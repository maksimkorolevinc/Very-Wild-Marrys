using System;
using System.Collections.Generic;
using System.Linq;
using Core;
using GameplayTags;
namespace GameEvents
{
    /// <summary>Active tags belong to actual owned runs, not a separate deadline.</summary>
    public sealed class GameEventRuntimeRegistry : ISessionResettable
    {
        private readonly Dictionary<string, float> lastStarted = new();
        private readonly Dictionary<GameEventDefinition, GameEventRun> active = new();
        public bool CanStart(GameEventDefinition definition, float now) => definition != null &&
            !string.IsNullOrWhiteSpace(definition.StableId) && !IsActive(definition, now) && CanAcquireGroup(definition) && GetCooldownRemaining(definition, now) <= 0f;
        public bool CanAcquireGroup(GameEventDefinition definition) => definition.ExclusiveGroup == null || !active.Keys.Any(d=>d.ExclusiveGroup==definition.ExclusiveGroup);
        public bool IsActive(GameEventDefinition definition, float now) => definition != null && active.ContainsKey(definition);
        public float GetCooldownRemaining(GameEventDefinition definition, float now) => definition != null &&
            lastStarted.TryGetValue(definition.StableId, out float at) ? Math.Max(0f, definition.CooldownSeconds - (now-at)) : 0f;
        public void MarkStarted(GameEventRun run, float now) { lastStarted[run.Definition.StableId] = now; active.Add(run.Definition,run); }
        public void MarkEnded(GameEventRun run) { if(active.TryGetValue(run.Definition,out var current) && ReferenceEquals(run,current)) active.Remove(run.Definition); }
        public IReadOnlyList<ActiveGameEventInfo> GetActiveEvents(float now) => active.Values.Select(r=>new ActiveGameEventInfo(r.Definition,r.RemainingRealSeconds)).ToArray();
        public IReadOnlyCollection<GameplayTag> GetActiveTags(float now) => active.Keys.SelectMany(d=>d.Tags).Where(t=>t!=null).Distinct().ToArray();
        public bool IsTagActive(GameplayTag tag,float now) => tag != null && active.Keys.Any(d=>d.Tags.Contains(tag));
        public void ShiftCooldowns(float seconds) { foreach(var key in lastStarted.Keys.ToArray()) lastStarted[key] += Math.Max(0f,seconds); }
        public void ResetSessionState() { lastStarted.Clear(); active.Clear(); }
    }
    public readonly struct ActiveGameEventInfo
    {
        public readonly GameEventDefinition Definition;
        public readonly float RemainingRealSeconds;
        public ActiveGameEventInfo(GameEventDefinition definition,float remainingRealSeconds) { Definition=definition; RemainingRealSeconds=remainingRealSeconds; }
    }
}
