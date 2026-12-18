using System;
using Actors;
using System.Collections.Generic;
using Core;

namespace Encounters
{
    /// <summary>
    /// Domain Event: gameplay уже решил, успешным был outcome Actor'а или нет.
    ///
    /// Важно: это НЕ означает, что GameObject уже уничтожен. Покупатель после
    /// успешной выдачи ещё может проиграть анимацию ухода и только потом завершить
    /// Encounter через ActorRoot.MarkResolved().
    /// </summary>
    public readonly struct ActorOutcomeResolvedEvent : IDomainEvent
    {
        public readonly string ActorRuntimeId;
        public readonly ActorDefinition Definition;
        public readonly EncounterDefinition Encounter;
        public readonly ActorOutcomeDefinition Outcome;

        public ActorOutcomeResolvedEvent(
            string actorRuntimeId,
            ActorDefinition definition,
            EncounterDefinition encounter,
            ActorOutcomeDefinition outcome)
        {
            ActorRuntimeId = actorRuntimeId;
            Definition = definition;
            Encounter = encounter;
            Outcome = outcome;
        }
    }

    public sealed class ActorResolutionService : IActorResolutionService, ISessionResettable
    {
        private readonly IDomainEventBus _events;
        private readonly EncounterActorMembershipRegistry _membership;

        // RuntimeId уникален на один spawned экземпляр.
        private readonly HashSet<string> _resolvedActorIds = new();

        public ActorResolutionService(
            IDomainEventBus events,
            EncounterActorMembershipRegistry membership)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _membership = membership ?? throw new ArgumentNullException(nameof(membership));
        }

        public bool ResolveOutcome(ActorRoot actor, ActorOutcomeDefinition outcome)
        {
            if (outcome == null || actor == null || actor.IsResolved ||
                actor.Definition == null ||
                string.IsNullOrWhiteSpace(actor.RuntimeId))
            {
                return false;
            }

            if (!_resolvedActorIds.Add(actor.RuntimeId))
                return false;

            _membership.TryGetEncounter(actor.RuntimeId, out EncounterDefinition encounter);

            _events.Publish(
                new ActorOutcomeResolvedEvent(
                    actor.RuntimeId,
                    actor.Definition,
                    encounter,
                    outcome));

            return true;
        }

        public void Forget(string actorRuntimeId)
        {
            if (!string.IsNullOrWhiteSpace(actorRuntimeId))
                _resolvedActorIds.Remove(actorRuntimeId);
        }

        public void ResetSessionState() => _resolvedActorIds.Clear();
    }
}
