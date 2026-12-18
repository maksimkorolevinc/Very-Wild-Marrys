using UnityEngine;
using GameFlow;
using Infrastructure.Unity.Input;
using VContainer;
using System;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class PlayerMotor : MonoBehaviour, IGameSessionFeature, IPlayerMovementControl, IJumpModifierSink, ISpeedModifierSink
{
    [Header("References")]
    public Transform playerCam;
    public Transform orientation;

    [Header("Movement")]
    [Tooltip("Walking top speed in metres per second.")]
    public float maxSpeed = 7.5f;
    [SerializeField] private float sprintMultiplier = 1.5f;
    [SerializeField] private float crouchSpeedMultiplier = 0.55f;
    [SerializeField] private float wallContactMemory = 0.08f;

    public bool grounded;
    public LayerMask whatIsGround;
    public float maxSlopeAngle = 55f;

    [Header("Grounding")]
    [SerializeField] private float groundCheckDistance = 0.28f;
    [SerializeField] private float groundProbeInset = 0.04f;
    [SerializeField] private float extraFallGravity = 18f;
    [SerializeField] private float floorContactMemory = 0.08f;

    [Header("Crouch")]
    [SerializeField, Range(0.25f, 0.9f)] private float crouchHeightRatio = 0.38f;
    [SerializeField, Range(0.45f, 1f)] private float crouchRadiusRatio = 0.68f;
    [SerializeField] private float standClearance = 0.05f;

    [Header("Jump")]
    [SerializeField] private float jumpVelocity = 7.8f;
    [SerializeField] private float jumpCooldown = 0.12f;
    [SerializeField] private float coyoteTime = 0.1f;
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Input")]
    [SerializeField] private PlayerInputRouter inputRouter;

    [Header("Camera Feel")]
    [SerializeField] private FPCameraFeel cameraFeel;
    [SerializeField] private float crouchCameraPivotOffset = -0.95f;

    [Header("SFX")]
    [SerializeField] private SoundData jumpSound;
    [SerializeField] private AudioSource footSteps;
    private AudioService _audioService;

    private Rigidbody _body;
    private CapsuleCollider _capsule;
    private float _moveX;
    private float _moveY;
    private bool _sprinting;
    private bool _crouching;
    private bool _canMove;
    private bool _sessionAllowsMovement;
    private readonly HashSet<object> _movementBlockers = new();

    private Vector3 _groundNormal = Vector3.up;
    private Vector3 _lastFloorNormal = Vector3.up;
    private Vector3 _wallNormal;
    private float _lastFloorContactTime = float.NegativeInfinity;
    private float _lastWallContactTime = float.NegativeInfinity;
    private float _lastGroundedTime = float.NegativeInfinity;
    private float _lastJumpPressedTime = float.NegativeInfinity;
    private float _lastJumpTime = float.NegativeInfinity;

    private float _standingCapsuleHeight;
    private float _standingCapsuleRadius;
    private Vector3 _standingCapsuleCenter;
    private PhysicsMaterial _runtimeMovementMaterial;

    public bool IsSprinting => _sprinting && !_crouching && HasMoveInput;
    public bool IsCrouching => _crouching;
    public bool ControlsEnabled => _canMove;
    public float HorizontalSpeed
    {
        get
        {
            if (_body == null)
                return 0f;

            Vector3 velocity = _body.linearVelocity;
            velocity.y = 0f;
            return velocity.magnitude;
        }
    }

    public float NormalizedMoveSpeed
    {
        get
        {
            float referenceSpeed = Mathf.Max(0.01f, maxSpeed * sprintMultiplier);
            return Mathf.Clamp01(HorizontalSpeed / referenceSpeed);
        }
    }

    private bool HasMoveInput => Mathf.Abs(_moveX) > 0.01f || Mathf.Abs(_moveY) > 0.01f;

    [Inject]
    public void Construct(AudioService audioService)
    {
        _audioService = audioService;
    }

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();

        _standingCapsuleHeight = _capsule.height;
        _standingCapsuleRadius = _capsule.radius;
        _standingCapsuleCenter = _capsule.center;

        _body.interpolation = RigidbodyInterpolation.Interpolate;
        _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _body.constraints |= RigidbodyConstraints.FreezeRotation;

        if (cameraFeel == null)
        {
            if (playerCam != null)
                cameraFeel = playerCam.GetComponent<FPCameraFeel>() ?? playerCam.GetComponentInChildren<FPCameraFeel>(true);

            if (cameraFeel == null)
                cameraFeel = GetComponentInChildren<FPCameraFeel>(true);
        }

        ConfigureLowFrictionCollider();
        _sessionAllowsMovement = false;
        _movementBlockers.Clear();
        DisableMovement();
    }

    private void Start()
    {
        if (inputRouter == null)
            inputRouter = GetComponentInParent<PlayerInputRouter>();

        if (inputRouter == null)
        {
            Debug.LogError("[VWM:Player] PlayerMovement requires PlayerInputRouter.", this);
            return;
        }

    }

    private void OnDestroy()
    {
        if (_runtimeMovementMaterial != null)
            Destroy(_runtimeMovementMaterial);
    }

    private void Update()
    {
        ReadInput();
    }

    private void FixedUpdate()
    {
        UpdateGrounding();
        SimulateMovement();
        TryConsumeBufferedJump();
        ApplyExtraGravity();
    }

    private void LateUpdate()
    {
        UpdateFootsteps();
    }

    private void ReadInput()
    {
        if (inputRouter == null || inputRouter.Input == null)
            return;

        if (!_canMove)
        {
            _moveX = 0f;
            _moveY = 0f;
            _sprinting = false;
            cameraFeel?.SetMovementState(false, false, _crouching, grounded);
            return;
        }

        Vector2 moveInput = inputRouter.Move;
        _moveX = moveInput.x;
        _moveY = moveInput.y;
        _sprinting = inputRouter.SprintPressed;

        if (inputRouter.JumpPressedThisFrame)
        {
            UpdateGrounding();
            _lastJumpPressedTime = Time.time;
        }

        bool wantsCrouch = inputRouter.CrouchPressed;
        if (wantsCrouch && !_crouching)
            EnterCrouch();
        else if (!wantsCrouch && _crouching && CanStand())
            ExitCrouch();

        cameraFeel?.SetMovementState(
            HasMoveInput,
            IsSprinting,
            _crouching,
            grounded);
    }

    private void SimulateMovement()
    {
        Vector3 velocity = _body.linearVelocity;
        Vector3 up = grounded ? _groundNormal : Vector3.up;
        Vector3 originalPlanarVelocity = Vector3.ProjectOnPlane(velocity, up);
        Vector3 normalVelocity = velocity - originalPlanarVelocity;
        Vector3 planarVelocity = SlideAlongWall(originalPlanarVelocity);

        if (!_canMove)
        {
            if (grounded && Vector3.Dot(normalVelocity, _groundNormal) < 0f)
                normalVelocity = Vector3.zero;

            // Movement lock must feel immediate as well; no residual horizontal drift.
            _body.linearVelocity = normalVelocity;
            return;
        }

        Vector3 moveDirection = orientation != null
            ? orientation.forward * _moveY + orientation.right * _moveX
            : transform.forward * _moveY + transform.right * _moveX;

        moveDirection.y = 0f;
        if (moveDirection.sqrMagnitude > 1f)
            moveDirection.Normalize();

        float targetSpeed = EffectiveMaxSpeed;
        if (IsSprinting)
            targetSpeed *= sprintMultiplier;
        if (_crouching)
            targetSpeed *= crouchSpeedMultiplier;

        Vector3 desiredVelocity = moveDirection.sqrMagnitude > 0.0001f
            ? Vector3.ProjectOnPlane(moveDirection, up).normalized * targetSpeed
            : Vector3.zero;

        desiredVelocity = SlideAlongWall(desiredVelocity);

        // No acceleration/deceleration smoothing. On the ground input maps directly
        // to the requested horizontal speed. In the air, new directional input also
        // applies immediately; releasing input preserves the current airborne momentum.
        Vector3 nextPlanarVelocity = grounded || HasMoveInput
            ? desiredVelocity
            : planarVelocity;

        if (grounded && Vector3.Dot(normalVelocity, _groundNormal) < 0f)
            normalVelocity = Vector3.zero;

        _body.linearVelocity = nextPlanarVelocity + normalVelocity;
    }

    private Vector3 SlideAlongWall(Vector3 velocity)
    {
        if (Time.time - _lastWallContactTime > wallContactMemory || _wallNormal.sqrMagnitude < 0.5f)
            return velocity;

        if (Vector3.Dot(velocity, _wallNormal) >= 0f)
            return velocity;

        return Vector3.ProjectOnPlane(velocity, _wallNormal);
    }

    private void TryConsumeBufferedJump()
    {
        bool buffered = Time.time - _lastJumpPressedTime <= jumpBufferTime;
        bool coyote = grounded || Time.time - _lastGroundedTime <= coyoteTime;
        bool cooldownReady = Time.time - _lastJumpTime >= jumpCooldown;

        if (!buffered || !coyote || !cooldownReady || !_canMove)
            return;

        Vector3 velocity = _body.linearVelocity;
        velocity.y = EffectiveJumpVelocity;
        _body.linearVelocity = velocity;

        grounded = false;
        _lastFloorContactTime = float.NegativeInfinity;
        _lastJumpTime = Time.time;
        _lastJumpPressedTime = float.NegativeInfinity;

        if (jumpSound != null)
        {
            _audioService?.CreateSound()
                .WithSoundData(jumpSound)
                .With2D()
                .Play();
        }
    }

    private void ApplyExtraGravity()
    {
        if (!grounded && _body.linearVelocity.y < 0f)
            _body.AddForce(Vector3.down * extraFallGravity, ForceMode.Acceleration);
    }

    private void UpdateGrounding()
    {
        Bounds bounds = _capsule.bounds;
        Vector3 origin = bounds.center + transform.up * groundProbeInset;
        float castDistance = bounds.extents.y + groundCheckDistance + groundProbeInset;

        bool hitGround = Physics.Raycast(
            origin,
            -transform.up,
            out RaycastHit hit,
            castDistance,
            whatIsGround,
            QueryTriggerInteraction.Ignore);

        if (hitGround && IsFloor(hit.normal))
        {
            grounded = true;
            _groundNormal = hit.normal;
            _lastFloorNormal = hit.normal;
            _lastGroundedTime = Time.time;
        }
        else if (Time.time - _lastFloorContactTime <= floorContactMemory)
        {
            // Collision contacts are the authoritative fallback for authored floors
            // that sit slightly outside the probe distance/layer mask. This also
            // keeps jumping reliable on seams and edges without widening the probe
            // enough to mistake nearby walls for ground.
            grounded = true;
            _groundNormal = _lastFloorNormal;
            _lastGroundedTime = Time.time;
        }
        else
        {
            grounded = false;
            _groundNormal = Vector3.up;
        }
    }

    private bool IsFloor(Vector3 normal)
    {
        return Vector3.Angle(Vector3.up, normal) <= maxSlopeAngle;
    }

    private void OnCollisionStay(Collision collision)
    {
        Vector3 bestWallNormal = Vector3.zero;
        float bestIntoWall = 0f;
        Vector3 horizontalVelocity = _body.linearVelocity;
        horizontalVelocity.y = 0f;

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (IsFloor(normal))
            {
                _lastFloorNormal = normal;
                _lastFloorContactTime = Time.time;
                continue;
            }

            Vector3 horizontalNormal = Vector3.ProjectOnPlane(normal, Vector3.up);
            if (horizontalNormal.sqrMagnitude < 0.25f)
                continue;

            horizontalNormal.Normalize();
            float intoWall = -Vector3.Dot(horizontalVelocity, horizontalNormal);
            if (intoWall > bestIntoWall)
            {
                bestIntoWall = intoWall;
                bestWallNormal = horizontalNormal;
            }
        }

        if (bestWallNormal.sqrMagnitude > 0.5f)
        {
            _wallNormal = bestWallNormal;
            _lastWallContactTime = Time.time;
        }
    }

    private void EnterCrouch()
    {
        _crouching = true;
        float crouchedRadius = _standingCapsuleRadius * crouchRadiusRatio;
        float crouchedHeight = Mathf.Max(
            crouchedRadius * 2f,
            _standingCapsuleHeight * crouchHeightRatio);

        float heightDelta = _standingCapsuleHeight - crouchedHeight;
        _capsule.radius = crouchedRadius;
        _capsule.height = crouchedHeight;
        _capsule.center = _standingCapsuleCenter + Vector3.down * (heightDelta * 0.5f);

        cameraFeel?.SetPostureOffset(Vector3.up * crouchCameraPivotOffset);
    }

    private void ExitCrouch()
    {
        _crouching = false;
        _capsule.radius = _standingCapsuleRadius;
        _capsule.height = _standingCapsuleHeight;
        _capsule.center = _standingCapsuleCenter;

        cameraFeel?.SetPostureOffset(Vector3.zero);
    }

    private bool CanStand()
    {
        float crouchedTop = _capsule.center.y + _capsule.height * 0.5f;
        float standingTop = _standingCapsuleCenter.y + _standingCapsuleHeight * 0.5f;
        float requiredSpace = standingTop - crouchedTop;

        if (requiredSpace <= 0f)
            return true;

        float radius = Mathf.Max(0.05f, _standingCapsuleRadius - standClearance);
        Vector3 center = transform.TransformPoint(_capsule.center);
        Vector3 currentTopSphereCenter = center + transform.up * (_capsule.height * 0.5f - radius);

        return !Physics.SphereCast(
            currentTopSphereCenter,
            radius,
            Vector3.up,
            out _,
            requiredSpace + standClearance,
            whatIsGround,
            QueryTriggerInteraction.Ignore);
    }

    private void ConfigureLowFrictionCollider()
    {
        _runtimeMovementMaterial = new PhysicsMaterial("Player Movement - Runtime")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounciness = 0f,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        _capsule.material = _runtimeMovementMaterial;
    }

    private readonly Dictionary<object, float> jumpMultipliers = new();
    public float EffectiveJumpVelocity
    {
        get
        {
            float value = jumpVelocity;
            foreach (float multiplier in jumpMultipliers.Values) value *= multiplier;
            return value;
        }
    }
    public void SetJumpMultiplier(object owner, float multiplier)
    {
        if (owner == null) throw new ArgumentNullException(nameof(owner));
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f) throw new ArgumentOutOfRangeException(nameof(multiplier));
        jumpMultipliers[owner] = multiplier;
    }
    public void RemoveJumpMultiplier(object owner) { if (owner != null) jumpMultipliers.Remove(owner); }

    private readonly Dictionary<object, float> speedMultipliers = new();
    public float EffectiveMaxSpeed
    {
        get
        {
            float value = maxSpeed;
            foreach (float multiplier in speedMultipliers.Values) value *= multiplier;
            return value;
        }
    }
    public void SetSpeedMultiplier(object owner, float multiplier)
    {
        if (owner == null) throw new ArgumentNullException(nameof(owner));
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f) throw new ArgumentOutOfRangeException(nameof(multiplier));
        speedMultipliers[owner] = multiplier;
    }
    public void RemoveSpeedMultiplier(object owner) { if (owner != null) speedMultipliers.Remove(owner); }

    public Vector2 FindVelRelativeToLook()
    {
        if (_body == null)
            return Vector2.zero;

        Vector3 horizontalVelocity = _body.linearVelocity;
        horizontalVelocity.y = 0f;

        Transform basis = orientation != null ? orientation : transform;
        return new Vector2(
            Vector3.Dot(horizontalVelocity, basis.right),
            Vector3.Dot(horizontalVelocity, basis.forward));
    }

    private void UpdateFootsteps()
    {
        if (footSteps == null)
            return;

        bool audible = _canMove && grounded && HasMoveInput && HorizontalSpeed > 0.25f;
        float targetVolume = audible
            ? Mathf.Lerp(0.1f, 0.22f, NormalizedMoveSpeed)
            : 0f;

        footSteps.volume = Mathf.MoveTowards(
            footSteps.volume,
            targetVolume,
            Time.deltaTime * 1.5f);
    }

    private void EnableMovement()
    {
        _canMove = true;
        if (footSteps != null)
            footSteps.enabled = true;
    }

    private void DisableMovement()
    {
        _canMove = false;
        _moveX = 0f;
        _moveY = 0f;
        _sprinting = false;
        if (footSteps != null)
            footSteps.enabled = false;
    }

    public void StartSession()
    {
        _sessionAllowsMovement = true;
        RefreshMovementAvailability();
    }

    public void PauseSession()
    {
        _sessionAllowsMovement = false;
        RefreshMovementAvailability();
    }

    public void ResumeSession()
    {
        _sessionAllowsMovement = true;
        RefreshMovementAvailability();
    }

    public void StopSession()
    {
        jumpMultipliers.Clear();
        speedMultipliers.Clear();
        _sessionAllowsMovement = false;
        RefreshMovementAvailability();
    }

    public void SetMovementBlocked(object owner, bool blocked)
    {
        if (owner == null)
            throw new ArgumentNullException(nameof(owner));

        if (blocked)
            _movementBlockers.Add(owner);
        else
            _movementBlockers.Remove(owner);

        RefreshMovementAvailability();
    }

    private void RefreshMovementAvailability()
    {
        if (_sessionAllowsMovement && _movementBlockers.Count == 0)
            EnableMovement();
        else
            DisableMovement();
    }

}
