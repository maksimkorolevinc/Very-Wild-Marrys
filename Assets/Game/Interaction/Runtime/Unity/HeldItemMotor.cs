using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure.Unity.Interaction
{
    /// <summary>
    /// Sole owner of the physical/visual transform state of the currently held world object.
    /// Pickup, drop, throw, manual rotation and movement sway all live here so several
    /// unrelated components never fight over the same Transform/Rigidbody.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeldItemMotor : MonoBehaviour
    {
        [Header("Holder")]
        [SerializeField] private Transform holdPosition;
        [SerializeField] private Transform playerView;
        [SerializeField] private Transform holderFacingTarget;
        [SerializeField] private Collider holderCollider;

        [Header("Physics")]
        [SerializeField, Min(0f)] private float throwSpeed = 8f;
        [SerializeField, Min(0f)] private float dropSpeed = 1.5f;
        [SerializeField] private string heldLayerName = "Hold";

        [Header("Pickup")]
        [SerializeField] private float pickupTransitionDuration = 0.16f;
        [SerializeField] private float rotationSensitivity = 0.01f;

        [Header("Movement Animation")]
        [SerializeField] private Vector2 walkBobAmplitude = new(0.012f, 0.018f);
        [SerializeField] private float walkBobFrequency = 9f;
        [SerializeField] private float sprintFrequencyMultiplier = 1.25f;
        [SerializeField] private float sprintAmplitudeMultiplier = 1.35f;
        [SerializeField] private float crouchAmplitudeMultiplier = 0.55f;
        [SerializeField] private float movementBlendSpeed = 14f;
        [SerializeField] private float lookSwayPosition = 0.0012f;
        [SerializeField] private float lookSwayRotation = 0.16f;
        [SerializeField] private float lookSwayReturnSpeed = 18f;

        private readonly List<LayerSnapshot> _layerSnapshots = new();

        private GameObject _heldObject;
        private Rigidbody _heldBody;
        private Collider _heldCollider;
        private int _heldLayer;

        private Vector3 _holdBaseLocalPosition;
        private Quaternion _holdBaseLocalRotation;
        private Vector3 _pickupStartLocalPosition;
        private float _pickupElapsed;
        private bool _isTransitioning;

        private float _bobPhase;
        private float _movementBlend;
        private Vector2 _lookSway;

        public bool IsHoldingObject => _heldObject != null;
        public GameObject HeldObject => _heldObject;

        private void Awake()
        {
            if (playerView == null) playerView = transform;
            _heldLayer = LayerMask.NameToLayer(heldLayerName);

            if (holdPosition != null)
            {
                _holdBaseLocalPosition = holdPosition.localPosition;
                _holdBaseLocalRotation = holdPosition.localRotation;
            }
        }

        private void OnDisable()
        {
            ResetHolderMotion();
        }

        public bool TryPickUp(GameObject item)
        {
            if (_heldObject != null || item == null || holdPosition == null)
                return false;

            if (!item.TryGetComponent(out Rigidbody body) ||
                !item.TryGetComponent(out Collider itemCollider))
                return false;

            _heldObject = item;
            _heldBody = body;
            _heldCollider = itemCollider;

            SnapshotAndApplyHeldLayer(item);

            if (holderCollider != null)
                Physics.IgnoreCollision(_heldCollider, holderCollider, true);

            _heldBody.linearVelocity = Vector3.zero;
            _heldBody.angularVelocity = Vector3.zero;
            _heldBody.isKinematic = true;

            if (holderFacingTarget != null)
            {
                item.transform.LookAt(holderFacingTarget.position);
                item.transform.Rotate(Vector3.up, 180f);
            }

            item.transform.SetParent(holdPosition, true);
            _pickupStartLocalPosition = item.transform.localPosition;
            _pickupElapsed = 0f;
            _isTransitioning = pickupTransitionDuration > 0.001f;

            if (!_isTransitioning)
                item.transform.localPosition = Vector3.zero;

            return true;
        }

        /// <summary>
        /// Updates held-item presentation from the same movement facts that drive the player.
        /// No independent tween/timer owns the object anymore.
        /// </summary>
        public void TickMotion(
            float normalizedSpeed,
            bool grounded,
            bool sprinting,
            bool crouching,
            Vector2 lookDelta)
        {
            if (_heldObject == null || holdPosition == null)
            {
                ResetHolderMotion();
                return;
            }

            float dt = Time.deltaTime;
            UpdatePickupTransition(dt);

            float movingTarget = grounded && normalizedSpeed > 0.02f ? 1f : 0f;
            _movementBlend = Damp(_movementBlend, movingTarget, movementBlendSpeed, dt);

            float frequency = walkBobFrequency;
            float amplitudeScale = Mathf.Clamp01(normalizedSpeed);

            if (sprinting)
            {
                frequency *= sprintFrequencyMultiplier;
                amplitudeScale *= sprintAmplitudeMultiplier;
            }

            if (crouching)
                amplitudeScale *= crouchAmplitudeMultiplier;

            _bobPhase += dt * frequency * Mathf.Lerp(0.65f, 1f, Mathf.Clamp01(normalizedSpeed));

            Vector3 bobOffset = Vector3.zero;
            if (_movementBlend > 0.001f)
            {
                float x = Mathf.Sin(_bobPhase * 0.5f) * walkBobAmplitude.x;
                float y = -Mathf.Abs(Mathf.Sin(_bobPhase)) * walkBobAmplitude.y;
                bobOffset = new Vector3(x, y, 0f) * amplitudeScale * _movementBlend;
            }

            Vector2 lookTarget = new(
                Mathf.Clamp(-lookDelta.x * lookSwayPosition, -0.025f, 0.025f),
                Mathf.Clamp(-lookDelta.y * lookSwayPosition, -0.02f, 0.02f));
            _lookSway = Vector2.Lerp(
                _lookSway,
                lookTarget,
                1f - Mathf.Exp(-lookSwayReturnSpeed * dt));

            Vector3 targetPosition = _holdBaseLocalPosition + bobOffset + new Vector3(_lookSway.x, _lookSway.y, 0f);
            holdPosition.localPosition = Vector3.Lerp(
                holdPosition.localPosition,
                targetPosition,
                1f - Mathf.Exp(-movementBlendSpeed * dt));

            float bobRoll = Mathf.Sin(_bobPhase * 0.5f) * 0.7f * amplitudeScale * _movementBlend;
            Vector3 swayEuler = new(
                _lookSway.y * lookSwayRotation * 100f,
                -_lookSway.x * lookSwayRotation * 100f,
                bobRoll);
            Quaternion targetRotation = _holdBaseLocalRotation * Quaternion.Euler(swayEuler);
            holdPosition.localRotation = Quaternion.Slerp(
                holdPosition.localRotation,
                targetRotation,
                1f - Mathf.Exp(-movementBlendSpeed * dt));
        }

        public void Rotate(Vector2 lookDelta)
        {
            if (_heldObject == null)
                return;

            _heldObject.transform.Rotate(Vector3.down, lookDelta.x * rotationSensitivity, Space.Self);
            _heldObject.transform.Rotate(Vector3.right, lookDelta.y * rotationSensitivity, Space.Self);
        }

        private Ray HolderView => new(playerView.position, playerView.forward);

        public GameObject Release(bool addForce) =>
            addForce ? Throw(throwSpeed, null) : ReleaseAtSpeed(dropSpeed, null);

        public GameObject Throw(float speed, Ray? aim) => ReleaseAtSpeed(speed, aim ?? HolderView);

        private GameObject ReleaseAtSpeed(float speed, Ray? aim)
        {
            if (_heldObject == null)
                return null;

            GameObject released = _heldObject;
            Vector3 origin = released.transform.position;

            if (_heldCollider != null && holderCollider != null)
                Physics.IgnoreCollision(_heldCollider, holderCollider, false);

            RestoreOriginalLayers();

            if (_heldBody != null)
                WorldThrowMotion.Launch(released, origin, (aim ?? HolderView).direction * speed, holderCollider, aim);
            else
                released.transform.SetParent(null, true);

            _heldObject = null;
            _heldBody = null;
            _heldCollider = null;
            _isTransitioning = false;
            ResetHolderMotion();
            return released;
        }

        private void UpdatePickupTransition(float dt)
        {
            if (!_isTransitioning || _heldObject == null)
                return;

            _pickupElapsed += dt;
            float t = Mathf.Clamp01(_pickupElapsed / pickupTransitionDuration);
            float eased = t * t * (3f - 2f * t);
            _heldObject.transform.localPosition = Vector3.LerpUnclamped(
                _pickupStartLocalPosition,
                Vector3.zero,
                eased);

            if (t >= 1f)
            {
                _heldObject.transform.localPosition = Vector3.zero;
                _isTransitioning = false;
            }
        }

        private void ResetHolderMotion()
        {
            _movementBlend = 0f;
            _lookSway = Vector2.zero;

            if (holdPosition == null)
                return;

            holdPosition.localPosition = _holdBaseLocalPosition;
            holdPosition.localRotation = _holdBaseLocalRotation;
        }

        private static float Damp(float current, float target, float speed, float dt)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
        }

        private void SnapshotAndApplyHeldLayer(GameObject item)
        {
            _layerSnapshots.Clear();

            foreach (Transform child in item.GetComponentsInChildren<Transform>(true))
            {
                _layerSnapshots.Add(new LayerSnapshot(child.gameObject, child.gameObject.layer));
                if (_heldLayer >= 0)
                    child.gameObject.layer = _heldLayer;
            }
        }

        private void RestoreOriginalLayers()
        {
            foreach (LayerSnapshot snapshot in _layerSnapshots)
            {
                if (snapshot.GameObject != null)
                    snapshot.GameObject.layer = snapshot.Layer;
            }

            _layerSnapshots.Clear();
        }

        private readonly struct LayerSnapshot
        {
            public LayerSnapshot(GameObject gameObject, int layer)
            {
                GameObject = gameObject;
                Layer = layer;
            }

            public GameObject GameObject { get; }
            public int Layer { get; }
        }
    }
}
