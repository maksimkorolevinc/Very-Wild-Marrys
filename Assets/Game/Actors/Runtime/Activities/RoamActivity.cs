using Core;
using UnityEngine;
using VContainer;
namespace Actors
{
    public sealed class RoamActivity : ActorActivity
    {
        [SerializeField] private Vector2 radius = new(2f, 8f);
        [SerializeField] private Vector2 staySeconds = new(1.5f, 4f);
        [SerializeField] private bool facePlayer;
        [SerializeField, Min(0.1f)] private float travelTimeout = 12f;
        private DeskQueueLayout layout;
        private IRandomSource random;
        private float elapsed, duration;
        private bool staying;
        [Inject] public void Construct(DeskQueueLayout layout, IRandomSource random) { this.layout = layout; this.random = random; }
        protected override bool BeginActivity()
        {
            var center = layout != null ? layout.DeskPosition : Actor.transform.position;
            if (!Navigation.TryGetRandomReachablePoint(center, radius.x, radius.y, random, out var destination)) return false;
            elapsed = 0f; staying = false;
            Navigation.SetIntent(NavigationIntent.Roaming); Navigation.Resume(); Navigation.MoveTo(destination);
            ShowMoving(); return true;
        }
        public override void Tick(float deltaTime)
        {
            if (IsComplete) return;
            elapsed += deltaTime;
            if (!staying)
            {
                if (!Navigation.HasReachedDestination && elapsed < travelTimeout) return;
                if (!Navigation.HasReachedDestination) { Cancel(); return; }
                staying = true; elapsed = 0f;
                duration = random.Range(Mathf.Min(staySeconds.x, staySeconds.y), Mathf.Max(staySeconds.x, staySeconds.y));
                Navigation.Stop(); ShowActive();
            }
            else
            {
                if (facePlayer && layout != null && layout.PlayerTarget != null)
                {
                    var direction = layout.PlayerTarget.position - Actor.transform.position; direction.y = 0f;
                    if (direction.sqrMagnitude > 0.001f)
                        Actor.transform.rotation = Quaternion.Slerp(Actor.transform.rotation, Quaternion.LookRotation(direction), deltaTime * 4f);
                }
                if (elapsed >= duration) Complete();
            }
        }
    }
}
