using Actors;
using Core;
using Delivery;
using Encounters;
using GameEvents;
using GameFlow;
using Economy;
using Infrastructure.Unity;
using Infrastructure.Unity.Input;
using Orders;
using Progression;
using UnityEngine;
using UnityEngine.AI;

namespace Debugging
{
    /// <summary>
    /// All MUTATING debug commands live here.
    ///
    /// RuntimeDebugOverlay is only presentation: buttons and fields. Keeping actions
    /// separate makes it obvious which code can change the game and prevents the UI
    /// class from turning into another CheatManager/God Object.
    ///
    /// This is development tooling. Gameplay must never depend on debug actions.
    /// </summary>
    public sealed class RuntimeDebugActions
    {
        private readonly IGameLogger _logger;
        private readonly EncounterDirector _encounters;
        private readonly GameEventDirector _events;
        private readonly UnityEncounterSpawner _actorSpawner;
        private readonly DeskService _desk;
        private readonly ServeOrderUseCase _serveOrder;
        private readonly OrderRepository _orderRepository;
        private readonly OrderShipmentService _shipments;
        private readonly UnityOrderBoxSpawner _orderBoxSpawner;
        private readonly WorldBoxRegistry _worldBoxes;
        private readonly ITimeScaleService _timeScale;
        private readonly DeliveryScheduler _delivery;
        private readonly GameSessionController _session;

        private readonly Progression.IReputationService _reputation;
        private readonly IReputationDebugControl _reputationDebug;
        private readonly global::PlayerStress _stress;
        private readonly Economy.IMoneyService _money;
        private readonly PlayerInputRouter _inputRouter;
        private readonly ResourceInventory _resources;

        public RuntimeDebugActions(
            IGameLogger logger,
            EncounterDirector encounters,
            GameEventDirector events,
            UnityEncounterSpawner actorSpawner,
            DeskService desk,
            ServeOrderUseCase serveOrder,
            OrderRepository orderRepository,
            OrderShipmentService shipments,
            UnityOrderBoxSpawner orderBoxSpawner,
            WorldBoxRegistry worldBoxes,
            ITimeScaleService timeScale,
            DeliveryScheduler delivery,
            GameSessionController session,
            Progression.IReputationService reputation,
            IReputationDebugControl reputationDebug,
            global::PlayerStress stress,
            Economy.IMoneyService money,
            PlayerInputRouter inputRouter,
            ResourceInventory resources)
        {
            _logger = logger ?? NullGameLogger.Instance;
            _encounters = encounters;
            _events = events;
            _actorSpawner = actorSpawner;
            _desk = desk;
            _serveOrder = serveOrder;
            _orderRepository = orderRepository;
            _shipments = shipments;
            _orderBoxSpawner = orderBoxSpawner;
            _worldBoxes = worldBoxes;
            _timeScale = timeScale;
            _delivery = delivery;
            _session = session;
            _reputation = reputation;
            _reputationDebug = reputationDebug;
            _stress = stress;
            _money = money;
            _inputRouter = inputRouter;
            _resources = resources;
        }

        public void SetEncounterAutomatic(bool enabled) =>
            _encounters?.SetAutomaticEnabled(enabled);

        public void SetEventAutomatic(bool enabled) =>
            _events?.SetAutomaticEnabled(enabled);

        public void SetTruckAutomatic(bool enabled) =>
            _delivery?.SetAutomaticEnabled(enabled);

        public void SetTruckInterval(float minSeconds, float maxSeconds) =>
            _delivery?.SetAutomaticInterval(minSeconds, maxSeconds);

        public bool ForceEncounter(EncounterDefinition definition)
        {
            return _encounters != null &&
                   _encounters.ForceStart(definition, ignoreRestrictions: true);
        }

        public bool ForceEvent(
            GameEventDefinition definition,
            bool ignoreRestrictions) =>
            _events != null && _events.ForceStart(definition, ignoreRestrictions);

        /// <summary>
        /// Spawn one Actor beside the player, optionally preparing its world dependency.
        /// OrderCustomer gets a REGISTERED order before Instantiate/Start.
        /// Pig/Thief get a physical unregistered box if the world currently has none.
        /// </summary>
        public ActorRoot SpawnActorNearPlayer(
            ActorDefinition definition,
            bool prepareDependencies)
        {
            if (definition == null || definition.Prefab == null || _actorSpawner == null)
                return null;

            Transform player = _inputRouter != null
                ? _inputRouter.transform
                : Camera.main != null
                    ? Camera.main.transform
                    : null;

            if (player == null)
            {
                _logger.Warning("DebugAction", "Spawn actor failed: player transform not found.");
                return null;
            }

            Vector3 desired =
                player.position + player.forward * 2.5f + Vector3.up * 0.1f;

            // Spawner знает реальные размеры NavMeshAgent prefab'а и умеет проверять
            // collider clearance. Поэтому не ограничиваемся простым SamplePosition:
            // точка может быть "на NavMesh", но физически находиться внутри полки.
            desired = _actorSpawner.ResolveSafeDebugPosition(definition, desired);

            if (prepareDependencies)
                PrepareActorDependency(definition, desired, player.right);

            Vector3 faceDirection = player.position - desired;
            faceDirection.y = 0f;

            Quaternion rotation = faceDirection.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(faceDirection.normalized, Vector3.up)
                : player.rotation;

            ActorRoot actor = _actorSpawner.DebugSpawnActorAt(
                definition,
                desired,
                rotation);

            _logger.Info(
                "DebugAction",
                actor != null
                    ? $"Actor '{definition.DisplayName}' spawned near player. prepareDependencies={prepareDependencies}."
                    : $"Actor '{definition.DisplayName}' spawn failed.");

            return actor;
        }

