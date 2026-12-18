using System;
using System.Collections.Generic;
using Actors;
using Core;
using Encounters;
using UnityEngine;
using UnityEngine.AI;
using VContainer;
using VContainer.Unity;
using GameFlow;

namespace Infrastructure.Unity
{
    public interface IEncounterSpawnListener
    {
        void BindEncounter(IReadOnlyList<ActorRoot> actors);
    }

    /// <summary>
    /// Unity Adapter для IEncounterSpawner.
    /// Только этот слой знает про Instantiate, Transform и prefab'ы.
    /// EncounterDirector остаётся обычным C# классом.
    /// </summary>
    public sealed class UnityEncounterSpawner
        : MonoBehaviour, IEncounterSpawner, IGameSessionFeature
    {
        [Tooltip("Точки, из которых могут появляться Actor'ы Encounter'а.")]
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Transform[] exitPoints;

        [Tooltip("Runtime-parent, чтобы spawned Actor'ы не засоряли root сцены.")]
        [SerializeField] private Transform runtimeActorsParent;

        [Tooltip(
            "Точка на ОСНОВНОМ игровом NavMesh. Safe spawn обязан иметь полный путь " +
            "до неё. Это отсекает отдельные NavMesh islands на полках/декорациях.")]
        [SerializeField] private Transform navigationAnchor;

        [Header("Safe NavMesh spawn")]
        [Tooltip(
            "Actor не создаётся в raw Transform.position spawn point'а. " +
            "Сначала ищется ближайшая свободная точка NavMesh. Это защищает debug/production spawn " +
            "от полок, стен и точек, расположенных выше пола.")]
        [SerializeField, Min(1f)] private float safeSpawnSearchRadius = 8f;

        [Tooltip("Шаг радиальных попыток вокруг исходной spawn point.")]
        [SerializeField, Min(0.5f)] private float safeSpawnRingStep = 1.5f;

        [Tooltip("Сколько направлений проверяется на каждом кольце поиска.")]
        [SerializeField, Range(4, 24)] private int safeSpawnDirections = 12;

        private IObjectResolver _resolver;
        private IRandomSource _random;
        private IGameLogger _logger;
        private EncounterActorMembershipRegistry _membership;
        private readonly SpawnedActorGroup actors = new();

#if UNITY_EDITOR
        /// <summary>
        /// Editor-only настройка ссылок для ArchitecturePhase04Setup.
        /// В runtime эти ссылки уже сохранены внутри сцены как serialized fields.
        /// </summary>
        public void EditorConfigure(
            Transform[] configuredSpawnPoints,
            Transform configuredRuntimeActorsParent)
        {
            spawnPoints = configuredSpawnPoints;
            runtimeActorsParent = configuredRuntimeActorsParent;
        }

        /// <summary>
        /// Поздняя migration-настройка. Desk point гарантированно находится на том
        /// NavMesh, по которому NPC должны добираться внутрь ПВЗ, поэтому используем
        /// его как connectivity anchor для production и debug spawn.
        /// </summary>
        public void EditorConfigureNavigationAnchor(Transform configuredAnchor)
        {
            navigationAnchor = configuredAnchor;
        }
#endif

        [Inject]
        public void Construct(
            IObjectResolver resolver,
            IRandomSource random,
            IGameLogger logger,
            EncounterActorMembershipRegistry membership)
        {
            _resolver = resolver;
            _random = random;
            _logger = logger ?? NullGameLogger.Instance;
            _membership = membership;
        }

        public IEncounterInstance Spawn(EncounterDefinition definition)
        {
            if (definition == null || spawnPoints == null || spawnPoints.Length == 0)
            {
                Debug.LogWarning("[UnityEncounterSpawner] Encounter or spawn points are missing.");
                return null;
            }

            var spawnedActors = new List<ActorRoot>();
            Transform groupEntrance = null;

            foreach (ActorSpawnEntry entry in definition.Actors)
            {
                if (entry == null)
                    continue;

                for (int i = 0; i < entry.Count; i++)
                {
                    var actor = entry.SelectActor(_random);
                    if (actor == null || actor.Prefab == null)
                        continue;

                    if (definition.SpawnTogether && groupEntrance == null)
                        groupEntrance = SelectGroupEntrance(actor);

                    Transform spawnPoint = groupEntrance != null
                        ? groupEntrance : spawnPoints[_random.Range(0, spawnPoints.Length)];
                    Vector3 requestedPosition = spawnPoint.position;
                    if (groupEntrance != null && spawnedActors.Count > 0)
                    {
                        Vector3 start = spawnedActors[0].transform.position;
                        Vector3 direction = navigationAnchor != null ? navigationAnchor.position - start : spawnPoint.forward;
                        requestedPosition = start + Vector3.ProjectOnPlane(direction, Vector3.up).normalized * (2f * spawnedActors.Count);
                    }

                    // Authored spawn points в SampleScene находятся не строго на NavMesh:
                    // часть из них на 0.3-1.1 м выше поверхности и некоторые пересекают
                    // collider окружающей геометрии. Без коррекции NavMeshAgent может
                    // визуально появиться на полке/в стене и уже
                    // никогда не построить корректный путь.
                    //
                    // Поэтому definition сначала получает безопасную world-position.
                    Vector3 spawnPosition = ResolveSafeSpawnPosition(actor, requestedPosition);

                    // Используем resolver.Instantiate, а не Object.Instantiate.
                    // Важное отличие: VContainer после создания сможет выполнить
                    // [Inject] на компонентах нового prefab'а.
                    // Spawn сразу в финальной world-position.
                    //
                    // Раньше мы сначала Instantiate'или prefab как child runtimeParent,
                    // а уже ПОСЛЕ активации переставляли Transform на spawn point.
                    // Для обычного GameObject это почти незаметно, но NavMeshAgent
                    // успевает активироваться ещё в старой prefab-position и Unity
                    // может вывести "Failed to create agent because it is not close
                    // enough to the NavMesh". VContainer имеет overload, который
                    // сохраняет DI, но создаёт объект сразу в нужной позиции.
                    GameObject instance = _resolver.Instantiate(
                        actor.Prefab,
                        spawnPosition,
                        spawnPoint.rotation,
                        runtimeActorsParent);

                    ActorRoot actorRoot = instance.GetComponent<ActorRoot>();

                    if (actorRoot == null)
                    {
                        Debug.LogError(
                            $"[UnityEncounterSpawner] Prefab '{actor.Prefab.name}' " +
                            "must contain ActorRoot.");

                        Destroy(instance);
                        continue;
                    }

                    // Every spawned Actor needs a lifetime capability. Keep this
                    // invariant at the spawning boundary so brains never need to
                    // know how a prefab was authored or repaired.
                    if (instance.GetComponent<ActorLifetime>() == null)
                        instance.AddComponent<ActorLifetime>();

                    actorRoot.Initialize(
                        actor,
                        spawnPosition, SelectExit(spawnPoint.position));
                    _membership?.Register(actorRoot.RuntimeId, definition);
                    actors.Track(actorRoot);
                    spawnedActors.Add(actorRoot);

                    _logger.Info(
                        "ActorSpawn",
                        $"Encounter actor '{actor.DisplayName}' spawned at {spawnPosition} " +
                        $"(requested {requestedPosition}).");
                }
            }

            foreach (var actor in spawnedActors)
                actor.GetComponent<IEncounterSpawnListener>()?.BindEncounter(spawnedActors);

            return spawnedActors.Count == 0
                ? null
                : new UnityEncounterInstance(spawnedActors, _membership);
        }

        /// <summary>
        /// Runtime-debug spawn of ONE Actor without wrapping it in an Encounter.
        ///
        /// This is intentionally on the Unity adapter rather than ActorDefinition:
        /// only Infrastructure is allowed to know about Instantiate/Transform.
        /// The Actor still receives VContainer injection exactly like an Encounter spawn.
        /// </summary>
        public ActorRoot DebugSpawnActorAt(
            ActorDefinition definition,
            Vector3 position,
            Quaternion rotation)
        {
            if (definition == null || definition.Prefab == null || _resolver == null)
            {
                _logger.Warning("ActorSpawn", "Debug actor spawn failed: definition/prefab/resolver missing.");
                return null;
            }

            // Даже debug spawn проходит тот же safety resolver, что production Encounter.
            // Это важно: тестовая кнопка должна проверять Brain/FSM, а не случайный
            // NavMeshAgent, зажатый внутри полки рядом с игроком.
            Vector3 safePosition = ResolveSafeSpawnPosition(definition, position);

            // Debug spawn использует тот же position-aware Instantiate, что и
            // production Encounter spawn. Особенно важно для NavMeshAgent:
            // объект не должен даже на один activation-frame появляться в prefab origin.
            GameObject instance = _resolver.Instantiate(
                definition.Prefab,
                safePosition,
                rotation,
                runtimeActorsParent);

            ActorRoot root = instance.GetComponent<ActorRoot>();

            if (root == null)
            {
                _logger.Error(
                    "ActorSpawn",
                    $"Debug actor spawn failed: '{definition.Prefab.name}' has no ActorRoot.");

                Destroy(instance);
                return null;
            }

            if (instance.GetComponent<ActorLifetime>() == null)
                instance.AddComponent<ActorLifetime>();

            // SpawnPosition is the actor's EXIT destination, not necessarily its
            // current debug position. For an actor spawned beside the player we keep
            // the normal scene entrance as its exit so its leaving FSM still makes sense.
            Vector3 exitPosition = GetDebugExitPosition(definition, safePosition);

            root.Initialize(definition, position, SelectExit(exitPosition));
            actors.Track(root);

            _logger.Info(
                "ActorSpawn",
                $"DEBUG SPAWN '{definition.DisplayName}' at {safePosition} " +
                $"(requested {position}) | exit={exitPosition}.");

            return root;
        }

        public void StartSession() => ResumeSession();
        public void PauseSession() => actors.SetPaused(true);
        public void ResumeSession() => actors.SetPaused(false);
        public void StopSession() => actors.Clear(_membership);

        /// <summary>
        /// Публичный helper для DebugActions: зависимости Actor'а (например test box)
        /// нужно подготовить ДО Instantiate/Start, поэтому debug layer должен заранее
        /// знать фактическую safe position, которую затем использует spawner.
        /// </summary>
        public Vector3 ResolveSafeDebugPosition(
            ActorDefinition definition,
            Vector3 requestedPosition)
        {
            return ResolveSafeSpawnPosition(definition, requestedPosition);
        }

        private Vector3 GetDebugExitPosition(
            ActorDefinition definition,
            Vector3 currentPosition)
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
                return currentPosition;

            // Use nearest real entrance/exit so a debug-spawned actor does not cross
            // the entire map unnecessarily when its FSM finishes.
            Transform best = null;
            float bestSqrDistance = float.PositiveInfinity;

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                Transform candidate = spawnPoints[i];
                if (candidate == null)
                    continue;

                float sqr = (candidate.position - currentPosition).sqrMagnitude;

                if (sqr < bestSqrDistance)
                {
                    best = candidate;
                    bestSqrDistance = sqr;
                }
            }

