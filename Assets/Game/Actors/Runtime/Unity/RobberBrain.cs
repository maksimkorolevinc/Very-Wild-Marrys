using Actors;
using Core;
using Interaction;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Actors
{
    public readonly struct EnemyHitConfirmed : IDomainEvent
    {
        public bool Fatal { get; }
        public EnemyHitConfirmed(bool fatal) => Fatal = fatal;
    }

    public sealed class RobberBrain : ActorBrain, IHitReceiver
    {
        public enum Phase { Entering, Threatening, Fighting, Leaving, Down }
        private const float ThreatRange = 12f;
        [SerializeField] private ActorRoot actor;
        [SerializeField] private ActorLifetime lifetime;
        [SerializeField] private ActorDeparture departure;
        [SerializeField] private NavigationMotor navigation;
        [SerializeField] private ActorRagdoll ragdoll;
        [SerializeField] private RobberView view;
        [SerializeField] private CapsuleCollider standingCollider;
        [SerializeField] private RobberGear gear;
        [SerializeField, Min(1f)] private float maximumHealth = 100f;
        [SerializeField, Min(1f)] private float runSpeed = 6.2f;
        [SerializeField, Min(1f)] private float aimedSpeed = 3.25f;
        [SerializeField, Min(0f)] private float meleeStress = 12f;
        [SerializeField, Min(0f)] private float shotStress = 18f;

        private readonly RaycastHit[] sightHits = new RaycastHit[16];
        private DeskQueueLayout layout;
        private PlayerMotor player;
        private CapsuleCollider playerCollider;
        private Camera playerCamera;
        private IStressController stress;
        private ISimulationClock clock;
        private IDomainEventBus events;
        private RobberyNegotiation robbery;
        private HealthModel health;
        private Vector3 meetingPoint;
        private float entryDeadline;
        private float busyUntil;
        private float damageAt;
        private float strikeRange;
        private RobberGear strikeGear;
        private int slot;
        private bool strikePending;
        private float pushSeconds;
        private Vector3 pushVelocity;

        public Phase State { get; private set; }
        public override string CurrentStateName => State.ToString();
        public float CurrentHealth => health?.Current ?? maximumHealth;
        public bool CanFlee => isActiveAndEnabled && State == Phase.Fighting;

        [Inject]
        public void Construct(DeskQueueLayout layout, PlayerMotor player, Camera camera, IStressController stress, ISimulationClock clock, IDomainEventBus events)
        {
            this.layout = layout;
            this.player = player;
            playerCollider = player.GetComponent<CapsuleCollider>();
            playerCamera = camera;
            this.stress = stress;
            this.clock = clock;
            this.events = events;
        }

        internal void Join(RobberyNegotiation robbery, int slot)
        { this.robbery = robbery; this.slot = slot; }

        private void Start()
        {
            health ??= new HealthModel(maximumHealth);
            if (State != Phase.Entering) return;
            view.ShowHealth(false);
            if (robbery == null && TryGetComponent<RobberyNegotiation>(out var negotiation))
                negotiation.BindEncounter(new[] { actor });
            if (robbery == null)
            {
                Leave(false);
                return;
            }

            meetingPoint = layout.GetPositionForQueueIndex(slot);
            entryDeadline = clock.Time + 32f;
            navigation.SetSpeed(6.2f);
            view.SetGear(RobberGear.None);
            navigation.MoveTo(meetingPoint);
        }

        protected override void Update()
        {
            if (SimulationPaused || clock.DeltaTime <= 0f || State == Phase.Down) return;
            if (pushSeconds > 0f)
            {
                float step = Mathf.Min(clock.DeltaTime, pushSeconds);
                navigation.MoveByImpact(pushVelocity * step);
                pushVelocity *= Mathf.Exp(-8f * step);
                pushSeconds -= step;
            }

            view.SetMovement(navigation.MovementSpeed, clock.DeltaTime);
            switch (State)
            {
                case Phase.Entering:
                    navigation.MoveTo(meetingPoint);
                    if (navigation.HasReachedDestination || (transform.position - meetingPoint).sqrMagnitude < 2.25f)
                    {
                        State = Phase.Threatening;
                        navigation.Stop();
                        view.SetGear(gear);
                    }
                    else if (clock.Time >= entryDeadline) Leave(false);
                    break;
                case Phase.Threatening:
                    FacePlayer();
                    robbery.Tick(this);
                    break;
                case Phase.Fighting:
                    Fight();
                    break;
                case Phase.Leaving:
                    if (departure.HasReachedExit) lifetime.Despawn();
                    break;
            }
        }

        internal bool CanThreatenPlayer()
        {
            Vector3 eye = playerCamera.transform.position;
            return (eye - standingCollider.bounds.center).sqrMagnitude <= ThreatRange * ThreatRange && CanSee(eye);
        }

        internal void BeginFight()
        {
            if (State is not (Phase.Entering or Phase.Threatening)) return;
            State = Phase.Fighting;
            busyUntil = clock.Time + .6f;
            view.SetGear(gear);
            view.ShowHealth(true, CurrentHealth / maximumHealth);
        }

        internal void Leave(bool frightened)
        {
            if (State is Phase.Leaving or Phase.Down) return;
            State = Phase.Leaving;
            strikePending = false;
            view.SetGear(RobberGear.None);
            view.ShowHealth(false);
            departure.Begin(frightened ? runSpeed * 1.22f : runSpeed, 22f);
        }

        public void ReceiveHit(Hit hit)
        {
            health ??= new HealthModel(maximumHealth);
            if (!health.Damage(hit.Damage)) return;
            if (State is Phase.Entering or Phase.Threatening) robbery?.Escalate();
            strikePending = false;
            view.FlashHit();
            if (hit.FromPlayer) events.Publish(new EnemyHitConfirmed(health.IsDead));
            var knockback = hit.KnockbackVelocity;
            var impulse = new Vector3(knockback.X, knockback.Y, knockback.Z);
            if (health.IsDead)
            {
                State = Phase.Down;
                view.ShowHealth(false);
                ragdoll.Activate(navigation.ReleaseToPhysics(), impulse);
                robbery?.OnMemberDown(this);
                return;
            }

            view.ShowHealth(State == Phase.Fighting, health.Current / health.Maximum);
            navigation.Stop();
            view.PlayHit();
            pushVelocity = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(impulse, Vector3.up), 4f);
            if (pushVelocity.sqrMagnitude < .001f) pushVelocity = -transform.forward * 1.8f;
            pushSeconds = .19f;
            busyUntil = clock.Time + .57f;
            if (State == Phase.Leaving) navigation.Resume();
        }

        private void Fight()
        {
            Vector3 target = playerCamera.transform.position;
            float distance = Vector3.Distance(standingCollider.bounds.center, target);
            if (strikePending && clock.Time >= damageAt)
            {
                strikePending = false;
                if (distance <= strikeRange && CanSee(target))
                    stress.AddStress(strikeGear == RobberGear.Pistol ? shotStress : meleeStress);
            }
            if (clock.Time < busyUntil)
            {
                FacePlayer();
                return;
            }

            const float meleeRange = 3.35f;
            var attack = gear == RobberGear.Pistol && distance <= meleeRange ? RobberGear.None : gear;
            float range = attack == RobberGear.Pistol ? ThreatRange : meleeRange;
            if (distance > range || !CanSee(target))
            {
                view.SetGear(gear);
                navigation.SetSpeed(gear == RobberGear.Pistol ? aimedSpeed : runSpeed);
                Vector3 feet = player.transform.position;
                feet.y = playerCollider.bounds.min.y + .12f;
                navigation.MoveTo(feet);
                return;
            }

            navigation.Stop();
            FacePlayer();
            strikeGear = attack;
            strikeRange = range + .35f;
            strikePending = true;
            damageAt = clock.Time + (attack == RobberGear.Pistol ? .14f : .48f);
            busyUntil = clock.Time + (attack == RobberGear.Pistol ? 1.32f : 1.03f);
            view.SetGear(attack);
            view.Play(attack switch
            {
                RobberGear.Pistol => RobberView.RecoilState,
                RobberGear.Knife => RobberView.KnifeState,
                _ => RobberView.PunchState
            });
        }

        private bool CanSee(Vector3 target)
        {
            Vector3 origin = standingCollider.bounds.center + Vector3.up * standingCollider.bounds.extents.y * .40f;
            Vector3 ray = target - origin;
            int count = Physics.RaycastNonAlloc(origin, ray.normalized, sightHits, ray.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!sightHits[i].transform.IsChildOf(transform) && !sightHits[i].transform.IsChildOf(player.transform)) return false;
            return count < sightHits.Length;
        }

        private void FacePlayer()
        {
            Vector3 direction = Vector3.ProjectOnPlane(playerCamera.transform.position - transform.position, Vector3.up);
            if (direction.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 420f * clock.DeltaTime);
        }
    }
}
