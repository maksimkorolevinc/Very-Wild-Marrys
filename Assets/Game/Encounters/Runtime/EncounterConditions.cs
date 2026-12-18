using System;
using System.Collections.Generic;
using UnityEngine;

namespace Encounters
{
    /// <summary>
    /// Data-only condition configuration. A ScriptableObject condition does not
    /// receive a world snapshot and does not know any runtime service.
    /// </summary>
    public abstract class EncounterCondition : ScriptableObject
    {
    }

    public interface IEncounterConditionEvaluator
    {
        Type ConditionType { get; }
        bool Evaluate(EncounterCondition condition);
    }

    public abstract class EncounterConditionEvaluator<TCondition>
        : IEncounterConditionEvaluator
        where TCondition : EncounterCondition
    {
        public Type ConditionType => typeof(TCondition);

        public bool Evaluate(EncounterCondition condition)
        {
            return condition is TCondition typed && Evaluate(typed);
        }

        protected abstract bool Evaluate(TCondition condition);
    }

    /// <summary>
    /// Orchestrates condition evaluators. This is the only class that knows there
    /// can be many condition kinds; each evaluator still knows exactly one service.
    /// </summary>
    public sealed class EncounterConditionDispatcher
    {
        private readonly Dictionary<Type, IEncounterConditionEvaluator> _evaluators = new();

        public EncounterConditionDispatcher(
            IEnumerable<IEncounterConditionEvaluator> evaluators)
        {
            if (evaluators == null)
                return;

            foreach (IEncounterConditionEvaluator evaluator in evaluators)
            {
                if (evaluator != null)
                    _evaluators[evaluator.ConditionType] = evaluator;
            }
        }

        public bool AreAllMet(IReadOnlyList<EncounterCondition> conditions)
        {
            if (conditions == null)
                return true;

            for (int i = 0; i < conditions.Count; i++)
            {
                EncounterCondition condition = conditions[i];
                if (condition == null)
                    continue;

                if (!_evaluators.TryGetValue(
                        condition.GetType(),
                        out IEncounterConditionEvaluator evaluator) ||
                    !evaluator.Evaluate(condition))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
