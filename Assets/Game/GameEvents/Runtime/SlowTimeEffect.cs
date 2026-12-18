using UnityEngine;

namespace GameEvents
{
    /// <summary>
    /// Тестовый игровой event-effect: замедляет simulation на N РЕАЛЬНЫХ секунд.
    /// </summary>
    [CreateAssetMenu(
        fileName = "SlowTimeEffect",
        menuName = "Very Wild Marry's/Game Events/Effects/Slow Time")]
    public sealed class SlowTimeEffect : GameEventEffect
    {
        [SerializeField, Range(0.05f, 1f)] private float timeScale = 0.5f;
        public float TimeScale => timeScale;

#if UNITY_EDITOR
        public void EditorConfigure(float scale)
        {
            timeScale = Mathf.Clamp(scale, 0.05f, 1f);
        }
#endif
    }

    public sealed class SlowTimeEffectHandler
        : GameEventEffectHandler<SlowTimeEffect>
    {
        private readonly ITimeScaleService _timeScale;

        public SlowTimeEffectHandler(ITimeScaleService timeScale)
        {
            _timeScale = timeScale;
        }

        protected override IGameEventEffectRun Start(SlowTimeEffect effect, float durationSeconds) => _timeScale.Acquire(effect.TimeScale, durationSeconds);
    }
}