            return best != null
                ? ResolveSafeSpawnPosition(definition, best.position)
                : currentPosition;
        }

        /// <summary>
        /// Находит ближайшую к requestedPosition точку, которая одновременно:
        /// 1) действительно лежит на NavMesh;
        /// 2) имеет свободный объём под capsule конкретного Actor prefab.
        ///
        /// Одного NavMesh.SamplePosition недостаточно: NavMesh может проходить очень
        /// близко к крупному MeshCollider здания/полки. В таком случае Agent technically
        /// "on NavMesh", но его тело уже находится внутри геометрии.
        /// </summary>
        private Vector3 ResolveSafeSpawnPosition(
            ActorDefinition definition,
            Vector3 requestedPosition)
        {
            var (areaMask, radius, height) = SpawnFootprint(definition);

            if (TryFindFreeSpawnPosition(requestedPosition, areaMask, radius, height, out Vector3 free))
            {
                if ((free - requestedPosition).sqrMagnitude > .01f)
                    _logger.Info("ActorSpawn", $"Spawn {requestedPosition} resolved to {free}.");
                return free;
            }

            float maxRadius = Mathf.Max(safeSpawnRingStep, safeSpawnSearchRadius);
            if (NavMesh.SamplePosition(requestedPosition, out NavMeshHit fallback, maxRadius, areaMask))
            {
                _logger.Warning("ActorSpawn", $"No collider-clear spawn found near {requestedPosition}; using NavMesh fallback {fallback.position}.");
                return fallback.position;
            }

            _logger.Error("ActorSpawn", $"No NavMesh spawn found near {requestedPosition}; raw point is used as final fallback.");
            return requestedPosition;
        }

        private bool TryFindFreeSpawnPosition(Vector3 requestedPosition, int areaMask, float radius, float height, out Vector3 result)
        {
            if (TrySampleFreePosition(requestedPosition, areaMask, radius, height, out result))
                return true;

            float maxRadius = Mathf.Max(safeSpawnRingStep, safeSpawnSearchRadius);
            float step = Mathf.Max(0.5f, safeSpawnRingStep);
            int directions = Mathf.Clamp(safeSpawnDirections, 4, 24);

            // Ищем кольцами от ближайшей точки к дальней. Благодаря этому actor не
            // телепортируется в случайный угол карты, если достаточно сдвинуть spawn
            // на 1-2 метра от полки/стены.
            for (float ring = step; ring <= maxRadius + 0.001f; ring += step)
            {
                for (int i = 0; i < directions; i++)
                {
                    float angle = i * Mathf.PI * 2f / directions;
                    Vector3 offset = new(
                        Mathf.Cos(angle) * ring,
                        0f,
                        Mathf.Sin(angle) * ring);

                    if (TrySampleFreePosition(requestedPosition + offset, areaMask, radius, height, out result))
                        return true;
                }
            }
            return false;
        }

        private Transform SelectGroupEntrance(ActorDefinition definition)
        {
            var (areaMask, radius, height) = SpawnFootprint(definition);
            int first = _random.Range(0, spawnPoints.Length);
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                var entrance = spawnPoints[(first + i) % spawnPoints.Length];
                if (entrance != null && TryFindFreeSpawnPosition(entrance.position, areaMask, radius, height, out _))
                    return entrance;
            }
            return spawnPoints[first];
        }

        private static (int areaMask, float radius, float height) SpawnFootprint(ActorDefinition definition)
        {
            var agent = definition != null && definition.Prefab != null ? definition.Prefab.GetComponent<NavMeshAgent>() : null;
            if (agent == null) return (NavMesh.AllAreas, .45f, 1.8f);
            float radius = Mathf.Max(.2f, agent.radius);
            return (agent.areaMask, radius, Mathf.Max(radius * 2f + .1f, agent.height));
        }

        private bool TrySampleFreePosition(
            Vector3 requested,
            int areaMask,
            float radius,
            float height,
            out Vector3 result)
        {
            // Небольшой вертикальный search radius нужен потому, что authoring spawn
            // point может стоять на уровне глаз, а NavMesh — на полу под ней.
            if (!NavMesh.SamplePosition(
                    requested,
                    out NavMeshHit hit,
                    3f,
                    areaMask))
            {
                result = default;
                return false;
            }

            Vector3 point = hit.position;

            // Нижний шар capsule начинается чуть выше NavMesh, чтобы ground collider
            // под ногами не считался препятствием. Стена/полка/другой объём рядом с
            // телом Actor'а при этом корректно блокирует candidate.
            float safeRadius = Mathf.Max(0.15f, radius * 0.9f);
            Vector3 bottom = point + Vector3.up * (safeRadius + 0.08f);
            Vector3 top = point + Vector3.up * Mathf.Max(
                safeRadius + 0.1f,
                height - safeRadius - 0.08f);

            bool blocked = Physics.CheckCapsule(
                bottom,
                top,
                safeRadius,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore);

            if (blocked)
            {
                result = point;
                return false;
            }

            // КРИТИЧНО ДЛЯ DEBUG SPAWN.
            // NavMesh.SamplePosition отвечает только "рядом есть polygon NavMesh?".
            // Он НЕ гарантирует, что этот polygon связан с основной игровой зоной.
            // В сцене некоторые полки/декорации могут иметь отдельные маленькие
            // NavMesh islands. Старый алгоритм считал такую точку безопасной, Actor
            // появлялся прямо на полке и потом никогда не мог дойти до стойки/выхода.
            //
            // Теперь candidate принимается только если от него существует ПОЛНЫЙ
            // путь до navigationAnchor (desk point на основном NavMesh).
            if (navigationAnchor != null)
            {
                if (!NavMesh.SamplePosition(
                        navigationAnchor.position,
                        out NavMeshHit anchorHit,
                        4f,
                        areaMask))
                {
                    result = point;
                    return false;
                }

                var path = new NavMeshPath();
                bool pathFound = NavMesh.CalculatePath(
                    point,
                    anchorHit.position,
                    areaMask,
                    path);

                if (!pathFound || path.status != NavMeshPathStatus.PathComplete)
                {
                    result = point;
                    return false;
                }
            }

            result = point;
            return true;
        }

        /// <summary>
        /// Считает, сколько Actor'ов конкретного Encounter ещё не завершились.
        /// Когда последний Actor вызывает MarkResolved(), instance сообщает Director'у Completed.
        /// </summary>
        private sealed class UnityEncounterInstance : IEncounterInstance
        {
            public event Action Completed;

            private readonly List<ActorRoot> _actors;
            private readonly EncounterActorMembershipRegistry _membership;
            private int _remaining;
            private bool _disposed;

            public UnityEncounterInstance(
                List<ActorRoot> actors,
                EncounterActorMembershipRegistry membership)
            {
                _actors = actors;
                _membership = membership;
                _remaining = actors.Count;

                foreach (ActorRoot actor in _actors)
                    actor.Resolved += OnActorResolved;
            }

            private void OnActorResolved(ActorRoot actor)
            {
                actor.Resolved -= OnActorResolved;
                _membership?.Forget(actor.RuntimeId);
                _remaining--;

                if (_remaining <= 0)
                    Completed?.Invoke();
            }

            public void Dispose()
            {
                if (_disposed)
                    return;

                _disposed = true;

                foreach (ActorRoot actor in _actors)
                {
                    if (actor != null)
                        actor.Resolved -= OnActorResolved;
                }
            }
        }
        private Vector3 SelectExit(Vector3 fallback)
        {
            if (exitPoints == null || exitPoints.Length == 0) return fallback;
            var exits = System.Array.FindAll(exitPoints, point => point != null);
            return exits.Length > 0 ? exits[_random.Range(0, exits.Length)].position : fallback;
        }

    }
}
