using System.Collections.Generic;
using Core;

namespace Encounters
{
    /// <summary>
    /// Stores exactly one justified cross-domain fact: which Encounter spawned an
    /// Actor. ActorRoot stays encounter-agnostic, while reward/diagnostics may query
    /// the relationship when they genuinely need it.
    /// </summary>
    public sealed class EncounterActorMembershipRegistry : ISessionResettable
    {
        private readonly Dictionary<string, EncounterDefinition> _originByActor = new();

        public void Register(string actorRuntimeId, EncounterDefinition encounter)
        {
            if (!string.IsNullOrWhiteSpace(actorRuntimeId) && encounter != null)
                _originByActor[actorRuntimeId] = encounter;
        }

        public bool TryGetEncounter(
            string actorRuntimeId,
            out EncounterDefinition encounter)
        {
            if (string.IsNullOrWhiteSpace(actorRuntimeId))
            {
                encounter = null;
                return false;
            }

            return _originByActor.TryGetValue(actorRuntimeId, out encounter);
        }

        public void Forget(string actorRuntimeId)
        {
            if (!string.IsNullOrWhiteSpace(actorRuntimeId))
                _originByActor.Remove(actorRuntimeId);
        }

        public void ResetSessionState() => _originByActor.Clear();
    }
}
