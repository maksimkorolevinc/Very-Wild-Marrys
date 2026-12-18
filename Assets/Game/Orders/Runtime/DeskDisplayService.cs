using System;
using Core;
namespace Orders
{
    /// <summary>Read model of one scanned visit; stale owners cannot clear another visit.</summary>
    public sealed class DeskDisplayService
    {
        public event Action<DeskDisplayData?> Changed;
        public DeskDisplayData? VisibleRequest { get; private set; }
        private readonly IGameLogger logger;
        public DeskDisplayService(IGameLogger logger = null) => this.logger = logger ?? NullGameLogger.Instance;
        public int? VisibleOrderId => VisibleRequest?.OrderId;
        public void Show(DeskSession visit)
        {
            if (visit == null || !visit.PhoneScanned || visit.IsResolved) return;
            VisibleRequest = new DeskDisplayData(visit); Notify();
        }
        public void Hide(CustomerSessionId owner)
        {
            if (VisibleRequest is not DeskDisplayData data || !data.SessionId.Equals(owner)) return;
            ForceHide();
        }
        public void ForceHide() { VisibleRequest = null; Notify(); }
        private void Notify()
            => CommittedObservers.Notify(Changed?.GetInvocationList(), VisibleRequest, logger, "Desk");
    }
}
