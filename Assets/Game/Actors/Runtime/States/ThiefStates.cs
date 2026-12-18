using Actors.States;
using UnityEngine;

namespace Actors
{
    public sealed class ThiefSneakingState : ActorState<ThiefBrain>
    {
        public ThiefSneakingState(ThiefBrain brain, ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            ShowPose(ActorPose.Walk);
            Brain.BeginSneaking();
        }

        public override void Update()
        {
            Brain.TickSneaking();
        }
    }

    public sealed class ThiefGrabbingState : ActorState<ThiefBrain>
    {
        public ThiefGrabbingState(ThiefBrain brain, ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            Brain.GrabBox();
            ShowPose(Brain.HasBox ? ActorPose.Carry : ActorPose.Idle);
        }
    }

    public sealed class ThiefEscapingState : ActorState<ThiefBrain>
    {
        public ThiefEscapingState(ThiefBrain brain, ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            ShowPose(ActorPose.Carry);
            Brain.BeginEscape();
        }
    }

    public sealed class ThiefDroppingState : ActorState<ThiefBrain>
    {
        public ThiefDroppingState(ThiefBrain brain, ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            Brain.DropBox();
        }
    }

    public sealed class ThiefFleeingState : ActorState<ThiefBrain>
    {
        public ThiefFleeingState(ThiefBrain brain, ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            ShowPose(ActorPose.Walk);
            Brain.BeginFlee();
        }
    }

    public sealed class ThiefFinishedState : ActorState<ThiefBrain>
    {
        public ThiefFinishedState(ThiefBrain brain, ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            Brain.FinishActor();
        }
    }
}
