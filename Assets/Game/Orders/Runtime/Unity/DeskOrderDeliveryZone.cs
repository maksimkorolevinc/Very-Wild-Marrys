using Orders;
using UnityEngine;
using VContainer;
namespace Infrastructure.Unity
{
    public sealed class DeskOrderDeliveryZone : MonoBehaviour
    {
        private ServeOrderUseCase serve;
        private CustomerSessionId? visitId;
        [Inject] public void Construct(ServeOrderUseCase serve) => this.serve = serve;
        public void SetVisit(CustomerSessionId? visit) => visitId = visit;
        private void OnTriggerEnter(Collider other)
        {
            if (serve == null || visitId is not CustomerSessionId id || other == null) return;
            var box = other.GetComponentInParent<WorldOrderBox>();
            if (box == null || box.OrderId <= 0 || !box.TryClaimDelivery()) return;
            var result = serve.Execute(id, box.OrderId);
            if (!result.HasCustomer) { box.ReleaseDeliveryClaim(); return; }
            box.Remove(result.IsCorrect ? WorldBoxRemovalReason.Delivered : WorldBoxRemovalReason.WrongDelivery);
        }
    }
}
