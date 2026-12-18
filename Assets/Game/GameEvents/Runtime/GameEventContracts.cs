using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameEvents
{
    /// <summary>
    /// Data-only condition configuration. Runtime services are owned by a matching
    /// evaluator, so the asset never receives a generic world snapshot.
    /// </summary>
    public abstract class GameEventCondition : ScriptableObject
    {
    }

    public interface IGameEventConditionEvaluator
    {
        Type ConditionType { get; }
        bool Evaluate(GameEventCondition condition);
    }

    public abstract class GameEventConditionEvaluator<TCondition>
        : IGameEventConditionEvaluator
        where TCondition : GameEventCondition
    {
        public Type ConditionType => typeof(TCondition);

        public bool Evaluate(GameEventCondition condition)
        {
            return condition is TCondition typed && Evaluate(typed);
        }

        protected abstract bool Evaluate(TCondition condition);
    }

    public sealed class GameEventConditionDispatcher
    {
        private readonly Dictionary<Type, IGameEventConditionEvaluator> _evaluators = new();

        public GameEventConditionDispatcher(
            IEnumerable<IGameEventConditionEvaluator> evaluators)
        {
            if (evaluators == null)
                return;

            foreach (IGameEventConditionEvaluator evaluator in evaluators)
            {
                if (evaluator != null)
                    _evaluators[evaluator.ConditionType] = evaluator;
            }
        }

        public bool AreAllMet(IReadOnlyList<GameEventCondition> conditions)
        {
            if (conditions == null)
                return true;

            for (int i = 0; i < conditions.Count; i++)
            {
                GameEventCondition condition = conditions[i];
                if (condition == null)
                    continue;

                if (!_evaluators.TryGetValue(
                        condition.GetType(),
                        out IGameEventConditionEvaluator evaluator) ||
                    !evaluator.Evaluate(condition))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Port к глобальному Unity Time.timeScale.
    /// GameEventEffect зависит от интерфейса, поэтому сам SO легко тестировать.
    /// </summary>
    public interface ITimeScaleService
    {
        float CurrentScale { get; }
        bool HasTemporaryOverride { get; }
        float RemainingRealSeconds { get; }

        IGameEventEffectRun Acquire(float scale, float realSeconds);
        void SetPaused(bool paused);
        void Reset();
    }

    /// <summary>
    /// Data-only effect configuration. Execution belongs to a dedicated handler
    /// with only the dependency required by that effect.
    /// </summary>
    public abstract class GameEventEffect : ScriptableObject
    {
    }

    public interface IGameEventEffectHandler
    {
        Type EffectType { get; }
        IGameEventEffectRun Start(GameEventEffect effect, float durationSeconds);
    }

    public abstract class GameEventEffectHandler<TEffect> : IGameEventEffectHandler
        where TEffect : GameEventEffect
    {
        public Type EffectType => typeof(TEffect);

        public IGameEventEffectRun Start(GameEventEffect effect, float durationSeconds)
            => effect is TEffect typed ? Start(typed, durationSeconds) : null;
        protected abstract IGameEventEffectRun Start(TEffect effect, float durationSeconds);
    }

    public sealed class GameEventEffectDispatcher
    {
        private readonly Dictionary<Type, IGameEventEffectHandler> _handlers = new();

        public GameEventEffectDispatcher(IEnumerable<IGameEventEffectHandler> handlers)
        {
            if (handlers == null)
                return;

            foreach (IGameEventEffectHandler handler in handlers)
            {
                if (handler != null)
                    _handlers[handler.EffectType] = handler;
            }
        }

        public bool TryStart(GameEventEffect effect, float durationSeconds, out IGameEventEffectRun run)
        {
            run = null;
            if (effect == null ||
                !_handlers.TryGetValue(effect.GetType(), out IGameEventEffectHandler handler))
            {
                return false;
            }

            run = handler.Start(effect, durationSeconds);
            return run != null;
        }
    }

    /// <summary>Complete starts the outro; Dispose cancels this effect immediately.</summary>
    public interface IGameEventEffectRun : IDisposable
    {
        bool IsComplete { get; }
        void Tick(float realDeltaTime);
        void SetPaused(bool paused);
        void Complete();
    }
}
