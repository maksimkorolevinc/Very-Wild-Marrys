using UnityEngine;

namespace Delivery
{
    /// <summary>
    /// Authoring-конфигурация delivery loop.
    ///
    /// Важно: здесь лежат только стартовые значения. Runtime Debug Lab меняет
    /// копию настроек внутри DeliveryScheduler, поэтому Play Mode не пачкает asset.
    /// Это позволяет безопасно тестировать интервалы/количество коробок и после
    /// выхода из Play Mode получить исходные production значения обратно.
    /// </summary>
    [CreateAssetMenu(
        fileName = "DeliverySettings",
        menuName = "Very Wild Marry's/Delivery/Delivery Settings")]
    public sealed class DeliverySettings : ScriptableObject
    {
        [Header("Automatic schedule")]
        [SerializeField, Min(0.1f)] private float minDelaySeconds = 30f;
        [SerializeField, Min(0.1f)] private float maxDelaySeconds = 60f;

        [Header("Shipment size")]
        [SerializeField, Min(1)] private int minOrders = 2;

        [Tooltip("Exclusive upper bound, exactly like Random.Range(int,int).")]
        [SerializeField, Min(2)] private int maxOrdersExclusive = 9;

        [Header("Truck presentation")]
        [SerializeField] private TruckMotionView truckPresentation;

        public float MinDelaySeconds => Mathf.Max(0.1f, minDelaySeconds);
        public float MaxDelaySeconds => Mathf.Max(MinDelaySeconds, maxDelaySeconds);
        public int MinOrders => Mathf.Max(1, minOrders);
        public int MaxOrdersExclusive => Mathf.Max(MinOrders + 1, maxOrdersExclusive);
        public TruckMotionView TruckPresentation => truckPresentation;

#if UNITY_EDITOR
        /// <summary>
        /// Editor authoring helper for delivery tuning. Runtime code treats this
        /// ScriptableObject as immutable configuration.
        /// </summary>
        public void EditorConfigure(
            float configuredMinDelay,
            float configuredMaxDelay,
            int configuredMinOrders,
            int configuredMaxOrdersExclusive)
        {
            minDelaySeconds = Mathf.Max(0.1f, configuredMinDelay);
            maxDelaySeconds = Mathf.Max(minDelaySeconds, configuredMaxDelay);
            minOrders = Mathf.Max(1, configuredMinOrders);
            maxOrdersExclusive = Mathf.Max(minOrders + 1, configuredMaxOrdersExclusive);
        }
#endif
    }
}
