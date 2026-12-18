using GameFlow;
using VContainer.Unity;

namespace Surveillance
{
    public sealed class SurveillanceSessionFeature : IGameSessionFeature
    {
        private readonly SurveillanceDirector _director;

        public SurveillanceSessionFeature(SurveillanceDirector director)
        {
            _director = director;
        }

        public void StartSession() => _director.Start();
        public void PauseSession() => _director.Pause();
        public void ResumeSession() => _director.Resume();
        public void StopSession() => _director.Stop();
    }

    public sealed class SurveillanceTickEntryPoint : ITickable
    {
        private readonly SurveillanceDirector _director;

        public SurveillanceTickEntryPoint(SurveillanceDirector director)
        {
            _director = director;
        }

        public void Tick() => _director.Tick();
    }
}
