using Core;
using UnityEngine;
using UnityEngine.AI;
using VContainer;

namespace Actors
{
    /// <summary>
    /// Capability "Actor умеет перемещаться по NavMesh".
    ///
    /// Brain больше не таскает NavMeshAgent по всем states. State знает только
    /// NavigationMotor с маленьким понятным API.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class NavigationMotor : MonoBehaviour
    {
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private CrowdAvoidanceStrategy crowdAvoidanceStrategy;

        [Header("Path requests")]
        [Tooltip(
            "SetDestination не отправляется заново каждый Update, пока цель не сдвинулась " +
            "хотя бы на это расстояние. Это важно для FSM states, которые обновляют target " +
            "каждый frame: постоянный SetDestination может держать NavMeshAgent в pathPending.")]
        [SerializeField, Min(0.01f)] private float repathDistance = 0.25f;

        private Vector3 lastRequestedDestination;
        private Vector3 lastResolvedDestination;
        private bool hasRequestedDestination;
        private bool hasResolvedDestination;
        private float authoredRadius;
        private float authoredStoppingDistance;
        private NavigationIntent currentIntent;
        private INavigationQuery navigationQuery;
        private bool paused, stoppedBeforePause;
        private bool positionBeforePause, rotationBeforePause;

        public bool IsPaused => paused;
        public float MovementSpeed => agent != null && agent.enabled && agent.isOnNavMesh &&
            agent.updatePosition && !agent.isStopped && !paused
            ? Vector3.ProjectOnPlane(agent.velocity, Vector3.up).magnitude : 0f;

        [Inject]
        public void Construct(INavigationQuery query)
        {
            navigationQuery = query;
        }

        public bool HasReachedDestination
        {
            get
            {
                if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                    return false;

                if (!hasRequestedDestination || !hasResolvedDestination || agent.pathPending || agent.pathStatus != NavMeshPathStatus.PathComplete)
                    return false;
                float tolerance = Mathf.Max(agent.stoppingDistance, 0.05f) + 0.05f;
                return agent.remainingDistance <= tolerance &&
                    Vector3.Distance(agent.transform.position, lastResolvedDestination) <= tolerance;
            }
        }

        private void Awake()
        {
            if (agent == null)
                agent = GetComponent<NavMeshAgent>();

            if (agent != null)
            {
                authoredRadius = agent.radius;
                authoredStoppingDistance = agent.stoppingDistance;
                ApplyCrowdAvoidance();
            }
        }

        public void SetIntent(NavigationIntent intent)
        {
            if (currentIntent == intent)
                return;

            currentIntent = intent;
            ApplyCrowdAvoidance();
        }

        public void MoveTo(Vector3 worldPosition)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                return;

            agent.isStopped = paused;

            // Thief/Pig state вызывают MoveTo() из Update(), потому что их target
            // потенциально может исчезнуть/сдвинуться. Если безусловно вызывать
            // NavMeshAgent.SetDestination каждый frame, асинхронный path calculation
            // может постоянно перезапускаться и agent зависает с pathPending=true.
            //
            // Поэтому новый request уходит только если цель реально изменилась.
            float thresholdSqr = repathDistance * repathDistance;
            bool destinationChanged =
                !hasRequestedDestination ||
                (worldPosition - lastRequestedDestination).sqrMagnitude > thresholdSqr;

            if (!destinationChanged && hasResolvedDestination)
                return;

            lastRequestedDestination = worldPosition;

            // IMPORTANT: world target is often a Box sitting ON A SHELF, not a point
            // on the walkable floor. Feeding that Transform directly to SetDestination
            // creates PathPartial and Pig/Thief can stand at a wall forever.
            // Resolve a nearby point that is actually reachable from THIS agent first.
            if (navigationQuery == null ||
                !navigationQuery.TryResolveReachablePoint(
                    agent.transform.position,
                    worldPosition,
                    agent.areaMask,
                    out lastResolvedDestination))
            {
                hasRequestedDestination = false;
                hasResolvedDestination = false;
                return;
            }

            hasRequestedDestination = true;
            hasResolvedDestination = true;

            if (!agent.SetDestination(lastResolvedDestination))
            {
                // False означает, что request не был принят. Сбрасываем cache,
                // чтобы следующий Update мог попробовать снова после изменения NavMesh.
                hasRequestedDestination = false;
                hasResolvedDestination = false;
            }
        }

