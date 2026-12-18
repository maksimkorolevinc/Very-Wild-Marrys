using Core;
namespace Orders
{
    /// <summary>Commits a scanned return once. It has no economy or reward dependency.</summary>
    public sealed class ProcessReturnUseCase
    {
        private readonly DeskService desk;
        private readonly OrderRepository orders;
        private readonly IDomainEventBus events;
        public ProcessReturnUseCase(DeskService desk, OrderRepository orders, IDomainEventBus events)
        { this.desk = desk; this.orders = orders; this.events = events; }
        public bool Execute(CustomerSessionId visitId)
        {
            var current = desk.Current;
            if (current == null || !orders.CanReturn(current.ExpectedOrderId, current.ActorRuntimeId) ||
                !desk.TryResolveCurrent(visitId, DeskRequestType.Return, out var visit)) return false;
            orders.MarkReturned(visit.ExpectedOrderId, visit.ActorRuntimeId);
            events.Publish(new DeskRequestCompletedEvent(visit.SessionId, true)); return true;
        }
    }
}