        private void PrepareActorDependency(
            ActorDefinition definition,
            Vector3 actorPosition,
            Vector3 playerRight)
        {
            if (definition?.Prefab == null)
                return;

            Vector3 boxPosition = actorPosition + playerRight.normalized * 1.4f;

            if (definition.Prefab.GetComponent<OrderCustomerBrain>() != null)
            {
                int id = CreateDebugOrderAt(
                    boxPosition,
                    Quaternion.identity,
                    registered: true);

                _logger.Info("DebugAction", $"Prepared registered customer order #{id}.");
                return;
            }

            // Thief/Pig need a world box target, but not a registered customer order.
            if ((definition.Prefab.GetComponent<ThiefBrain>() != null ||
                 definition.Prefab.GetComponent<PigBrain>() != null) &&
                GetWorldBoxCount() == 0)
            {
                // Pig/Thief должны ПРОЙТИ к тестовой коробке. Старое значение 1.4 м
                // попадало прямо внутрь ReachedBox radius Pig'а (2 м), поэтому он
                // появлялся и мгновенно начинал Eat state — тест вообще не проверял
                // navigation/approach.
                Vector3 farCandidate =
                    actorPosition + playerRight.normalized * 5.5f;

                if (NavMesh.SamplePosition(
                        farCandidate,
                        out NavMeshHit boxGround,
                        3f,
                        NavMesh.AllAreas))
                {
                    // Коробка — физический объект, поэтому слегка приподнимаем её над
                    // NavMesh floor, чтобы Rigidbody спокойно сел на поверхность.
                    boxPosition = boxGround.position + Vector3.up * 0.35f;
                }
                else
                {
                    boxPosition = farCandidate + Vector3.up * 0.35f;
                }

                int id = CreateDebugOrderAt(
                    boxPosition,
                    Quaternion.identity,
                    registered: false);

                _logger.Info(
                    "DebugAction",
                    $"Prepared physical target box #{id} at {boxPosition}; " +
                    $"distance={Vector3.Distance(actorPosition, boxPosition):0.0}m.");
            }
        }

        public void SendTruckNow(int boxCount)
        {
            if (_delivery == null)
                return;

            _delivery.RequestDeliveryNow(boxCount);

            _logger.Info(
                "DebugAction",
                $"Truck requested now with exact payload={Mathf.Max(1, boxCount)}.");
        }

        public void SpawnShipmentInstantly(int boxCount)
        {
            if (_shipments == null || _orderBoxSpawner == null)
                return;

            Transform player = _inputRouter != null
                ? _inputRouter.transform
                : Camera.main?.transform;

            if (player == null)
            {
                _logger.Warning("DebugAction", "Instant shipment failed: player transform not found.");
                return;
            }

            // Это НЕ грузовиковая поставка. Debug shortcut должен быстро создать
            // физические коробки перед игроком, чтобы не бегать к кузову после
            // каждого теста Scanner/Orders/Customer flow.
            Vector3 center =
                player.position + player.forward * 2.2f + Vector3.up * 0.15f;

            int safeCount = Mathf.Clamp(boxCount, 0, 30);
            int created = 0;

            Vector3 right = player.right;
            Vector3 forward = player.forward;
            right.y = 0f;
            forward.y = 0f;

            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            right.Normalize();
            forward.Normalize();

            const int columns = 4;
            const float spacing = 0.9f;

            for (int i = 0; i < safeCount; i++)
            {
                if (!_shipments.TryCreateOrder(out int id))
                    break;

                int row = i / columns;
                int column = i % columns;
                float x = (column - (columns - 1) * 0.5f) * spacing;
                float z = row * spacing;
                Vector3 position = center + right * x + forward * z;

                WorldOrderBox box = _orderBoxSpawner.DebugSpawnBoxAt(
                    id,
                    position,
                    Quaternion.identity,
                    registeredVisual: false);

                if (box == null)
                {
                    _orderRepository.Remove(id);
                    continue;
                }

                created++;
            }

            _logger.Info(
                "DebugAction",
                $"Instant shipment spawned near player: {created} box(es).");
        }

