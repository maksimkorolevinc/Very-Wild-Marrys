using Core;
using UnityEngine;
namespace Actors
{
    /// <summary>One return decision and a pauseable delay owned by this customer's route.</summary>
    public sealed class CustomerReturnJourney
    {
        private readonly CustomerReturnSettings settings;
        private readonly IRandomSource random;
        public bool Scheduled { get; private set; }
        public bool Returned { get; private set; }
        public CustomerReturnOrigin Origin { get; private set; }
        public float Remaining { get; private set; }
        public bool Ready => Scheduled && Remaining <= 0f;
        public CustomerReturnJourney(CustomerReturnSettings settings, IRandomSource random)
        { this.settings = settings; this.random = random; }
        public bool TrySchedule(CustomerReturnOrigin origin)
        {
            if (Returned || Scheduled || settings == null) return false;
            Origin = origin;
            var rule = settings.Rule(origin);
            if (rule == null) return false;
            float chance = Mathf.Clamp01(rule.chance);
            if (chance <= 0f || (chance < 1f && random.Value01() >= chance)) return false;
            Remaining = Mathf.Max(0f, random.Range(Mathf.Min(rule.delaySeconds.x, rule.delaySeconds.y), Mathf.Max(rule.delaySeconds.x, rule.delaySeconds.y)));
            Scheduled = true; return true;
        }
        public void Tick(float deltaTime) { if (Scheduled) Remaining -= Mathf.Max(0f, deltaTime); }
        public void BeginReturn() { Returned = true; Scheduled = false; }
        public void Cancel() { Scheduled = false; Remaining = 0f; }
    }
}
