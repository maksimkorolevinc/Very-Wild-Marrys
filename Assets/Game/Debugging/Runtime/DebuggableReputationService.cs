using System;
using Core;
using Progression;

namespace Debugging
{
    public interface IReputationDebugControl
    {
        bool Frozen { get; }
        void SetFrozen(bool frozen);
        void DebugSet(float value);
    }

    /// <summary>
    /// Debug-only decorator. Production code still depends only on
    /// Progression.IReputationService; freeze/set controls are visible only to the
    /// migration debug UI.
    /// </summary>
    public sealed class DebuggableReputationService
        : Progression.IReputationService, IReputationDebugControl, ISessionResettable
    {
        private readonly ReputationService _inner;

        public bool Frozen { get; private set; }

        public event Action<float> Changed
        {
            add => _inner.Changed += value;
            remove => _inner.Changed -= value;
        }

        public event Action Depleted
        {
            add => _inner.Depleted += value;
            remove => _inner.Depleted -= value;
        }

        public float Current => _inner.Current;
        public float Max => _inner.Max;
        public float Normalized => _inner.Normalized;

        public DebuggableReputationService(ReputationService inner)
        {
            _inner = inner;
        }

        public void Add(float delta)
        {
            if (!Frozen)
                _inner.Add(delta);
        }

        public void Set(float value)
        {
            if (!Frozen)
                _inner.Set(value);
        }

        public void Reset()
        {
            Frozen = false;
            _inner.Reset();
        }

        public void SetFrozen(bool frozen) => Frozen = frozen;

        public void DebugSet(float value) => _inner.Set(value);

        public void ResetSessionState() => Reset();
    }
}
