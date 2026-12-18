using DialogueSystem;
using Encounters;
using GameEvents;
using GameFlow;
using GameplayTags;
using Orders;
using Progression;

namespace Composition
{
    /// <summary>
    /// The only cross-feature query for active gameplay tags.
    /// It exists because "is this tag active anywhere?" is a real question that
    /// spans Encounter and GameEvent registries. Consumers do not see either registry.
    /// </summary>
    public sealed class ActiveGameplayTagQuery : IActiveGameplayTagQuery
    {
        private readonly EncounterRuntimeRegistry _encounters;
        private readonly GameEventRuntimeRegistry _events;
        private readonly Core.IRealTimeClock _realTime;

        public ActiveGameplayTagQuery(
            EncounterRuntimeRegistry encounters,
            GameEventRuntimeRegistry events,
            Core.IRealTimeClock realTime)
        {
            _encounters = encounters;
            _events = events;
            _realTime = realTime;
        }

        public bool IsActive(GameplayTag tag)
        {
            return tag != null &&
                   (_encounters.IsTagActive(tag) ||
                    _events.IsTagActive(tag, _realTime.Time));
        }
    }

    public sealed class RegisteredOrderExistsEvaluator
        : EncounterConditionEvaluator<RegisteredOrderExistsCondition>
    {
        private readonly OrderRepository _orders;

        public RegisteredOrderExistsEvaluator(OrderRepository orders)
        {
            _orders = orders;
        }

        protected override bool Evaluate(RegisteredOrderExistsCondition condition)
        {
            return _orders.HasRegisteredAvailable();
        }
    }

    public sealed class MinimumBoxesEvaluator
        : EncounterConditionEvaluator<MinimumBoxesCondition>
    {
        private readonly WorldBoxRegistry _boxes;

        public MinimumBoxesEvaluator(WorldBoxRegistry boxes)
        {
            _boxes = boxes;
        }

        protected override bool Evaluate(MinimumBoxesCondition condition)
        {
            _boxes.Cleanup();
            return _boxes.Count >= condition.Minimum;
        }
    }

    public sealed class ReputationBelowEvaluator
        : EncounterConditionEvaluator<ReputationBelowCondition>
    {
        private readonly Progression.IReputationService _reputation;

        public ReputationBelowEvaluator(Progression.IReputationService reputation)
        {
            _reputation = reputation;
        }

        protected override bool Evaluate(ReputationBelowCondition condition)
        {
            return _reputation.Normalized <= condition.Threshold;
        }
    }

    public sealed class EncounterGameTimeReachedEvaluator
        : EncounterConditionEvaluator<GameTimeReachedCondition>
    {
        private readonly ISessionClock _clock;

        public EncounterGameTimeReachedEvaluator(ISessionClock clock)
        {
            _clock = clock;
        }

        protected override bool Evaluate(GameTimeReachedCondition condition)
        {
            return _clock.ElapsedSeconds >= condition.Seconds;
        }
    }

    public sealed class EncounterHasTagEvaluator
        : EncounterConditionEvaluator<HasTagCondition>
    {
        private readonly IActiveGameplayTagQuery _tags;

        public EncounterHasTagEvaluator(IActiveGameplayTagQuery tags)
        {
            _tags = tags;
        }

        protected override bool Evaluate(HasTagCondition condition)
        {
            return condition.Tag != null && _tags.IsActive(condition.Tag);
        }
    }

    public sealed class EncounterNoActiveTagEvaluator
        : EncounterConditionEvaluator<NoActiveTagCondition>
    {
        private readonly IActiveGameplayTagQuery _tags;

        public EncounterNoActiveTagEvaluator(IActiveGameplayTagQuery tags)
        {
            _tags = tags;
        }

        protected override bool Evaluate(NoActiveTagCondition condition)
        {
            return condition.Tag != null && !_tags.IsActive(condition.Tag);
        }
    }

    public sealed class GameEventTimeReachedEvaluator
        : GameEventConditionEvaluator<GameEventTimeReachedCondition>
    {
        private readonly ISessionClock _clock;

        public GameEventTimeReachedEvaluator(ISessionClock clock)
        {
            _clock = clock;
        }

        protected override bool Evaluate(GameEventTimeReachedCondition condition)
        {
            return _clock.ElapsedSeconds >= condition.Seconds;
        }
    }

    public sealed class GameEventHasTagEvaluator
        : GameEventConditionEvaluator<GameEventHasTagCondition>
    {
        private readonly IActiveGameplayTagQuery _tags;

        public GameEventHasTagEvaluator(IActiveGameplayTagQuery tags)
        {
            _tags = tags;
        }

        protected override bool Evaluate(GameEventHasTagCondition condition)
        {
            return condition.Tag != null && _tags.IsActive(condition.Tag);
        }
    }

    public sealed class GameEventNoActiveTagEvaluator
        : GameEventConditionEvaluator<GameEventNoActiveTagCondition>
    {
        private readonly IActiveGameplayTagQuery _tags;

        public GameEventNoActiveTagEvaluator(IActiveGameplayTagQuery tags)
        {
            _tags = tags;
        }

        protected override bool Evaluate(GameEventNoActiveTagCondition condition)
        {
            return condition.Tag != null && !_tags.IsActive(condition.Tag);
        }
    }

    public sealed class DialogueReputationRangeEvaluator
        : DialogueConditionEvaluator<DialogueReputationRangeCondition>
    {
        private readonly Progression.IReputationService _reputation;

        public DialogueReputationRangeEvaluator(Progression.IReputationService reputation)
        {
            _reputation = reputation;
        }

        protected override bool Evaluate(DialogueReputationRangeCondition condition)
        {
            float value = _reputation.Normalized;
            return value >= condition.Min && value <= condition.Max;
        }
    }
}
