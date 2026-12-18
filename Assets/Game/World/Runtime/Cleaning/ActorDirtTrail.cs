using Actors;
using Core;
using UnityEngine;
using VContainer;
namespace WorldCleaning
{
    /// <summary>A configured actor may leave one patch while actually walking on an allowed floor.</summary>
    public sealed class ActorDirtTrail : MonoBehaviour
    {
        [SerializeField] private DirtSpawnSettings settings;
        private NavigationMotor navigation;
        private DirtSpawner dirt;
        private IRandomSource random;
        private Vector3 previous;
        private float walked, requiredDistance;
        private bool selected, emitted;
        [Inject] public void Construct(DirtSpawner spawner, IRandomSource source) { dirt = spawner; random = source; }
        private void Awake() => navigation = GetComponent<NavigationMotor>();
        private void Start()
        {
            previous = transform.position;
            selected = settings != null && random != null && random.Value01() < settings.CustomerChance;
            if (selected) requiredDistance = random.Range(settings.WalkingDistance.x, settings.WalkingDistance.y);
        }
        private void Update()
        {
            var position = transform.position;
            float step = Vector3.ProjectOnPlane(position - previous, Vector3.up).magnitude;
            previous = position;
            if (!selected || emitted || navigation == null || navigation.IsPaused || navigation.MovementSpeed < 0.05f ||
                step > 2f || dirt == null || !dirt.TryGetFloor(position, out _)) return;
            walked += step;
            if (walked >= requiredDistance && dirt.TrySpawn(position, random.Range(0f, 360f))) emitted = true;
        }
    }
}
