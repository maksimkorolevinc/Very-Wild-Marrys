using GameFlow;
using VContainer.Unity;

namespace Delivery
{
    /// <summary>
    /// Adapter lifecycle GameSession -> DeliveryScheduler.
    /// </summary>
    public sealed class DeliverySessionFeature : IGameSessionFeature
    {
        private readonly DeliveryScheduler _scheduler;

        public DeliverySessionFeature(DeliveryScheduler scheduler)
        {
            _scheduler = scheduler;
        }

        public void StartSession() => _scheduler.Start();
        public void PauseSession() => _scheduler.Pause();
        public void ResumeSession() => _scheduler.Resume();
        public void StopSession() => _scheduler.Stop();
    }

    public sealed class DeliveryTickEntryPoint : ITickable
    {
        private readonly DeliveryScheduler _scheduler;

        public DeliveryTickEntryPoint(DeliveryScheduler scheduler)
        {
            _scheduler = scheduler;
        }

        public void Tick() => _scheduler.Tick();
    }
}
