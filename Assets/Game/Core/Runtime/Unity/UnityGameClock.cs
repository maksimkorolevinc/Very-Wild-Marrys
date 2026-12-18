using Core;

namespace Infrastructure.Unity
{
    /// <summary>
    /// Production clock adapter. One object can implement both time sources, while
    /// each consumer receives only the narrow interface it actually needs.
    /// </summary>
    public sealed class UnityGameClock : ISimulationClock, IRealTimeClock
    {
        public float Time => UnityEngine.Time.time;
        public float DeltaTime => UnityEngine.Time.deltaTime;
        public float UnscaledTime => UnityEngine.Time.unscaledTime;
        public float UnscaledDeltaTime => UnityEngine.Time.unscaledDeltaTime;

        float IRealTimeClock.Time => UnityEngine.Time.unscaledTime;
        float IRealTimeClock.DeltaTime => UnityEngine.Time.unscaledDeltaTime;
    }
}
