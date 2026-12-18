using System;
using Core;
using VContainer.Unity;

namespace GameFlow
{
    /// <summary>
    /// Time that belongs to the current gameplay run. It starts at zero for every
    /// new session and excludes explicit pause time.
    /// </summary>
    public interface ISessionClock
    {
        float ElapsedSeconds { get; }
    }

    /// <summary>
    /// Runtime timer сессии без TMP/Canvas.
    /// UI подписывается на Changed отдельно.
    /// </summary>
    public sealed class GameTimerService : IGameSessionFeature, ISessionClock
    {
        public event Action<float> Changed;

        private readonly ISimulationClock _clock;

        private bool _running;
        private bool _paused;
        private float _sessionStart;
        private float _pausedAt;
        private float _totalPaused;

        public float CurrentTime { get; private set; }
        public float ElapsedSeconds => CurrentTime;

        public GameTimerService(ISimulationClock clock)
        {
            _clock = clock;
        }

        public void StartSession()
        {
            CurrentTime = 0f;
            _totalPaused = 0f;
            _sessionStart = _clock.Time;
            _running = true;
            _paused = false;
            Changed?.Invoke(CurrentTime);
        }

        public void PauseSession()
        {
            if (!_running || _paused)
                return;

            _paused = true;
            _pausedAt = _clock.Time;
        }

        public void ResumeSession()
        {
            if (!_running || !_paused)
                return;

            _totalPaused += _clock.Time - _pausedAt;
            _paused = false;
        }

        public void StopSession()
        {
            _running = false;
            _paused = false;
        }

        public void Tick()
        {
            if (!_running || _paused)
                return;

            CurrentTime =
                _clock.Time - _sessionStart - _totalPaused;

            Changed?.Invoke(CurrentTime);
        }
    }

    /// <summary>
    /// VContainer вызывает ITickable вместо MonoBehaviour.Update на service.
    /// </summary>
    public sealed class GameTimerEntryPoint : ITickable
    {
        private readonly GameTimerService _timer;

        public GameTimerEntryPoint(GameTimerService timer)
        {
            _timer = timer;
        }

        public void Tick() => _timer.Tick();
    }
}
