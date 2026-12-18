using System.Collections.Generic;
using Core;
using GameplayTags;

namespace Encounters
{
    /// <summary>
    /// Хранит только runtime-метаданные запущенных Encounter'ов:
    /// сколько экземпляров активно, когда последний раз стартовали и какие tags активны.
    ///
    /// Это отдельный класс, чтобы EncounterDirector не превращался в хранилище всего подряд.
    /// </summary>
    public sealed class EncounterRuntimeRegistry : ISessionResettable
    {
        private readonly IGameLogger _logger;
        private readonly Dictionary<string, int> _activeCounts = new();
        private readonly Dictionary<string, EncounterDefinition> _definitionsById = new();
        // GameplayTag asset является ключом. Поэтому typo в строке физически
        // невозможно создать из Inspector — нужно выбрать существующий asset.
        private readonly Dictionary<GameplayTag, int> _tagCounts = new();
        private readonly Dictionary<string, float> _lastStartedAt = new();

        public EncounterRuntimeRegistry(IGameLogger logger = null)
        {
            _logger = logger ?? NullGameLogger.Instance;
        }

        public bool CanStart(EncounterDefinition definition, float now)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.StableId))
                return false;

            int activeCount = _activeCounts.TryGetValue(
                definition.StableId,
                out int foundCount)
                ? foundCount
                : 0;

            if (activeCount >= definition.MaxConcurrent)
                return false;

            // Проверяем cooldown именно для этого EncounterDefinition.
            // Другие encounter'ы при этом продолжают быть доступны.
            if (_lastStartedAt.TryGetValue(definition.StableId, out float lastStart) &&
                now - lastStart < definition.CooldownSeconds)
            {
                return false;
            }

            return true;
        }

        public void MarkStarted(EncounterDefinition definition, float now)
        {
            IncrementString(_activeCounts, definition.StableId);
            _definitionsById[definition.StableId] = definition;
            _lastStartedAt[definition.StableId] = now;

            foreach (GameplayTag tag in definition.Tags)
            {
                if (tag != null)
                    Increment(_tagCounts, tag);
            }

            _logger.Info(
                "Encounter",
                $"ACTIVE +1 '{definition.DisplayName}' | active={GetActiveCount(definition)} | tags={definition.Tags.Count}");
        }

        public void MarkEnded(EncounterDefinition definition)
        {
            if (definition == null)
                return;

            DecrementString(_activeCounts, definition.StableId);

            foreach (GameplayTag tag in definition.Tags)
            {
                if (tag != null)
                    Decrement(_tagCounts, tag);
            }

            if (GetActiveCount(definition) <= 0)
                _definitionsById.Remove(definition.StableId);

            _logger.Info(
                "Encounter",
                $"ACTIVE -1 '{definition.DisplayName}' | remaining={GetActiveCount(definition)}");
        }

        public int GetActiveCount(EncounterDefinition definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.StableId))
                return 0;

            return _activeCounts.TryGetValue(definition.StableId, out int count)
                ? count
                : 0;
        }

        /// <summary>
        /// Debug snapshot: какие EncounterDefinition сейчас реально активны.
        /// </summary>
        public IReadOnlyCollection<EncounterDefinition> GetActiveDefinitions()
        {
            return new List<EncounterDefinition>(_definitionsById.Values);
        }

        public IReadOnlyCollection<GameplayTag> GetActiveTags()
        {
            var result = new List<GameplayTag>();

            foreach (KeyValuePair<GameplayTag, int> pair in _tagCounts)
            {
                if (pair.Value > 0)
                    result.Add(pair.Key);
            }

            return result;
        }

        public void ResetSessionState()
        {
            _activeCounts.Clear();
            _definitionsById.Clear();
            _tagCounts.Clear();
            _lastStartedAt.Clear();
        }

        public bool IsTagActive(GameplayTag tag)
        {
            return tag != null &&
                   _tagCounts.TryGetValue(tag, out int count) &&
                   count > 0;
        }

        private static void Increment(
            Dictionary<GameplayTag, int> map,
            GameplayTag key)
        {
            if (key == null)
                return;

            map[key] = map.TryGetValue(key, out int count)
                ? count + 1
                : 1;
        }

        private static void Decrement(
            Dictionary<GameplayTag, int> map,
            GameplayTag key)
        {
            if (key == null || !map.TryGetValue(key, out int count))
                return;

            count--;

            if (count <= 0)
                map.Remove(key);
            else
                map[key] = count;
        }

        /// <summary>
        /// StableId самого Encounter пока остаётся строкой: это не gameplay tag,
        /// а постоянный идентификатор конкретного Definition asset.
        /// Поэтому для него отдельные helpers, чтобы не смешивать два понятия.
        /// </summary>
        private static void IncrementString(
            Dictionary<string, int> map,
            string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return;

            map[key] = map.TryGetValue(key, out int count)
                ? count + 1
                : 1;
        }

        private static void DecrementString(
            Dictionary<string, int> map,
            string key)
        {
            if (string.IsNullOrWhiteSpace(key) ||
                !map.TryGetValue(key, out int count))
            {
                return;
            }

            count--;

            if (count <= 0)
                map.Remove(key);
            else
                map[key] = count;
        }
    }
}
