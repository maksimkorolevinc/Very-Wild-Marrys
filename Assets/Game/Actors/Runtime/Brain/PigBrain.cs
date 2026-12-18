using System;
using System.Collections.Generic;
using Core;
using Interaction;
using UnityEngine;
using VContainer;
namespace Actors
{
    public sealed class PigBrain : ActorBrain, IHitReceiver
    {
        [SerializeField] private ActorRoot actorRoot;
        [SerializeField] private ActorLifetime actorLifetime;
        [SerializeField] private NavigationMotor navigation;
        [SerializeField] private ActorAnimationView animationView;
        [SerializeField] private ActorActivityRunner activities;
        [SerializeField] private ActorDeparture departure;
        [SerializeField] private MonoBehaviour feedbackSource;
        [SerializeField] private ActorActivityDefinition[] availableActivities = Array.Empty<ActorActivityDefinition>();
        [SerializeField, Range(0f, 1f)] private float requiresHitToLeaveChance = 0.35f;
        [SerializeField, Min(5f)] private float minNaturalLifetime = 22f, maxNaturalLifetime = 45f;
        [SerializeField, Min(0.1f)] private float speed = 4f;
        [SerializeField, Min(1f)] private float leaveFallbackSeconds = 15f;
        private readonly HashSet<ActorActivityDefinition> attempted = new();
        private IActorResolutionService resolution;
        private IRandomSource random;
        private ISimulationClock clock;
        private float naturalLeaveAt, nextChoiceAt;
        private bool leaving, finished;
        public bool RequiresHitToLeave { get; private set; }
        public bool IsFinished => finished;
        private ActorOutcomeSet outcomes;
        [Inject] public void ConstructOutcomes(ActorOutcomeSet outcomes) => this.outcomes = outcomes;
        [Inject] public void Construct(IActorResolutionService resolution, IRandomSource random, ISimulationClock clock)
        { this.resolution = resolution; this.random = random; this.clock = clock; }
        private void Start()
        {
            navigation.SetSpeed(speed);
            RequiresHitToLeave = random.Value01() < requiresHitToLeaveChance;
            naturalLeaveAt = RequiresHitToLeave ? float.PositiveInfinity : clock.Time + random.Range(minNaturalLifetime, maxNaturalLifetime);
            var active = new PigActivityState(this, animationView);
            var exiting = new PigLeavingState(this, animationView);
            var done = new PigFinishedState(this, animationView);
            At(active, exiting, () => leaving);
            At(exiting, done, () => departure.HasReachedExit);
            StateMachine.SetState(active);
        }
        internal void TickActivities()
        {
            if (clock.Time >= naturalLeaveAt) { RequestLeave(); return; }
            activities.Tick(clock.DeltaTime);
            if (activities.IsRunning || clock.Time < nextChoiceAt) return;
            var candidates = new List<ActorActivityDefinition>();
            foreach (var definition in availableActivities)
                if (definition != null && definition.Weight > 0f && !(definition.OncePerActor && attempted.Contains(definition))) candidates.Add(definition);
            while (candidates.Count > 0)
            {
                float total = 0f; foreach (var candidate in candidates) total += candidate.Weight;
                float roll = random.Value01() * total;
                var selected = candidates[candidates.Count - 1];
                foreach (var candidate in candidates) { roll -= candidate.Weight; if (roll <= 0f) { selected = candidate; break; } }
                candidates.Remove(selected); attempted.Add(selected);
                if (activities.TryBegin(selected)) return;
            }
            navigation.Stop(); animationView?.Play(ActorPose.Idle); nextChoiceAt = clock.Time + 0.5f;
        }
        public void ReceiveHit(Hit hit)
        {
            if (leaving || finished || hit.Damage <= 0f) return;
            (feedbackSource as IActorFeedback)?.PlayHit();
            resolution.ResolveOutcome(actorRoot, outcomes.Success); RequestLeave();
        }
        private void RequestLeave() { activities.Cancel(); leaving = true; }
        internal void BeginLeaving() { activities.Cancel(); departure.Begin(speed, leaveFallbackSeconds); }
        internal void FinishActor()
        {
            if (finished) return;
            finished = true; activities.Cancel();
            resolution.ResolveOutcome(actorRoot, outcomes.Neutral);
            actorRoot.MarkResolved(); actorLifetime.Despawn();
        }
        protected override void OnDestroy()
        { activities?.Cancel(); base.OnDestroy(); }
    }
}
