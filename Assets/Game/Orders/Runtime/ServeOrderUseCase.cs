using System;
using Core;
namespace Orders
{
    public sealed class ServeOrderUseCase
    {
        private readonly DeskService desk;
        private readonly IOrderCompletionGateway orders;
        private readonly IDomainEventBus events;
        public ServeOrderUseCase(DeskService desk, IOrderCompletionGateway orders, IDomainEventBus events)
        { this.desk = desk; this.orders = orders; this.events = events; }
        public ServeOrderResult Execute(CustomerSessionId visitId, int deliveredOrderId)
        {
            if (!desk.TryResolveCurrent(visitId, DeskRequestType.Pickup, out var visit)) return new(false, false, null);
            bool correct = visit.ExpectedOrderId == deliveredOrderId;
            if (correct) orders.MarkOrderCompleted(deliveredOrderId);
            events.Publish(new DeskRequestCompletedEvent(visit.SessionId, correct));
            return new(true, correct, visit);
        }
    }
}
