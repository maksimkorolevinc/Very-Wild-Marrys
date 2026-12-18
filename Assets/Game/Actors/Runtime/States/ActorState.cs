using Core.StateMachine;
namespace Actors.States
{
    public abstract class ActorState<TBrain> : IState where TBrain : ActorBrain
    {
        protected readonly TBrain Brain;
        private readonly ActorAnimationView view;
        protected ActorState(TBrain brain, ActorAnimationView view) { Brain = brain; this.view = view; }
        public virtual void OnEnter() { }
        public virtual void Update() { }
        public virtual void FixedUpdate() { }
        public virtual void LateUpdate() { }
        public virtual void OnExit() { }
        protected void ShowPose(ActorPose pose) => view?.Play(pose);
    }
}
