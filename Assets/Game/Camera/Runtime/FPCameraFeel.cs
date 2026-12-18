using System.Collections.Generic;
using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Presentation-only first-person motion. It never decides gameplay movement and never
/// changes the player's look controls: PlayerMotor/PlayerLookController feed facts (moving/sprint/
/// crouch/grounded + look delta), and this component turns those facts into visual offsets.
/// </summary>
[DisallowMultipleComponent]
public sealed class FPCameraFeel : MonoBehaviour, IWeaponCameraFeedback
{
    [Header("Master")]
    public bool allEffectsEnabled = true;
    [Range(0f, 2f)] public float masterIntensity = 1f;

    [Header("References")]
    [SerializeField] private Rigidbody characterRb;
    [SerializeField] private Camera playerCamera;

    [Header("Head Bob")]
    public bool bobEnabled = true;
    [Range(0f, 0.1f)] public float bobAmplitudeX = 0.018f;
    [Range(0f, 0.1f)] public float bobAmplitudeY = 0.025f;
    [Range(0f, 20f)] public float bobFrequencyWalk = 9f;
    [Range(0f, 30f)] public float bobFrequencySprint = 13.5f;
    [Range(1f, 3f)] public float bobSprintAmplitudeScale = 1.3f;
    [Range(1f, 30f)] public float bobBlendSpeed = 14f;
    [SerializeField] private float bobReferenceSpeed = 7.5f;

    [Header("Strafe Tilt")]
    public bool tiltEnabled = true;
    [Range(0f, 8f)] public float maxTiltAngle = 1.6f;
    [Range(1f, 30f)] public float tiltSmoothSpeed = 14f;

    [Header("Landing Impact")]
    public bool impactEnabled = true;
    [Range(0f, 0.2f)] public float impactDepth = 0.045f;
    [Range(0.05f, 1f)] public float impactDuration = 0.22f;
    [Range(0f, 10f)] public float impactMinFallSpeed = 2.5f;
    [Range(0f, 30f)] public float impactMaxFallSpeed = 11f;
    [Header("Look Inertia")]
    public bool inertiaEnabled = true;
    [Range(0f, 0.08f)] public float inertiaMultiplier = 0.008f;
    [Range(1f, 30f)] public float inertiaDamping = 16f;

    [Header("Breathing")]
    public bool breathingEnabled = true;
    [Range(0.1f, 2f)] public float breathFrequency = 0.45f;
    [Range(0f, 0.02f)] public float breathAmplitudeY = 0.003f;
    [Range(0f, 0.02f)] public float breathAmplitudeX = 0.002f;
    [Range(0f, 1f)] public float breathAmplitudeRoll = 0.08f;
    [Range(0f, 5f)] public float breathIdleDelay = 1.2f;

    [Header("FOV")]
    public bool fovEnabled = true;
    [Range(40f, 120f)] public float baseFov = 70f;
    [Range(40f, 120f)] public float sprintFov = 75f;
    [Range(1f, 20f)] public float fovSpeed = 8f;
    [SerializeField] private Camera holdCamera;
    [SerializeField, Range(0f, 1f)] private float holdCameraZoomRatio = 0.65f;

    private readonly struct AimZoomEntry
    {
        public readonly float FovOffset;
        public readonly float MotionScale;

        public AimZoomEntry(float fovOffset, float motionScale)
        {
            FovOffset = fovOffset;
            MotionScale = motionScale;
        }
    }

    private readonly Dictionary<object, AimZoomEntry> aimZoomEntries = new();
    private CinemachineCamera cinemachineCamera;
    private float baseCinemachineFov;
    private float baseHoldFov = 90f;
    private float currentMotionScale = 1f;

    private Vector3 weaponRecoilPos;
    private Vector3 weaponRecoilRot;
    private float weaponFovPunch;

    private Vector3 _baseLocalPosition;
    private Quaternion _baseLocalRotation;
    private Quaternion _lookLocalRotation;

    private bool _isMoving;
    private bool _isSprinting;
    private bool _isCrouching;
    private bool _isGrounded;
    private bool _wasGrounded;

    private float _bobPhase;
    private float _bobBlend;
    private float _tilt;
    private Vector2 _lookDelta;
    private Vector2 _lookInertia;

    private float _idleTime;
    private float _breathPhase;
    private float _breathBlend;

