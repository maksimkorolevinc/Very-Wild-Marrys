using UnityEngine;
namespace WorldCleaning
{
    [CreateAssetMenu(menuName = "Game/World/Customer Dirt")]
    public sealed class DirtSpawnSettings : ScriptableObject
    {
        [SerializeField] private DirtPatch prefab;
        [SerializeField, Range(0f, 1f)] private float customerChance = 0.1f;
        [SerializeField] private Vector2 walkingDistance = new(1f, 3f);
        [SerializeField, Min(0.1f)] private float cleaningSeconds = 3f;
        public DirtPatch Prefab => prefab;
        public float CustomerChance => customerChance;
        public Vector2 WalkingDistance => walkingDistance;
        public float CleaningSeconds => cleaningSeconds;
    }
}
