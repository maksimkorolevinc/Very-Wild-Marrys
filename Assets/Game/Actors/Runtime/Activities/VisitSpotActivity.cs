using Core;
using UnityEngine;
using VContainer;
namespace Actors
{
    public sealed class VisitSpotActivity : ActorActivity
    {
        [SerializeField] private ActorSpotCategory category;
        [SerializeField] private Vector2 staySeconds = new(4f, 9f);
        [SerializeField, Min(0.1f)] private float travelTimeout = 15f;
        private ActorSpotReservationService spots;
        private IRandomSource random;
        private Transform destination;
        private float elapsed, duration;
        private bool staying;
        [Inject] public void Construct(ActorSpotReservationService spots, IRandomSource random) { this.spots = spots; this.random = random; }
        protected override bool BeginActivity()
        {
            if (!spots.TryReserve(category, this, out destination)) return false;
            elapsed = 0f; staying = false;
            Navigation.SetIntent(NavigationIntent.Roaming); Navigation.Resume(); Navigation.MoveTo(destination.position);
            ShowMoving(); return true;
        }
        public override void Tick(float deltaTime)
        {
            if (IsComplete) return;
            elapsed += deltaTime;
            if (destination == null) { Cancel(); return; }
            if (!staying)
            {
                if (!Navigation.HasReachedDestination && elapsed < travelTimeout) return;
                if (!Navigation.HasReachedDestination) { Cancel(); return; }
                staying = true; elapsed = 0f;
                duration = random.Range(Mathf.Min(staySeconds.x, staySeconds.y), Mathf.Max(staySeconds.x, staySeconds.y));
                Navigation.Stop();
                spots.MarkArrived(this);
                ShowActive();
            }
            else if (elapsed >= duration) { spots.Release(this); Complete(); }
        }
        public override void Cancel() { spots?.Release(this); destination = null; base.Cancel(); }
        private void OnDisable() { if (!IsComplete) Cancel(); }
    }
}
