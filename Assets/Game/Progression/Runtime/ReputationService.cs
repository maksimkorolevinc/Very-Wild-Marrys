using System;
using Core;

namespace Progression
{
    // Canonical runtime reputation contract.
    public interface IReputationService
    {
        event Action<float> Changed;
        event Action Depleted;

        float Current { get; }
        float Max { get; }
        float Normalized { get; }

        void Add(float delta);
        void Set(float value);
        void Reset();
    }

    /// <summary>
    /// Pure reputation model. В нём нет Update(), Canvas и EventChannel.
    /// Depleted публикуется один раз при переходе через ноль.
    /// </summary>
    public sealed class ReputationService : IReputationService
    {
        public event Action<float> Changed;
        public event Action Depleted;

        private readonly float _start;
        private readonly IGameLogger _logger;
        private bool _depletedRaised;

        public float Current { get; private set; }
        public float Max { get; }
        public float Normalized => Max <= 0f ? 0f : Current / Max;

        public ReputationService(
            float max = 100f,
            float start = 100f,
            IGameLogger logger = null)
        {
            Max = Math.Max(1f, max);
            _start = Math.Clamp(start, 0f, Max);
            Current = _start;
            _logger = logger ?? NullGameLogger.Instance;
        }

        public void Add(float delta) => Set(Current + delta);

        public void Set(float value)
        {
            float next = Math.Clamp(value, 0f, Max);

            if (Math.Abs(next - Current) < 0.0001f)
                return;

            Current = next;
            Changed?.Invoke(Normalized);

            _logger.Info(
                "Reputation",
                $"Reputation={Current:0.0}/{Max:0.0} ({Normalized:P0}).");

            if (Current <= 0f && !_depletedRaised)
            {
                _depletedRaised = true;
                _logger.Warning("Reputation", "Reputation depleted.");
                Depleted?.Invoke();
            }

            if (Current > 0f)
                _depletedRaised = false;
        }

        public void Reset()
        {
            _depletedRaised = false;
            Current = _start;
            Changed?.Invoke(Normalized);
            _logger.Info("Reputation", $"Reputation reset to {Current:0.0}.");
        }
    }

}
