using Core;
using GameEvents;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.VFX;
namespace Infrastructure.Unity.GameEvents
{
    /// <summary>Owns rise, eruption VFX, arrival impulse and a private red volume.</summary>
    public sealed class VolcanoEventView : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField] private Transform craterAnchor;
        [SerializeField] private VisualEffect[] eruptionEffects;
        [SerializeField] private LavaField lava;
        [SerializeField] private CinemachineImpulseSource arrivalImpulse;
        [SerializeField] private Color colorFilter=new(1f,0.66f,0.58f);
        [SerializeField,Min(0.1f)] private float riseSeconds=2f,fadeSeconds=2f;
        [SerializeField,Min(1f)] private float riseDepth=110f;
        private Volume volume;
        private VolumeProfile profile;
        private CinemachineImpulseManager.ImpulseEvent impulse;
        private float impulseStarted,elapsed,outro,endingWeight,travelDepth;
        private Vector3 modelPosition,endingPosition;
        private bool ending,cleared,paused;
        public bool IsComplete=>cleared || ending && outro>=fadeSeconds;
        public float Elapsed=>elapsed;
        public float ColorWeight=>volume!=null?volume.weight:0f;
        public LavaField Lava=>lava;
        public int ArrivalCount {get;private set;}
        public void Begin(VolcanoEffect settings,VolcanoEventScene scene,IRandomSource random)
        {
            if(model==null || craterAnchor==null || lava==null || arrivalImpulse==null)throw new System.InvalidOperationException("Incomplete volcano presentation prefab.");
            var renderer=model.GetComponentInChildren<MeshRenderer>();travelDepth=Mathf.Max(riseDepth,renderer!=null?renderer.bounds.size.y+5f:riseDepth);
            modelPosition=model.localPosition;model.localPosition=modelPosition-Vector3.up*travelDepth;
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            var color=profile.Add<ColorAdjustments>(true);color.colorFilter.Override(colorFilter);color.contrast.Override(8f);
            var bloom=profile.Add<Bloom>(true);bloom.intensity.Override(1.25f);bloom.threshold.Override(0.85f);bloom.scatter.Override(0.7f);
            volume=gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.priority=50f;volume.sharedProfile=profile;volume.weight=0f;
            lava.Begin(settings,scene,random);
            foreach(var effect in eruptionEffects)if(effect!=null){effect.transform.position=craterAnchor.position;effect.pause=false;effect.Reinit();}
            impulseStarted=CinemachineImpulseManager.Instance.CurrentTime;
            impulse=arrivalImpulse.ImpulseDefinition.CreateAndReturnEvent(transform.position,arrivalImpulse.DefaultVelocity);
            if(impulse==null)throw new System.InvalidOperationException("Volcano arrival impulse was rejected by its definition.");ArrivalCount++;
        }
        public void Tick(float delta)
        {
            if(cleared || paused)return;
            elapsed+=delta;
            if(impulse!=null && CinemachineImpulseManager.Instance.CurrentTime-impulseStarted>=arrivalImpulse.ImpulseDefinition.ImpulseDuration)impulse=null;
            if(ending)
            {
                outro+=delta;float t=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(outro/fadeSeconds));
                volume.weight=endingWeight*(1f-t);model.localPosition=Vector3.Lerp(endingPosition,modelPosition-Vector3.up*travelDepth,t);
            }
            else
            {
                float t=1f-Mathf.Pow(1f-Mathf.Clamp01(elapsed/riseSeconds),3f);
                volume.weight=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(elapsed/1.5f));model.localPosition=Vector3.Lerp(modelPosition-Vector3.up*travelDepth,modelPosition,t);
                lava.Tick(delta);
            }
        }
        public void SetPaused(bool value)
        {
            paused=value;foreach(var effect in eruptionEffects)if(effect!=null)effect.pause=value;lava.SetPaused(value);
        }
        public void Finish()
        {
            if(cleared || ending)return;ending=true;endingWeight=volume.weight;endingPosition=model.localPosition;lava.Finish();
            foreach(var effect in eruptionEffects)if(effect!=null)effect.Stop();
        }
        public void Clear()
        {
            if(cleared)return;cleared=true;
            if(impulse!=null && CinemachineImpulseManager.Instance.CurrentTime-impulseStarted<arrivalImpulse.ImpulseDefinition.ImpulseDuration)
                impulse.Cancel(CinemachineImpulseManager.Instance.CurrentTime,true);
            impulse=null;
            if(volume!=null){volume.weight=0f;volume.sharedProfile=null;}
            if(profile!=null){foreach(var component in profile.components)Destroy(component);profile.components.Clear();Destroy(profile);profile=null;}
            lava?.Clear();foreach(var effect in eruptionEffects)if(effect!=null){effect.Stop();effect.enabled=false;}
        }
        private void OnDisable()=>Clear();
        private void OnDestroy()=>Clear();
    }
}
