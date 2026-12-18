using System;
using System.Collections.Generic;
using System.Linq;
using Actors;
using Core;
using Delivery;
using Encounters;
using GameEvents;
using GameFlow;
using Economy;
using GameplayTags;
using Infrastructure.Unity;
using Infrastructure.Unity.Input;
using Orders;
using Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using Object = UnityEngine.Object;
using static Debugging.RuntimeDebugText;
using static Localization.GameLocale;

namespace Debugging
{
    /// <summary>
    /// Interactive runtime dashboard for development and gameplay verification.
    ///
    /// WHY IMGUI HERE:
    /// This window is a developer tool, not production UI. IMGUI gives us dynamic
    /// lists of ScriptableObject content, sliders, toggles and buttons without
    /// polluting the existing game Canvas or changing its visual hierarchy.
    /// The actual game HUD remains completely untouched.
    ///
    /// Only F3 and F8 are global shortcuts now:
    /// F3 = show/hide dashboard;
    /// F8 = print a text snapshot to Console.
    /// Everything that changes gameplay is an explicit button inside a named tab.
    /// </summary>
    public sealed class RuntimeDebugOverlay : MonoBehaviour
    {
        private enum DebugTab
        {
            Overview,
            Encounters,
            Events,
            TruckOrders,
            PlayerWorld
        }

        [Header("Window")]
        [SerializeField] private bool visibleOnStart = true;
        [SerializeField] private Vector2 defaultSize = new(760f, 860f);

        private ISimulationClock _simulationClock;
        private IRealTimeClock _realTimeClock;
        private IGameLogger _logger;
        private RuntimeDebugActions _actions;
        private RuntimeDebugSettings _settings;

        private ActorCatalog _actorCatalog;
        private EncounterCatalog _encounterCatalog;
        private EncounterDirector _encounters;
        private EncounterRuntimeRegistry _encounterRegistry;

        private GameEventCatalog _eventCatalog;
        private GameEventDirector _events;
        private GameEventRuntimeRegistry _eventRegistry;
        private ITimeScaleService _timeScale;

        private DeskService _desk;
        private OrderRepository _orderRepository;
        private WorldBoxRegistry _worldBoxes;
        private UnityOrderBoxSpawner _orderBoxSpawner;

        private DeliveryScheduler _delivery;
        private TruckController _deliveryTruck;
        private Progression.IReputationService _reputation;
        private IReputationDebugControl _reputationDebug;
        private Economy.IMoneyService _money;
        private global::PlayerStress _stress;
        private PlayerInputRouter _inputRouter;
        private GameSessionController _session;

        private bool _visible;
        private RuntimeDebugImGuiHost _guiHost;
        private DebugTab _tab;
        private Rect _windowRect;
        private Vector2 _scroll;
        private bool _stylesReady;
        private bool _prepareActorDependencies = true;
        private bool _ignoreEventRestrictionsForManualTrigger = true;
        private string _truckBoxCountText = "5";
        private string _truckMinTimeText = "20";
        private string _truckMaxTimeText = "40";
        private string _moneySetText = "1000";
        private Func<string> _lastAction = () => Text("Готово", "Ready");

        private GUIStyle _windowStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _mutedStyle;
        private GUIStyle _goodStyle;
        private GUIStyle _warningStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _dangerButtonStyle;
        private GUIStyle _tabStyle;

        private Texture2D _windowTexture;
        private Texture2D _cardTexture;
        private Texture2D _buttonTexture;
        private Texture2D _dangerTexture;
        private Texture2D _tabTexture;

        [Inject]
        public void Construct(
            ISimulationClock simulationClock,
            IRealTimeClock realTimeClock,
            IGameLogger logger,
            RuntimeDebugActions actions,
            RuntimeDebugSettings settings,
            ActorCatalog actorCatalog,
            EncounterCatalog encounterCatalog,
            EncounterDirector encounters,
            EncounterRuntimeRegistry encounterRegistry,
            GameEventCatalog eventCatalog,
            GameEventDirector events,
            GameEventRuntimeRegistry eventRegistry,
            ITimeScaleService timeScale,
            DeskService desk,
            OrderRepository orderRepository,
            WorldBoxRegistry worldBoxes,
            UnityOrderBoxSpawner orderBoxSpawner,
            DeliveryScheduler delivery,
            TruckController deliveryTruck,
            Progression.IReputationService reputation,
            IReputationDebugControl reputationDebug,
            Economy.IMoneyService money,
            global::PlayerStress stress,
            PlayerInputRouter inputRouter,
            GameSessionController session)
        {
            _simulationClock = simulationClock;
            _realTimeClock = realTimeClock;
            _logger = logger ?? NullGameLogger.Instance;
            _actions = actions;
            _settings = settings;

            _actorCatalog = actorCatalog;
            _encounterCatalog = encounterCatalog;
            _encounters = encounters;
            _encounterRegistry = encounterRegistry;

            _eventCatalog = eventCatalog;
            _events = events;
            _eventRegistry = eventRegistry;
            _timeScale = timeScale;

            _desk = desk;
            _orderRepository = orderRepository;
            _worldBoxes = worldBoxes;
            _orderBoxSpawner = orderBoxSpawner;
            _delivery = delivery;
            _deliveryTruck = deliveryTruck;
            _reputation = reputation;
            _reputationDebug = reputationDebug;
            _money = money;
            _stress = stress;
            _inputRouter = inputRouter;
            _session = session;
        }

