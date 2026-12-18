using Interaction;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Interaction
{
    /// <summary>F interaction capability; another world terminal only needs an authored view and camera.</summary>
    public sealed class WorldFocusInteraction : MonoBehaviour, IInteractionTarget
    {
        [SerializeField] private WorldFocusView view;
        private PlayerFocusSession focus;
        [Inject] public void Construct(PlayerFocusSession session) => focus = session;
        public bool CanInteract => isActiveAndEnabled && view != null && view.isActiveAndEnabled && view.IsConfigured && focus != null && focus.CanOpen;
        public InteractionAction Action => InteractionAction.UseTerminal;
        public bool TryInteract() => CanInteract && focus.TryOpen(view);
        private void OnDisable() => focus?.CloseIfOwnedBy(view);
    }
}
