using System.Collections.Generic;
using Core;
using UnityEngine;
namespace Actors
{
    public sealed class ActorSpotReservationService : ISessionResettable
    {
        private readonly ActorSceneLayout layout;
        private readonly IRandomSource random;
        private readonly Dictionary<Transform, object> owners = new();
        private readonly Dictionary<object, Reservation> leases = new();

        private sealed class Reservation
        {
            private readonly IActorSpotVisitListener listener;
            public ActorSpotCategory Category { get; }
            public Transform Point { get; }
            public bool HasArrived { get; set; }

            public Reservation(ActorSpotCategory category, Transform point)
            {
                Category = category;
                Point = point;
                listener = point.GetComponentInParent<IActorSpotVisitListener>(includeInactive: true);
            }

            public void Notify(ActorSpotVisitPhase phase, bool immediate = false)
            {
                if (listener is Component component && component != null)
                    listener.SetVisitPhase(phase, immediate);
            }
        }

        public ActorSpotReservationService(ActorSceneLayout layout, IRandomSource random, IGameLogger logger) { this.layout = layout; this.random = random; }
        public bool TryReserve(ActorSpotCategory category, object owner, out Transform point)
        {
            point = null;
            if (layout == null || category == null || owner == null) return false;
            if (leases.TryGetValue(owner, out var lease))
            {
                if (lease.Point != null) { point = lease.Point; return lease.Category == category; }
                Release(owner);
            }
            var candidates = new List<Transform>();
            foreach (var candidate in layout.GetPoints(category))
                if (candidate != null && !owners.ContainsKey(candidate) && !candidates.Contains(candidate)) candidates.Add(candidate);
            if (candidates.Count == 0) return false;
            point = candidates[random.Range(0, candidates.Count)];
            owners[point] = owner;
            var reservation = new Reservation(category, point);
            leases[owner] = reservation;
            reservation.Notify(ActorSpotVisitPhase.Approaching);
            return true;
        }

        public void MarkArrived(object owner)
        {
            if (owner == null || !leases.TryGetValue(owner, out var reservation) || reservation.HasArrived) return;
            reservation.HasArrived = true;
            reservation.Notify(ActorSpotVisitPhase.Visiting);
        }

        public void Release(object owner)
        {
            if (owner == null || !leases.Remove(owner, out var lease)) return;
            owners.Remove(lease.Point);
            lease.Notify(ActorSpotVisitPhase.Available);
        }

        public void ResetSessionState()
        {
            foreach (var reservation in leases.Values)
                reservation.Notify(ActorSpotVisitPhase.Available, immediate: true);
            owners.Clear();
            leases.Clear();
        }
    }
}
