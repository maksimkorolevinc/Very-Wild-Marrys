using Core;
using Orders;

namespace Delivery
{
    /// <summary>
    /// Решает КОГДА отправлять грузовик.
    /// Никаких Coroutine/Spline/Input.GetKey здесь нет.
    /// </summary>
    public sealed class DeliveryScheduler
    {
        private readonly IDeliveryTruck _truck;
        private readonly OrderShipmentService _shipments;
        private readonly IRandomSource _random;
        private readonly ISimulationClock _clock;
        private readonly IGameLogger _logger;

        private float _minDelay = 30f;
        private float _maxDelay = 60f;
        private int _minOrders = 2;
        private int _maxOrdersExclusive = 9;

        private bool _running;
        private bool _paused;
        private bool _automaticEnabled = true;
        private bool _manualRequested;
        private int _nextExactOrderCount = -1;
        private float _nextDeliveryAt;

        public DeliveryScheduler(
            IDeliveryTruck truck,
            OrderShipmentService shipments,
            IRandomSource random,
            ISimulationClock clock,
            IGameLogger logger,
            DeliverySettings settings)
        {
            _truck = truck;
            _shipments = shipments;
            _random = random;
            _clock = clock;
            _logger = logger ?? NullGameLogger.Instance;

            // Settings are copied into runtime fields. Debug controls therefore do
            // NOT modify the ScriptableObject asset while Play Mode is running.
            if (settings != null)
            {
                _minDelay = settings.MinDelaySeconds;
                _maxDelay = settings.MaxDelaySeconds;
                _minOrders = settings.MinOrders;
                _maxOrdersExclusive = settings.MaxOrdersExclusive;
            }

            _truck.ReadyToUnload += OnReadyToUnload;
            _truck.DeliveryCompleted += OnDeliveryCompleted;
        }

        public void Configure(
            float minDelay,
            float maxDelay,
            int minOrders,
            int maxOrdersExclusive)
        {
            _minDelay = System.Math.Max(0.1f, minDelay);
            _maxDelay = System.Math.Max(_minDelay, maxDelay);
            _minOrders = System.Math.Max(1, minOrders);
            _maxOrdersExclusive =
                System.Math.Max(_minOrders + 1, maxOrdersExclusive);
        }

        public void Start()
        {
            if (_running)
                return;

            _running = true;
            _paused = false;
            _manualRequested = false;
            _nextExactOrderCount = -1;

            if (_automaticEnabled)
                ScheduleNext();
            else
                _nextDeliveryAt = float.PositiveInfinity;

            _logger.Info("Delivery", "DeliveryScheduler started.");
        }

        public void Stop()
        {
            _running = false;
            _paused = false;
            _manualRequested = false;
            _nextExactOrderCount = -1;
            _nextDeliveryAt = float.PositiveInfinity;
            _truck.Cancel();

            _logger.Info("Delivery", "DeliveryScheduler stopped.");
        }

        public void Pause()
        {
            if (!_running)
                return;

            _paused = true;
            _truck.Pause();
        }

        public void Resume()
        {
            if (!_running)
                return;

            _paused = false;
            _truck.Resume();
        }

        /// <summary>
        /// DebugCommand может попросить доставку немедленно, не симулируя KeyCode.
        /// exactOrderCount применяется ТОЛЬКО к следующей ручной доставке.
        /// </summary>
        public void RequestDeliveryNow(int exactOrderCount = -1)
        {
            if (_running)
            {
                _nextExactOrderCount = exactOrderCount > 0
                    ? exactOrderCount
                    : -1;
                _manualRequested = true;

                _logger.Info(
                    "Delivery",
                    "Manual delivery requested | boxes=" +
                    (_nextExactOrderCount > 0
                        ? _nextExactOrderCount.ToString()
                        : "configured range") + ".");
            }
        }

        public void Tick()
        {
            if (!_running || _paused || _truck.IsBusy)
                return;

            // Manual requests work even when automatic deliveries are disabled.
            // Automatic mode, on the other hand, is entirely skipped when OFF.
            bool automaticDue =
                _automaticEnabled &&
                _clock.Time >= _nextDeliveryAt;

            if (!_manualRequested && !automaticDue)
                return;

            _manualRequested = false;
            _logger.Info("Delivery", "Starting truck delivery.");
            _truck.StartDelivery();
        }

        private void OnReadyToUnload()
        {
            if (_nextExactOrderCount > 0)
            {
                int requested = _nextExactOrderCount;
                _nextExactOrderCount = -1;

                int created = _shipments.CreateShipmentExact(requested);

                _logger.Info(
                    "Delivery",
                    $"Truck unload exact debug payload | requested={requested} | created={created}.");
                return;
            }

            _logger.Info(
                "Delivery",
                $"Truck is ready to unload. Creating {_minOrders}..{_maxOrdersExclusive - 1} orders.");

            _shipments.CreateShipment(
                _minOrders,
                _maxOrdersExclusive);
        }

        private void OnDeliveryCompleted()
        {
            _logger.Info("Delivery", "Truck delivery completed.");

            if (_running && _automaticEnabled)
                ScheduleNext();
            else
                _nextDeliveryAt = float.PositiveInfinity;
        }

        private void ScheduleNext()
        {
            if (!_automaticEnabled)
            {
                _nextDeliveryAt = float.PositiveInfinity;
                return;
            }

            float delay = _random.Range(_minDelay, _maxDelay);
            _nextDeliveryAt = _clock.Time + delay;

            _logger.Info("Delivery", $"Next truck scheduled in {delay:0.0}s.");
        }

        public bool IsRunning => _running;
        public bool IsPaused => _paused;
        public bool AutomaticEnabled => _automaticEnabled;
        public float MinDelaySeconds => _minDelay;
        public float MaxDelaySeconds => _maxDelay;
        public int MinOrders => _minOrders;
        public int MaxOrdersExclusive => _maxOrdersExclusive;
        public int NextExactOrderCount => _nextExactOrderCount;
        public float SecondsUntilNextDelivery =>
            !_running || !_automaticEnabled
                ? -1f
                : System.Math.Max(0f, _nextDeliveryAt - _clock.Time);

        /// <summary>
        /// Debug/authoring runtime toggle. Existing truck is NOT cancelled; only the
        /// next autonomous start is controlled. Manual RequestDeliveryNow remains valid.
        /// </summary>
        public void SetAutomaticEnabled(bool enabled)
        {
            if (_automaticEnabled == enabled)
                return;

            _automaticEnabled = enabled;

            if (enabled && _running)
                ScheduleNext();
            else if (!enabled)
                _nextDeliveryAt = float.PositiveInfinity;

            _logger.Info("Delivery", $"Automatic delivery scheduling = {enabled}.");
        }

        /// <summary>
        /// Changes only the runtime automatic interval. Useful for Debug Lab and does
        /// not mutate DeliverySettings.asset.
        /// </summary>
        public void SetAutomaticInterval(float minSeconds, float maxSeconds)
        {
            _minDelay = System.Math.Max(0.1f, minSeconds);
            _maxDelay = System.Math.Max(_minDelay, maxSeconds);

            if (_running && _automaticEnabled && !_truck.IsBusy)
                ScheduleNext();

            _logger.Info(
                "Delivery",
                $"Automatic interval = {_minDelay:0.0}..{_maxDelay:0.0}s.");
        }
    }
}