        public int RegisterAllOrders()
        {
            int changed = _orderRepository?.RegisterAllCreated() ?? 0;

            // Repository is source of truth. WorldOrderBox owns only its world presentation.
            if (_worldBoxes != null)
            {
                _worldBoxes.Cleanup();

                for (int i = 0; i < _worldBoxes.Boxes.Count; i++)
                {
                    WorldOrderBox worldBox = _worldBoxes.Boxes[i];
                    if (worldBox == null) continue;

                    if (_orderRepository.TryGet(worldBox.OrderId, out OrderRecord order) &&
                        order.State != OrderState.Created)
                    {
                        if (!worldBox.IsRegistered)
                            worldBox.SetRegisteredVisual(true);
                    }
                }
            }

            return changed;
        }

        public int CreateRegisteredOrderNearPlayer()
        {
            Transform player = _inputRouter != null
                ? _inputRouter.transform
                : Camera.main?.transform;

            if (player == null || _shipments == null || _orderBoxSpawner == null)
                return -1;

            Vector3 position =
                player.position + player.forward * 1.8f + player.right * 0.8f;

            int id = CreateDebugOrderAt(
                position,
                Quaternion.identity,
                registered: true);
            return id;
        }

        public void ClearOrdersAndBoxes()
        {
            DestroyAllWorldBoxes();
            _orderRepository?.Clear();
        }

        private int CreateDebugOrderAt(
            Vector3 position,
            Quaternion rotation,
            bool registered)
        {
            if (_shipments == null || _orderBoxSpawner == null || _orderRepository == null)
                return -1;

            if (!_shipments.TryCreateOrder(out int id))
                return -1;

            WorldOrderBox box = _orderBoxSpawner.DebugSpawnBoxAt(
                id,
                position,
                rotation,
                registeredVisual: registered);

            if (box == null)
            {
                _orderRepository.Remove(id);
                return -1;
            }

            if (registered)
                _orderRepository.Register(id);

            _logger.Info(
                "DebugAction",
                $"Debug order #{id} created at {position} | registered={registered}.");

            return id;
        }

        private int GetWorldBoxCount()
        {
            if (_worldBoxes == null)
                return 0;

            _worldBoxes.Cleanup();
            return _worldBoxes.Count;
        }

        private void DestroyAllWorldBoxes()
        {
            if (_worldBoxes == null)
                return;

            _worldBoxes.Cleanup();

            // Snapshot нужен, потому что Destroy() вызовет Unregister позже,
            // а мы не хотим менять коллекцию во время обхода.
            var snapshot = new System.Collections.Generic.List<WorldOrderBox>(
                _worldBoxes.Boxes);

            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i] != null)
                    Object.Destroy(snapshot[i].gameObject);
            }

            _worldBoxes.Clear();
        }

        public bool ServeCurrentCorrectly()
        {
            DeskSession session = GetDeskSession();

            if (session != null && _serveOrder != null)
            {
                ServeOrderResult result = _serveOrder.Execute(session.SessionId, session.ExpectedOrderId);
                return result.HasCustomer && result.IsCorrect;
            }

            return false;
        }

        public bool ServeCurrentWrong()
        {
            DeskSession session = GetDeskSession();

            if (session != null && _serveOrder != null)
            {
                // Order IDs are 1..99. 1000+ can never accidentally equal
                // the expected one, making this a deterministic failure test.
                ServeOrderResult result = _serveOrder.Execute(session.SessionId, 1000 + session.ExpectedOrderId);
                return result.HasCustomer && !result.IsCorrect;
            }

            return false;
        }

        private DeskSession GetDeskSession()
        {
            return _desk?.Current;
        }

        public void AddMoney(int amount) => _money?.Add(amount);
        public void SetMoney(int amount) => _money?.Set(amount);

        public void SetReputation(float value) => _reputationDebug?.DebugSet(value);
        public void FreezeReputation(bool frozen) => _reputationDebug?.SetFrozen(frozen);

        public void SetStress(float value) => _stress?.DebugSetStress(value);
        public void FreezeStress(bool frozen) => _stress?.SetDebugFrozen(frozen);

        public void RefillResources()
        {
            foreach (var pickup in Object.FindObjectsByType<ResourcePickup>(FindObjectsInactive.Include))
                _resources.Add(pickup.Resource, 0, fillToCapacity: true);
            _logger.Info("DebugAction", "Scene resources refilled.");
        }

        public void ResetTimeScale()
        {
            _timeScale?.Reset();
            _logger.Info("DebugAction", "Time scale reset to 1.0.");
        }

        public int DestroyAllActors()
        {
            ActorRoot[] actors = Object.FindObjectsByType<ActorRoot>(
                FindObjectsInactive.Include);

            for (int i = 0; i < actors.Length; i++)
            {
                if (actors[i] != null)
                    Object.Destroy(actors[i].gameObject);
            }

            _logger.Info("DebugAction", $"Destroy all Actors requested: {actors.Length}.");
            return actors.Length;
        }

        public void TriggerGameOver()
        {
            _session?.EndGame(GameOverReason.Unknown);
        }
    }

}

