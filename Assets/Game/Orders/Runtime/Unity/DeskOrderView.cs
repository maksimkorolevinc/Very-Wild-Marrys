using Orders;
using UnityEngine;
using VContainer;
namespace Infrastructure.Unity
{
    public sealed class DeskOrderView : MonoBehaviour
    {
        [SerializeField] private OrderComputerView computerView;
        [SerializeField] private GameObject boxZone;
        private DeskDisplayService display;
        private ProcessReturnUseCase returns;
        private bool subscribed;
        [Inject] public void Construct(DeskDisplayService display, ProcessReturnUseCase returns)
        {
            Unsubscribe(); this.display = display; this.returns = returns;
            if (isActiveAndEnabled) Subscribe();
        }
        private void OnEnable() => Subscribe();
        private void OnDisable() => Unsubscribe();
        private void Subscribe()
        {
            if (subscribed || display == null) return;
            display.Changed += Show;
            if (computerView != null) computerView.ReturnRequested += ProcessReturn;
            subscribed = true; Show(display.VisibleRequest);
        }
        private void Unsubscribe()
        {
            if (!subscribed) return;
            display.Changed -= Show;
            if (computerView != null) computerView.ReturnRequested -= ProcessReturn;
            subscribed = false;
        }
        private void Show(DeskDisplayData? data)
        {
            computerView?.ShowRequest(data);
            if (boxZone == null) return;
            bool pickup = data?.RequestType == DeskRequestType.Pickup;
            boxZone.GetComponent<DeskOrderDeliveryZone>()?.SetVisit(pickup ? data?.SessionId : null);
            boxZone.SetActive(pickup);
        }
        private void ProcessReturn(CustomerSessionId visitId) => returns.Execute(visitId);
    }
}
