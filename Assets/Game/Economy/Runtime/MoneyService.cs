using System;
using Core;

namespace Economy
{
    public interface IMoneyService
    {
        event Action<int> Changed;
        int Current { get; }

        bool CanAfford(int amount);
        bool Spend(int amount);
        void Add(int amount);
        void Set(int amount);
    }

    /// <summary>
    /// Pure wallet model — никакого Singleton и никакой подписки на customers.
    /// </summary>
    public sealed class MoneyService : IMoneyService, ISessionResettable
    {
        public event Action<int> Changed;

        private readonly IGameLogger _logger;
        private readonly int _startingMoney;

        public int Current { get; private set; }

        public MoneyService(
            int startingMoney = 0,
            IGameLogger logger = null)
        {
            _startingMoney = Math.Max(0, startingMoney);
            Current = _startingMoney;
            _logger = logger ?? NullGameLogger.Instance;
        }

        public bool CanAfford(int amount)
        {
            return amount >= 0 && Current >= amount;
        }

        public bool Spend(int amount)
        {
            if (!CanAfford(amount))
                return false;

            Current -= amount;
            Changed?.Invoke(Current);
            _logger.Info("Economy", $"SPEND {amount}. Money={Current}.");
            return true;
        }

        public void Add(int amount)
        {
            Current = Math.Max(0, Current + amount);
            Changed?.Invoke(Current);
            _logger.Info("Economy", $"ADD {amount}. Money={Current}.");
        }

        public void Set(int amount)
        {
            Current = Math.Max(0, amount);
            Changed?.Invoke(Current);
            _logger.Info("Economy", $"SET money={Current}.");
        }

        public void ResetSessionState()
        {
            Current = _startingMoney;
            Changed?.Invoke(Current);
            _logger.Info("Economy", $"RESET money={Current}.");
        }
    }
}
