using Core;

namespace Orders
{
    public sealed class CustomerVisitFactory
    {
        private readonly OrderRepository orders;
        private readonly DeskService desk;
        private readonly DeskDisplayService display;
        private readonly IDomainEventBus events;
        private readonly IRandomSource random;
        public CustomerVisitFactory(OrderRepository orders, DeskService desk, DeskDisplayService display,
            IDomainEventBus events, IRandomSource random)
        { this.orders = orders; this.desk = desk; this.display = display; this.events = events; this.random = random; }

        public bool TryBeginPickup(string actorId, out CustomerVisit visit)
        {
            visit = null;
            if (!orders.TryAssignRegisteredOrder(actorId, out int orderId)) return false;
            visit = Create(actorId, orderId, DeskRequestType.Pickup); return true;
        }
        public bool TryBeginReturn(string actorId, int orderId, out CustomerVisit visit)
        {
            visit = null;
            if (!orders.CanReturn(orderId, actorId)) return false;
            visit = Create(actorId, orderId, DeskRequestType.Return); return true;
        }
        private CustomerVisit Create(string actorId, int orderId, DeskRequestType type) =>
            new(desk.CreateVisit(actorId, orderId, type), desk, orders, display, events, random);
    }
}
