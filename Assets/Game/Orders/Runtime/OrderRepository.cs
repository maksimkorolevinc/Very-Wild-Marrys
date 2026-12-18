using System;
using System.Collections.Generic;
using Core;

namespace Orders
{
    /// <summary>
    /// Явное состояние заказа вместо трёх разрозненных bool/list в OrderManager.
    /// </summary>
    public enum OrderState
    {
        Created,
        Registered,
        Assigned,
        Completed,
        Lost,
        Returned
    }

    public sealed class OrderRecord
    {
        public int Id { get; }
        public OrderState State { get; internal set; }
        public string AssignedActorRuntimeId { get; internal set; }
        public string DeliveredToActorRuntimeId { get; internal set; }

        public OrderRecord(int id)
        {
            Id = id;
            State = OrderState.Created;
        }
    }

    /// <summary>
    /// Единственный source of truth для runtime orders.
    ///
    /// Repository ничего не знает про UI, Actor prefabs или desk presentation.
    /// </summary>
    public sealed class OrderRepository
        : IOrderAssignmentGateway,
          IOrderCompletionGateway,
          IOrderLossGateway,
          ISessionResettable
    {
        private readonly Dictionary<int, OrderRecord> _orders = new();
        private readonly IGameLogger _logger;

        public OrderRepository(IGameLogger logger = null)
        {
            _logger = logger ?? NullGameLogger.Instance;
        }

        public IReadOnlyCollection<OrderRecord> All => _orders.Values;
        public int Count => _orders.Count;

        public bool Contains(int id) => _orders.ContainsKey(id);

        public bool TryGet(int id, out OrderRecord order)
        {
            return _orders.TryGetValue(id, out order);
        }

        /// <summary>
        /// Rollback helper when creating a world shipment fails. Completed orders
        /// remain available for return eligibility until the session is reset.
        /// </summary>
        public bool Remove(int id)
        {
            if (!_orders.Remove(id))
                return false;

            _logger.Warning("Orders", $"REMOVE order #{id} (world-spawn rollback)." );
            return true;
        }

        public bool AddCreated(int id)
        {
            if (id <= 0 || _orders.ContainsKey(id))
                return false;

            _orders.Add(id, new OrderRecord(id));

            _logger.Info("Orders", $"CREATE order #{id}. Total={_orders.Count}");
            return true;
        }

        public bool Register(int id)
        {
            if (!_orders.TryGetValue(id, out OrderRecord order))
                return false;

            if (order.State == OrderState.Completed || order.State == OrderState.Returned)
                return false;

            // Повторный scan безопасен и idempotent.
            if (order.State == OrderState.Created)
            {
                order.State = OrderState.Registered;

                _logger.Info("Orders", $"REGISTER order #{id}.");
            }

            return true;
        }

        /// <summary>
        /// Debug/migration helper: регистрирует все Created orders за один проход.
        /// Возвращает количество реально изменённых записей.
        /// Production Scanner по-прежнему регистрирует одну конкретную коробку.
        /// </summary>
        public int RegisterAllCreated()
        {
            int changed = 0;

            foreach (OrderRecord order in _orders.Values)
            {
                if (order.State != OrderState.Created)
                    continue;

                order.State = OrderState.Registered;
                changed++;

                _logger.Info("Orders", $"REGISTER order #{order.Id} (bulk debug)." );
            }

            return changed;
        }

        public bool HasRegisteredAvailable()
        {
            foreach (OrderRecord order in _orders.Values)
            {
                if (order.State == OrderState.Registered)
                    return true;
            }

            return false;
        }

        public bool TryPeekRegisteredOrder(out int orderId)
        {
            foreach (OrderRecord order in _orders.Values)
            {
                if (order.State != OrderState.Registered)
                    continue;

                orderId = order.Id;
                return true;
            }

            orderId = default;
            return false;
        }

        public int CountByState(OrderState state)
        {
            int count = 0;

            foreach (OrderRecord order in _orders.Values)
                if (order.State == state) count++;

            return count;
        }

        public bool TryAssignRegisteredOrder(
            string actorRuntimeId,
            out int orderId)
        {
            if (string.IsNullOrWhiteSpace(actorRuntimeId))
            {
                orderId = default;
                return false;
            }

            // Детерминированный первый подход здесь намеренный.
            // Random selection можно вынести в отдельную Policy, но Repository
            // не должен зависеть от Random только ради выбора записи.
            foreach (OrderRecord order in _orders.Values)
            {
                if (order.State != OrderState.Registered)
                    continue;

                order.State = OrderState.Assigned;
                order.AssignedActorRuntimeId = actorRuntimeId;
                orderId = order.Id;

                _logger.Info(
                    "Orders",
                    $"ASSIGN order #{order.Id} -> actor={actorRuntimeId}.");
                return true;
            }

            orderId = default;
            return false;
        }

        public void ReleaseAssignment(int orderId)
        {
            if (!_orders.TryGetValue(orderId, out OrderRecord order))
                return;

            if (order.State != OrderState.Assigned)
                return;

            order.State = OrderState.Registered;
            order.AssignedActorRuntimeId = null;

            _logger.Info("Orders", $"RELEASE order #{orderId}; it is Registered again.");
        }

        public void MarkOrderCompleted(int orderId)
        {
            if (!_orders.TryGetValue(orderId, out OrderRecord order))
                return;

            if (order.State != OrderState.Assigned) return;
            order.DeliveredToActorRuntimeId = order.AssignedActorRuntimeId;
            order.State = OrderState.Completed;
            order.AssignedActorRuntimeId = null;

            _logger.Info("Orders", $"COMPLETE order #{orderId}.");
        }

        public void MarkOrderLost(int orderId)
        {
            if (!_orders.TryGetValue(orderId, out OrderRecord order))
                return;

            if (order.State == OrderState.Completed || order.State == OrderState.Returned || order.State == OrderState.Lost)
                return;

            order.State = OrderState.Lost;
            order.AssignedActorRuntimeId = null;
            _logger.Warning("Orders", $"LOST order #{orderId}: physical package removed from world.");
        }

        public void Clear()
        {
            int count = _orders.Count;
            _orders.Clear();

            if (count > 0)
                _logger.Info("Orders", $"Repository cleared. Removed {count} order(s).");
        }

        public void ResetSessionState() => Clear();

        public bool CanReturn(int id, string actorId) => _orders.TryGetValue(id, out var order) &&
            order.State == OrderState.Completed && order.DeliveredToActorRuntimeId == actorId;
        public bool MarkReturned(int id, string actorId)
        {
            if (!CanReturn(id, actorId)) return false;
            _orders[id].State = OrderState.Returned; return true;
        }
    }
}

