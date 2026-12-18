using System;
using System.Collections.Generic;
using Core;

namespace DialogueSystem
{
    /// <summary>
    /// Application-service, который решает МОЖНО ЛИ начать конкретный диалог.
    ///
    /// Он отвечает за chance, oncePerRun, cooldown и conditions.
    /// Он НЕ печатает текст и НЕ читает input — это другие ответственности.
    /// </summary>
    public sealed class DialogueDirector : ISessionResettable
    {
        private readonly IRandomSource _random;
        private readonly ISimulationClock _clock;
        private readonly IDialoguePlayback _playback;
        private readonly DialogueConditionDispatcher _conditions;

        private readonly HashSet<string> _consumed = new();
        private readonly Dictionary<string, float> _lastPlayedAt = new();
        public bool IsBusy => _playback.IsBusy;

        public DialogueDirector(
            IRandomSource random,
            ISimulationClock clock,
            IDialoguePlayback playback,
            DialogueConditionDispatcher conditions)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _playback = playback ?? throw new ArgumentNullException(nameof(playback));
            _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
        }

        public bool TryTrigger(DialogueTriggerDefinition trigger, IReadOnlyList<IDialogueAction> actions = null)
        {
            if (trigger == null || trigger.Dialogue == null)
                return false;

            // Пока один диалог отображается, второй не может поверх него захватить UI.
            if (_playback.IsBusy)
                return false;

            if (trigger.OncePerRun && _consumed.Contains(trigger.StableId))
                return false;

            if (_lastPlayedAt.TryGetValue(trigger.StableId, out float lastPlayed) &&
                _clock.Time - lastPlayed < trigger.CooldownSeconds)
            {
                return false;
            }

            if (!_conditions.AreAllMet(trigger.Conditions))
                return false;

            // Value01() инъецирован через интерфейс, поэтому в тесте можно дать
            // deterministic random: например всегда 0.2 или всегда 0.8.
            if (_random.Value01() > trigger.Chance)
                return false;

            _playback.Play(trigger.Dialogue, actions);
            _lastPlayedAt[trigger.StableId] = _clock.Time;

            if (trigger.OncePerRun)
                _consumed.Add(trigger.StableId);

            return true;
        }

        public void ResetSessionState()
        {
            _consumed.Clear();
            _lastPlayedAt.Clear();
        }
    }
}
