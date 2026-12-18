using System;
using Core;
using Encounters;
using Progression;
using VContainer.Unity;

namespace Economy
{
    /// <summary>
    /// Applies the outcome policy of the Encounter that created an Actor.
    /// ActorDefinition stays identity/content-only and carries no economic policy.
    /// </summary>
    public sealed class ActorOutcomeRewardService : IStartable, IDisposable
    {
        private readonly IDomainEventBus _events;
        private readonly IMoneyService _money;
        private readonly IReputationService _reputation;
        private readonly IRandomSource _random;
        private IDisposable _subscription;

        public ActorOutcomeRewardService(
            IDomainEventBus events,
            IMoneyService money,
            IReputationService reputation,
            IRandomSource random)
        {
            _events = events;
            _money = money;
            _reputation = reputation;
            _random = random;
        }

        public void Start()
        {
            _subscription = _events.Subscribe<ActorOutcomeResolvedEvent>(OnResolved);
        }

        public void Dispose()
        {
            _subscription?.Dispose();
            _subscription = null;
        }

        private void OnResolved(ActorOutcomeResolvedEvent evt)
        {
            EncounterDefinition encounter = evt.Encounter;
            if (encounter == null) return;
            foreach (var reward in encounter.OutcomeRewards)
            {
                if (reward == null || reward.Outcome != evt.Outcome) continue;
                _reputation.Add(reward.Reputation);
                if (reward.MaximumPayment > 0)
                    _money.Add(_random.Range(reward.MinimumPayment, reward.MaximumPayment + 1));
                return;
            }
        }
    }
}
