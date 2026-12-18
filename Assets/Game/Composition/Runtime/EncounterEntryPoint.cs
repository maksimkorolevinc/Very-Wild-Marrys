using Encounters;
using GameFlow;
using VContainer.Unity;

namespace Composition
{
    /// <summary>
    /// Lifecycle adapter GameSession -> EncounterDirector.
    /// GameSessionController решает КОГДА система активна, а EncounterDirector
    /// по-прежнему владеет только encounter scheduling.
    /// </summary>
    public sealed class EncounterSessionFeature : IGameSessionFeature
    {
        private readonly EncounterDirector _director;

        public EncounterSessionFeature(EncounterDirector director)
        {
            _director = director;
        }

        public void StartSession() => _director.Start();
        public void PauseSession() => _director.Pause();
        public void ResumeSession() => _director.Resume();
        public void StopSession() => _director.Stop();
    }

    /// <summary>
    /// VContainer frame adapter. Lifecycle больше НЕ читается из GameManager:
    /// director просто получает Tick(), а собственные running/paused flags
    /// гарантируют, что вне активной сессии ничего не произойдёт.
    /// </summary>
    public sealed class EncounterEntryPoint : ITickable
    {
        private readonly EncounterDirector _director;

        public EncounterEntryPoint(EncounterDirector director)
        {
            _director = director;
        }

        public void Tick() => _director.Tick();
    }

}
