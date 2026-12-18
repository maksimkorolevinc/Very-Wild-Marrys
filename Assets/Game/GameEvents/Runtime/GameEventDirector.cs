using System.Collections.Generic;
using Core;

namespace GameEvents
{
    public enum GameEventAvailability
    {
        Available,
        Missing,
        Disabled,
        Active,
        ExclusiveGroup,
        Cooldown,
        Conditions
    }

    /// <summary>
    /// Планировщик data-driven GameEvent'ов.
    ///
    /// Важное отличие от EncounterDirector:
    /// Encounter обычно создаёт Actor'ов, а GameEvent меняет правила/состояние мира
    /// (Slow Time, blackout, скидка, дождь и т.д.).
    ///
    /// Для debug UI Director заранее сохраняет PlannedEvent и точное время следующей
    /// попытки. Поэтому во время Play Mode видно: ЧТО произойдёт и ЧЕРЕЗ СКОЛЬКО.
    /// Перед фактическим запуском conditions проверяются ещё раз: если мир изменился,
    /// Director безопасно перевыберет событие.
    /// </summary>
    public sealed class GameEventDirector : System.IDisposable
    {
        private readonly GameEventCatalog _catalog;
        private readonly GameEventConditionDispatcher _conditions;
        private readonly GameEventEffectDispatcher _effects;
        private readonly GameEventRuntimeRegistry _registry;
        private readonly IRandomSource _random;
        private readonly IRealTimeClock _clock;
        private readonly IGameLogger _logger;

        // Список переиспользуется между selection passes, чтобы не создавать
        // дополнительный garbage каждый scheduler tick.
        private readonly List<GameEventDefinition> _eligible = new();
        private readonly List<GameEventRun> activeRuns = new();
        private float pausedAt;

        private float _minDelay = 45f;
        private float _maxDelay = 90f;
        private float _nextAttemptAtUnscaled;
        private bool _running;
        private bool _paused;
        private bool _automaticEnabled = true;

        public bool IsRunning => _running;
        public void Dispose() => Stop();
        public bool IsPaused => _paused;
        public bool AutomaticEnabled => _automaticEnabled;
        public float NextAttemptAtUnscaled => _nextAttemptAtUnscaled;

        public float SecondsUntilNextAttempt =>
            !_running
                ? 0f
                : System.Math.Max(0f, _nextAttemptAtUnscaled - _clock.Time);

        public GameEventDefinition PlannedEvent { get; private set; }
        public GameEventDefinition LastStartedEvent { get; private set; }

        public GameEventDirector(
            GameEventCatalog catalog,
            GameEventConditionDispatcher conditions,
            GameEventEffectDispatcher effects,
            GameEventRuntimeRegistry registry,
            IRandomSource random,
            IRealTimeClock clock,
            IGameLogger logger)
        {
            _catalog = catalog;
            _conditions = conditions;
            _effects = effects;
            _registry = registry;
            _random = random;
            _clock = clock;
            _logger = logger ?? NullGameLogger.Instance;
        }

        public void ConfigureAttemptDelay(float min, float max)
        {
            _minDelay = System.Math.Max(0.1f, min);
            _maxDelay = System.Math.Max(_minDelay, max);
        }

        public void Start()
        {
            if (_running)
                return;

            // Scheduler timing лежит в content catalog, а не захардкожен в Director.
            // Для текущего тестового Slow Time мы используем 20-30 секунд, позже это
            // можно изменить в одном asset без перекомпиляции кода.
            if (_catalog != null)
                ConfigureAttemptDelay(_catalog.MinAttemptDelay, _catalog.MaxAttemptDelay);

            _running = true;
            _paused = false;
            ScheduleNext();

            _logger.Info("GameEvent", "GameEventDirector started.");
        }

        public void Stop()
        {
            if (!_running)
                return;

            _running = false;
            _paused = false;
            PlannedEvent = null;
            foreach (var run in activeRuns) { run.Dispose(); _registry.MarkEnded(run); }
            activeRuns.Clear();

            _logger.Info("GameEvent", "GameEventDirector stopped.");
        }

        public void Pause()
        {
            if (!_running || _paused)
                return;

            _paused = true;
            pausedAt = _clock.Time;
            foreach (var run in activeRuns) run.SetPaused(true);
            _logger.Info("GameEvent", "GameEventDirector paused.");
        }

        public void Resume()
        {
            if (!_running || !_paused)
                return;

            _paused = false;
            float pauseSeconds = System.Math.Max(0f, _clock.Time - pausedAt);
            _nextAttemptAtUnscaled += pauseSeconds; _registry.ShiftCooldowns(pauseSeconds);
            foreach (var run in activeRuns) run.SetPaused(false);
            _logger.Info("GameEvent", "GameEventDirector resumed.");
        }

        public void Tick()
        {
            if (!_running || _paused) return;
            for (int i = activeRuns.Count - 1; i >= 0; i--)
            {
                var run = activeRuns[i];
                try { run.Tick(_clock.DeltaTime); }
                catch (System.Exception ex) { _logger.Error("GameEvent", "Run failed: " + ex); run.Dispose(); }
                if (run.IsComplete) { run.Dispose(); _registry.MarkEnded(run); activeRuns.RemoveAt(i); }
            }
            if (!_automaticEnabled || _clock.Time < _nextAttemptAtUnscaled) return;

            TryStartOne();
            ScheduleNext();
        }

        /// <summary>
        /// Debug-кнопка вызывает этот метод: событие запускается немедленно,
        /// затем countdown планируется заново, чтобы через секунду не сработал
        /// старый scheduled timestamp.
        /// </summary>
        public bool ForceStartOne()
        {
            bool started = TryStartOne();
            ScheduleNext();
            return started;
        }

