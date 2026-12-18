using UnityEngine;
using VContainer;
namespace Actors
{
    public sealed class EatBoxActivity : ActorActivity
    {
        [SerializeField, Min(0.1f)] private float eatSeconds = 3f;
        [SerializeField, Min(0.1f)] private float travelTimeout = 12f;
        [SerializeField] private Vector3 boxLocalPosition = new(0f, 2.06f, 1.71f);
        private IBoxTargetProvider boxes;
        private IActorResolutionService resolution;
        private IBoxTarget target;
        private float elapsed;
        private bool eating;
        private ActorOutcomeSet outcomes;
        [Inject] public void ConstructOutcomes(ActorOutcomeSet outcomes) => this.outcomes = outcomes;
        [Inject] public void Construct(IBoxTargetProvider boxes, IActorResolutionService resolution) { this.boxes = boxes; this.resolution = resolution; }
        protected override bool BeginActivity()
        {
            target = boxes.AcquireRandom(Actor.RuntimeId);
            if (target == null || !target.IsValid) return false;
            eating = false; elapsed = 0f;
            Navigation.SetIntent(NavigationIntent.Roaming); Navigation.Resume(); Navigation.MoveTo(target.Transform.position);
            ShowMoving(); return true;
        }
        public override void Tick(float deltaTime)
        {
            if (IsComplete) return;
            if (target == null || !target.IsValid) { Cancel(); return; }
            elapsed += deltaTime;
            if (!eating)
            {
                Navigation.MoveTo(target.Transform.position);
                if (!Navigation.HasReachedDestination && elapsed < travelTimeout) return;
                if (!Navigation.HasReachedDestination || !target.Attach(Actor.transform, boxLocalPosition, true)) { Cancel(); return; }
                eating = true; elapsed = 0f; Navigation.Stop(); View?.Play(ActorPose.Eat); Feedback?.PlayEat();
            }
            else if (elapsed >= eatSeconds)
            {
                target.ConsumeOrRemove(); target = null;
                resolution.ResolveOutcome(Actor, outcomes.Failure); Complete();
            }
        }
        public override void Cancel()
        {
            if (target != null) { if (eating) target.Drop(); target.ReleaseReservation(); target = null; }
            base.Cancel();
        }
    }
}
