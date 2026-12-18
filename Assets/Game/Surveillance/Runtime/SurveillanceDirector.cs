using Core;

namespace Surveillance
{
    /// <summary>
    /// Выбирает активную admin camera и передаёт observation в rules.
    /// </summary>
    public sealed class SurveillanceDirector
    {
        private readonly SurveillanceRegistry _registry;
        private readonly SurveillanceRules _rules;
        private readonly IPlayerConductReader _player;
        private readonly ISurveillanceFeedback _feedback;
        private readonly ISurveillancePenaltySink _penalties;
        private readonly IRandomSource _random;
        private readonly ISimulationClock _clock;

        private ISurveillanceCamera _current;

        private float _minActiveSeconds = 10f;
        private float _maxActiveSeconds = 30f;
        private float _minIdleSeconds = 5f;
        private float _maxIdleSeconds = 10f;

        private float _nextSwitchAt;
        private bool _running;
        private bool _paused;
        private bool _cameraActive;

        public SurveillanceDirector(
            SurveillanceRegistry registry,
            SurveillanceRules rules,
            IPlayerConductReader player,
            ISurveillanceFeedback feedback,
            ISurveillancePenaltySink penalties,
            IRandomSource random,
            ISimulationClock clock,
            SurveillanceSettings settings)
        {
            _registry = registry;
            _rules = rules;
            _player = player;
            _feedback = feedback;
            _penalties = penalties;
            _random = random;
            _clock = clock;

            if (settings != null)
            {
                Configure(
                    settings.MinActiveSeconds,
                    settings.MaxActiveSeconds,
                    settings.MinIdleSeconds,
                    settings.MaxIdleSeconds);
            }
        }

        public void Configure(
            float minActiveSeconds,
            float maxActiveSeconds,
            float minIdleSeconds,
            float maxIdleSeconds)
        {
            _minActiveSeconds = System.Math.Max(0.1f, minActiveSeconds);
            _maxActiveSeconds = System.Math.Max(_minActiveSeconds, maxActiveSeconds);
            _minIdleSeconds = System.Math.Max(0.1f, minIdleSeconds);
            _maxIdleSeconds = System.Math.Max(_minIdleSeconds, maxIdleSeconds);
        }

        public void Start()
        {
            _running = true;
            _paused = false;
            _cameraActive = false;
            ScheduleIdle();
        }

        public void Stop()
        {
            _running = false;
            _paused = false;
            _current?.LightOff();
            _current = null;
            _cameraActive = false;
            _feedback.SetViolation(false, null, _player?.PlayerTransform);
        }

        public void Pause()
        {
            _paused = true;
            _feedback.SetViolation(false, _current?.Transform, _player?.PlayerTransform);
        }

        public void Resume() => _paused = false;

        public void Tick()
        {
            if (!_running || _paused)
                return;

            if (_clock.Time >= _nextSwitchAt)
            {
                if (_cameraActive)
                    DeactivateCurrent();
                else
                    ActivateRandom();
            }

            bool observed =
                _cameraActive &&
                _current != null &&
                _current.PlayerInsideZone;

            SurveillanceEvaluation evaluation = _rules.Evaluate(
                observed,
                _player,
                _clock.DeltaTime);

            if (evaluation.ReputationDelta != 0f)
                _penalties?.ApplyReputationDelta(evaluation.ReputationDelta);

            _feedback.SetViolation(
                evaluation.IsViolation,
                _current?.Transform,
                _player?.PlayerTransform);
        }

        private void ActivateRandom()
        {
            if (_registry.Cameras.Count == 0)
            {
                ScheduleIdle();
                return;
            }

            int index = _random.Range(0, _registry.Cameras.Count);
            _current = _registry.Cameras[index];
            _current.LightOn();
            _cameraActive = true;

            _nextSwitchAt =
                _clock.Time +
                _random.Range(_minActiveSeconds, _maxActiveSeconds);
        }

        private void DeactivateCurrent()
        {
            _current?.LightOff();
            _current = null;
            _cameraActive = false;
            _feedback.SetViolation(false, null, _player?.PlayerTransform);
            ScheduleIdle();
        }

        private void ScheduleIdle()
        {
            _nextSwitchAt =
                _clock.Time +
                _random.Range(_minIdleSeconds, _maxIdleSeconds);
        }
    }
}