        private void Start()
        {
            float width = Mathf.Min(defaultSize.x, Screen.width - 30f);
            float height = Mathf.Min(defaultSize.y, Screen.height - 30f);

            _windowRect = new Rect(
                Mathf.Max(15f, Screen.width - width - 18f),
                15f,
                width,
                height);

            // Start text fields from the CURRENT scene configuration instead of
            // arbitrary defaults, so opening Debug Lab does not silently change tuning.
            if (_delivery != null)
            {
                _truckMinTimeText = _delivery.MinDelaySeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                _truckMaxTimeText = _delivery.MaxDelaySeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            }

            // Checkbox-настройки Debug Lab переживают Play Mode и перезапуск игры.
            // ВАЖНО: здесь восстанавливаются только configuration flags.
            // Никакие кнопочные действия вроде Spawn/Serve/AddMoney не повторяются.
            LoadPersistedToggleSettings();

            _guiHost = GetComponent<RuntimeDebugImGuiHost>() ?? gameObject.AddComponent<RuntimeDebugImGuiHost>();
            _guiHost.Bind(RenderOverlayGui);
            _guiHost.enabled = visibleOnStart;
            SetVisible(visibleOnStart);

            _logger.Info(
                "DebugUI",
                "Runtime Debug Dashboard ready. F3 toggle, F8 console snapshot. " +
                "All gameplay mutations are now explicit tab actions.");
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            if (keyboard.f3Key.wasPressedThisFrame)
                ToggleVisible();

            if (keyboard.f8Key.wasPressedThisFrame)
                LogSnapshot();
        }

        private void RenderOverlayGui()
        {
            if (!_visible)
                return;

            EnsureStyles();

            // Prevent the window from ending up permanently outside the game view
            // after resizing the editor window / changing resolution.
            _windowRect.width = Mathf.Min(_windowRect.width, Screen.width - 10f);
            _windowRect.height = Mathf.Min(_windowRect.height, Screen.height - 10f);
            _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Screen.width - _windowRect.width);
            _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Screen.height - _windowRect.height);

