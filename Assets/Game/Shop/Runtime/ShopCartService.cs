using System;
using System.Collections.Generic;
using Core;
using Economy;

namespace Shop
{
    /// <summary>
    /// Session-scoped shopping cart and checkout rules for the in-game phone shop.
    /// Keeps cart state cleanly outside ScriptableObject configs and MonoBehaviour views.
    /// </summary>
    public sealed class ShopCartService : ISessionResettable
    {
        private readonly IMoneyService money;
        private readonly Dictionary<ShopOffer, int> quantities = new();

        public event Action Changed;

        public ShopCartService(IMoneyService moneyService)
        {
            money = moneyService ?? throw new ArgumentNullException(nameof(moneyService));
        }

        public int TotalItems
        {
            get
            {
                int total = 0;
                foreach (int count in quantities.Values) total += count;
                return total;
            }
        }

        public int TotalPrice
        {
            get
            {
                int total = 0;
                foreach (var pair in quantities)
                    if (pair.Key != null && pair.Value > 0)
                        total += pair.Key.price * pair.Value;
                return total;
            }
        }

        public bool IsEmpty => TotalItems == 0;

        public int GetQuantity(ShopOffer offer) =>
            offer != null && quantities.TryGetValue(offer, out int count) ? count : 0;

        public bool CanCheckout => !IsEmpty && money.CanAfford(TotalPrice);

        public void Add(ShopOffer offer, int maxPerOffer = 9)
        {
            if (offer == null) return;
            int current = GetQuantity(offer);
            if (current >= maxPerOffer) return;
            quantities[offer] = current + 1;
            Changed?.Invoke();
        }

        public void Remove(ShopOffer offer)
        {
            if (offer == null || !quantities.TryGetValue(offer, out int current)) return;
            if (current <= 1) quantities.Remove(offer);
            else quantities[offer] = current - 1;
            Changed?.Invoke();
        }

        public void Clear()
        {
            if (quantities.Count == 0) return;
            quantities.Clear();
            Changed?.Invoke();
        }

        public bool TryCheckout(out List<ShopOffer> purchasedItems)
        {
            purchasedItems = null;
            if (IsEmpty) return false;

            int cost = TotalPrice;
            if (!money.Spend(cost)) return false;

            purchasedItems = new List<ShopOffer>(TotalItems);
            foreach (var pair in quantities)
            {
                if (pair.Key == null || pair.Value <= 0) continue;
                for (int i = 0; i < pair.Value; i++)
                    purchasedItems.Add(pair.Key);
            }

            quantities.Clear();
            Changed?.Invoke();
            return true;
        }

        public void ResetSessionState() => Clear();
    }
}
