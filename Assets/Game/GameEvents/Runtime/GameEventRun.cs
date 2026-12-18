using System;
using System.Collections.Generic;
using Core;

namespace GameEvents
{
    /// <summary>Owns accepted effects, active duration, outro and rollback.</summary>
    public sealed class GameEventRun : IDisposable
    {
        private readonly List<IGameEventEffectRun> effects = new();
        private readonly IGameLogger logger;
        private float elapsed;
        private bool finishing, disposed;
        public GameEventDefinition Definition { get; }
        public float RemainingRealSeconds => Math.Max(0f, Definition.ActiveDurationSeconds - elapsed);
        public bool IsComplete => disposed || effects.TrueForAll(e => e.IsComplete);
        private GameEventRun(GameEventDefinition definition, IGameLogger logger) { Definition = definition; this.logger = logger; }
        public static bool TryStart(GameEventDefinition definition, GameEventEffectDispatcher dispatcher, IGameLogger logger, out GameEventRun run)
        {
            run = null;
            if (definition == null || definition.Effects.Count == 0) return false;
            var candidate = new GameEventRun(definition, logger ?? NullGameLogger.Instance);
            try
            {
                foreach (var effect in definition.Effects)
                {
                    if (!dispatcher.TryStart(effect, definition.ActiveDurationSeconds, out var started)) { candidate.Dispose(); return false; }
                    candidate.effects.Add(started);
                }
                run = candidate; return true;
            }
            catch (Exception ex) { candidate.Dispose(); candidate.logger.Error("GameEvent", "Effect start failed: " + ex); return false; }
        }
        public void Tick(float deltaTime)
        {
            if (disposed) return;
            float remainingDelta = Math.Max(0f, deltaTime);
            if (!finishing)
            {
                float activeDelta = Math.Min(remainingDelta, RemainingRealSeconds);
                foreach (var effect in effects) effect.Tick(activeDelta);
                elapsed += activeDelta; remainingDelta -= activeDelta;
                if (RemainingRealSeconds <= 0f) { finishing = true; foreach (var effect in effects) effect.Complete(); }
            }
            if (finishing && remainingDelta > 0f) foreach (var effect in effects) effect.Tick(remainingDelta);
        }
        public void SetPaused(bool paused) { if (!disposed) foreach (var effect in effects) effect.SetPaused(paused); }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            for (int i = effects.Count - 1; i >= 0; i--)
                try { effects[i].Dispose(); } catch (Exception ex) { logger.Error("GameEvent", "Effect cleanup failed: " + ex); }
            effects.Clear();
        }
    }
}
