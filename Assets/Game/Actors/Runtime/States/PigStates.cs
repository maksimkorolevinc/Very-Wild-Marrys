using Actors.States;
namespace Actors
{
    public sealed class PigActivityState : ActorState<PigBrain>
    {
        public PigActivityState(PigBrain brain, ActorAnimationView view) : base(brain, view) { }
        public override void Update() => Brain.TickActivities();
    }
    public sealed class PigLeavingState : ActorState<PigBrain>
    {
        public PigLeavingState(PigBrain brain, ActorAnimationView view) : base(brain, view) { }
        public override void OnEnter() { ShowPose(ActorPose.Walk); Brain.BeginLeaving(); }
    }
    public sealed class PigFinishedState : ActorState<PigBrain>
    {
        public PigFinishedState(PigBrain brain, ActorAnimationView view) : base(brain, view) { }
        public override void OnEnter() => Brain.FinishActor();
    }
}
