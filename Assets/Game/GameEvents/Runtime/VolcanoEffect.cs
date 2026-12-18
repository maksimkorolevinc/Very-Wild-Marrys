using UnityEngine;
namespace GameEvents
{
    [CreateAssetMenu(fileName="VolcanoEffect",menuName="Very Wild Marry's/Game Events/Effects/Volcano")]
    public sealed class VolcanoEffect : GameEventEffect
    {
        [SerializeField] private GameObject volcanoPrefab, lavaPoolPrefab;
        [SerializeField,Range(1,32)] private int maximumPools=8;
        [SerializeField,Min(0.1f)] private float poolIntervalSeconds=3f;
        [SerializeField,Min(0.05f)] private float damageIntervalSeconds=0.5f;
        [SerializeField,Min(0f)] private float damagePerSecond=10f;
        [SerializeField] private Vector2 poolRadius=new(0.9f,1.35f);
        public GameObject VolcanoPrefab=>volcanoPrefab;
        public GameObject LavaPoolPrefab=>lavaPoolPrefab;
        public int MaximumPools=>Mathf.Max(1,maximumPools);
        public float PoolIntervalSeconds=>Mathf.Max(0.1f,poolIntervalSeconds);
        public float DamageIntervalSeconds=>Mathf.Max(0.05f,damageIntervalSeconds);
        public float DamagePerSecond=>Mathf.Max(0f,damagePerSecond);
        public Vector2 PoolRadius=>new(Mathf.Max(0.1f,poolRadius.x),Mathf.Max(poolRadius.x,poolRadius.y));
    }
}
