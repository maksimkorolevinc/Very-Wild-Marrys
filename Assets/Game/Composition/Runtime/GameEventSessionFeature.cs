using GameFlow;
using VContainer.Unity;

namespace GameEvents
{
    public sealed class GameEventSessionFeature : IGameSessionFeature
    {
        private readonly GameEventDirector _director;
        private readonly ITimeScaleService _timeScale;

        public GameEventSessionFeature(
            GameEventDirector director,
            ITimeScaleService timeScale)
        {
            _director = director;
            _timeScale = timeScale;
        }

        public void StartSession() { _timeScale.SetPaused(false); _timeScale.Reset(); _director.Start(); }
        public void PauseSession() { _director.Pause(); _timeScale.SetPaused(true); }
        public void ResumeSession() { _timeScale.SetPaused(false); _director.Resume(); }

        public void StopSession()
        {
            _director.Stop();
            _timeScale.SetPaused(false);
            _timeScale.Reset();
        }
    }

    public sealed class GameEventTickEntryPoint : ITickable
    {
        private readonly GameEventDirector _director;

        public GameEventTickEntryPoint(
            GameEventDirector director)
        {
            _director = director;
        }

        public void Tick()
        {
            _director.Tick();
        }
    }
}