    private float _lastAirborneVelocityY;
    private float _landingOffset;
    private float _landingVelocity;
    private Vector3 postureOffset, targetPostureOffset;
    [SerializeField, Min(1f)] private float postureBlendSpeed = 14f;

    public void SetPostureOffset(Vector3 offset) => targetPostureOffset = offset;

    public void SetMovementState(bool moving, bool sprinting, bool crouching, bool grounded)
    {
        _isMoving = moving;
        _isSprinting = sprinting && moving;
        _isCrouching = crouching;
        _isGrounded = grounded;
    }

    public void SetLookDelta(Vector2 delta)
    {
        _lookDelta = delta;
    }

    /// <summary>
    /// When this component lives on the same transform as PlayerMotor.playerCam,
    /// it becomes the single owner of that transform's local rotation and applies
    /// procedural motion additively on top of the look rotation.
    /// </summary>
    public void SetLookRotation(Quaternion localRotation)
    {
        _lookLocalRotation = localRotation;
    }

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();
        cinemachineCamera = GetComponent<CinemachineCamera>();
        if (cinemachineCamera != null)
            baseCinemachineFov = cinemachineCamera.Lens.FieldOfView;
        if (holdCamera == null && playerCamera != null)
        {
            foreach (var childCam in playerCamera.GetComponentsInChildren<Camera>(true))
            {
                if (childCam != playerCamera)
                {
                    holdCamera = childCam;
                    break;
                }
            }
        }
        if (holdCamera != null)
            baseHoldFov = holdCamera.fieldOfView;
        if (characterRb == null)
            characterRb = GetComponentInParent<Rigidbody>();

        _baseLocalPosition = transform.localPosition;
        _baseLocalRotation = transform.localRotation;
        _lookLocalRotation = _baseLocalRotation;

