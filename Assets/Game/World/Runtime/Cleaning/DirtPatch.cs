using System;
using Core;
using Interaction;
using UnityEngine;
namespace WorldCleaning
{
    [RequireComponent(typeof(DirtDecalView))]
    public sealed class DirtPatch : MonoBehaviour, ICleanable
    {
        [SerializeField, Min(0.1f)] private float cleaningSeconds = 3f;
        private DirtDecalView view;
        private IDomainEventBus events;
        private float elapsed;
        private bool active;
        public float Progress => Mathf.Clamp01(elapsed / cleaningSeconds);
        public bool CanClean => active && isActiveAndEnabled && Progress < 1f;
        public event Action<DirtPatch> Cleaned;
        private void Awake() => view = GetComponent<DirtDecalView>();
        public void BeginSession(IDomainEventBus eventBus, float duration)
        {
            events = eventBus; cleaningSeconds = Mathf.Max(0.1f, duration);
            elapsed = 0f; active = true; gameObject.SetActive(true);
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = true;
            view.ShowProgress(0f);
        }
        public bool Clean(float seconds)
        {
            if (!CanClean || seconds <= 0f) return false;
            elapsed = Mathf.Min(cleaningSeconds, elapsed + seconds);
            view.ShowProgress(Progress);
            if (Progress < 1f) return false;
            active = false;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            gameObject.SetActive(false);
            events?.Publish(new DirtCleanedEvent());
            Cleaned?.Invoke(this);
            return true;
        }
        public void EndSession() { active = false; gameObject.SetActive(false); }
    }
}
