using Composition;
using Actors;
using Core;
using Debugging;
using Delivery;
using DialogueSystem;
using Encounters;
using GameEvents;
using GameFlow;
using GameplayTags;
using Infrastructure.Unity;
using Infrastructure.Unity.GameFlow;
using Infrastructure.Unity.Input;
using Infrastructure.Unity.GameEvents;
using Infrastructure.Unity.Dialogue;
using Infrastructure.Unity.Interaction;
using Infrastructure.Unity.Player;
using Infrastructure.Unity.Surveillance;
using Orders;
using Surveillance;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using WorldCleaning;

/// <summary>
/// Composition Root игры.
///
/// Composition Root — это единственное место, где мы "собираем конструктор"
/// приложения: говорим VContainer, какая реализация соответствует какому интерфейсу.
///
/// В gameplay-коде нельзя делать Container.Resolve<T>() или искать LifetimeScope.
/// Иначе Dependency Injection снова превратится в Service Locator.
/// </summary>
public sealed class GameLifetimeScope : LifetimeScope
{
    [Header("Scene components")]
    [SerializeField] private AudioService audioService;
    [SerializeField] private PlayerInputRouter playerInputRouter;
    [SerializeField] private PlayerMotor playerMovement;
    [SerializeField] private PlayerStress playerStress;
    [SerializeField] private PlayerInit playerStartReset;

    [Header("Session presentation")]
    [SerializeField] private GameSessionPresenter gameSessionPresentation;
    [SerializeField] private SessionPauseInputBridge sessionPauseInput;
    [Header("Cleaning and action feedback")]
    [SerializeField] private DirtSpawner dirtSpawner;
    [SerializeField] private CleaningProgressView cleaningProgress;
    [SerializeField] private ActionFeedbackView actionFeedback;

    [Header("Surveillance")]
    [SerializeField] private SurveillanceSettings surveillanceSettings;
    [SerializeField] private CameraController[] surveillanceCameras;
    [SerializeField] private CameraIndicator surveillanceIndicator;
    [SerializeField] private Infrastructure.Unity.Surveillance.WarehouseMotionAlertView warehouseMotionAlert;
    [SerializeField] private PlayerItemController playerItems;
    [SerializeField] private PlayerSpeedBuffService playerSpeedBuff;

    [Header("Encounters")]
    [SerializeField] private EncounterCatalog encounterCatalog;
    [SerializeField] private ActorCatalog actorCatalog;
    [SerializeField] private ActorOutcomeSet actorOutcomes;
    [SerializeField] private UnityEncounterSpawner encounterSpawner;

    [Header("Actor scene")]
    [Tooltip("Scene coordinates for desk + waiting queue.")]
    [SerializeField] private DeskQueueLayout deskQueueLayout;

    [Tooltip(
        "Authored Actor destinations that do not belong to the desk itself. " +
        "Currently contains the two FittingRoomDestination scene points.")]
    [SerializeField] private ActorSceneLayout actorSceneLayout;

    [Tooltip("World indicator presentation used by actor/surveillance feedback.")]
    [SerializeField] private IndicatorService indicatorService;

    [Header("Desk")]
    [Tooltip("View component that drives the order-number HUD from DeskDisplayService.")]
    [SerializeField] private DeskOrderView deskOrderView;

    [Tooltip("Desk trigger that hands a world order box to ServeOrderUseCase.")]
    [SerializeField] private DeskOrderDeliveryZone deskOrderDeliveryZone;

    [Header("Orders world")]
    [Tooltip("Physical box spawner owned by the Orders world flow.")]
    [SerializeField] private UnityOrderBoxSpawner orderBoxSpawner;
    [SerializeField] private WarehousePadlock warehousePadlock;

    [Header("Delivery")]
    [Tooltip("Pure-data delivery tuning. Debug Lab changes runtime copies, not this asset.")]
    [SerializeField] private DeliverySettings deliverySettings;

