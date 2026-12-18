using Interaction;
using Infrastructure.Unity.Interaction;
using GamePresentation;
using UnityEngine;
using VContainer;
using Infrastructure.Unity.Input;

namespace Infrastructure.Unity.Player
{
    /// <summary>
    /// Cohesive held-world-object feature: target pickup, prompt/feedback and motion.
    /// It owns no input subscriptions and no equipped-item rules.
    /// </summary>
    public sealed class HeldObjectController : MonoBehaviour
    {
        [SerializeField] private HeldItemMotor heldItemMotor;
        [SerializeField] private PlayerMotor playerMovement;
        [SerializeField] private VisibilityView pickupPromptView;
        [SerializeField] private PlayerLookDetector lookDetector;
        [SerializeField] private SoundData pickupSound;
        private PlayerInputRouter inputRouter;

        private AudioService audioService;
        private bool canRelease = true;

        public bool IsHoldingObject => HeldObject != null;
        public GameObject HeldObject => heldItemMotor != null ? heldItemMotor.HeldObject : null;
        public Ray? AimRay => lookDetector != null ? lookDetector.AimRay : null;

        private void Awake() => inputRouter = GetComponentInParent<PlayerInputRouter>();

        [Inject]
        public void Construct(AudioService configuredAudioService) => audioService = configuredAudioService;

        private void Update()
        {
            pickupPromptView?.SetVisible(!IsHoldingObject && (inputRouter == null || !inputRouter.HandsBlocked) &&
                lookDetector != null && lookDetector.IsLookingAtPickup);
        }

        private void OnDisable() => pickupPromptView?.SetVisible(false, true);

        public bool TryPickUpLookTarget()
        {
            if (lookDetector == null || !lookDetector.IsLookingAtPickup || lookDetector.CurrentHoldable == null)
                return false;

            if (lookDetector.CurrentHoldable is not Component component || !lookDetector.CurrentHoldable.CanHold)
                return false;

            GameObject target = component.gameObject;
            if (heldItemMotor == null || !heldItemMotor.TryPickUp(target))
                return false;

            pickupPromptView?.SetVisible(false);
            if (!target.TryGetComponent<GrabJellyBounce>(out _))
                target.AddComponent<GrabJellyBounce>();

            foreach (IHoldLifecycle lifecycle in target.GetComponents<IHoldLifecycle>())
                lifecycle.OnHoldStarted();

            PlayPickupSound();
            return true;
        }

        public void Tick(Vector2 lookDelta, bool rotatePressed)
        {
            if (!IsHoldingObject)
            {
                canRelease = true;
                return;
            }

            if (playerMovement == null)
            {
                heldItemMotor.TickMotion(0f, false, false, false, Vector2.zero);
            }
            else
            {
                heldItemMotor.TickMotion(
                    playerMovement.NormalizedMoveSpeed,
                    playerMovement.grounded,
                    playerMovement.IsSprinting,
                    playerMovement.IsCrouching,
                    lookDelta);
            }

            if (rotatePressed)
            {
                canRelease = false;
                heldItemMotor.Rotate(lookDelta);
            }
            else
            {
                canRelease = true;
            }
        }

        public bool TryThrow(float speed) => canRelease && FinishRelease(heldItemMotor?.Throw(speed, AimRay));

        public bool Release(bool addForce) => FinishRelease(heldItemMotor?.Release(addForce));

        private bool FinishRelease(GameObject released)
        {
            if (released == null)
                return false;

            foreach (IHoldLifecycle lifecycle in released.GetComponents<IHoldLifecycle>())
                lifecycle.OnHoldEnded();

            canRelease = true;
            return true;
        }

        private void PlayPickupSound()
        {
            if (pickupSound == null || pickupSound.clip == null)
                return;

            audioService?.CreateSound()
                .WithSoundData(pickupSound)
                .With2D()
                .Play();
        }
    }
}
