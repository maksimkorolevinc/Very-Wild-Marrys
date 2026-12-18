using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    /// <summary>
    /// Data-only dialogue condition. Runtime knowledge lives in a matching
    /// evaluator, never in a generic context object.
    /// </summary>
    public abstract class DialogueCondition : ScriptableObject
    {
    }

    public interface IDialogueConditionEvaluator
    {
        Type ConditionType { get; }
        bool Evaluate(DialogueCondition condition);
    }

    public abstract class DialogueConditionEvaluator<TCondition>
        : IDialogueConditionEvaluator
        where TCondition : DialogueCondition
    {
        public Type ConditionType => typeof(TCondition);

        public bool Evaluate(DialogueCondition condition)
        {
            return condition is TCondition typed && Evaluate(typed);
        }

        protected abstract bool Evaluate(TCondition condition);
    }

    public sealed class DialogueConditionDispatcher
    {
        private readonly Dictionary<Type, IDialogueConditionEvaluator> _evaluators = new();

        public DialogueConditionDispatcher(
            IEnumerable<IDialogueConditionEvaluator> evaluators)
        {
            if (evaluators == null)
                return;

            foreach (IDialogueConditionEvaluator evaluator in evaluators)
            {
                if (evaluator != null)
                    _evaluators[evaluator.ConditionType] = evaluator;
            }
        }

        public bool AreAllMet(IReadOnlyList<DialogueCondition> conditions)
        {
            if (conditions == null)
                return true;

            for (int i = 0; i < conditions.Count; i++)
            {
                DialogueCondition condition = conditions[i];
                if (condition == null)
                    continue;

                if (!_evaluators.TryGetValue(
                        condition.GetType(),
                        out IDialogueConditionEvaluator evaluator) ||
                    !evaluator.Evaluate(condition))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Описывает НЕ сам текст, а правило "когда и с какой вероятностью его показать".
    ///
    /// Благодаря этому один и тот же Actor может иметь optional dialogue без
    /// отдельного TalkativeCustomer : DefaultCustomer класса.
    /// </summary>
    [CreateAssetMenu(
        fileName = "DialogueTrigger",
        menuName = "Very Wild Marry's/Dialogue/Dialogue Trigger")]
    public sealed class DialogueTriggerDefinition : ScriptableObject
    {
        [SerializeField] private string stableId;
        [SerializeField] private GameplayCue cue;
        [SerializeField] private DialogueDefinition dialogue;

        [Header("Probability")]
        [Tooltip("0 = никогда, 1 = всегда, 0.35 = 35%.")]
        [SerializeField, Range(0f, 1f)] private float chance = 1f;

        [Header("Lifetime")]
        [Tooltip("Если включено, trigger может успешно сработать только один раз за запуск сцены.")]
        [SerializeField] private bool oncePerRun;

        [Tooltip("Глобальный cooldown именно этого trigger между успешными запусками.")]
        [SerializeField, Min(0f)] private float cooldownSeconds;

        [Header("Conditions")]
        [SerializeField] private DialogueCondition[] conditions =
            Array.Empty<DialogueCondition>();

        public string StableId => stableId;
        public GameplayCue Cue => cue;
        public DialogueDefinition Dialogue => dialogue;
        public float Chance => chance;
        public bool OncePerRun => oncePerRun;
        public float CooldownSeconds => cooldownSeconds;
        public IReadOnlyList<DialogueCondition> Conditions => conditions;

#if UNITY_EDITOR
        public void EditorConfigure(
            string id,
            GameplayCue triggerMoment,
            DialogueDefinition definition,
            float triggerChance,
            bool triggerOncePerRun,
            float triggerCooldownSeconds)
        {
            stableId = id;
            cue = triggerMoment;
            dialogue = definition;
            chance = Mathf.Clamp01(triggerChance);
            oncePerRun = triggerOncePerRun;
            cooldownSeconds = Mathf.Max(0f, triggerCooldownSeconds);
            conditions = Array.Empty<DialogueCondition>();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(stableId))
                stableId = Guid.NewGuid().ToString("N");
        }
#endif
    }

    /// <summary>
    /// Порт к отображению диалога.
    /// Director не знает, Canvas это, консоль или fake для unit-test.
    /// </summary>
    public interface IDialoguePlayback
    {
        bool IsBusy { get; }
        void Play(DialogueDefinition dialogue, IReadOnlyList<IDialogueAction> actions = null);
    }
}