    [Tooltip("Physical spline/door controller and sole owner of authored truck motion.")]
    [SerializeField] private TruckController deliveryTruckController;

    [Tooltip("Drone delivery service for phone shop orders.")]
    [SerializeField] private Delivery.Drone.DroneDeliveryService droneDeliveryService;

    [Header("Dialogue")]
    [Tooltip("Production dialogue presenter for actor and tutorial dialogue.")]
    [SerializeField] private DialoguePresenter dialoguePresenter;
    [SerializeField] private DialogueActionsView dialogueActions;
    [SerializeField] private CustomerDismissalSettings customerDismissal;

    [Header("Game Events")]
    [Tooltip("Data-driven игровые события.")]
    [SerializeField] private GameEventCatalog gameEventCatalog;
    [SerializeField] private VolcanoEventScene volcanoEventScene;

    [Header("Runtime Debug Dashboard")]
    [Tooltip("Developer runtime dashboard. Не меняет существующий игровой UI.")]
    [SerializeField] private RuntimeDebugOverlay runtimeDebugOverlay;

    [Header("Economy / Progression presentation")]
    [SerializeField] private MoneyView[] moneyViews;
    [SerializeField] private ReputationView[] reputationViews;

    protected override void Configure(IContainerBuilder builder)
    {
        RegisterCore(builder);
        RegisterSceneServices(builder);
        RegisterEncounters(builder);
        RegisterDialogue(builder);
        RegisterOrders(builder);
        RegisterDelivery(builder);
        RegisterEconomyAndProgression(builder);
        RegisterSurveillance(builder);
        RegisterActorRuntime(builder);
        RegisterGameEvents(builder);
        RegisterRuntimeDebug(builder);
        RegisterGameSession(builder);
    }

    private static void RegisterCore(IContainerBuilder builder)
    {
        // Lifetime.Singleton означает "один экземпляр на этот LifetimeScope".
        // Все consumers IRandomSource получат один UnityRandomSource.
        builder.Register<UnityRandomSource>(Lifetime.Singleton)
            .As<IRandomSource>();

        builder.Register<UnityGameClock>(Lifetime.Singleton)
            .As<ISimulationClock>()
            .As<IRealTimeClock>();

        builder.Register<DomainEventBus>(Lifetime.Singleton)
            .As<IDomainEventBus>();

        // Один формат логов для модулей: [VWM:Category] message.
        builder.Register<UnityGameLogger>(Lifetime.Singleton)
            .As<IGameLogger>();

        builder.Register<UnityNavigationQuery>(Lifetime.Singleton)
            .As<INavigationQuery>();

        builder.Register<CursorController>(Lifetime.Singleton);
    }