            _windowRect = GUI.Window(
                // Unity 6.6 deprecates GetInstanceID(); EntityId is the supported
                // stable runtime identity and its hash is sufficient for IMGUI window IDs.
                GetEntityId().GetHashCode(),
                _windowRect,
                DrawWindow,
                GUIContent.none,
                _windowStyle);
        }

        private void DrawWindow(int id)
        {
            DrawHeader();
            GUILayout.Space(8f);
            DrawTabs();
            GUILayout.Space(8f);

            _scroll = GUILayout.BeginScrollView(_scroll, false, true);

            switch (_tab)
            {
                case DebugTab.Overview:
                    DrawOverview();
                    break;
                case DebugTab.Encounters:
                    DrawEncounters();
                    break;
                case DebugTab.Events:
                    DrawEvents();
                    break;
                case DebugTab.TruckOrders:
                    DrawTruckOrders();
                    break;
                case DebugTab.PlayerWorld:
                    DrawPlayerWorld();
                    break;
            }

            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            GUILayout.Label(Format("Последнее действие: {0}", "Last action: {0}", _lastAction()), _mutedStyle);

            // Only the header area drags the window. Controls below remain clickable.
            GUI.DragWindow(new Rect(0f, 0f, _windowRect.width, 58f));
        }

        private void DrawHeader()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Text("VERY WILD MARRY'S  •  ОТЛАДКА", "VERY WILD MARRY'S  •  DEBUG LAB"), _headerStyle);
            GUILayout.FlexibleSpace();

            bool gameplay = _session != null &&
                            (_session.State == GameSessionState.Playing ||
                             _session.State == GameSessionState.Paused);

            GUILayout.Label(
                gameplay ? Text("● В ИГРЕ", "● GAMEPLAY") : Text("● ОЖИДАНИЕ", "● WAITING"),
                gameplay ? _goodStyle : _warningStyle,
                GUILayout.Width(110f));

            if (GUILayout.Button("×", _buttonStyle, GUILayout.Width(34f), GUILayout.Height(28f)))
                SetVisible(false);

            GUILayout.EndHorizontal();
        }

        private void DrawTabs()
        {
            string[] labels =
            {
                Text("ОБЗОР", "OVERVIEW"),
                Text("ВИЗИТЫ", "ENCOUNTERS"),
                Text("СОБЫТИЯ", "EVENTS"),
                Text("ДОСТАВКА / ЗАКАЗЫ", "TRUCK / ORDERS"),
                Text("ИГРОК / МИР", "PLAYER / WORLD")
            };

            GUILayout.BeginHorizontal();

            for (int i = 0; i < labels.Length; i++)
            {
                bool selected = (int)_tab == i;
                GUIStyle style = selected ? _buttonStyle : _tabStyle;

                if (GUILayout.Button(labels[i], style, GUILayout.Height(32f)))
                {
                    _tab = (DebugTab)i;
                    _scroll = Vector2.zero;
                }
            }

            GUILayout.EndHorizontal();
        }

        private void DrawOverview()
        {
            Section(Text("СМЕНА", "SESSION"));

            KeyValue(Text("Состояние игры", "Game state"), SessionState(_session?.State));
            KeyValue(Text("Игровое время", "Scaled game time"), Seconds(_simulationClock?.Time ?? Time.time));
            KeyValue(Text("Реальное время", "Real time"), Seconds(_realTimeClock?.Time ?? Time.unscaledTime));
            KeyValue(Text("Скорость времени", "Time scale"), $"{_timeScale?.CurrentScale ?? Time.timeScale:0.00}x");

            if (_timeScale?.HasTemporaryOverride == true)
                KeyValue(Text("До конца эффекта", "Time override left"), Seconds(_timeScale.RemainingRealSeconds));

            Section(Text("ПРЕДСТОЯЩЕЕ", "NEXT CONTENT"));
            KeyValue(
                Text("Событие", "GameEvent"),
                _events?.AutomaticEnabled == false
                    ? Text("АВТО ВЫКЛ.", "AUTO OFF")
                    : Format("{0} через {1:0.0} с", "{0} in {1:0.0}s", _events?.PlannedEvent?.DisplayName ?? "—", _events?.SecondsUntilNextAttempt ?? 0f));

            KeyValue(
                Text("Визит", "Encounter"),
                _encounters?.AutomaticEnabled == false
                    ? Text("АВТО ВЫКЛ.", "AUTO OFF")
                    : Format("попытка через {0:0.0} с", "attempt in {0:0.0}s", _encounters?.SecondsUntilNextAttempt ?? 0f));

            KeyValue(
                Text("Грузовик", "Truck"),
                _delivery?.AutomaticEnabled == false
                    ? Text("АВТО ВЫКЛ.", "AUTO OFF")
                    : _deliveryTruck != null && _deliveryTruck.IsBusy
                        ? TruckState(_deliveryTruck.State)
                        : _delivery != null && _delivery.SecondsUntilNextDelivery >= 0f
                            ? Format("через {0:0.0} с", "in {0:0.0}s", _delivery.SecondsUntilNextDelivery)
                            : Text("Ручной режим", "manual wait"));

            Section(Text("СТОЙКА / ТЕКУЩИЙ КЛИЕНТ", "DESK / CURRENT CUSTOMER"));
            DeskSession session = _desk?.Current;

            if (session != null)
            {
                KeyValue(Text("Очередь", "Desk queue"), (_desk?.Count ?? 0).ToString());
                KeyValue(Text("Персонаж", "Actor"), ShortId(session.ActorRuntimeId));
                KeyValue(Text("Запрос", "Request"), session.RequestType == DeskRequestType.Return ? Text("Возврат", "Return") : Text("Выдача", "Pickup"));
                KeyValue(Text("Ожидаемый заказ", "Expected order"), $"#{session.ExpectedOrderId}");
            }
            else
            {
                KeyValue(Text("Очередь", "Desk queue"), (_desk?.Count ?? 0).ToString());
                KeyValue(Text("Текущий персонаж", "Current actor"), "—");
            }

            Section(Text("АКТИВНЫЕ ТЕГИ", "ACTIVE TAGS"));
            GUILayout.Label(BuildActiveTagsText(), _cardStyle);

            Section(Text("БЫСТРЫЕ ДЕЙСТВИЯ", "QUICK ACTIONS"));
            GUILayout.BeginHorizontal();

            if (GUILayout.Button(Text("СНИМОК В КОНСОЛЬ  [F8]", "LOG SNAPSHOT  [F8]"), _buttonStyle, GUILayout.Height(36f)))
                LogSnapshot();

            if (GUILayout.Button(Text("СБРОСИТЬ СКОРОСТЬ ВРЕМЕНИ", "RESET TIME SCALE"), _buttonStyle, GUILayout.Height(36f)))
            {
                _actions.ResetTimeScale();
                SetLast(() => Text("Скорость времени сброшена", "Time scale reset"));
            }

            GUILayout.EndHorizontal();
        }

        private void DrawEncounters()
        {
            Section(Text("АВТОМАТИЧЕСКИЕ ВИЗИТЫ", "AUTOMATIC ENCOUNTERS"));

            bool auto = _encounters?.AutomaticEnabled ?? false;
            bool nextAuto = GUILayout.Toggle(auto, Text(" Включить автоматические визиты", " Allow automatic EncounterDirector spawns"));

            if (nextAuto != auto)
            {
                _settings.Set(
                    RuntimeDebugOption.EncounterAutomatic,
                    nextAuto);
                SetLast(() => Format("Автовизиты: {0}", "Automatic visits: {0}", OnOff(nextAuto)));
            }

            KeyValue(Text("Планировщик", "Director"), _encounters?.IsRunning == true ? Text("РАБОТАЕТ", "RUNNING") : Text("ОСТАНОВЛЕН", "STOPPED"));
            KeyValue(Text("Следующая попытка", "Next attempt"), Seconds(_encounters?.SecondsUntilNextAttempt ?? 0f));

            Section(Text("ТИПЫ ВИЗИТОВ", "ENCOUNTER DEFINITIONS"));

            if (_encounterCatalog == null || _encounterCatalog.Encounters.Count == 0)
            {
                GUILayout.Label(
                    Text("Каталог визитов пуст. Добавьте типы визитов в его настройки.", "EncounterCatalog is empty. Assign encounter definitions in its config."),
                    _warningStyle);
            }
            else
            {
                foreach (EncounterDefinition definition in _encounterCatalog.Encounters)
                {
                    if (definition == null)
                        continue;

                    bool eligible = _encounters.IsEligibleNow(definition);

                    GUILayout.BeginVertical(_cardStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(definition.DisplayName, _sectionStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(eligible ? Text("ДОСТУПЕН", "ELIGIBLE") : Text("ЗАБЛОКИРОВАН", "BLOCKED"), eligible ? _goodStyle : _warningStyle);
                    GUILayout.EndHorizontal();

                    GUILayout.Label(
                        Format("Персонажи: {0}   Теги: {1}", "Actors: {0}   Tags: {1}", definition.Actors.Count, TagsToText(definition.Tags)),
                        _mutedStyle);

                    GUILayout.BeginHorizontal();

                    if (GUILayout.Button(Text("ЗАПУСТИТЬ ВИЗИТ", "FORCE SPAWN"), _buttonStyle, GUILayout.Height(32f)))
                    {
                        bool started = _actions.ForceEncounter(definition);
                        SetLast(() => Format("Запуск визита «{0}»: {1}", "Triggered visit '{0}': {1}", definition.DisplayName, Result(started)));
                    }

                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();
                }
            }

            Section(Text("СОЗДАТЬ ПЕРСОНАЖА РЯДОМ С ИГРОКОМ", "SPAWN SINGLE ACTOR @ PLAYER"));
            bool nextPrepareDependencies = GUILayout.Toggle(
                _prepareActorDependencies,
                Text(" Подготовить заказ или коробку для персонажа", " Prepare dependency automatically (customer order / thief-pig target box)"));

            if (nextPrepareDependencies != _prepareActorDependencies)
            {
                _prepareActorDependencies = nextPrepareDependencies;
                _settings.Set(
                    RuntimeDebugOption.PrepareActorDependencies,
                    _prepareActorDependencies);
            }

            if (_actorCatalog == null || _actorCatalog.Actors.Count == 0)
            {
                GUILayout.Label(Text("Каталог персонажей пуст.", "ActorCatalog is empty."), _warningStyle);
            }
            else
            {
                foreach (ActorDefinition actor in _actorCatalog.Actors)
                {
                    if (actor == null)
                        continue;

                    GUILayout.BeginHorizontal(_cardStyle);
                    GUILayout.Label(
                        $"{actor.DisplayName}\n<size=80%>{TagsToText(actor.Tags)}</size>",
                        _sectionStyle,
                        GUILayout.ExpandWidth(true));

                    if (GUILayout.Button(Text("СОЗДАТЬ РЯДОМ", "SPAWN @ ME"), _buttonStyle, GUILayout.Width(150f), GUILayout.Height(42f)))
                    {
                        ActorRoot spawned = _actions.SpawnActorNearPlayer(
                            actor,
                            _prepareActorDependencies);

                        bool success = spawned != null;
                        SetLast(
                            () => success
                                ? Format("Создан персонаж «{0}»", "Spawned '{0}'", actor.DisplayName)
                                : Format("Не удалось создать «{0}»", "Failed to spawn '{0}'", actor.DisplayName));
                    }

                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(10f);

            if (GUILayout.Button(Text("УДАЛИТЬ ВСЕХ ПЕРСОНАЖЕЙ", "DESTROY ALL ACTORS"), _dangerButtonStyle, GUILayout.Height(36f)))
            {
                int count = _actions.DestroyAllActors();
                SetLast(() => Format("Запрошено удаление персонажей: {0}", "Actor removal requested: {0}", count));
            }
        }

        private void DrawEvents()
        {
            Section(Text("АВТОМАТИЧЕСКИЕ СОБЫТИЯ", "AUTOMATIC GAME EVENTS"));

            bool auto = _events?.AutomaticEnabled ?? false;
            bool nextAuto = GUILayout.Toggle(auto, Text(" Включить автоматические события", " Allow automatic GameEventDirector triggers"));

            if (nextAuto != auto)
            {
                _settings.Set(
                    RuntimeDebugOption.EventAutomatic,
                    nextAuto);
                SetLast(() => Format("Автособытия: {0}", "Automatic events: {0}", OnOff(nextAuto)));
            }

            GUILayout.Space(4f);
            bool nextIgnoreEventRestrictions = GUILayout.Toggle(
                _ignoreEventRestrictionsForManualTrigger,
                Text(" Ручной запуск игнорирует ограничения", " Manual TRIGGER ignores active/cooldown/conditions"));

            if (nextIgnoreEventRestrictions != _ignoreEventRestrictionsForManualTrigger)
            {
                _ignoreEventRestrictionsForManualTrigger = nextIgnoreEventRestrictions;
                _settings.Set(
                    RuntimeDebugOption.IgnoreManualEventRestrictions,
                    _ignoreEventRestrictionsForManualTrigger);
            }

            GUILayout.Label(
                _ignoreEventRestrictionsForManualTrigger
                    ? Text("Ручной запуск обходит условия и задержки автоматических событий.", "Manual trigger is a hard debug override. AUTO can say BLOCKED and the button still restarts the event.")
                    : Text("Ручной запуск соблюдает условия автоматических событий.", "Manual trigger now obeys the same restrictions as automatic scheduling."),
                _mutedStyle);

            KeyValue(Text("Планировщик", "Director"), _events?.IsRunning == true ? Text("РАБОТАЕТ", "RUNNING") : Text("ОСТАНОВЛЕН", "STOPPED"));
            KeyValue(Text("Запланировано", "Planned"), _events?.PlannedEvent?.DisplayName ?? "—");
            KeyValue(Text("До запуска", "Countdown"), Seconds(_events?.SecondsUntilNextAttempt ?? 0f));

            IReadOnlyList<ActiveGameEventInfo> active =
                _eventRegistry?.GetActiveEvents(_realTimeClock?.Time ?? Time.unscaledTime);

            if (active != null && active.Count > 0)
            {
                for (int i = 0; i < active.Count; i++)
                    KeyValue(Text("Активно", "Active"), $"{active[i].Definition.DisplayName} ({Seconds(active[i].RemainingRealSeconds)})");
            }

            Section(Text("ТИПЫ СОБЫТИЙ", "EVENT DEFINITIONS"));

            if (_eventCatalog == null || _eventCatalog.Events.Count == 0)
            {
                GUILayout.Label(Text("Каталог событий пуст.", "GameEventCatalog is empty."), _warningStyle);
            }
            else
            {
                foreach (GameEventDefinition definition in _eventCatalog.Events)
                {
                    if (definition == null)
                        continue;

                    GameEventAvailability availability = _events.GetAvailability(definition, out float cooldown);
                    string eligibilityText = EventAvailability(availability, cooldown);

                    GUILayout.BeginVertical(_cardStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(definition.DisplayName, _sectionStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(
                        eligibilityText,
                        availability == GameEventAvailability.Available ? _goodStyle : _warningStyle);
                    GUILayout.EndHorizontal();
                    GUILayout.Label(
                        Format("Длительность: {0}   Теги: {1}", "Duration: {0}   Tags: {1}", Seconds(definition.ActiveDurationSeconds), TagsToText(definition.Tags)),
                        _mutedStyle);

                    string triggerLabel = _ignoreEventRestrictionsForManualTrigger
                        ? Text("ЗАПУСТИТЬ / ПЕРЕЗАПУСТИТЬ", "TRIGGER / RESTART NOW (FORCE)")
                        : Text("ЗАПУСТИТЬ ПРИ ВЫПОЛНЕНИИ УСЛОВИЙ", "TRIGGER NOW (OBEY AUTO RULES)");

                    if (GUILayout.Button(triggerLabel, _buttonStyle, GUILayout.Height(32f)))
                    {
                        bool started = _actions.ForceEvent(
                            definition,
                            _ignoreEventRestrictionsForManualTrigger);

                        SetLast(
                            () => Format("Ручной запуск «{0}»: {1}", "Manual event '{0}': {1}", definition.DisplayName, Result(started)));
                    }

                    GUILayout.EndVertical();
                }
            }

            GUILayout.Space(10f);

            if (GUILayout.Button(Text("СБРОСИТЬ СКОРОСТЬ ВРЕМЕНИ", "RESET TIME SCALE / CANCEL TIME OVERRIDE"), _dangerButtonStyle, GUILayout.Height(36f)))
            {
                _actions.ResetTimeScale();
                SetLast(() => Text("Эффект времени сброшен", "Time override reset"));
            }
        }

        private void DrawTruckOrders()
        {
            Section(Text("ГРУЗОВИК", "TRUCK"));

            bool auto = _delivery?.AutomaticEnabled ?? false;
            bool nextAuto = GUILayout.Toggle(auto, Text(" Автоматические поставки", " Automatic truck deliveries"));

            if (nextAuto != auto)
            {
                _settings.Set(
                    RuntimeDebugOption.TruckAutomatic,
                    nextAuto);
                SetLast(() => Format("Автопоставки: {0}", "Automatic deliveries: {0}", OnOff(nextAuto)));
            }

            GUILayout.Label(
                auto
                    ? Text("Автоматические поставки идут по заданному интервалу. Грузовик можно вызвать сразу.", "AUTOMATIC mode: truck uses the min/max interval below. SEND TRUCK NOW still interrupts the wait.")
                    : Text("В ручном режиме грузовик приезжает только по кнопке вызова.", "MANUAL mode: truck will NEVER arrive by timer; only SEND TRUCK NOW can call it."),
                auto ? _goodStyle : _warningStyle);

            KeyValue(Text("Состояние", "State"), TruckState(_deliveryTruck?.State));
            KeyValue(
                Text("До запуска", "Countdown"),
                _delivery == null || _delivery.SecondsUntilNextDelivery < 0f
                    ? Text("Ручной режим", "manual wait")
                    : Seconds(_delivery.SecondsUntilNextDelivery));

            if (_delivery?.NextExactOrderCount > 0)
                KeyValue(Text("Коробок в ручной поставке", "Queued manual payload"), _delivery.NextExactOrderCount.ToString());

            KeyValue(Text("Лимит коробок", "Spawn capacity"), (_orderBoxSpawner?.Capacity ?? 0).ToString());

            GUILayout.BeginHorizontal(_cardStyle);
            GUILayout.Label(Text("Мин. интервал", "Auto interval min"), _mutedStyle, GUILayout.Width(145f));
            _truckMinTimeText = GUILayout.TextField(_truckMinTimeText, GUILayout.Width(70f));
            GUILayout.Label(Text("макс.", "max"), _mutedStyle, GUILayout.Width(35f));
            _truckMaxTimeText = GUILayout.TextField(_truckMaxTimeText, GUILayout.Width(70f));

            if (GUILayout.Button(Text("ПРИМЕНИТЬ ИНТЕРВАЛ", "APPLY INTERVAL"), _buttonStyle, GUILayout.Height(26f)))
            {
                float min = ParsePositiveFloat(
                    _truckMinTimeText,
                    _delivery?.MinDelaySeconds ?? 10f);

                float max = ParsePositiveFloat(
                    _truckMaxTimeText,
                    _delivery?.MaxDelaySeconds ?? min);

                if (max < min)
                    max = min;

                _actions.SetTruckInterval(min, max);
                _truckMinTimeText = min.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                _truckMaxTimeText = max.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                SetLast(() => Format("Интервал поставок: {0} — {1}", "Delivery interval: {0} to {1}", Seconds(min), Seconds(max)));
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label(Text("Коробок в поставке", "Boxes in next debug delivery"), GUILayout.Width(200f));
            _truckBoxCountText = GUILayout.TextField(_truckBoxCountText, GUILayout.Width(80f));
            GUILayout.EndHorizontal();

            int requestedBoxes = ParsePositiveInt(_truckBoxCountText, fallback: 5);

            GUILayout.BeginHorizontal();

            if (GUILayout.Button(Text("ВЫЗВАТЬ ГРУЗОВИК", "SEND TRUCK NOW"), _buttonStyle, GUILayout.Height(38f)))
            {
                _actions.SendTruckNow(requestedBoxes);
                SetLast(() => Format("Коробок в запрошенной поставке: {0}", "Boxes in requested delivery: {0}", requestedBoxes));
            }

            if (GUILayout.Button(Text("СОЗДАТЬ КОРОБКИ РЯДОМ", "SPAWN BOXES @ ME (NO TRUCK)"), _buttonStyle, GUILayout.Height(38f)))
            {
                _actions.SpawnShipmentInstantly(requestedBoxes);
                SetLast(() => Format("Создано коробок: {0}", "Spawned boxes: {0}", requestedBoxes));
            }

            GUILayout.EndHorizontal();

            Section(Text("ЗАКАЗЫ", "ORDERS"));
            DrawOrderCounts();

            GUILayout.BeginHorizontal();

            if (GUILayout.Button(Text("ЗАРЕГИСТРИРОВАТЬ ВСЕ", "REGISTER ALL ORDERS"), _buttonStyle, GUILayout.Height(36f)))
            {
                int changed = _actions.RegisterAllOrders();
                SetLast(() => Format("Зарегистрировано заказов: {0}", "Registered orders: {0}", changed));
            }

            if (GUILayout.Button(Text("СОЗДАТЬ ГОТОВЫЙ ЗАКАЗ", "CREATE REGISTERED BOX @ ME"), _buttonStyle, GUILayout.Height(36f)))
            {
                int id = _actions.CreateRegisteredOrderNearPlayer();
                SetLast(() => id > 0 ? Format("Создан заказ №{0}", "Created order #{0}", id) :
                    Text("Не удалось создать заказ", "Order creation failed"));
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();

            if (GUILayout.Button(Text("ВЫДАТЬ НУЖНЫЙ ЗАКАЗ", "SERVE CURRENT CORRECTLY"), _buttonStyle, GUILayout.Height(36f)))
            {
                bool success = _actions.ServeCurrentCorrectly();
                SetLast(() => Format("Выдача нужного заказа: {0}", "Correct order test: {0}", Result(success)));
            }

            if (GUILayout.Button(Text("ВЫДАТЬ ЧУЖОЙ ЗАКАЗ", "SERVE CURRENT WRONG"), _dangerButtonStyle, GUILayout.Height(36f)))
            {
                bool success = _actions.ServeCurrentWrong();
                SetLast(() => Format("Проверка неверной выдачи: {0}", "Wrong order test: {0}", Result(success)));
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(10f);

            if (GUILayout.Button(Text("УДАЛИТЬ ЗАКАЗЫ И КОРОБКИ", "CLEAR ALL ORDERS + BOXES"), _dangerButtonStyle, GUILayout.Height(36f)))
            {
                _actions.ClearOrdersAndBoxes();
                SetLast(() => Text("Заказы и коробки удалены", "Orders and boxes cleared"));
            }
        }

        private void DrawPlayerWorld()
        {
            Section(Text("ДЕНЬГИ", "MONEY"));
            KeyValue(Text("Текущее значение", "Current"), (_money?.Current ?? 0).ToString());

            GUILayout.BeginHorizontal();

            if (GUILayout.Button("+100", _buttonStyle, GUILayout.Height(34f)))
                _actions.AddMoney(100);
            if (GUILayout.Button("+1 000", _buttonStyle, GUILayout.Height(34f)))
                _actions.AddMoney(1000);
            if (GUILayout.Button("+10 000", _buttonStyle, GUILayout.Height(34f)))
                _actions.AddMoney(10000);

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label(Text("Задать сумму", "Set exact"), GUILayout.Width(100f));
            _moneySetText = GUILayout.TextField(_moneySetText, GUILayout.Width(100f));

            if (GUILayout.Button(Text("ЗАДАТЬ", "SET"), _buttonStyle, GUILayout.Width(80f)))
            {
                int value = Mathf.Max(0, ParseInt(_moneySetText, _money?.Current ?? 0));
                _actions.SetMoney(value);
                SetLast(() => Format("Деньги: {0}", "Money: {0}", value));
            }

            GUILayout.EndHorizontal();

            Section(Text("РЕПУТАЦИЯ", "REPUTATION"));
            float reputation = _reputation?.Current ?? 0f;
            float repMax = Mathf.Max(1f, _reputation?.Max ?? 100f);
            GUILayout.Label($"{reputation:0.0} / {repMax:0.0}");
            float newReputation = GUILayout.HorizontalSlider(reputation, 0f, repMax);

            if (!Mathf.Approximately(newReputation, reputation))
                _actions.SetReputation(newReputation);

            bool repFrozen = _reputationDebug?.Frozen ?? false;
            bool nextRepFrozen = GUILayout.Toggle(repFrozen, Text(" Заморозить репутацию", " Freeze reputation (gameplay changes ignored)"));

            if (nextRepFrozen != repFrozen)
            {
                _settings.Set(
                    RuntimeDebugOption.FreezeReputation,
                    nextRepFrozen);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("0", _buttonStyle)) _actions.SetReputation(0f);
            if (GUILayout.Button("50", _buttonStyle)) _actions.SetReputation(repMax * 0.5f);
            if (GUILayout.Button(Text("МАКС.", "MAX"), _buttonStyle)) _actions.SetReputation(repMax);
            GUILayout.EndHorizontal();

            Section(Text("СТРЕСС", "STRESS"));
            float stress = _stress?.CurrentStress ?? 0f;
            float stressMax = Mathf.Max(1f, _stress?.MaxStress ?? 100f);
            GUILayout.Label($"{stress:0.0} / {stressMax:0.0}");
            float newStress = GUILayout.HorizontalSlider(stress, 0f, stressMax);

            if (!Mathf.Approximately(newStress, stress))
                _actions.SetStress(newStress);

            bool stressFrozen = _stress?.DebugFrozen ?? false;
            bool nextStressFrozen = GUILayout.Toggle(stressFrozen, Text(" Заморозить стресс", " Freeze stress (accumulation and gameplay writes ignored)"));

            if (nextStressFrozen != stressFrozen)
            {
                _settings.Set(
                    RuntimeDebugOption.FreezeStress,
                    nextStressFrozen);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Text("СТРЕСС 0", "CALM 0"), _buttonStyle)) _actions.SetStress(0f);
            if (GUILayout.Button("50%", _buttonStyle)) _actions.SetStress(stressMax * 0.5f);
            if (GUILayout.Button(Text("МАКС.", "MAX"), _buttonStyle)) _actions.SetStress(stressMax);
            GUILayout.EndHorizontal();

            Section(Text("УПРАВЛЕНИЕ СМЕНОЙ", "PLAYER / SESSION TOOLS"));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Text("ПОПОЛНИТЬ РЕСУРСЫ", "REFILL RESOURCES"), _buttonStyle, GUILayout.Height(34f)))
            {
                _actions.RefillResources();
                SetLast(() => Text("Ресурсы пополнены", "Resources refilled"));
            }
            if (GUILayout.Button(Text("СБРОСИТЬ СКОРОСТЬ ВРЕМЕНИ", "RESET TIME SCALE"), _buttonStyle, GUILayout.Height(34f)))
            {
                _actions.ResetTimeScale();
                SetLast(() => Text("Скорость времени сброшена", "Time scale reset"));
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            if (GUILayout.Button(Text("ЗАВЕРШИТЬ СМЕНУ", "TRIGGER GAME OVER"), _dangerButtonStyle, GUILayout.Height(36f)))
            {
                _actions.TriggerGameOver();
                SetLast(() => Text("Смена завершена из отладки", "GameOver triggered from debug panel"));
            }
        }

        private void DrawOrderCounts()
        {
            // OrderRepository is the authoritative source for all debug order counts.
            int created = _orderRepository?.CountByState(OrderState.Created) ?? 0;
            int registered = _orderRepository?.CountByState(OrderState.Registered) ?? 0;
            int assigned = _orderRepository?.CountByState(OrderState.Assigned) ?? 0;
            int done = _orderRepository?.CountByState(OrderState.Completed) ?? 0;

            KeyValue(Text("Без сканирования", "Created / unscanned"), created.ToString());
            KeyValue(Text("Зарегистрированы", "Registered"), registered.ToString());
            KeyValue(Text("Назначены", "Assigned"), assigned.ToString());
            KeyValue(Text("Завершены", "Done"), done.ToString());

            if (_worldBoxes != null)
            {
                _worldBoxes.Cleanup();
                KeyValue(Text("Коробок на сцене", "World boxes"), _worldBoxes.Count.ToString());
            }

            DeskSession current = _desk?.Current;
            int expected = current?.ExpectedOrderId ?? -1;
            KeyValue(Text("Ожидаемый номер", "Current expected"), expected > 0 ? $"#{expected}" : "—");
        }

        /// <summary>
        /// Восстанавливает только persistent checkbox-настройки.
        ///
        /// Для runtime-сервисов используем Has(key): если пользователь ещё ни разу
        /// не менял конкретный checkbox, сохраняем authoring/default состояние сцены.
        /// Это важно, например, для Truck: testing scene может специально стартовать
        /// в MANUAL mode, и Debug Lab не должен самовольно включать AUTO.
        /// </summary>
        private void LoadPersistedToggleSettings()
        {
            if (_settings == null)
            {
                Debug.LogError("[VWM:Debug] RuntimeDebugOverlay settings were not injected.", this);
                return;
            }
            _prepareActorDependencies = _settings.Get(RuntimeDebugOption.PrepareActorDependencies, _prepareActorDependencies);
            _ignoreEventRestrictionsForManualTrigger = _settings.Get(RuntimeDebugOption.IgnoreManualEventRestrictions, _ignoreEventRestrictionsForManualTrigger);
            _settings.ApplySavedSettings();
        }
        public void ToggleVisible()
        {
            SetVisible(!_visible);
        }

        public void SetVisible(bool visible)
        {
            if (_visible == visible)
                return;

            _visible = visible;
            if (_guiHost != null)
                _guiHost.enabled = visible;

            // Debug controls are mouse-driven. While the panel is open, gameplay
            // Disable only gameplay input while the debug window owns mouse focus.
            // UI actions remain available through the same sole input owner.
            _inputRouter?.SetGameplayBlocked(this, visible);

            if (visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                if (_session != null && _session.State == GameSessionState.Playing)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        public void LogSnapshot()
        {
            string snapshot = BuildPlainSnapshot();
            _logger.Info("DebugSnapshot", "\n" + snapshot);
            SetLast(() => Text("Снимок записан в консоль", "Snapshot printed to Console"));
        }

        private string BuildPlainSnapshot()
        {
            var lines = new List<string>();
            DeskSession session = _desk?.Current;

            lines.Add("===== VWM RUNTIME DEBUG SNAPSHOT =====");
            lines.Add($"GameState: {_session?.State.ToString() ?? "missing"}");
            lines.Add($"GameTime: {_simulationClock?.Time ?? Time.time:0.00}");
            lines.Add($"UnscaledTime: {_realTimeClock?.Time ?? Time.unscaledTime:0.00}");
            lines.Add($"TimeScale: {_timeScale?.CurrentScale ?? Time.timeScale:0.00}");
            lines.Add($"EventAuto: {_events?.AutomaticEnabled} | Planned: {_events?.PlannedEvent?.DisplayName ?? "none"} | next={_events?.SecondsUntilNextAttempt ?? 0f:0.0}s");
            lines.Add($"EncounterAuto: {_encounters?.AutomaticEnabled} | next={_encounters?.SecondsUntilNextAttempt ?? 0f:0.0}s | last={_encounters?.LastStartedEncounter?.DisplayName ?? "none"}");
            lines.Add(
                $"Truck: {_deliveryTruck?.CurrentStateName ?? "missing"} | " +
                $"auto={_delivery?.AutomaticEnabled} | " +
                $"next={_delivery?.SecondsUntilNextDelivery ?? -1f:0.0}s");
            lines.Add(
                $"Orders: created={_orderRepository?.CountByState(OrderState.Created) ?? 0} | " +
                $"registered={_orderRepository?.CountByState(OrderState.Registered) ?? 0} | " +
                $"assigned={_orderRepository?.CountByState(OrderState.Assigned) ?? 0} | " +
                $"completed={_orderRepository?.CountByState(OrderState.Completed) ?? 0}");
            lines.Add($"DeskQueue: {_desk?.Count ?? 0} | expected={(session != null ? session.ExpectedOrderId.ToString() : "none")}");
            lines.Add($"Money: {_money?.Current ?? 0}");
            lines.Add($"Reputation: {_reputation?.Current ?? 0f:0.0}/{_reputation?.Max ?? 0f:0.0} | frozen={_reputationDebug?.Frozen}");
            lines.Add($"Stress: {_stress?.CurrentStress ?? 0f:0.0}/{_stress?.MaxStress ?? 0f:0.0} | frozen={_stress?.DebugFrozen}");
            lines.Add($"Tags: {BuildActiveTagsText()}");
            lines.Add($"Actors: {Object.FindObjectsByType<ActorRoot>(FindObjectsInactive.Exclude).Length}");
            lines.Add("======================================");
            return string.Join("\n", lines);
        }

        private string BuildActiveTagsText()
        {
            var tags = new HashSet<GameplayTag>();

            if (_encounterRegistry != null)
            {
                foreach (GameplayTag tag in _encounterRegistry.GetActiveTags())
                    if (tag != null) tags.Add(tag);
            }

            if (_eventRegistry != null)
            {
                foreach (GameplayTag tag in _eventRegistry.GetActiveTags(
                    _realTimeClock?.Time ?? Time.unscaledTime))
                {
                    if (tag != null) tags.Add(tag);
                }
            }

            return tags.Count == 0
                ? "—"
                : string.Join(", ", tags.OrderBy(x => x.DisplayName).Select(x => x.DisplayName));
        }

        private static string TagsToText(IReadOnlyList<GameplayTag> tags)
        {
            if (tags == null || tags.Count == 0)
                return "—";

            return string.Join(
                ", ",
                tags.Where(x => x != null).Select(x => x.DisplayName));
        }

        private void Section(string title)
        {
            GUILayout.Space(8f);
            GUILayout.Label(title, _sectionStyle);
            GUILayout.Space(3f);
        }

        private void KeyValue(string key, string value)
        {
            GUILayout.BeginHorizontal(_cardStyle);
            GUILayout.Label(key, _mutedStyle, GUILayout.Width(180f));
            GUILayout.Label(value ?? "—");
            GUILayout.EndHorizontal();
        }

        private void SetLast(Func<string> message)
        {
            _lastAction = message;
            _logger.Info("DebugUI", message());
        }

        private static int ParsePositiveInt(string source, int fallback)
        {
            return int.TryParse(source, out int value)
                ? Mathf.Max(1, value)
                : Mathf.Max(1, fallback);
        }

        private static int ParseInt(string source, int fallback)
        {
            return int.TryParse(source, out int value) ? value : fallback;
        }

        private static float ParsePositiveFloat(string source, float fallback)
        {
            return float.TryParse(
                       source,
                       System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture,
                       out float value)
                ? Mathf.Max(0.1f, value)
                : Mathf.Max(0.1f, fallback);
        }

        private static string ShortId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "—";

            return value.Length <= 8 ? value : value.Substring(0, 8);
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
                return;

            _stylesReady = true;

            _windowTexture = MakeTexture(new Color(0.025f, 0.033f, 0.050f, 0.98f));
            _cardTexture = MakeTexture(new Color(0.055f, 0.070f, 0.100f, 0.94f));
            _buttonTexture = MakeTexture(new Color(0.12f, 0.34f, 0.52f, 1f));
            _dangerTexture = MakeTexture(new Color(0.48f, 0.15f, 0.19f, 1f));
            _tabTexture = MakeTexture(new Color(0.06f, 0.085f, 0.12f, 1f));

            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                padding = new RectOffset(14, 14, 14, 14),
                normal = { background = _windowTexture }
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.90f, 0.95f, 1f) }
            };

            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                richText = true,
                normal = { textColor = new Color(0.50f, 0.82f, 1f) }
            };

            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 7, 7),
                margin = new RectOffset(0, 0, 2, 2),
                richText = true,
                normal =
                {
                    background = _cardTexture,
                    textColor = new Color(0.88f, 0.91f, 0.95f)
                }
            };

            _mutedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                richText = true,
                wordWrap = true,
                normal = { textColor = new Color(0.58f, 0.66f, 0.76f) }
            };

            _goodStyle = new GUIStyle(_mutedStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.38f, 0.90f, 0.58f) }
            };

            _warningStyle = new GUIStyle(_mutedStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.72f, 0.30f) }
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(10, 10, 5, 5),
                normal =
                {
                    background = _buttonTexture,
                    textColor = Color.white
                }
            };

            _dangerButtonStyle = new GUIStyle(_buttonStyle)
            {
                normal =
                {
                    background = _dangerTexture,
                    textColor = Color.white
                }
            };

            _tabStyle = new GUIStyle(_buttonStyle)
            {
                fontSize = 9,
                normal =
                {
                    background = _tabTexture,
                    textColor = new Color(0.65f, 0.73f, 0.82f)
                }
            };
        }

        private static Texture2D MakeTexture(Color color)
        {
            var texture = new Texture2D(1, 1)
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private void OnDestroy()
        {
            if (_windowTexture != null) Destroy(_windowTexture);
            if (_cardTexture != null) Destroy(_cardTexture);
            if (_buttonTexture != null) Destroy(_buttonTexture);
            if (_dangerTexture != null) Destroy(_dangerTexture);
            if (_tabTexture != null) Destroy(_tabTexture);
        }

#if UNITY_EDITOR
        public void EditorConfigure(bool configuredVisibleOnStart = true)
        {
            visibleOnStart = configuredVisibleOnStart;
        }
#endif
    }
}
