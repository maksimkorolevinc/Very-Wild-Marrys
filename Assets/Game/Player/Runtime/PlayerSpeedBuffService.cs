using System;
using Core;
using GameFlow;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

namespace Infrastructure.Unity.Player
{
    /// <summary>
    /// Session-scoped owner of the player's temporary Energy Drink speed boost (default 5 minutes).
    /// Applies an owner-keyed multiplier to ISpeedModifierSink, drives an isolated URP post-processing
    /// Volume (never mutating Global Volume), pauses cleanly with the session, and resets on Stop.
    /// </summary>
    public sealed class PlayerSpeedBuffService : MonoBehaviour, IGameSessionFeature, ISessionResettable
    {
        [Header("Post-Processing (Isolated Volume)")]
        [SerializeField] private Volume speedBoostVolume;
        [SerializeField, Min(0.1f)] private float blendSpeed = 4.5f;
        [SerializeField, Range(0f, 1f)] private float maxVolumeWeight = 0.85f;

        private ISpeedModifierSink speedSink;
        private float totalDuration = 300f;
        private float remainingSeconds;
        private float activeMultiplier = 1f;
        private bool running;
        private bool paused;

        public bool IsActive => remainingSeconds > 0f;
        public float RemainingSeconds => remainingSeconds;
        public float TotalDuration => totalDuration;
        public float ActiveMultiplier => IsActive ? activeMultiplier : 1f;
        public float NormalizedRemaining => totalDuration > 0f ? Mathf.Clamp01(remainingSeconds / totalDuration) : 0f;
        public float CurrentVolumeWeight => speedBoostVolume != null ? speedBoostVolume.weight : 0f;

        public event Action Changed;

        [Inject]
        public void Construct(ISpeedModifierSink sink)
        {
            speedSink = sink;
            SyncSpeedModifier();
        }

        private void Awake()
        {
            if (speedBoostVolume != null)
            {
                speedBoostVolume.weight = 0f;
                speedBoostVolume.enabled = true;
            }
        }

        public void ApplyBoost(float durationSeconds = 300f, float speedMultiplier = 1.48f)
        {
            float clampedDuration = Mathf.Max(1f, durationSeconds);
            float clampedMultiplier = Mathf.Max(1.01f, speedMultiplier);

            totalDuration = Mathf.Max(clampedDuration, remainingSeconds);
            remainingSeconds = Mathf.Max(remainingSeconds, clampedDuration);
            activeMultiplier = Mathf.Max(activeMultiplier, clampedMultiplier);

            SyncSpeedModifier();
            Changed?.Invoke();
        }

        public void ClearBoost()
        {
            bool wasActive = remainingSeconds > 0f || activeMultiplier > 1f;
            remainingSeconds = 0f;
            activeMultiplier = 1f;
            speedSink?.RemoveSpeedMultiplier(this);
            if (speedBoostVolume != null)
                speedBoostVolume.weight = 0f;
            if (wasActive)
                Changed?.Invoke();
        }

        private void Update()
        {
            if (running && !paused && remainingSeconds > 0f)
            {
                remainingSeconds = Mathf.Max(0f, remainingSeconds - Time.deltaTime);
                if (remainingSeconds <= 0f)
                {
                    activeMultiplier = 1f;
                    speedSink?.RemoveSpeedMultiplier(this);
                    Changed?.Invoke();
                }
            }

            if (speedBoostVolume != null)
            {
                float targetWeight = running && IsActive ? maxVolumeWeight : 0f;
                if (!Mathf.Approximately(speedBoostVolume.weight, targetWeight))
                {
                    speedBoostVolume.weight = Mathf.MoveTowards(
                        speedBoostVolume.weight,
                        targetWeight,
                        blendSpeed * Time.unscaledDeltaTime);
                }
            }
        }

        private void SyncSpeedModifier()
        {
            if (speedSink == null) return;
            if (IsActive && activeMultiplier > 1f)
                speedSink.SetSpeedMultiplier(this, activeMultiplier);
            else
                speedSink.RemoveSpeedMultiplier(this);
        }

        public void StartSession()
        {
            running = true;
            paused = false;
            ClearBoost();
        }

        public void PauseSession() => paused = true;
        public void ResumeSession() => paused = false;

        public void StopSession()
        {
            running = false;
            paused = false;
            ClearBoost();
        }

        public void ResetSessionState() => ClearBoost();

        private void OnDestroy()
        {
            speedSink?.RemoveSpeedMultiplier(this);
        }
    }
}