        if (cinemachineCamera == null && playerCamera != null && fovEnabled)
            playerCamera.fieldOfView = baseFov;
    }

    private void LateUpdate()
    {
        TickPresentation(Time.deltaTime);
    }

    private void TickPresentation(float dt)
    {
        postureOffset = Vector3.Lerp(postureOffset, targetPostureOffset, 1f - Mathf.Exp(-postureBlendSpeed * dt));
        if (!allEffectsEnabled)
        {
            Apply(_baseLocalPosition + postureOffset + weaponRecoilPos, _lookLocalRotation * Quaternion.Euler(weaponRecoilRot));
            _lookDelta = Vector2.zero;
            return;
        }

        UpdateLanding(dt);

        Vector3 positionOffset = Vector3.zero;
        Vector3 rotationOffset = Vector3.zero;

        float targetMotionScale = ComputeAimMotionScale();
        currentMotionScale = Damp(currentMotionScale, targetMotionScale, 12f, dt);

        if (bobEnabled)
            AddHeadBob(ref positionOffset, ref rotationOffset, dt);
        if (tiltEnabled)
            AddStrafeTilt(ref rotationOffset, dt);
        if (impactEnabled)
            positionOffset.y -= _landingOffset;
        if (inertiaEnabled)
            AddLookInertia(ref positionOffset, ref rotationOffset, dt);
        if (breathingEnabled)
            AddBreathing(ref positionOffset, ref rotationOffset, dt);

        positionOffset *= currentMotionScale;
        rotationOffset *= currentMotionScale;

        UpdateFov(dt);

        positionOffset += weaponRecoilPos;
        rotationOffset += weaponRecoilRot;

        positionOffset *= masterIntensity;
        rotationOffset *= masterIntensity;

        Apply(
            _baseLocalPosition + postureOffset + positionOffset,
            _lookLocalRotation * Quaternion.Euler(rotationOffset));

        _lookDelta = Vector2.zero;
    }

    private void AddHeadBob(ref Vector3 position, ref Vector3 rotation, float dt)
    {
        float horizontalSpeed = HorizontalSpeed();
        float speed01 = Mathf.Clamp01(horizontalSpeed / Mathf.Max(0.01f, bobReferenceSpeed));
        float targetBlend = _isGrounded && _isMoving && horizontalSpeed > 0.08f ? 1f : 0f;
        _bobBlend = Damp(_bobBlend, targetBlend, bobBlendSpeed, dt);

        float frequency = _isSprinting ? bobFrequencySprint : bobFrequencyWalk;
        frequency *= Mathf.Lerp(0.72f, 1f, speed01);
        _bobPhase += dt * frequency;

        float amplitude = Mathf.Lerp(0.55f, 1f, speed01) * _bobBlend;
        if (_isSprinting)
            amplitude *= bobSprintAmplitudeScale;
        if (_isCrouching)
            amplitude *= 0.55f;

        float step = Mathf.Sin(_bobPhase);
        float side = Mathf.Sin(_bobPhase * 0.5f);

        position.x += side * bobAmplitudeX * amplitude;
        position.y -= Mathf.Abs(step) * bobAmplitudeY * amplitude;
        rotation.x += step * 0.45f * amplitude;
        rotation.y += side * 0.22f * amplitude;
        rotation.z += side * 0.55f * amplitude;
    }

    private void AddStrafeTilt(ref Vector3 rotation, float dt)
    {
        float strafeSpeed = 0f;
        if (characterRb != null)
        {
            Transform basis = transform.parent != null ? transform.parent : transform;
            Vector3 localVelocity = basis.InverseTransformDirection(characterRb.linearVelocity);
            strafeSpeed = localVelocity.x;
        }

        float target = -Mathf.Clamp(strafeSpeed / Mathf.Max(1f, bobReferenceSpeed), -1f, 1f) * maxTiltAngle;
        _tilt = Damp(_tilt, target, tiltSmoothSpeed, dt);
        rotation.z += _tilt;
    }

    private void AddLookInertia(ref Vector3 position, ref Vector3 rotation, float dt)
    {
        Vector2 target = -_lookDelta * inertiaMultiplier;
        float t = 1f - Mathf.Exp(-inertiaDamping * dt);
        _lookInertia = Vector2.Lerp(_lookInertia, target, t);

        position.x += _lookInertia.x;
        position.y += _lookInertia.y;
        rotation.z += _lookInertia.x * 18f;
    }

    private void AddBreathing(ref Vector3 position, ref Vector3 rotation, float dt)
    {
        bool actuallyIdle = !_isMoving && HorizontalSpeed() < 0.08f;
        if (actuallyIdle)
            _idleTime += dt;
        else
            _idleTime = 0f;

        float targetBlend = _idleTime > breathIdleDelay ? 1f : 0f;
        _breathBlend = Damp(_breathBlend, targetBlend, 3f, dt);
        _breathPhase += dt * breathFrequency * Mathf.PI * 2f;

        position.x += Mathf.Sin(_breathPhase * 0.5f) * breathAmplitudeX * _breathBlend;
        position.y += Mathf.Sin(_breathPhase) * breathAmplitudeY * _breathBlend;
        rotation.z += Mathf.Sin(_breathPhase * 0.33f) * breathAmplitudeRoll * _breathBlend;
    }

    private void UpdateLanding(float dt)
    {
        if (!_isGrounded && characterRb != null)
            _lastAirborneVelocityY = Mathf.Min(_lastAirborneVelocityY, characterRb.linearVelocity.y);

        if (!_wasGrounded && _isGrounded)
        {
            float fallSpeed = Mathf.Abs(Mathf.Min(0f, _lastAirborneVelocityY));
            if (impactEnabled && fallSpeed >= impactMinFallSpeed)
            {
                float strength = Mathf.InverseLerp(impactMinFallSpeed, impactMaxFallSpeed, fallSpeed);
                _landingOffset = Mathf.Max(_landingOffset, impactDepth * strength);
                _landingVelocity = 0f;
            }

            _lastAirborneVelocityY = 0f;
        }

        float smoothTime = Mathf.Max(0.035f, impactDuration * 0.5f);
        _landingOffset = Mathf.SmoothDamp(
            _landingOffset,
            0f,
            ref _landingVelocity,
            smoothTime,
            Mathf.Infinity,
            dt);

        _wasGrounded = _isGrounded;
    }

    private void UpdateFov(float dt)
    {
        if (!fovEnabled || (cinemachineCamera == null && playerCamera == null))
            return;

        float aimFovOffset = ComputeAimFovOffset();
        bool isAiming = aimFovOffset < -0.1f;
        float sprintDelta = Mathf.Max(0f, sprintFov - baseFov);
        float blend = 1f - Mathf.Exp(-fovSpeed * dt);

        if (cinemachineCamera != null)
        {
            float neutral = baseCinemachineFov > 1f ? baseCinemachineFov : baseFov;
            float baseTarget = neutral + (_isSprinting && !isAiming ? sprintDelta : 0f) + aimFovOffset;
            float targetFov = Mathf.Clamp(baseTarget + weaponFovPunch, 35f, 115f);
            var lens = cinemachineCamera.Lens;
            lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, targetFov, blend);
            cinemachineCamera.Lens = lens;
        }
        else if (playerCamera != null)
        {
            float baseTarget = (_isSprinting && !isAiming ? sprintFov : baseFov) + aimFovOffset;
            float targetFov = Mathf.Clamp(baseTarget + weaponFovPunch, 35f, 115f);
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, blend);
        }

        if (holdCamera != null)
        {
            float targetHoldFov = Mathf.Clamp(baseHoldFov + aimFovOffset * holdCameraZoomRatio + weaponFovPunch * 0.45f, 45f, 110f);
            holdCamera.fieldOfView = Mathf.Lerp(holdCamera.fieldOfView, targetHoldFov, blend);
        }
    }

    public void SetAimZoom(object owner, float fovOffset, float motionScale)
    {
        if (owner == null) return;
        aimZoomEntries[owner] = new AimZoomEntry(fovOffset, Mathf.Clamp(motionScale, 0.1f, 1f));
    }

    public void ClearAimZoom(object owner)
    {
        if (owner == null) return;
        aimZoomEntries.Remove(owner);
    }

    private float ComputeAimFovOffset()
    {
        float sum = 0f;
        foreach (var entry in aimZoomEntries.Values)
            sum += entry.FovOffset;
        return sum;
    }

    private float ComputeAimMotionScale()
    {
        float scale = 1f;
        foreach (var entry in aimZoomEntries.Values)
            scale = Mathf.Min(scale, entry.MotionScale);
        return scale;
    }

    private Tween recoilTween, fovTween;
    public void PlayWeaponRecoil(Vector3 rotationKick, Vector3 positionKick, float duration)
    {
        recoilTween?.Kill();
        weaponRecoilRot = Vector3.zero;
        weaponRecoilPos = Vector3.zero;

        float safeDuration = Mathf.Max(0.01f, duration);
        Sequence sequence = DOTween.Sequence();
        recoilTween = sequence;
        sequence.Append(DOTween.To(
            () => weaponRecoilRot,
            value => weaponRecoilRot = value,
            rotationKick,
            safeDuration * 0.2f).SetEase(Ease.OutQuad));
        sequence.Join(DOTween.To(
            () => weaponRecoilPos,
            value => weaponRecoilPos = value,
            positionKick,
            safeDuration * 0.2f).SetEase(Ease.OutQuad));
        sequence.Append(DOTween.To(
            () => weaponRecoilRot,
            value => weaponRecoilRot = value,
            Vector3.zero,
            safeDuration * 0.8f).SetEase(Ease.InOutSine));
        sequence.Join(DOTween.To(
            () => weaponRecoilPos,
            value => weaponRecoilPos = value,
            Vector3.zero,
            safeDuration * 0.8f).SetEase(Ease.InOutSine));
    }

    public void PunchFov(float amount, float duration)
    {
        fovTween?.Kill();
        weaponFovPunch = 0f;
        float half = Mathf.Max(0.01f, duration * 0.5f);
        Sequence sequence = DOTween.Sequence();
        fovTween = sequence;
        sequence.Append(DOTween.To(
            () => weaponFovPunch,
            value => weaponFovPunch = value,
            amount,
            half).SetEase(Ease.OutQuad));
        sequence.Append(DOTween.To(
            () => weaponFovPunch,
            value => weaponFovPunch = value,
            0f,
            half).SetEase(Ease.InOutSine));
    }

    private void OnDestroy() { recoilTween?.Kill(); fovTween?.Kill(); }

    private float HorizontalSpeed()
    {
        if (characterRb == null)
            return 0f;

        Vector3 velocity = characterRb.linearVelocity;
        velocity.y = 0f;
        return velocity.magnitude;
    }

    private void Apply(Vector3 localPosition, Quaternion localRotation)
    {
        transform.localPosition = localPosition;
        transform.localRotation = localRotation;
    }

    private static float Damp(float current, float target, float speed, float dt)
    {
        return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (sprintFov < baseFov)
            sprintFov = baseFov;
        if (impactMaxFallSpeed < impactMinFallSpeed)
            impactMaxFallSpeed = impactMinFallSpeed;
    }
#endif
}
