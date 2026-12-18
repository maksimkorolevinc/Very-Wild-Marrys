using System;
using System.Collections.Generic;
using Core;

namespace Encounters
{
    /// <summary>
    /// Главный orchestration-класс системы Encounter.
    ///
    /// Он НЕ знает:
    /// - как устроен конкретный клиент;
    /// - как работает NavMesh;
    /// - как Instantiate создаёт prefab;
    /// - что делает вор после спавна.
    ///
    /// Он знает только когда попробовать стартовать ситуацию,
    /// какие definitions сейчас разрешены и какой spawner вызвать.
    /// </summary>
    public sealed class EncounterDirector
    {
        private readonly EncounterCatalog _catalog;
        private readonly EncounterConditionDispatcher _conditions;
        private readonly IEncounterSelector _selector;
        private readonly EncounterRuntimeRegistry _registry;
        private readonly IEncounterSpawner _spawner;
        private readonly IRandomSource _random;
        private readonly ISimulationClock _clock;
        private readonly IGameLogger _logger;

        // List переиспользуется между попытками, чтобы не создавать мусор в GC
        // каждый раз, когда Director проверяет доступные Encounter'ы.
        private readonly List<EncounterDefinition> _eligible = new();

        private float _minDelay = 5f;
        private float _maxDelay = 10f;
        private float _nextAttemptAt;

        private bool _running;
        private bool _paused;
        private bool _automaticEnabled = true;

        public bool IsRunning => _running;
        public bool IsPaused => _paused;
        public bool AutomaticEnabled => _automaticEnabled;
        public float NextAttemptAt => _nextAttemptAt;
        public float SecondsUntilNextAttempt =>
            !_running ? 0f : Math.Max(0f, _nextAttemptAt - _clock.Time);
        public EncounterDefinition LastStartedEncounter { get; private set; }

        public EncounterDirector(
            EncounterCatalog catalog,
            EncounterConditionDispatcher conditions,
            IEncounterSelector selector,
            EncounterRuntimeRegistry registry,
            IEncounterSpawner spawner,
            IRandomSource random,
            ISimulationClock clock,
            IGameLogger logger)
        {
            _catalog = catalog;
            _conditions = conditions;
            _selector = selector;
            _registry = registry;
            _spawner = spawner;
            _random = random;
            _clock = clock;
            _logger = logger ?? NullGameLogger.Instance;
        }

        public void ConfigureAttemptDelay(float minDelay, float maxDelay)
        {
            _minDelay = Math.Max(0.1f, minDelay);
            _maxDelay = Math.Max(_minDelay, maxDelay);
        }

        public void Start()
        {
            if (_running)
                return;

            _running = true;
            _paused = false;
            ScheduleNextAttempt();

            _logger.Info("Encounter", "EncounterDirector started.");
        }

        public void Stop()
        {
            _running = false;
            _paused = false;

            _logger.Info("Encounter", "EncounterDirector stopped.");
        }

        public void Pause()
        {
            if (_running)
            {
                _paused = true;
                _logger.Info("Encounter", "EncounterDirector paused.");
            }
        }

        public void Resume()
        {
            if (_running)
            {
                _paused = false;
                _logger.Info("Encounter", "EncounterDirector resumed.");
            }
        }

        /// <summary>
        /// Вызывается VContainer EntryPoint каждый frame.
        /// Пока MainEncounterCatalog пуст, метод ничего не заспавнит,
        /// поэтому фазу 4 можно безопасно запускать рядом с CustomerManager.
        /// </summary>
        public void Tick()
        {
            if (!_running || _paused || !_automaticEnabled || _clock.Time < _nextAttemptAt)
                return;

            TryStartOne();
            ScheduleNextAttempt();
        }

        /// <summary>
        /// Публичный метод полезен для будущих DebugCommands и GameEvents:
        /// можно попросить систему немедленно сделать одну попытку.
        /// </summary>
        public bool TryStartOne()
        {
            if (_catalog == null || _catalog.Encounters.Count == 0)
            {
                _logger.Warning("Encounter", "Cannot start encounter: catalog is empty.");
                return false;
            }

            _eligible.Clear();

            foreach (EncounterDefinition definition in _catalog.Encounters)
            {
                if (definition == null)
                    continue;

                if (!_registry.CanStart(definition, _clock.Time))
                    continue;

                if (!_conditions.AreAllMet(definition.Conditions))
                    continue;

                _eligible.Add(definition);
            }

            EncounterDefinition selected = _selector.Select(_eligible);

            if (selected == null)
            {
                _logger.Info("Encounter", "Attempt skipped: no eligible Encounter right now.");
                return false;
            }

            return StartDefinition(selected);
        }

        /// <summary>
        /// Debug dashboard entry point for testing one exact Encounter asset.
        /// By default it ignores eligibility/cooldown/maxConcurrent because a tester
        /// explicitly asked for THIS content. The normal automatic scheduler never
        /// calls this overload.
        /// </summary>
        public bool ForceStart(
            EncounterDefinition definition,
            bool ignoreRestrictions = true)
        {
            if (definition == null)
                return false;

            if (!ignoreRestrictions)
            {
                if (!_registry.CanStart(definition, _clock.Time) ||
                    !_conditions.AreAllMet(definition.Conditions))
                {
                    _logger.Warning(
                        "Encounter",
                        $"DEBUG FORCE '{definition.DisplayName}' blocked by normal restrictions.");
                    return false;
                }
            }

            bool started = StartDefinition(definition);

            if (started)
            {
                _logger.Info(
                    "Encounter",
                    $"DEBUG FORCE '{definition.DisplayName}' | ignoreRestrictions={ignoreRestrictions}.");
            }

            return started;
        }

        public bool IsEligibleNow(EncounterDefinition definition)
        {
            if (definition == null)
                return false;

            return _registry.CanStart(definition, _clock.Time) &&
                   _conditions.AreAllMet(definition.Conditions);
        }

        /// <summary>
        /// Turns only RANDOM/AUTOMATIC encounter scheduling on or off. Existing
        /// encounters continue their own Actor lifecycles, and ForceStart remains usable.
        /// </summary>
        public void SetAutomaticEnabled(bool enabled)
        {
            if (_automaticEnabled == enabled)
                return;

            _automaticEnabled = enabled;

            if (enabled && _running)
                ScheduleNextAttempt();

            _logger.Info("Encounter", $"Automatic scheduling = {enabled}.");
        }

        private bool StartDefinition(EncounterDefinition selected)
        {
            IEncounterInstance instance = _spawner.Spawn(selected);

            if (instance == null)
            {
                _logger.Error("Encounter", $"Spawner returned null for '{selected.DisplayName}'.");
                return false;
            }

            _registry.MarkStarted(selected, _clock.Time);
            LastStartedEncounter = selected;

            _logger.Info(
                "Encounter",
                $"START '{selected.DisplayName}' | actors={selected.Actors.Count} | tags={selected.Tags.Count}");

            // Локальная функция запоминает selected и instance именно этой попытки.
            // Когда encounter завершится, мы снимаем counters/tags и освобождаем подписки.
            void OnCompleted()
            {
                instance.Completed -= OnCompleted;
                _registry.MarkEnded(selected);
                instance.Dispose();

                _logger.Info("Encounter", $"END '{selected.DisplayName}'.");
            }

            instance.Completed += OnCompleted;
            return true;
        }

        private void ScheduleNextAttempt()
        {
            float delay = _random.Range(_minDelay, _maxDelay);
            _nextAttemptAt = _clock.Time + delay;

            _logger.Info("Encounter", $"Next encounter attempt in {delay:0.0}s.");
        }
    }
}
