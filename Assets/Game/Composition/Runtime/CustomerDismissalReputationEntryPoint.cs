using System;
using Core;
using Orders;
using Progression;
using VContainer.Unity;

namespace Composition
{
    public sealed class CustomerDismissalReputationEntryPoint : IStartable, IDisposable
    {
        private readonly IDomainEventBus events;
        private readonly IReputationService reputation;
        private readonly CustomerDismissalSettings settings;
        private IDisposable subscription;
        public CustomerDismissalReputationEntryPoint(IDomainEventBus events, IReputationService reputation, CustomerDismissalSettings settings)
        { this.events = events; this.reputation = reputation; this.settings = settings; }
        public void Start() => subscription = events.Subscribe<CustomerDismissedEvent>(_ => reputation.Add(-settings.ReputationPenalty));
        public void Dispose() { subscription?.Dispose(); subscription = null; }
    }
}
