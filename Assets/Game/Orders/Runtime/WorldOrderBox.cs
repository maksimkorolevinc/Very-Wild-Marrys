using Interaction;
using GamePresentation;
using UnityEngine;
using VContainer;

namespace Orders
{
    public enum WorldBoxRemovalReason { Delivered, Destroyed, Consumed, WrongDelivery, SessionCleanup }
    public enum WorldBoxPurpose { Shipment, ReturnedItem }
    public sealed class WorldOrderBox : MonoBehaviour, IScanTarget, IHoldLifecycle
    {
        [SerializeField] private int orderId;
        [SerializeField] private ScanFeedbackView feedback;
        private OrderRepository orders;
        private WorldBoxRegistry registry;
        private bool registered, removed;
        private bool deliveryClaimed;
        public WorldBoxPurpose Purpose { get; private set; }
        public bool IsRemoved => removed;
        public bool CanDeliver => !removed && !deliveryClaimed && !IsHeld && Purpose == WorldBoxPurpose.Shipment;
        public int OrderId => orderId;
        public bool IsRegistered => registered;
        public bool IsHeld { get; private set; }
        public bool HasBeenHeld { get; private set; }
        public bool CanScan => enabled && gameObject.activeInHierarchy && !registered && !removed && orders != null && Purpose == WorldBoxPurpose.Shipment;
        [Inject] public void Construct(OrderRepository repository, WorldBoxRegistry worldRegistry) { orders = repository; registry = worldRegistry; }
        public void Initialize(int id, WorldBoxPurpose purpose = WorldBoxPurpose.Shipment) { orderId = id; Purpose = purpose; }
        public bool TryClaimDelivery() { if (!CanDeliver) return false; deliveryClaimed = true; return true; }
        public void ReleaseDeliveryClaim() { if (!removed) deliveryClaimed = false; }
        private void Start() { registry?.Register(this); feedback?.ShowUnscanned(!registered && Purpose == WorldBoxPurpose.Shipment); }
        private void OnDestroy() => registry?.Unregister(this);
        public bool RegisterOrder() => orders != null && orders.Register(orderId);
        public bool TryScan()
        {
            if (!CanScan || !RegisterOrder()) return false;
            SetRegisteredVisual(true);
            return true;
        }
        public void SetRegisteredVisual(bool value)
        {
            registered = value;
            if (value) feedback?.ShowScanned(); else feedback?.ShowUnscanned(true);
        }
        public bool Remove(WorldBoxRemovalReason reason, float delay = 0f)
        {
            if (removed) return false;
            removed = true;
            registry?.Unregister(this);
            if (Purpose == WorldBoxPurpose.Shipment && (reason == WorldBoxRemovalReason.Destroyed || reason == WorldBoxRemovalReason.Consumed || reason == WorldBoxRemovalReason.WrongDelivery))
                (orders as IOrderLossGateway)?.MarkOrderLost(orderId);
            Destroy(gameObject, Mathf.Max(0f, delay));
            return true;
        }
        public void OnHoldStarted() { HasBeenHeld = true; IsHeld = true; }
        public void OnHoldEnded() => IsHeld = false;
    }
}
