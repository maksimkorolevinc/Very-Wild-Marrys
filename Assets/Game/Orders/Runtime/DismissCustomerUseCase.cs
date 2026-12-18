using Core;

namespace Orders
{
    /// <summary>Ends only the addressed current visit, independently of phone scanning.</summary>
    public sealed class DismissCustomerUseCase
    {
        private readonly DeskService desk;
        private readonly IDomainEventBus events;
        public DismissCustomerUseCase(DeskService desk, IDomainEventBus events)
        { this.desk = desk; this.events = events; }
        public bool Execute(CustomerSessionId id)
        {
            if (!desk.TryDismissCurrent(id, out var visit)) return false;
            events.Publish(new CustomerDismissedEvent(visit.SessionId));
            return true;
        }
    }
}
