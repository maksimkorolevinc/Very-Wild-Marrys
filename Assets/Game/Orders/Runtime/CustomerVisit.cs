using System;
using Core;

namespace Orders
{
    /// <summary>Owns a visit's queue membership, scan, display, patience, completion and cleanup.</summary>
    public sealed class CustomerVisit : IDisposable
    {
        private readonly DeskService desk;
        private readonly IOrderAssignmentGateway orders;
        private readonly DeskDisplayService display;
        private readonly IRandomSource random;
        private readonly IDisposable subscription, dismissalSubscription;
        private float duration, remaining;
        private bool waiting, disposed;
        public DeskSession Session { get; }
        public bool IsCurrent => !disposed && desk.IsCurrent(Session);
        public int QueueIndex => desk.IndexOf(Session);
        public int ApproachIndex => QueueIndex >= 0 ? QueueIndex : desk.Count;
        public bool ArrivalReported => desk.HasReportedArrival(Session);
        public bool PhoneScanned => Session.PhoneScanned;
        public bool Completed { get; private set; }
        public bool Succeeded { get; private set; }
        public bool Dismissed { get; private set; }
        public bool Expired => waiting && duration > 0f && remaining <= 0f;
        public float WaitingProgress => duration > 0f ? Math.Clamp(remaining / duration, 0f, 1f) : 1f;

        internal CustomerVisit(DeskSession session, DeskService desk, IOrderAssignmentGateway orders,
            DeskDisplayService display, IDomainEventBus events, IRandomSource random)
        {
            Session = session; this.desk = desk; this.orders = orders; this.display = display; this.random = random;
            subscription = events.Subscribe<DeskRequestCompletedEvent>(OnCompleted);
            dismissalSubscription = events.Subscribe<CustomerDismissedEvent>(OnDismissed);
        }
        public void ReportArrival(int frame) { if (!disposed) desk.ReportArrival(Session, frame); }
        public bool ScanPhone()
        {
            if (!IsCurrent || !Session.ConfirmPhoneScan()) return false;
            display.Show(Session); return true;
        }
        public void BeginWaiting(float minSeconds, float maxSeconds)
        {
            duration = Math.Max(0f, random.Range(Math.Min(minSeconds, maxSeconds), Math.Max(minSeconds, maxSeconds)));
            remaining = duration; waiting = true;
        }
        public void Tick(float deltaTime) { if (!disposed && waiting && !Completed) remaining -= Math.Max(0f, deltaTime); }
        private void OnCompleted(DeskRequestCompletedEvent evt)
        {
            if (disposed || !evt.SessionId.Equals(Session.SessionId)) return;
            Completed = true; Succeeded = evt.Success;
            display.Hide(Session.SessionId);
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; subscription.Dispose(); dismissalSubscription.Dispose(); display.Hide(Session.SessionId); desk.Remove(Session);
            if (Session.RequestType == DeskRequestType.Pickup && !Succeeded) orders.ReleaseAssignment(Session.ExpectedOrderId);
        }
        private void OnDismissed(CustomerDismissedEvent evt)
        {
            if (disposed || !evt.SessionId.Equals(Session.SessionId)) return;
            Completed = true; Dismissed = true;
            Dispose();
        }
    }
}