        public void Stop()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
                agent.isStopped = true;
        }

        public void MoveByImpact(Vector3 offset)
        {
            if (!paused && agent != null && agent.enabled && agent.isOnNavMesh)
                agent.Move(Vector3.ProjectOnPlane(offset, Vector3.up));
        }

        public Vector3 ReleaseToPhysics()
        {
            if (agent == null || !agent.enabled) return Vector3.zero;
            Vector3 velocity = agent.isOnNavMesh && !paused ? agent.velocity : Vector3.zero;
            agent.enabled = false;
            return velocity;
        }

        public void Resume()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
                agent.isStopped = paused;
        }

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (value)
            {
                stoppedBeforePause = agent.isStopped;
                positionBeforePause = agent.updatePosition; rotationBeforePause = agent.updateRotation;
                agent.isStopped = true;
                // A stopped agent still participates in avoidance. Freeze its pose,
                // then reconnect the simulation to that pose when gameplay resumes.
                agent.updatePosition = false; agent.updateRotation = false;
            }
            else
            {
                agent.nextPosition = transform.position;
                agent.updatePosition = positionBeforePause; agent.updateRotation = rotationBeforePause;
                agent.isStopped = stoppedBeforePause;
            }
        }
        public bool TryWarp(Vector3 position)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || navigationQuery == null ||
                !navigationQuery.TryResolveReachablePoint(agent.transform.position, position, agent.areaMask, out var point)) return false;
            agent.ResetPath(); hasRequestedDestination = hasResolvedDestination = false;
            return agent.Warp(point);
        }

        public void SetSpeed(float speed)
        {
            if (agent != null)
                agent.speed = Mathf.Max(0f, speed);
        }

        private void ApplyCrowdAvoidance()
        {
            if (agent == null)
                return;

            // NavigationMotor is the ONLY component allowed to mutate NavMeshAgent.
            // The strategy returns values; it never receives the agent itself.
            if (crowdAvoidanceStrategy == null)
                return;

            CrowdAvoidanceSettings settings = crowdAvoidanceStrategy.Evaluate(
                currentIntent,
                GetEntityId().GetHashCode());

            agent.radius = Mathf.Max(0.1f, authoredRadius * settings.RadiusMultiplier);
            agent.stoppingDistance = Mathf.Max(
                authoredStoppingDistance,
                settings.MinimumStoppingDistance);
            agent.obstacleAvoidanceType = settings.Quality;
            agent.avoidancePriority = settings.PriorityMin;
            agent.autoBraking = settings.AutoBraking;
        }

#if UNITY_EDITOR
        public void EditorConfigureCrowdAvoidance(CrowdAvoidanceStrategy strategy)
        {
            crowdAvoidanceStrategy = strategy;
        }
#endif

        /// <summary>
        /// Ищет случайную ДОСТИЖИМУЮ точку NavMesh вокруг center.
        ///
        /// Pig roaming использует этот helper вместо Random.insideUnitSphere +
        /// SetDestination напрямую. Нам важно не только найти polygon NavMesh,
        /// но и убедиться, что от текущего Actor'а до него существует полный путь.
        /// Это защищает от disconnected NavMesh islands на полках/декорациях.
        /// </summary>
        public bool TryGetRandomReachablePoint(
            Vector3 center,
            float minRadius,
            float maxRadius,
            IRandomSource random,
            out Vector3 destination,
            int attempts = 12)
        {
            destination = transform.position;

            if (agent == null ||
                !agent.enabled ||
                !agent.isOnNavMesh ||
                random == null)
            {
                return false;
            }

            return navigationQuery != null &&
                   navigationQuery.TryGetRandomReachablePoint(
                       agent.transform.position,
                       center,
                       minRadius,
                       maxRadius,
                       agent.areaMask,
                       random,
                       out destination,
                       attempts);
        }

        /// <summary>
        /// Принудительно разрешает повторный SetDestination даже для той же точки.
        /// Полезно после Warp/NavMesh rebuild/teleport, когда старый cached request
        /// больше не соответствует фактическому положению agent.
        /// </summary>
        public void InvalidatePathRequest()
        {
            hasRequestedDestination = false;
            hasResolvedDestination = false;
        }

    }
}
