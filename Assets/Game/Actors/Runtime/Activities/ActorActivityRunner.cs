using UnityEngine;
using VContainer;
using VContainer.Unity;
namespace Actors
{
    public sealed class ActorActivityRunner : MonoBehaviour
    {
        [SerializeField] private ActorRoot actor;
        [SerializeField] private NavigationMotor navigation;
        [SerializeField] private ActorAnimationView view;
        [SerializeField] private MonoBehaviour feedbackSource;
        private IObjectResolver resolver;
        private ActorActivity current;
        public bool IsRunning => current != null && !current.IsComplete;
        public bool WasCancelled => current == null || current.WasCancelled;
        [Inject] public void Construct(IObjectResolver resolver) => this.resolver = resolver;
        public bool TryBegin(ActorActivityDefinition definition)
        {
            if (definition == null || definition.Prefab == null || IsRunning) return false;
            Cancel();
            current = resolver.Instantiate(definition.Prefab, transform);
            if (current.Begin(actor, navigation, view, feedbackSource as IActorFeedback)) return true;
            Cancel(); return false;
        }
        public void Tick(float deltaTime) { if (IsRunning) current.Tick(deltaTime); }
        public void Cancel()
        {
            if (current == null) return;
            current.Cancel(); Destroy(current.gameObject); current = null;
        }
        private void OnDestroy() => Cancel();
    }
}
