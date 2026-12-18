using Economy;
using Progression;
using VContainer.Unity;

namespace Composition
{
    /// <summary>
    /// Composition-only binder between pure economy/progression services and the
    /// existing scene HUD. Views are not container services and can have multiple
    /// instances without duplicate-registration conflicts.
    /// </summary>
    public sealed class EconomyProgressionPresentationEntryPoint : IStartable
    {
        private readonly Economy.IMoneyService _money;
        private readonly Progression.IReputationService _reputation;
        private readonly global::MoneyView[] _moneyViews;
        private readonly global::ReputationView[] _reputationViews;

        public EconomyProgressionPresentationEntryPoint(
            Economy.IMoneyService money,
            Progression.IReputationService reputation,
            global::MoneyView[] moneyViews,
            global::ReputationView[] reputationViews)
        {
            _money = money;
            _reputation = reputation;
            _moneyViews = moneyViews;
            _reputationViews = reputationViews;
        }

        public void Start()
        {
            if (_moneyViews != null)
            {
                foreach (global::MoneyView view in _moneyViews)
                    view?.Bind(_money);
            }

            if (_reputationViews != null)
            {
                foreach (global::ReputationView view in _reputationViews)
                    view?.Bind(_reputation);
            }
        }
    }
}
