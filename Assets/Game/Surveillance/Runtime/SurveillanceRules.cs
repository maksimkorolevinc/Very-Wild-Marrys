using System.Collections.Generic;

namespace Surveillance
{
    public sealed class SurveillanceRules
    {
        private readonly HashSet<object> penalized = new();
        public SurveillanceEvaluation Evaluate(bool observed, IPlayerConductReader player, float deltaTime)
        {
            if (!observed || player == null) { penalized.Clear(); return SurveillanceEvaluation.None; }
            bool violation = false;
            float delta = 0f;
            var current = new HashSet<object>();
            foreach (var fact in player.ActiveConduct)
            {
                current.Add(fact.Key);
                violation = true;
                if (fact.Value.Mode == PenaltyMode.PerObservedSecond)
                    delta += fact.Value.ReputationPenalty * System.Math.Max(0f, deltaTime);
                else if (penalized.Add(fact.Key))
                    delta += fact.Value.ReputationPenalty;
            }
            penalized.RemoveWhere(run => !current.Contains(run));
            return new SurveillanceEvaluation(violation, delta);
        }
    }
    public readonly struct SurveillanceEvaluation
    {
        public static readonly SurveillanceEvaluation None = new(false, 0f);
        public readonly bool IsViolation;
        public readonly float ReputationDelta;
        public SurveillanceEvaluation(bool isViolation, float reputationDelta) { IsViolation = isViolation; ReputationDelta = reputationDelta; }
    }
}
