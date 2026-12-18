using Actors.States;
using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Пока customer не первый в DeskService, он стоит на queue point.
    /// Когда очередь сдвигается, state получает новый index и переставляет NavMesh target.
    /// </summary>
    public sealed class OrderCustomerQueueingState
        : ActorState<OrderCustomerBrain>
    {
        public OrderCustomerQueueingState(
            OrderCustomerBrain brain,
            ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            ShowPose(ActorPose.Walk);
            Brain.RefreshQueueDestination(force: true);
        }

        public override void Update()
        {
            Brain.RefreshQueueDestination();
        }
    }

    /// <summary>
    /// Показывает телефон только первому посетителю, дошедшему до стойки.
    /// </summary>
    public sealed class OrderCustomerShowingPhoneState
        : ActorState<OrderCustomerBrain>
    {
        public OrderCustomerShowingPhoneState(
            OrderCustomerBrain brain,
            ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            Brain.BeginShowingPhone();
            ShowPose(ActorPose.ShowPhone);
        }

        public override void Update()
        {
            Brain.FacePlayer();
        }

        public override void OnExit()
        {
            Brain.EndShowingPhone();
            ShowPose(ActorPose.HidePhone);
        }
    }

    public sealed class OrderCustomerWaitingState
        : ActorState<OrderCustomerBrain>
    {
        public OrderCustomerWaitingState(
            OrderCustomerBrain brain,
            ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            ShowPose(ActorPose.HidePhone);
            Brain.BeginWaitingForOrder();
        }

        public override void Update()
        {
            Brain.TickWaitingForOrder();
        }

        public override void OnExit()
        {
            Brain.EndWaitingForOrder();
        }
    }

    public sealed class OrderCustomerLeavingState
        : ActorState<OrderCustomerBrain>
    {
        public OrderCustomerLeavingState(
            OrderCustomerBrain brain,
            ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            ShowPose(ActorPose.Walk);
            Brain.BeginLeaving();
        }
    }

    public sealed class OrderCustomerActivityState : ActorState<OrderCustomerBrain>
    {
        public OrderCustomerActivityState(OrderCustomerBrain brain, ActorAnimationView view) : base(brain, view) { }
        public override void Update() => Brain.TickPostServiceActivity();
        public override void OnExit() => Brain.CancelPostServiceActivity();
    }

    public sealed class OrderCustomerReturnDelayState : ActorState<OrderCustomerBrain>
    {
        public OrderCustomerReturnDelayState(OrderCustomerBrain brain, ActorAnimationView view) : base(brain, view) { }
        public override void OnEnter() { ShowPose(ActorPose.Idle); Brain.BeginReturnDelay(); }
        public override void Update() => Brain.TickReturnDelay();
        public override void OnExit() => Brain.EndReturnDelay();
    }

    public sealed class OrderCustomerFinishedState
        : ActorState<OrderCustomerBrain>
    {
        public OrderCustomerFinishedState(
            OrderCustomerBrain brain,
            ActorAnimationView animator)
            : base(brain, animator) { }

        public override void OnEnter()
        {
            Brain.FinishActor();
        }
    }
}
