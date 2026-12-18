using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;
namespace Infrastructure.Unity.GameEvents
{
    public sealed class LavaPoolView : MonoBehaviour
    {
        [SerializeField] private VisualEffect[] effects;
        [SerializeField] private MeshRenderer surface;
        [SerializeField] private Light glow;
        private float radius;
        private readonly Collider[] overlapBuffer = new Collider[32];
        public float Radius=>radius;
        public void Begin(float size)
        {
            radius=size; transform.localScale=Vector3.one*radius;
            if(glow!=null)glow.range=3f;
            foreach(var effect in effects) if(effect!=null) { effect.pause=false; effect.Reinit(); }
        }
        public void CollectBoxes(HashSet<BoxHealth> boxes)
        {
            Vector3 center = transform.position + Vector3.up * 0.3f;
            int count = Physics.OverlapBoxNonAlloc(center, new Vector3(radius, 0.35f, radius), overlapBuffer, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            float sqrRadius = radius * radius;
            for (int i = 0; i < count; i++)
            {
                var collider = overlapBuffer[i];
                if (collider == null) continue;
                var health = collider.GetComponentInParent<BoxHealth>();
                if (health == null || !health.isActiveAndEnabled || health.Model.IsDead) continue;
                var closest = collider.ClosestPoint(center);
                var horizontal = Vector3.ProjectOnPlane(closest - transform.position, Vector3.up);
                if (horizontal.sqrMagnitude <= sqrRadius) boxes.Add(health);
            }
        }
        public void SetPaused(bool paused) { foreach(var effect in effects) if(effect!=null)effect.pause=paused; }
        public void StopEffects() { foreach(var effect in effects) if(effect!=null)effect.Stop(); }
    }
}
