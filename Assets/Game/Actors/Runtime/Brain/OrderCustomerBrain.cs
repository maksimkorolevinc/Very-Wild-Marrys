using Interaction;
using Core;
using DialogueSystem;
using Orders;
using UnityEngine;
using VContainer;

namespace Actors
{
    /// <summary>Coordinates the customer's route. CustomerVisit owns service; views own presentation.</summary>
    public sealed class OrderCustomerBrain : ActorBrain, IHitReceiver, IPhoneScanReceiver
    {
        [Header("Actor components")]
        [SerializeField] private ActorRoot actorRoot;
        [SerializeField] private ActorLifetime actorLifetime;
        [SerializeField] private NavigationMotor navigation;
        [SerializeField] private ActorAnimationView animationView;
        [SerializeField] private ActorDeparture departure;
        [SerializeField] private DialogueParticipant dialogueParticipant;
        [SerializeField] private MonoBehaviour feedbackSource;
        [SerializeField] private CustomerView view;
        [SerializeField] private ActorPhoneScannable phoneScannable;
        [Header("Health")]
        [SerializeField, Min(0.01f)] private float maxHealth = 100f;
        [SerializeField] private ActorRagdoll ragdoll;
        [Header("Waiting")]
        [SerializeField, Min(1f)] private float minWaitingTime = 20f;
        [SerializeField, Min(1f)] private float maxWaitingTime = 40f;
        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float defaultSpeed = 4f;
        [SerializeField, Min(1f)] private float leaveFallbackSeconds = 15f;
        [Header("After pickup")]
        [SerializeField, Range(0f, 1f)] private float postServiceChance = 0.35f;
        [SerializeField] private ActorActivityDefinition postServiceActivity;
        [SerializeField] private ActorActivityRunner activities;
        [SerializeField] private CustomerReturnSettings returnSettings;
        [SerializeField] private MonoBehaviour returnPresentationSource;
        [SerializeField] private ActorPresenceView presenceView;
        [SerializeField] private GameplayCue arrivedCue, leavingCue, hitCue, returnRequestedCue, dismissedCue;
        private CustomerVisitFactory visits;
        private DeskQueueLayout layout;
        private IActorResolutionService resolution;
        private IRandomSource random;
        private ISimulationClock clock;
        private ActorOutcomeSet outcomes;
        private CustomerVisit visit;
        private CustomerReturnJourney returnJourney;
        private IActorFeedback feedback;
        private ICustomerReturnPresentation returnPresentation;
        private HealthModel health;
        private bool mustLeave, finished, phoneVisible, outcomeResolved, postServicePlanned, activityDecisionMade, returnReady;
        private int lastQueueIndex = int.MinValue;
        public ActorRoot ActorRoot => actorRoot;
        public NavigationMotor Navigation => navigation;
        private HealthModel Health => health ??= new HealthModel(maxHealth);
        public float CurrentHealth => Health.Current;
        public DeskSession Session => visit?.Session;
        public bool HasPhoneBeenScanned => visit?.PhoneScanned ?? false;
        public bool CanScanPhone => phoneVisible && !mustLeave && visit != null && visit.IsCurrent && !HasPhoneBeenScanned;
        public bool MustLeave => mustLeave || (visit?.Dismissed ?? false);
        public bool IsFinished => finished;
        public bool HasPostServiceActivity => postServicePlanned;
        public bool PostServiceActivityComplete => !activities.IsRunning;
        public bool IsCurrentDeskCustomer => visit?.IsCurrent ?? false;
        public bool HasReachedQueueTarget => visit != null && lastQueueIndex == visit.ApproachIndex &&
            navigation != null && navigation.HasReachedDestination;
        public bool HasReachedExit => departure.HasReachedExit;
        public float WaitingProgress01 => visit?.WaitingProgress ?? 0f;
        public bool IsReturning => Session?.RequestType == DeskRequestType.Return;
        public bool ReturnScheduled => returnJourney?.Scheduled ?? false;
        public bool ReturnFromFittingRoom => ReturnScheduled && returnJourney.Origin == CustomerReturnOrigin.FittingRoom;
        public bool ReturnReady => returnReady;
        public float ReturnDelayRemaining => returnJourney?.Remaining ?? 0f;

        [Inject]
        public void Construct(CustomerVisitFactory visits, DeskQueueLayout layout, IActorResolutionService resolution,
            IRandomSource random, ISimulationClock clock, ActorOutcomeSet outcomes)
        { this.visits = visits; this.layout = layout; this.resolution = resolution; this.random = random; this.clock = clock; this.outcomes = outcomes; }