        public bool TryStartOne()
        {
            if (_catalog == null || _catalog.Events.Count == 0)
            {
                _logger.Warning("GameEvent", "Cannot start event: GameEventCatalog is empty.");
                return false;
            }

            // Сначала пытаемся использовать то, что UI уже показывал пользователю.
            // Но conditions могли измениться с момента планирования, поэтому обязательно
            // повторно валидируем planned definition прямо перед Execute().
            GameEventDefinition selected = IsEligible(
                    PlannedEvent,
                    _clock.Time)
                ? PlannedEvent
                : SelectWeightedEligible(_clock.Time);

            if (selected == null)
            {
                _logger.Info("GameEvent", "Scheduled attempt skipped: no eligible GameEvent right now.");
                PlannedEvent = null;
                return false;
            }

            return StartDefinition(selected);
        }

        /// <summary>
        /// Debug-only explicit content trigger. This is intentionally separate from
        /// TryStartOne(): automatic gameplay always obeys conditions and cooldowns.
        /// </summary>
        public bool ForceStart(
            GameEventDefinition definition,
            bool ignoreRestrictions = true)
        {
            if (definition == null)
                return false;

            if (!ignoreRestrictions)
            {
                if (!IsEligible(definition, _clock.Time))
                {
                    _logger.Warning(
                        "GameEvent",
                        $"DEBUG FORCE '{definition.DisplayName}' blocked by normal restrictions.");
                    return false;
                }
            }

            bool started = StartDefinition(definition);
            ScheduleNext();

            if (started)
            {
                _logger.Info(
                    "GameEvent",
                    $"DEBUG FORCE '{definition.DisplayName}' | ignoreRestrictions={ignoreRestrictions}.");
            }

            return started;
        }

        public bool IsEligibleNow(GameEventDefinition definition)
        {
            if (definition == null)
                return false;

            return IsEligible(definition, _clock.Time);
        }

        /// <summary>Availability under the automatic scheduling rules.</summary>
        public GameEventAvailability GetAvailability(GameEventDefinition definition, out float cooldown)
        {
            cooldown = 0f;
            if (definition == null || string.IsNullOrWhiteSpace(definition.StableId))
                return GameEventAvailability.Missing;

            if (definition.Weight <= 0f)
                return GameEventAvailability.Disabled;

            float now = _clock.Time;
            if (_registry.IsActive(definition, now))
                return GameEventAvailability.Active;
            if (!_registry.CanAcquireGroup(definition))
                return GameEventAvailability.ExclusiveGroup;

            cooldown = _registry.GetCooldownRemaining(definition, now);
            if (cooldown > 0f)
                return GameEventAvailability.Cooldown;

            return _conditions.AreAllMet(definition.Conditions)
                ? GameEventAvailability.Available
                : GameEventAvailability.Conditions;
        }

        public void SetAutomaticEnabled(bool enabled)
        {
            if (_automaticEnabled == enabled)
                return;

            _automaticEnabled = enabled;

            if (enabled && _running)
                ScheduleNext();

            _logger.Info("GameEvent", $"Automatic scheduling = {enabled}.");
        }

        private bool StartDefinition(GameEventDefinition selected)
        {
            if (selected == null || !_running || _paused || _registry.IsActive(selected, _clock.Time) || !_registry.CanAcquireGroup(selected)) return false;
            if (!GameEventRun.TryStart(selected, _effects, _logger, out var run)) return false;
            activeRuns.Add(run); _registry.MarkStarted(run, _clock.Time);

            LastStartedEvent = selected;
            PlannedEvent = null;

            _logger.Info(
                "GameEvent",
                $"START '{selected.DisplayName}' | duration={selected.ActiveDurationSeconds:0.0}s | " +
                $"effects={selected.Effects.Count} | tags={selected.Tags.Count}");

            return true;
        }

        private void ScheduleNext()
        {
            float delay = _random.Range(_minDelay, _maxDelay);
            _nextAttemptAtUnscaled = _clock.Time + delay;

            // Preview выбираем сейчас, но CanStart проверяем относительно будущего
            // timestamp. Поэтому event, у которого cooldown закончится к моменту запуска,
            // уже может отображаться как planned.
            PlannedEvent = SelectWeightedEligible(_nextAttemptAtUnscaled);

            string plannedName = PlannedEvent != null
                ? PlannedEvent.DisplayName
                : "<no eligible event yet>";

            _logger.Info(
                "GameEvent",
                $"Next attempt in {delay:0.0}s. Planned: {plannedName}.");
        }

        private GameEventDefinition SelectWeightedEligible(float registryTime)
        {
            _eligible.Clear();
            float totalWeight = 0f;

            for (int i = 0; i < _catalog.Events.Count; i++)
            {
                GameEventDefinition definition = _catalog.Events[i];

                if (!IsEligible(definition, registryTime))
                    continue;

                _eligible.Add(definition);
                totalWeight += definition.Weight;
            }

            if (_eligible.Count == 0 || totalWeight <= 0f)
                return null;

            float roll = _random.Range(0f, totalWeight);
            float accumulated = 0f;

            for (int i = 0; i < _eligible.Count; i++)
            {
                accumulated += _eligible[i].Weight;

                if (roll <= accumulated)
                    return _eligible[i];
            }

            // Floating-point safety fallback.
            return _eligible[_eligible.Count - 1];
        }

        private bool IsEligible(
            GameEventDefinition definition,
            float registryTime)
        {
            return definition != null &&
                   definition.Weight > 0f &&
                   _registry.CanStart(definition, registryTime) &&
                   _conditions.AreAllMet(definition.Conditions);
        }
    }
}
