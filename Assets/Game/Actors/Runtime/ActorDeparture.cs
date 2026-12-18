using Core;
using UnityEngine;
using VContainer;
namespace Actors
{
    public sealed class ActorDeparture : MonoBehaviour
    {
        [SerializeField] private ActorRoot actor;
        [SerializeField] private NavigationMotor navigation;
        private ISimulationClock clock;
        private float startedAt, timeout;
        private bool active;
        private bool paused;
        private float pausedAt;
        [Inject] public void Construct(ISimulationClock clock) => this.clock = clock;
        public bool HasReachedExit => active && (actor == null || actor.IsNearExit() ||
            (navigation != null && navigation.HasReachedDestination) || clock.Time - startedAt >= timeout);
        public void Begin(float speed, float fallbackSeconds)
        {
            active = true; startedAt = clock.Time; timeout = Mathf.Max(0.1f, fallbackSeconds);
            navigation.SetIntent(NavigationIntent.Fleeing);
            navigation.SetSpeed(speed); navigation.Resume(); navigation.MoveTo(actor.ExitPosition);
        }
        public void SetPaused(bool value)
        {
            if (paused == value || clock == null) return;
            paused = value;
            if (value) pausedAt = clock.Time;
            else if (active) startedAt += Mathf.Max(0f, clock.Time - pausedAt);
        }
    }
}
