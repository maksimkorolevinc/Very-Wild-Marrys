using System;
using Core;
using GameEvents;
using UnityEngine;
namespace Infrastructure.Unity.GameEvents
{
    /// <summary>Authored world locations and the factory of an event's owned objects.</summary>
    public sealed class VolcanoEventScene : MonoBehaviour
    {
        [SerializeField] private Transform volcanoAnchor;
        [SerializeField] private Transform[] lavaLocations;
        [SerializeField] private Collider[] floorSurfaces;
        public Transform VolcanoAnchor=>volcanoAnchor;
        public Transform[] LavaLocations=>lavaLocations;
        public Collider[] FloorSurfaces=>floorSurfaces;
        public IGameEventEffectRun StartEffect(VolcanoEffect effect,IRandomSource random)
        {
            if(!isActiveAndEnabled || volcanoAnchor==null || lavaLocations==null || lavaLocations.Length==0 || floorSurfaces==null ||
                effect.VolcanoPrefab==null || effect.LavaPoolPrefab==null || effect.VolcanoPrefab.GetComponent<VolcanoEventView>()==null ||
                effect.LavaPoolPrefab.GetComponent<LavaPoolView>()==null) return null;
            var instance=Instantiate(effect.VolcanoPrefab,volcanoAnchor.position,volcanoAnchor.rotation,transform);
            try
            {
                var view=instance.GetComponent<VolcanoEventView>();
                view.Begin(effect,this,random); return new VolcanoRun(view);
            }
            catch { Destroy(instance); throw; }
        }
        private sealed class VolcanoRun : IGameEventEffectRun
        {
            private VolcanoEventView view;
            public VolcanoRun(VolcanoEventView view)=>this.view=view;
            public bool IsComplete=>view==null || !view.isActiveAndEnabled || view.IsComplete;
            public void Tick(float delta)=>view?.Tick(delta);
            public void SetPaused(bool paused)=>view?.SetPaused(paused);
            public void Complete()=>view?.Finish();
            public void Dispose() { if(view==null)return; view.Clear(); Destroy(view.gameObject); view=null; }
        }
    }
    public sealed class VolcanoEffectHandler : GameEventEffectHandler<VolcanoEffect>
    {
        private readonly VolcanoEventScene scene;
        private readonly IRandomSource random;
        public VolcanoEffectHandler(VolcanoEventScene scene,IRandomSource random) { this.scene=scene;this.random=random; }
        protected override IGameEventEffectRun Start(VolcanoEffect effect,float durationSeconds)=>scene.StartEffect(effect,random);
    }
}
