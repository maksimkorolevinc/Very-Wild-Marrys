using System.Collections.Generic;
using Interaction;
using Core;
using UnityEngine;
using VContainer;

namespace Actors
{
    /// <summary>
    /// Thief Brain на общей Actor FSM.
    ///
    /// FSM:
    /// Sneaking -> Grabbing -> Escaping -> Finished
    ///      \-> Fleeing -> Finished          |
    ///                       ^                v
    ///                    Dropping <--- hit while carrying
    /// </summary>
    public sealed class ThiefBrain
        : ActorBrain,
          IHitReceiver
    {
        private static readonly HashSet<ThiefBrain> ActiveThievesSet = new();
        public static IReadOnlyCollection<ThiefBrain> ActiveThieves => ActiveThievesSet;

        private void OnEnable() => ActiveThievesSet.Add(this);
        private void OnDisable() => ActiveThievesSet.Remove(this);
        private void OnDestroy() => ActiveThievesSet.Remove(this);
        [Header("Actor components")]
        [SerializeField] private ActorRoot actorRoot;
        [SerializeField] private ActorLifetime actorLifetime;
        [SerializeField] private NavigationMotor navigation;
        [SerializeField] private ActorAnimationView animationView;
        [SerializeField] private ActorDeparture departure;
        [SerializeField] private MonoBehaviour feedbackSource;
        [SerializeField] private ActorVisibilitySensor visibilitySensor;

        [Header("Detection")]
        [SerializeField, Range(1f, 180f)] private float detectionAngle = 60f;
        [SerializeField, Min(0.5f)] private float detectionDistance = 15f;

        [Header("Movement")]
        [SerializeField] private float sneakSpeed = 2f;
        [SerializeField] private float runSpeed = 6f;
        [SerializeField] private float fleeFallbackSeconds = 12f;

        [Header("Carry pose")]
        [SerializeField] private Vector3 boxLocalPosition =
            new(0f, 1.5f, 0.5f);

        private IBoxTargetProvider _boxes;
        private IActorResolutionService _resolution;
        private IActorIndicatorService _indicator;
        private ISimulationClock _clock;

        private IBoxTarget _target;
        private IActorFeedback _feedback;

        private bool _spotted;
        private bool _wasHit;
        private bool _hasBox;
        private bool _finished;

        public NavigationMotor Navigation => navigation;
        public IBoxTarget Target => _target;
        public bool IsSpotted => _spotted;
        public bool WasHit => _wasHit;
        public bool HasBox => _hasBox;
        public bool IsFinished => _finished;

        public bool ReachedTargetBox
        {
            get
            {
                if (_target == null || !_target.IsValid)
                    return false;

                return Vector3.Distance(
                    transform.position,
                    _target.Transform.position) <= 3f;
            }
        }

        public bool ReachedExit => departure.HasReachedExit;

        private ActorOutcomeSet outcomes;
        [Inject] public void ConstructOutcomes(ActorOutcomeSet outcomes) => this.outcomes = outcomes;
        [Inject]
        public void Construct(
            IBoxTargetProvider boxes,
            IActorResolutionService resolution,
            IActorIndicatorService indicator,
            ISimulationClock clock)
        {
            _boxes = boxes;
            _resolution = resolution;
            _indicator = indicator;
            _clock = clock;
        }

        protected override void Awake()
        {
            base.Awake();

            if (actorRoot == null)
                actorRoot = GetComponent<ActorRoot>();
            if (actorLifetime == null)
                actorLifetime = GetComponent<ActorLifetime>();
            if (navigation == null)
                navigation = GetComponent<NavigationMotor>();
            if (animationView == null)
                animationView = GetComponent<ActorAnimationView>();

            _feedback = feedbackSource as IActorFeedback;
        }

        private void Start()
        {
            FindTargetBox();
            BuildStateMachine();
        }

        private void BuildStateMachine()
        {
            var sneaking = new ThiefSneakingState(this, animationView);
            var grabbing = new ThiefGrabbingState(this, animationView);
            var escaping = new ThiefEscapingState(this, animationView);
            var dropping = new ThiefDroppingState(this, animationView);
            var fleeing = new ThiefFleeingState(this, animationView);
            var finished = new ThiefFinishedState(this, animationView);

            At(sneaking, grabbing, () => ReachedTargetBox && !_spotted);
            At(sneaking, fleeing, () => (_spotted || _wasHit || _target == null) && !_hasBox);
            At(grabbing, escaping, () => _hasBox);
            At(grabbing, fleeing, () => !_hasBox);
            At(escaping, finished, () => ReachedExit && _hasBox && !_wasHit);
            At(escaping, dropping, () => _wasHit && _hasBox);
            At(dropping, fleeing, () => !_hasBox);
            At(fleeing, finished, () => ReachedExit);

            StateMachine.SetState(
                _target != null ? sneaking : fleeing);
        }

        internal void BeginSneaking()
        {
            navigation.SetIntent(NavigationIntent.Sneaking);
            navigation.SetSpeed(sneakSpeed);
            MoveTowardTargetBox();
        }

        internal void TickSneaking()
        {
            if (IsInPlayerView())
            {
                MarkSpotted();
                return;
            }

            if (_target == null || !_target.IsValid)
                FindTargetBox();

            MoveTowardTargetBox();
        }

        internal void GrabBox()
        {
            if (_target == null || !_target.IsValid)
                return;

            if (!_target.Attach(
                    transform,
                    boxLocalPosition,
                    colliderAsTrigger: false))
            {
                _target = null;
                _hasBox = false;
                return;
            }

            _hasBox = true;
            _feedback?.PlayGrab();
        }

        internal void BeginEscape()
        {
            departure.Begin(runSpeed, fleeFallbackSeconds);

            Logger.Info(
                "ActorRoute",
                $"Thief ({actorRoot.RuntimeId}) escaping to {actorRoot.ExitPosition}.");
        }

        internal void DropBox()
        {
            if (!_hasBox)
                return;

            _target?.Drop();
            _hasBox = false;
        }

        internal void BeginFlee()
        {
            // Если вор ещё НЕ держал коробку, его reservation больше не нужен.
            // Иначе другой Pig/Thief мог бы считать эту коробку занятой до конца
            // жизни первого Actor'а, хотя тот уже убегает от неё.
            if (!_hasBox && _target != null)
            {
                _target.ReleaseReservation();
                _target = null;
            }

            departure.Begin(runSpeed + 1f, fleeFallbackSeconds);

            Logger.Info(
                "ActorRoute",
                $"Thief ({actorRoot.RuntimeId}) fleeing to {actorRoot.ExitPosition}.");

            // Если вор убежал потому что игрок его заметил/ударил ДО кражи,
            // это считается успешной реакцией игрока.
            if (!_hasBox)
                _resolution.ResolveOutcome(actorRoot, outcomes.Success);
        }

        internal void FinishActor()
        {
            if (_finished)
                return;

            // Если вор дошёл до выхода с коробкой — игрок провалил encounter.
            if (_hasBox)
            {
                _resolution.ResolveOutcome(actorRoot, outcomes.Failure);
                _target?.ConsumeOrRemove();
                _hasBox = false;
            }
            else
            {
                _target?.ReleaseReservation();
            }

            _finished = true;
            Logger.Info("ActorRoute", $"Thief ({actorRoot.RuntimeId}) finished and will despawn.");
            actorRoot.MarkResolved();
            _resolution.Forget(actorRoot.RuntimeId);
            actorLifetime?.Despawn();
        }

        public void ReceiveHit(Hit hit)
        {
            if (_finished)
                return;

            _wasHit = true;
            _feedback?.PlayHit();

            // Outcome success публикуем один раз; физическая коробка будет
            // отброшена отдельным FSM state Dropping.
            _resolution.ResolveOutcome(actorRoot, outcomes.Success);
        }

        private void MarkSpotted()
        {
            if (_spotted)
                return;

            _spotted = true;
            _indicator?.Show(transform);
        }

        private bool IsInPlayerView()
        {
            return visibilitySensor != null &&
                   visibilitySensor.IsVisible(transform, detectionAngle, detectionDistance);
        }

        private void FindTargetBox()
        {
            _target?.ReleaseReservation();

            _target = actorRoot != null
                ? _boxes?.AcquireRandom(actorRoot.RuntimeId, forTheft: true)
                : null;

            if (_target != null)
            {
                Logger.Info(
                    "Thief",
                    $"actor={actorRoot.RuntimeId} reserved box target at {_target.Transform.position}.");
            }
        }

        private void MoveTowardTargetBox()
        {
            if (_target != null && _target.IsValid)
                navigation.MoveTo(_target.Transform.position);
        }

    }
}
