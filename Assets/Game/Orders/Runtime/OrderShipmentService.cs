using System;
using Core;

namespace Orders
{
    /// <summary>
    /// Порт к Unity world: application layer просит "создай коробку №57",
    /// но не знает ничего про Instantiate/Transform/TMP.
    /// </summary>
    public interface IOrderBoxSpawner
    {
        /// <summary>
        /// Сколько физических коробок можно безопасно разместить в одной поставке.
        /// Для грузовика это обычно количество его authored spawn points.
        /// </summary>
        int Capacity { get; }

        /// <summary>
        /// Создать коробку в конкретном shipment-slot.
        /// Передаём slotIndex явно, чтобы несколько коробок одной поставки никогда
        /// случайно не выбрали одну и ту же точку и не заспавнились друг в друге.
        /// </summary>
        void SpawnBox(int orderId, int slotIndex);
        void RemoveAllBoxes();
    }

    /// <summary>
    /// Use Case формирования новой поставки заказов.
    /// Заменяет OrderManager.CreateOrderStack/BuildOrder.
    /// </summary>
    public sealed class OrderShipmentService
    {
        private readonly OrderRepository _orders;
        private readonly IOrderBoxSpawner _spawner;
        private readonly IRandomSource _random;

        private int _minOrderId = 1;
        private int _maxOrderIdExclusive = 100;

        public OrderShipmentService(
            OrderRepository orders,
            IOrderBoxSpawner spawner,
            IRandomSource random)
        {
            _orders = orders ?? throw new ArgumentNullException(nameof(orders));
            _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public void ConfigureOrderIdRange(int minInclusive, int maxExclusive)
        {
            _minOrderId = Math.Max(1, minInclusive);
            _maxOrderIdExclusive = Math.Max(_minOrderId + 1, maxExclusive);
        }

        public int CreateShipment(int minCount, int maxCountExclusive)
        {
            int safeMin = Math.Max(1, minCount);
            int safeMax = Math.Max(safeMin + 1, maxCountExclusive);
            int requested = _random.Range(safeMin, safeMax);

            return CreateShipmentExact(requested);
        }

        /// <summary>
        /// Создаёт ровно requestedCount коробок, но никогда не превышает реальную
        /// вместимость world-spawner'а. Этот метод нужен и DeliveryScheduler, и
        /// Debug Lab ("привези N коробок").
        /// </summary>
        public int CreateShipmentExact(int requestedCount)
        {
            int capacity = Math.Max(0, _spawner.Capacity);

            if (capacity == 0 || requestedCount <= 0)
                return 0;

            int safeCount = Math.Min(requestedCount, capacity);

            int created = 0;

            for (int i = 0; i < safeCount; i++)
            {
                if (!TryCreateOrder(out int orderId))
                    break;

                _spawner.SpawnBox(orderId, i);
                created++;
            }

            return created;
        }

        /// <summary>
        /// Генерирует только domain/application запись заказа, без Unity GameObject.
        /// Public нужен debug/migration tooling: оно может создать тот же order record,
        /// но положить physical box возле игрока вместо грузовика.
        /// </summary>
        public bool TryCreateOrder(out int orderId)
        {
            // Диапазон маленький, поэтому ограниченный random retry + linear
            // fallback проще и надёжнее сложного генератора свободных id.
            for (int attempt = 0; attempt < 32; attempt++)
            {
                int candidate = _random.Range(
                    _minOrderId,
                    _maxOrderIdExclusive);

                if (_orders.AddCreated(candidate))
                {
                    orderId = candidate;
                    return true;
                }
            }

            for (int candidate = _minOrderId;
                 candidate < _maxOrderIdExclusive;
                 candidate++)
            {
                if (_orders.AddCreated(candidate))
                {
                    orderId = candidate;
                    return true;
                }
            }

            orderId = default;
            return false;
        }
    }
}
