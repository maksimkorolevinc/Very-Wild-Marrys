using DialogueSystem;
using UnityEngine;
namespace Actors
{
    public abstract class ActorActivity : MonoBehaviour
    {
        [SerializeField] private ActorAnimationDefinition movingAnimation;
        [SerializeField] private ActorAnimationDefinition activeAnimation;
        [SerializeField] private GameplayCue startedCue;
        [SerializeField] private GameplayCue completedCue;
        protected ActorRoot Actor { get; private set; }
        protected NavigationMotor Navigation { get; private set; }
        protected ActorAnimationView View { get; private set; }
        protected IActorFeedback Feedback { get; private set; }
        private DialogueParticipant dialogue;
        public bool IsComplete { get; private set; }
        public bool WasCancelled { get; private set; }
        public bool Begin(ActorRoot actor, NavigationMotor navigation, ActorAnimationView view, IActorFeedback feedback)
        {
            Actor = actor; Navigation = navigation; View = view; Feedback = feedback; IsComplete = false; WasCancelled = false;
            dialogue = actor.GetComponent<DialogueParticipant>();
            if (!BeginActivity()) { Cancel(); return false; }
            dialogue?.Trigger(startedCue);
            return true;
        }
        protected abstract bool BeginActivity();
        public abstract void Tick(float deltaTime);
        public virtual void Cancel() { if (!IsComplete) WasCancelled = true; IsComplete = true; }
        protected void Complete()
        {
            if (IsComplete) return;
            IsComplete = true; dialogue?.Trigger(completedCue);
        }
        protected void ShowMoving() => View?.PlayMovement(movingAnimation);
        protected void ShowActive() { if (activeAnimation != null) View?.Play(activeAnimation); else View?.Play(ActorPose.Idle); }
        protected virtual void OnDestroy() => Cancel();
    }
}