    private void RegisterSceneServices(IContainerBuilder builder)
    {
        // Scene-owned components that are genuine runtime services/capabilities.
        // RegisterComponent does not create another MonoBehaviour instance.
        builder.RegisterComponent(audioService);
        builder.RegisterComponent(playerInputRouter).AsSelf().As<Interaction.IHandsUseAvailability>();
        if (dirtSpawner != null) builder.RegisterComponent(dirtSpawner).AsSelf().As<IGameSessionFeature>();
        if (cleaningProgress != null) builder.RegisterComponent(cleaningProgress);
        if (actionFeedback != null)
        {
            builder.RegisterComponent(actionFeedback).AsSelf().As<IGameSessionFeature>();
            builder.RegisterEntryPoint<ActionFeedbackEntryPoint>();
        }
        builder.Register<PlayerFocusSession>(Lifetime.Singleton).AsSelf().As<IGameSessionFeature>();
        builder.Register<EquippedItemFactory>(Lifetime.Singleton).AsSelf().As<ISessionResettable>();
        builder.Register<ResourceInventory>(Lifetime.Singleton).AsSelf().As<ISessionResettable>();
        builder.Register<ConductRegistry>(Lifetime.Singleton).AsSelf().As<ISessionResettable>();
        builder.Register<DoorPadlockService>(Lifetime.Singleton).AsSelf().As<IGameSessionFeature>().As<ISessionResettable>();

        PlayerLookDetector playerLookDetector =
            playerMovement != null && playerMovement.playerCam != null
                ? playerMovement.playerCam.GetComponentInChildren<PlayerLookDetector>(true)
                : null;
        if (playerLookDetector != null)
            builder.RegisterComponent(playerLookDetector);

        Camera playerCamera =
            playerMovement != null && playerMovement.playerCam != null
                ? playerMovement.playerCam.GetComponentInChildren<Camera>(true)
                : null;
        if (playerCamera != null)
            builder.RegisterComponent(playerCamera);

        FPCameraFeel cameraFeel =
            playerMovement != null && playerMovement.playerCam != null
                ? playerMovement.playerCam.GetComponentInChildren<FPCameraFeel>(true)
                : null;
        if (cameraFeel != null)
            builder.RegisterComponent(cameraFeel).As<IWeaponCameraFeedback>();

        PlayerLookController playerLookController =
            playerInputRouter != null
                ? playerInputRouter.GetComponentInChildren<PlayerLookController>(true)
                : null;
        if (playerLookController != null)
            builder.RegisterComponent(playerLookController).As<IViewRecoil>();

        PlayerItemController playerHands = playerItems;
        if (playerHands != null)
        {
            builder.RegisterComponent(playerHands)
                .AsSelf()
                .As<IGameSessionFeature>()
                .As<ISessionResettable>();
        }
        else
        {
            Debug.LogError("[GameLifetimeScope] PlayerItemController is missing on the player root.");
        }

        builder.RegisterComponent(playerMovement)
            .AsSelf()
            .As<IGameSessionFeature>().As<IPlayerMovementControl>().As<IJumpModifierSink>().As<ISpeedModifierSink>();
        if (playerSpeedBuff != null)
        {
            builder.RegisterComponent(playerSpeedBuff)
                .AsSelf()
                .As<IGameSessionFeature>()
                .As<ISessionResettable>();
        }
        if (warehouseMotionAlert != null)
        {
            builder.RegisterComponent(warehouseMotionAlert)
                .AsSelf()
                .As<IGameSessionFeature>();
        }
        var phone = playerMovement.GetComponent<PhoneController>();
        if (phone != null) builder.RegisterComponent(phone).AsSelf().As<IGameSessionFeature>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var supply in root.GetComponentsInChildren<ItemSupply>(true))
                builder.RegisterComponent(supply).As<ISessionResettable>();
            foreach (var pickup in root.GetComponentsInChildren<ResourcePickup>(true))
                builder.RegisterComponent(pickup).As<ISessionResettable>();
        }
        builder.RegisterComponent(playerStress)
            .AsSelf()
            .As<IStressController>()
            .As<IGameSessionFeature>()
            .As<ISessionResettable>();

        if (playerStartReset != null)
        {
            builder.RegisterComponent(playerStartReset)
                .As<ISessionResettable>();
        }

        // Scene-authored MonoBehaviours are not created by VContainer, so only the
        // concrete components that actually request runtime services are injected here.
        // Prefabs spawned through resolver.Instantiate are injected automatically.
        builder.RegisterBuildCallback(resolver =>
        {
            InjectSceneComponents<HealthView>(resolver);
            InjectSceneComponents<BoxDestructionConsequences>(resolver);
            InjectSceneComponents<BoomBox>(resolver);
            InjectSceneComponents<ResourcePickup>(resolver);
            InjectSceneComponents<DoorView>(resolver);
            InjectSceneComponents<ItemSupply>(resolver);
            InjectSceneComponents<ResourceCountView>(resolver);
            InjectSceneComponents<PhoneController>(resolver);
            InjectSceneComponents<PlayerItemController>(resolver);
            InjectSceneComponents<HeldObjectController>(resolver);
            if (playerHands != null) InjectSceneComponents<CrosshairUI>(resolver);
            InjectSceneComponents<CustomerDoor>(resolver);
            InjectSceneComponents<WorldFocusInteraction>(resolver);
            InjectSceneComponents<Infrastructure.Unity.Surveillance.TerminalSurveillanceView>(resolver);
            InjectSceneComponents<Shop.PhoneShopController>(resolver);
            InjectSceneComponents<UI.Hud.SpeedBuffHudView>(resolver);
            InjectSceneComponents<Infrastructure.Unity.Surveillance.WarehouseMotionAlertView>(resolver);
            InjectSceneComponents<GameMainTimer>(resolver);
            InjectSceneComponents<Infrastructure.Unity.GameFlow.GameSessionAudioFeedback>(resolver);
        });
    }

    private void InjectSceneComponents<T>(IObjectResolver resolver)
        where T : MonoBehaviour
    {
        GameObject[] roots = gameObject.scene.GetRootGameObjects();
        for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
        {
            T[] components = roots[rootIndex].GetComponentsInChildren<T>(true);
            for (int i = 0; i < components.Length; i++)
                resolver.Inject(components[i]);
        }
    }

    private void RegisterEncounters(IContainerBuilder builder)
    {
        // RegisterInstance говорит контейнеру использовать именно этот ScriptableObject asset.
        builder.RegisterInstance(encounterCatalog);

        if (actorCatalog != null)
            builder.RegisterInstance(actorCatalog);

        builder.Register<EncounterRuntimeRegistry>(Lifetime.Singleton)
            .AsSelf()
            .As<ISessionResettable>();
        builder.Register<EncounterActorMembershipRegistry>(Lifetime.Singleton)
            .AsSelf()
            .As<ISessionResettable>();

        builder.Register<WeightedEncounterSelector>(Lifetime.Singleton)
            .As<IEncounterSelector>();

        builder.Register<RegisteredOrderExistsEvaluator>(Lifetime.Singleton)
            .As<IEncounterConditionEvaluator>();
        builder.Register<MinimumBoxesEvaluator>(Lifetime.Singleton)
            .As<IEncounterConditionEvaluator>();
        builder.Register<ReputationBelowEvaluator>(Lifetime.Singleton)
            .As<IEncounterConditionEvaluator>();
        builder.Register<EncounterGameTimeReachedEvaluator>(Lifetime.Singleton)
            .As<IEncounterConditionEvaluator>();
        builder.Register<EncounterHasTagEvaluator>(Lifetime.Singleton)
            .As<IEncounterConditionEvaluator>();
        builder.Register<EncounterNoActiveTagEvaluator>(Lifetime.Singleton)
            .As<IEncounterConditionEvaluator>();
        builder.Register<EncounterConditionDispatcher>(Lifetime.Singleton);

        builder.RegisterComponent(encounterSpawner)
            .AsSelf()
            .As<IEncounterSpawner>()
            .As<IGameSessionFeature>();

        builder.Register<EncounterDirector>(Lifetime.Singleton);

        // Lifecycle теперь принадлежит общему GameSessionController. EntryPoint
        // остаётся только frame adapter для pure C# Director.
        builder.Register<EncounterSessionFeature>(Lifetime.Singleton)
            .As<IGameSessionFeature>();
        builder.RegisterEntryPoint<EncounterEntryPoint>();
    }

    /// <summary>
    /// Production dialogue wiring.
    /// </summary>
    private void RegisterDialogue(IContainerBuilder builder)
    {
        if (dialoguePresenter == null)
        {
            Debug.LogWarning(
                "[GameLifetimeScope] DialoguePresenter is not wired.");
            return;
        }

        builder.RegisterComponent(dialoguePresenter)
            .AsSelf()
            .As<IDialoguePlayback>();
        if (dialogueActions != null) builder.RegisterComponent(dialogueActions).AsSelf().As<IGameSessionFeature>();

        builder.Register<DialogueDirector>(Lifetime.Singleton)
            .AsSelf()
            .As<ISessionResettable>();
        builder.Register<DialogueReputationRangeEvaluator>(Lifetime.Singleton)
            .As<IDialogueConditionEvaluator>();
        builder.Register<DialogueConditionDispatcher>(Lifetime.Singleton);

    }

    private void RegisterOrders(IContainerBuilder builder)
    {
        builder.Register<DeskService>(Lifetime.Singleton)
            .AsSelf()
            .As<ISessionResettable>();
        builder.Register<DeskDisplayService>(Lifetime.Singleton);
        builder.Register<CustomerVisitFactory>(Lifetime.Singleton);
        builder.Register<ProcessReturnUseCase>(Lifetime.Singleton);
        builder.Register<DismissCustomerUseCase>(Lifetime.Singleton);
        builder.RegisterInstance(customerDismissal);
        builder.RegisterEntryPoint<CustomerDismissalReputationEntryPoint>();
        builder.RegisterEntryPoint<DeskArrivalTick>();

        // OrderRepository is the single source of truth for order state.
        builder.Register<OrderRepository>(Lifetime.Singleton)
            .AsSelf()
            .As<IOrderAssignmentGateway>()
            .As<IOrderCompletionGateway>()
            .As<IOrderLossGateway>()
            .As<ISessionResettable>();

        builder.Register<ServeOrderUseCase>(Lifetime.Singleton);

        builder.Register<WorldBoxRegistry>(Lifetime.Singleton);

        if (orderBoxSpawner != null)
        {
            builder.RegisterComponent(orderBoxSpawner)
                .AsSelf()
                .As<IOrderBoxSpawner>()
                .As<IReturnParcelSpawner>()
                .As<IGameSessionFeature>();

            builder.Register<OrderShipmentService>(Lifetime.Singleton);
        }
        else
        {
            Debug.LogError(
                "[GameLifetimeScope] Orders world spawner is not wired. " +
                    "Order world spawning is unavailable.");
        }

        // Unity presentation / trigger boundary only. Business rules stay in Orders.
        if (deskOrderView != null)
            builder.RegisterComponent(deskOrderView);

        if (deskOrderDeliveryZone != null)
            builder.RegisterComponent(deskOrderDeliveryZone);

    }

    /// <summary>
    /// Delivery final ownership: DeliveryScheduler decides WHEN, TruckController
    /// decides HOW the authored truck moves, and OrderShipmentService owns payload.
    /// </summary>
    private void RegisterDelivery(IContainerBuilder builder)
    {
        if (deliverySettings == null || deliveryTruckController == null)
        {
            Debug.LogError(
                "[GameLifetimeScope] Delivery is not wired. " +
                "Delivery scheduling is unavailable.");
            return;
        }

        builder.RegisterInstance(deliverySettings);
        deliveryTruckController.SetPresentation(deliverySettings.TruckPresentation);

        builder.RegisterComponent(deliveryTruckController)
            .AsSelf()
            .As<IDeliveryTruck>();

        builder.Register<DeliveryScheduler>(Lifetime.Singleton);

        builder.Register<DeliverySessionFeature>(Lifetime.Singleton)
            .As<IGameSessionFeature>();
        builder.RegisterEntryPoint<DeliveryTickEntryPoint>();

        builder.Register<Shop.ShopCartService>(Lifetime.Singleton)
            .AsSelf()
            .As<ISessionResettable>();

        if (droneDeliveryService != null)
        {
            builder.RegisterComponent(droneDeliveryService)
                .AsSelf()
                .As<IGameSessionFeature>()
                .As<ISessionResettable>();
        }
    }

    private void RegisterEconomyAndProgression(IContainerBuilder builder)
    {
        builder.Register(
                resolver => new Progression.ReputationService(
                    100f,
                    100f,
                    resolver.Resolve<IGameLogger>()),
                Lifetime.Singleton)
            .AsSelf();

        builder.Register<DebuggableReputationService>(Lifetime.Singleton)
            .As<Progression.IReputationService>()
            .As<IReputationDebugControl>()
            .As<ISessionResettable>();

        builder.Register(
                resolver => new Economy.MoneyService(
                    0,
                    resolver.Resolve<IGameLogger>()),
                Lifetime.Singleton)
            .As<Economy.IMoneyService>()
            .As<ISessionResettable>();

        if (moneyViews != null)
            builder.RegisterInstance(moneyViews);
        else
            builder.RegisterInstance(System.Array.Empty<MoneyView>());

        if (reputationViews != null)
            builder.RegisterInstance(reputationViews);
        else
            builder.RegisterInstance(System.Array.Empty<ReputationView>());

        builder.RegisterEntryPoint<EconomyProgressionPresentationEntryPoint>();

        builder.RegisterEntryPoint<ReputationGameOverRule>();
        builder.RegisterEntryPoint<Economy.ActorOutcomeRewardService>();
    }

    private void RegisterSurveillance(IContainerBuilder builder)
    {
        if (surveillanceSettings == null ||
            surveillanceCameras == null ||
            surveillanceCameras.Length == 0)
        {
            Debug.LogError(
                "[GameLifetimeScope] Surveillance is not fully wired.");
            return;
        }

        builder.RegisterInstance(surveillanceSettings);

        ISurveillanceCamera[] cameras = System.Array.ConvertAll(
            System.Array.FindAll(surveillanceCameras, camera => camera != null),
            camera => (ISurveillanceCamera)camera);
        builder.RegisterInstance(cameras);

        builder.Register(resolver => new PlayerConductReader(
                resolver.Resolve<ConductRegistry>(), playerMovement.transform), Lifetime.Singleton)
            .As<IPlayerConductReader>();

        builder.RegisterInstance(
                new SurveillanceFeedback(
                    surveillanceIndicator,
                    indicatorService))
            .As<ISurveillanceFeedback>();

        builder.Register<SurveillanceReputationPenaltyAdapter>(Lifetime.Singleton)
            .As<ISurveillancePenaltySink>();
        builder.Register<SurveillanceRules>(Lifetime.Singleton);
        builder.Register<SurveillanceRegistry>(Lifetime.Singleton);
        builder.Register<SurveillanceDirector>(Lifetime.Singleton);
        builder.Register<SurveillanceSessionFeature>(Lifetime.Singleton)
            .As<IGameSessionFeature>();
        builder.RegisterEntryPoint<SurveillanceTickEntryPoint>();
    }

    /// <summary>
    /// Runtime dependencies required by the Actor prefabs.
    /// </summary>
    private void RegisterActorRuntime(IContainerBuilder builder)
    {
        builder.RegisterInstance(actorOutcomes);
        builder.Register<ActorResolutionService>(Lifetime.Singleton)
            .AsSelf()
            .As<IActorResolutionService>()
            .As<ISessionResettable>();

        // WorldOrderBox/WorldBoxRegistry are the production source for Pig/Thief targets.
        builder.Register<WorldBoxTargetProvider>(Lifetime.Singleton)
            .WithParameter<WarehousePadlock>(warehousePadlock)
            .As<IBoxTargetProvider>();
        if (warehousePadlock != null)
            builder.RegisterComponent(warehousePadlock).As<ISessionResettable>();

        if (deskQueueLayout != null)
            builder.RegisterComponent(deskQueueLayout);

        if (actorSceneLayout != null)
        {
            builder.RegisterComponent(actorSceneLayout);
            builder.Register<ActorSpotReservationService>(Lifetime.Singleton)
                .AsSelf()
                .As<ISessionResettable>();
        }
        else
        {
            Debug.LogError(
                "[GameLifetimeScope] ActorSceneLayout is not wired. " +
                "Customers/Pigs cannot reserve fitting rooms.");
        }

        if (indicatorService != null)
        {
            builder.RegisterComponent(indicatorService)
                .AsSelf()
                .As<IActorIndicatorService>();
        }

    }

    private void RegisterGameEvents(IContainerBuilder builder)
    {
        if (gameEventCatalog == null)
        {
            Debug.LogWarning(
                "[GameLifetimeScope] GameEventCatalog is not wired.");
            return;
        }

        builder.RegisterInstance(gameEventCatalog);
        builder.Register<GameEventRuntimeRegistry>(Lifetime.Singleton)
            .AsSelf()
            .As<ISessionResettable>();
        builder.Register<ActiveGameplayTagQuery>(Lifetime.Singleton)
            .As<IActiveGameplayTagQuery>();
        builder.Register<GameEventTimeReachedEvaluator>(Lifetime.Singleton)
            .As<IGameEventConditionEvaluator>();
        builder.Register<GameEventHasTagEvaluator>(Lifetime.Singleton)
            .As<IGameEventConditionEvaluator>();
        builder.Register<GameEventNoActiveTagEvaluator>(Lifetime.Singleton)
            .As<IGameEventConditionEvaluator>();
        builder.Register<GameEventConditionDispatcher>(Lifetime.Singleton);

        builder.Register<UnityTimeScaleService>(Lifetime.Singleton)
            .As<ITimeScaleService>();
        builder.Register<SlowTimeEffectHandler>(Lifetime.Singleton)
            .As<IGameEventEffectHandler>();
        if (volcanoEventScene != null)
        {
            builder.RegisterComponent(volcanoEventScene);
            builder.Register<VolcanoEffectHandler>(Lifetime.Singleton).As<IGameEventEffectHandler>();
        }
        builder.Register<GameEventEffectDispatcher>(Lifetime.Singleton);

        builder.Register<GameEventDirector>(Lifetime.Singleton);

        builder.Register<GameEventSessionFeature>(Lifetime.Singleton)
            .As<IGameSessionFeature>();
        builder.RegisterEntryPoint<GameEventTickEntryPoint>();
    }

    private void RegisterRuntimeDebug(IContainerBuilder builder)
    {
        builder.Register<RuntimeDebugSettings>(Lifetime.Singleton).AsSelf().As<IGameSessionFeature>();
        if (runtimeDebugOverlay == null)
        {
            Debug.LogWarning(
                "[GameLifetimeScope] RuntimeDebugOverlay is not wired.");
            return;
        }

        builder.Register<RuntimeDebugActions>(Lifetime.Singleton);
        builder.RegisterComponent(runtimeDebugOverlay);
    }

    /// <summary>
    /// GameSessionController is the single macro lifecycle owner.
    /// </summary>
    private void RegisterGameSession(IContainerBuilder builder)
    {
        builder.Register<SessionResetFeature>(Lifetime.Singleton)
            .As<IGameSessionFeature>();

        builder.Register<PlayerInputSessionFeature>(Lifetime.Singleton)
            .As<IGameSessionFeature>();

        builder.Register<GameTimerService>(Lifetime.Singleton)
            .AsSelf()
            .As<ISessionClock>()
            .As<IGameSessionFeature>();
        builder.RegisterEntryPoint<GameTimerEntryPoint>();

        builder.Register<GameSessionController>(Lifetime.Singleton);

        // Presentation observes session state; pause input sends narrow intent inward.
        if (gameSessionPresentation != null)
            builder.RegisterComponent(gameSessionPresentation);
        else
            Debug.LogError("[GameLifetimeScope] Game session presentation is not wired.");

        if (sessionPauseInput != null)
            builder.RegisterComponent(sessionPauseInput);
        else
            Debug.LogError("[GameLifetimeScope] Session pause input bridge is not wired.");
    }
}