        protected override void Awake()
        {
            base.Awake();
            actorRoot = actorRoot != null ? actorRoot : GetComponent<ActorRoot>();
            actorLifetime = actorLifetime != null ? actorLifetime : GetComponent<ActorLifetime>();
            navigation = navigation != null ? navigation : GetComponent<NavigationMotor>();
            animationView = animationView != null ? animationView : GetComponent<ActorAnimationView>();
            phoneScannable?.Bind(this);
            feedback = feedbackSource as IActorFeedback;
            returnPresentation = returnPresentationSource as ICustomerReturnPresentation;
        }
        private void Start()
        {
            if (visits == null || layout == null || actorRoot == null || navigation == null ||
                !visits.TryBeginPickup(actorRoot.RuntimeId, out visit)) { FinishActor(); return; }
            returnJourney = new CustomerReturnJourney(returnSettings, random);
            navigation.SetSpeed(defaultSpeed); view?.HideWaiting();
            BuildStateMachine();
        }
        private void BuildStateMachine()
        {
            var queue = new OrderCustomerQueueingState(this, animationView);
            var phone = new OrderCustomerShowingPhoneState(this, animationView);
            var waiting = new OrderCustomerWaitingState(this, animationView);
            var activity = new OrderCustomerActivityState(this, animationView);
            var leaving = new OrderCustomerLeavingState(this, animationView);
            var delay = new OrderCustomerReturnDelayState(this, animationView);
            var complete = new OrderCustomerFinishedState(this, animationView);
            At(queue, leaving, () => MustLeave);
            At(queue, phone, () => IsCurrentDeskCustomer && HasReachedQueueTarget);
            At(phone, leaving, () => MustLeave);
            At(phone, waiting, () => HasPhoneBeenScanned);
            At(waiting, activity, () => MustLeave && HasPostServiceActivity);
            At(waiting, leaving, () => MustLeave && !HasPostServiceActivity);
            At(activity, delay, () => PostServiceActivityComplete && ReturnFromFittingRoom);
            At(activity, leaving, () => PostServiceActivityComplete && !ReturnFromFittingRoom);
            At(leaving, delay, () => HasReachedExit && ReturnScheduled);
            At(leaving, complete, () => HasReachedExit && !ReturnScheduled);
            At(delay, queue, () => ReturnReady);
            At(delay, leaving, () => MustLeave);
            StateMachine.SetState(queue);
        }
        internal void RefreshQueueDestination(bool force = false)
        {
            if (visit == null || mustLeave) return;
            int index = visit.ApproachIndex;
            if (force || index != lastQueueIndex)
            {
                lastQueueIndex = index; navigation.SetIntent(NavigationIntent.Queueing);
                navigation.Resume(); navigation.MoveTo(layout.GetPositionForQueueIndex(index));
            }
            if (!visit.ArrivalReported && navigation.HasReachedDestination) visit.ReportArrival(Time.frameCount);
        }
        internal void BeginShowingPhone()
        {
            navigation.SetIntent(NavigationIntent.Default); navigation.Stop(); phoneVisible = true;
            phoneScannable?.ResetFeedback(); view?.ShowPhone(true);
            if (IsReturning) returnPresentation?.ShowReturn(Session.ExpectedOrderId, layout.PlayerTarget);
            dialogueParticipant?.TriggerWhenAvailable(IsReturning ? returnRequestedCue : arrivedCue);
        }
        internal void FacePlayer()
        {
            dialogueParticipant?.TryPlayPending();
            if (layout.PlayerTarget == null) return;
            var direction = layout.PlayerTarget.position - transform.position; direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), clock.DeltaTime * 6f);
        }
        internal void EndShowingPhone() { dialogueParticipant?.CancelPending(); phoneVisible = false; view?.ShowPhone(false); }
        public void OnPhoneScanned()
        {
            if (CanScanPhone && visit.ScanPhone()) feedback?.PlayOrderScanned();
        }
        internal void BeginWaitingForOrder()
        {
            navigation.Stop();
            var duration = IsReturning && returnSettings != null ? returnSettings.WaitingSeconds : new Vector2(minWaitingTime, maxWaitingTime);
            visit.BeginWaiting(duration.x, duration.y); view?.ShowWaiting(1f);
        }
        internal void TickWaitingForOrder()
        {
            if (MustLeave) return;
            visit.Tick(clock.DeltaTime); view?.UpdateWaiting(WaitingProgress01);
            if (visit.Completed) { CompleteVisit(); return; }
            if (!visit.Expired) return;
            if (!IsReturning) ResolveOutcome(outcomes.Failure);
            feedback?.PlayAngry(); RequestLeave();
        }
        private void CompleteVisit()
        {
            if (!IsReturning)
            {
                ResolveOutcome(visit.Succeeded ? outcomes.Success : outcomes.Failure);
                postServicePlanned = visit.Succeeded && random.Value01() < postServiceChance && activities.TryBegin(postServiceActivity);
                if (visit.Succeeded && !postServicePlanned) returnJourney.TrySchedule(CustomerReturnOrigin.Home);
            }
            else returnPresentation?.ClearReturn();
            visit.Dispose(); mustLeave = true;
        }
        internal void EndWaitingForOrder() => view?.HideWaiting();
        internal void TickPostServiceActivity()
        {
            activities.Tick(clock.DeltaTime);
            if (activities.IsRunning || activityDecisionMade) return;
            activityDecisionMade = true;
            returnJourney.TrySchedule(activities.WasCancelled ? CustomerReturnOrigin.Home : CustomerReturnOrigin.FittingRoom);
        }
        internal void CancelPostServiceActivity() { activities?.Cancel(); postServicePlanned = false; }
        internal void BeginLeaving()
        {
            bool dismissed = visit?.Dismissed ?? false;
            if (dismissed) { feedback?.PlayAngry(); RequestLeave(); }
            EndShowingPhone(); CancelPostServiceActivity();
            departure.Begin(defaultSpeed, leaveFallbackSeconds); dialogueParticipant?.Trigger(dismissed ? dismissedCue : leavingCue);
        }
        internal void BeginReturnDelay()
        {
            visit?.Dispose(); navigation.Stop(); mustLeave = false; returnReady = false;
            if (returnJourney.Origin == CustomerReturnOrigin.Home) presenceView?.SetVisible(false);
        }
        internal void TickReturnDelay()
        {
            returnJourney.Tick(clock.DeltaTime);
            if (!returnJourney.Ready) return;
            int orderId = Session.ExpectedOrderId;
            if (returnJourney.Origin == CustomerReturnOrigin.Home && !navigation.TryWarp(actorRoot.SpawnPosition) ||
                !visits.TryBeginReturn(actorRoot.RuntimeId, orderId, out var returningVisit))
            { RequestLeave(); return; }
            visit = returningVisit; returnJourney.BeginReturn(); presenceView?.SetVisible(true);
            phoneScannable?.ResetFeedback(); lastQueueIndex = int.MinValue; returnReady = true;
        }
        internal void EndReturnDelay() => presenceView?.SetVisible(true);
        public void ReceiveHit(Hit hit)
        {
            if (finished || !Health.Damage(hit.Damage)) return;
            if (ragdoll != null && (Health.IsDead || hit.KnockbackVelocity.LengthSquared() > 0f))
            {
                Fall(hit);
                return;
            }
            if (mustLeave) return;
            feedback?.PlayHit(); feedback?.PlayAngry(); dialogueParticipant?.Trigger(hitCue);
            if (!IsReturning) ResolveOutcome(outcomes.Failure);
            RequestLeave();
        }

        private void Fall(Hit hit)
        {
            finished = true;
            if (!MustLeave && !IsReturning) ResolveOutcome(outcomes.Failure);
            if (!isActiveAndEnabled) return;

            feedback?.PlayHit();
            Vector3 motion = navigation != null ? navigation.ReleaseToPhysics() : Vector3.zero;
            var knockback = hit.KnockbackVelocity;
            enabled = false;
            if (animationView != null) animationView.enabled = false;
            ragdoll.Activate(motion, new Vector3(knockback.X, knockback.Y, knockback.Z));
        }
        private void ResolveOutcome(ActorOutcomeDefinition outcome)
        {
            if (!outcomeResolved) outcomeResolved = resolution.ResolveOutcome(actorRoot, outcome);
        }
        private void RequestLeave()
        {
            mustLeave = true; visit?.Dispose(); returnJourney?.Cancel(); returnPresentation?.ClearReturn();
            CancelPostServiceActivity(); presenceView?.SetVisible(true);
        }
        internal void FinishActor()
        {
            if (finished) return;
            finished = true; CancelSession(); actorRoot?.MarkResolved(); actorLifetime?.Despawn();
        }
        public void CancelSession()
        {
            mustLeave = true; returnReady = false;
            visit?.Dispose(); returnJourney?.Cancel(); returnPresentation?.ClearReturn();
            CancelPostServiceActivity(); EndShowingPhone(); view?.HideWaiting();
            if (actorRoot != null) resolution?.Forget(actorRoot.RuntimeId);
        }
        private void OnDisable() => CancelSession();
        protected override void OnDestroy() { CancelSession(); base.OnDestroy(); }
    }
}
