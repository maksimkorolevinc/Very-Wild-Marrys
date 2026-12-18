using System.Collections.Generic;
using Core;
using GameEvents;
using UnityEngine;
namespace Infrastructure.Unity.GameEvents
{
    /// <summary>Owns pool spawning and one deduplicated box-damage pass for the field.</summary>
    public sealed class LavaField : MonoBehaviour
    {
        private readonly List<LavaPoolView> pools=new();
        private readonly HashSet<BoxHealth> boxes=new();
        private readonly List<Transform> locations=new();
        private VolcanoEffect settings;
        private VolcanoEventScene scene;
        private IRandomSource random;
        private float spawnElapsed,damageElapsed;
        private bool finished;
        public int PoolCount=>pools.Count;
        public IReadOnlyList<LavaPoolView> Pools=>pools;
        public void Begin(VolcanoEffect settings,VolcanoEventScene scene,IRandomSource random)
        {
            this.settings=settings;this.scene=scene;this.random=random;
            locations.AddRange(scene.LavaLocations);
            for(int i=locations.Count-1;i>0;i--) { int j=random.Range(0,i+1); (locations[i],locations[j])=(locations[j],locations[i]); }
        }
        public void Tick(float delta)
        {
            if(finished || settings==null)return;
            spawnElapsed+=delta;damageElapsed+=delta;
            while(spawnElapsed>=settings.PoolIntervalSeconds && pools.Count<settings.MaximumPools && locations.Count>0)
            { spawnElapsed-=settings.PoolIntervalSeconds; SpawnNext(); }
            while(damageElapsed>=settings.DamageIntervalSeconds)
            {
                damageElapsed-=settings.DamageIntervalSeconds;boxes.Clear();
                foreach(var pool in pools) if(pool!=null)pool.CollectBoxes(boxes);
                foreach(var box in boxes)if(box!=null)box.TakeDamage(settings.DamagePerSecond*settings.DamageIntervalSeconds);
            }
        }
        private void SpawnNext()
        {
            var location=locations[locations.Count-1];locations.RemoveAt(locations.Count-1);
            if(location==null)return;
            var ray=new Ray(location.position+Vector3.up*3f,Vector3.down);
            foreach(var floor in scene.FloorSurfaces)
                if(floor!=null && floor.enabled && floor.Raycast(ray,out var hit,6f))
                {
                    var instance=Instantiate(settings.LavaPoolPrefab,hit.point+hit.normal*0.035f,Quaternion.identity,transform);
                    var pool=instance.GetComponent<LavaPoolView>();
                    pool.Begin(random.Range(settings.PoolRadius.x,settings.PoolRadius.y));pools.Add(pool);return;
                }
        }
        public void SetPaused(bool paused) { foreach(var pool in pools)if(pool!=null)pool.SetPaused(paused); }
        public void Finish() { finished=true;boxes.Clear();foreach(var pool in pools)if(pool!=null)pool.StopEffects(); }
        public void Clear() { Finish();foreach(var pool in pools)if(pool!=null)Destroy(pool.gameObject);pools.Clear();locations.Clear(); }
        private void OnDisable()=>Finish();
        private void OnDestroy()=>Clear();
    }
}
