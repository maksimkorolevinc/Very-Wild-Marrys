using System.Collections.Generic;
using System.Linq;
using Core;
using GameEvents;
using UnityEngine;
namespace Infrastructure.Unity
{
    /// <summary>Owns Unity time scale; an event releases only its own lease.</summary>
    public sealed class UnityTimeScaleService : ITimeScaleService
    {
        private readonly List<ScaleRun> leases = new();
        private readonly float baseFixedDelta;
        private bool paused;
        public float CurrentScale => Time.timeScale;
        public bool HasTemporaryOverride => leases.Count > 0;
        public float RemainingRealSeconds => leases.Count == 0 ? 0f : leases.Max(l=>l.Remaining);
        public UnityTimeScaleService(IGameLogger logger) => baseFixedDelta = Time.fixedDeltaTime;
        public IGameEventEffectRun Acquire(float scale,float realSeconds)
        {
            var lease = new ScaleRun(this,Mathf.Clamp(scale,0.05f,1f),Mathf.Max(0f,realSeconds));
            leases.Add(lease); Apply(); return lease;
        }
        public void SetPaused(bool value) { paused=value; Apply(); }
        public void Reset() { foreach(var lease in leases.ToArray()) lease.Dispose(); Apply(); }
        private void Apply()
        {
            float scale = paused ? 0f : leases.Count == 0 ? 1f : leases.Min(l=>l.Scale);
            Time.timeScale = scale; Time.fixedDeltaTime = baseFixedDelta * (scale > 0f ? scale : 1f);
        }
        private sealed class ScaleRun : IGameEventEffectRun
        {
            private UnityTimeScaleService owner;
            private bool paused;
            public readonly float Scale;
            public float Remaining { get; private set; }
            public bool IsComplete => owner == null;
            public ScaleRun(UnityTimeScaleService owner,float scale,float duration) { this.owner=owner; Scale=scale; Remaining=duration; }
            public void Tick(float deltaTime) { if(owner == null || paused) return; Remaining=Mathf.Max(0f,Remaining-deltaTime); if(Remaining<=0f) Dispose(); }
            public void SetPaused(bool value) => paused=value;
            public void Complete() => Dispose();
            public void Dispose() { if(owner == null)return; var previous=owner; owner=null; previous.leases.Remove(this); previous.Apply(); }
        }
    }
}
