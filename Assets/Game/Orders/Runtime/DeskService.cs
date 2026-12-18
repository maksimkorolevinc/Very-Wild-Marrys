using System;
using System.Collections.Generic;
using Core;

namespace Orders
{
    /// <summary>Admission on arrival, with shuffled ties committed at the end of a frame.</summary>
    public sealed class DeskService : ISessionResettable
    {
        public event Action<DeskSession> SessionJoined, SessionRemoved;
        private readonly Queue<DeskSession> queue = new();
        private readonly Dictionary<DeskSession, int> arrivals = new();
        private readonly IRandomSource random;
        private readonly IGameLogger logger;
        public DeskService(IRandomSource random, IGameLogger logger = null)
        { this.random = random ?? throw new ArgumentNullException(nameof(random)); this.logger = logger ?? NullGameLogger.Instance; }
        public DeskSession Current => queue.Count > 0 ? queue.Peek() : null;
        public int Count => queue.Count;
        public int PendingArrivalCount => arrivals.Count;

        public DeskSession CreateVisit(string actorId, int orderId, DeskRequestType type)
        {
            if (string.IsNullOrWhiteSpace(actorId)) throw new ArgumentException("Actor id is required.", nameof(actorId));
            return new DeskSession(CustomerSessionId.New(), actorId, orderId, type);
        }
        public bool HasReportedArrival(DeskSession visit) => visit != null && (arrivals.ContainsKey(visit) || Contains(visit));
        public bool ReportArrival(DeskSession visit, int frame)
        {
            if (visit == null || visit.IsResolved || HasReportedArrival(visit)) return false;
            arrivals.Add(visit, frame); return true;
        }
        public void CommitArrivals()
        {
            if (arrivals.Count == 0) return;
            var batch = new List<KeyValuePair<DeskSession, int>>(arrivals);
            batch.Sort((a, b) => a.Value.CompareTo(b.Value));
            for (int start = 0; start < batch.Count;)
            {
                int end = start + 1;
                while (end < batch.Count && batch[end].Value == batch[start].Value) end++;
                for (int i = end - 1; i > start; i--)
                {
                    int j = random.Range(start, i + 1);
                    (batch[i], batch[j]) = (batch[j], batch[i]);
                }
                for (int i = start; i < end; i++)
                {
                    var visit = batch[i].Key;
                    if (!arrivals.Remove(visit) || visit.IsResolved) continue;
                    queue.Enqueue(visit); Notify(SessionJoined, visit);
                }
                start = end;
            }
        }
        public int IndexOf(DeskSession visit)
        {
            int index = 0;
            foreach (var queued in queue) { if (ReferenceEquals(queued, visit)) return index; index++; }
            return -1;
        }
        public bool IsCurrent(DeskSession visit) => visit != null && ReferenceEquals(Current, visit);
        public bool Contains(DeskSession visit) => visit != null && queue.Contains(visit);
        public bool TryResolveCurrent(CustomerSessionId id, DeskRequestType type, out DeskSession visit)
        {
            visit = Current;
            if (visit == null || !visit.SessionId.Equals(id) || visit.RequestType != type || !visit.TryResolve())
            { visit = null; return false; }
            Remove(visit); return true;
        }
        public void Remove(DeskSession visit)
        {
            if (visit == null) return;
            arrivals.Remove(visit);
            if (!queue.Contains(visit)) return;
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                var current = queue.Dequeue();
                if (!ReferenceEquals(current, visit)) queue.Enqueue(current);
            }
            Notify(SessionRemoved, visit);
        }
        public bool TryDismissCurrent(CustomerSessionId id, out DeskSession visit)
        {
            visit = Current;
            if (visit == null || !visit.SessionId.Equals(id) || !visit.TryDismiss())
            { visit = null; return false; }
            Remove(visit); return true;
        }
        public void Clear()
        {
            arrivals.Clear();
            var removed = queue.ToArray(); queue.Clear();
            foreach (var visit in removed) Notify(SessionRemoved, visit);
        }
        private void Notify(Action<DeskSession> listeners, DeskSession visit)
            => CommittedObservers.Notify(listeners?.GetInvocationList(), visit, logger, "Desk");
        public void ResetSessionState() => Clear();
    }
}
