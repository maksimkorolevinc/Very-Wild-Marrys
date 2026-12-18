using DialogueSystem;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Infrastructure.Unity.Input
{
    /// <summary>
    /// Narrow input boundary from the shared PlayerInputRouter to DialoguePresenter.
    /// It owns no dialogue state and no generated input wrapper.
    /// </summary>
    public sealed class DialogueInputBridge : MonoBehaviour
    {
        [SerializeField] private PlayerInputRouter inputRouter;
        [SerializeField] private DialoguePresenter presenter;

        private bool isSubscribed;

        private void OnEnable()
        {
            inputRouter?.SetHandsBlockQuery(this, () => presenter != null && presenter.IsBusy);
            TrySubscribe();
        }

        private void Start()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            inputRouter?.SetHandsBlockQuery(this, null);
            Unsubscribe();
        }

        private void OnAdvance(InputAction.CallbackContext _)
        {
            if (presenter != null && presenter.IsBusy && !presenter.HasActions)
                presenter.Advance();
        }

        private void TrySubscribe()
        {
            if (isSubscribed || inputRouter?.Input == null)
                return;

            inputRouter.Player.Attack.performed += OnAdvance;
            isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!isSubscribed)
                return;

            if (inputRouter?.Input != null)
                inputRouter.Player.Attack.performed -= OnAdvance;

            isSubscribed = false;
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            PlayerInputRouter configuredInputRouter,
            DialoguePresenter configuredPresenter)
        {
            inputRouter = configuredInputRouter;
            presenter = configuredPresenter;
        }
#endif
    }
}
