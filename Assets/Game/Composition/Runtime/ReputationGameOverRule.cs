using System;
using GameFlow;
using Progression;
using VContainer.Unity;

namespace Composition
{
    /// <summary>
    /// Cross-feature rule belongs to Composition: Progression only reports that
    /// reputation was depleted; GameFlow alone decides how a session ends.
    /// </summary>
    public sealed class ReputationGameOverRule : IStartable, IDisposable
    {
        private readonly Progression.IReputationService _reputation;
        private readonly GameSessionController _session;

        public ReputationGameOverRule(
            Progression.IReputationService reputation,
            GameSessionController session)
        {
            _reputation = reputation;
            _session = session;
        }

        public void Start() => _reputation.Depleted += OnDepleted;
        public void Dispose() => _reputation.Depleted -= OnDepleted;

        private void OnDepleted() =>
            _session.EndGame(GameOverReason.ReputationLost);
    }
}
