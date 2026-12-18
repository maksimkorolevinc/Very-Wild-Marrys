using GameFlow;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Input
{
    /// <summary>
    /// Narrow adapter from UI/Cancel input to session pause intent.
    /// PlayerInputRouter remains the sole generated-input owner.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SessionPauseInputBridge : MonoBehaviour
    {
        [SerializeField] private PlayerInputRouter inputRouter;

        private GameSessionController _session;

        [Inject]
        public void Construct(GameSessionController session)
        {
            _session = session;
        }

        private void OnEnable()
        {
            if (inputRouter == null)
                inputRouter = GetComponentInParent<PlayerInputRouter>();

            if (inputRouter != null)
                inputRouter.CancelPressed += OnCancel;
        }

        private void OnDisable()
        {
            if (inputRouter != null)
                inputRouter.CancelPressed -= OnCancel;
        }

        private void OnCancel()
        {
            _session?.TogglePause();
        }
    }
}
