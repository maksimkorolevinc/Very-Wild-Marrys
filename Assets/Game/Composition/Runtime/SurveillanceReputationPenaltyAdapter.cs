using Progression;
using Surveillance;

namespace Composition
{
    public sealed class SurveillanceReputationPenaltyAdapter : ISurveillancePenaltySink
    {
        private readonly Progression.IReputationService _reputation;

        public SurveillanceReputationPenaltyAdapter(
            Progression.IReputationService reputation)
        {
            _reputation = reputation;
        }

        public void ApplyReputationDelta(float delta) => _reputation.Add(delta);
    }
}
