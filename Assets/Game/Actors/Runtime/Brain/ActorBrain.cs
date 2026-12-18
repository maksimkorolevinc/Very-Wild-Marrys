using Core;
using Core.StateMachine;
using UnityEngine;
using VContainer;

namespace Actors
{
    /// <summary>
    /// Base MonoBehaviour для сложного поведения Actor'а.
    ///
    /// ВАЖНО: ActorBrain НЕ заменяет твою FSM. Наоборот — он просто владеет
    /// твоей StateMachine и прокидывает в неё Unity lifecycle.
    /// </summary>
    public abstract class ActorBrain : MonoBehaviour
    {
        protected StateMachine StateMachine { get; private set; }

        /// <summary>
        /// Read-only runtime diagnostics for Debug Lab.
        /// Gameplay must not branch on this string; it exists only so a tester can
        /// immediately see, for example, that Pig is stuck in PigLeavingState.
        /// </summary>
        public virtual string CurrentStateName =>
            StateMachine?.CurrentState?.GetType().Name ?? "<not started>";

        private IGameLogger _logger = NullGameLogger.Instance;
        private ActorRoot _actorRoot;
        private bool simulationPaused;
        public void SetSimulationPaused(bool paused) => simulationPaused = paused;

        protected IGameLogger Logger => _logger;
        protected bool SimulationPaused => simulationPaused;

        /// <summary>
        /// Logger внедряется один раз через VContainer. NullGameLogger остаётся
        /// безопасным null-object fallback для изолированных editor/tests.
        /// </summary>
        [Inject]
        public void ConstructActorBrainLogger(IGameLogger logger)
        {
            _logger = logger ?? NullGameLogger.Instance;
        }

        protected virtual void Awake()
        {
            StateMachine = new StateMachine();

            _actorRoot = GetComponent<ActorRoot>();

            // Одна подписка здесь автоматически покрывает ВСЕ FSM-based brains:
            // покупателя, вора, свинью и будущих NPC.
            StateMachine.StateChanged += OnStateChanged;
        }

        protected virtual void OnDestroy()
        {
            if (StateMachine != null)
                StateMachine.StateChanged -= OnStateChanged;
        }

        protected virtual void Update()
        {
            if (!simulationPaused) StateMachine?.Update();
        }

        protected virtual void FixedUpdate()
        {
            if (!simulationPaused) StateMachine?.FixedUpdate();
        }

        protected virtual void LateUpdate()
        {
            if (!simulationPaused) StateMachine?.LateUpdate();
        }


        protected void At(
            IState from,
            IState to,
            System.Func<bool> condition)
        {
            StateMachine.AddTransition(
                from,
                to,
                new FuncPredicate(condition));
        }

        protected void Any(
            IState to,
            System.Func<bool> condition)
        {
            StateMachine.AddAnyTransition(
                to,
                new FuncPredicate(condition));
        }

        private void OnStateChanged(IState from, IState to)
        {
            string actorName = _actorRoot != null && _actorRoot.Definition != null
                ? _actorRoot.Definition.DisplayName
                : gameObject.name;

            string runtimeId = _actorRoot != null
                ? _actorRoot.RuntimeId
                : "unidentified";

            _logger.Info(
                "ActorFSM",
                $"{actorName} ({runtimeId}): " +
                $"{from?.GetType().Name ?? "<none>"} -> {to?.GetType().Name ?? "<none>"}");
        }
    }
}
