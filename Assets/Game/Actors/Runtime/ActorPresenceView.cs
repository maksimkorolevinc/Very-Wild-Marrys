using System.Collections.Generic;
using UnityEngine;
namespace Actors
{
    /// <summary>Temporarily hides an actor at home while its route remains alive.</summary>
    public sealed class ActorPresenceView : MonoBehaviour
    {
        private readonly Dictionary<Renderer, bool> renderers = new();
        private readonly Dictionary<Collider, bool> colliders = new();
        private readonly Dictionary<Canvas, bool> canvases = new();
        private bool hidden;
        public void SetVisible(bool visible)
        {
            if (visible == !hidden) return;
            hidden = !visible;
            if (hidden)
            {
                foreach (var renderer in GetComponentsInChildren<Renderer>(true)) { renderers[renderer] = renderer.enabled; renderer.enabled = false; }
                foreach (var collider in GetComponentsInChildren<Collider>(true)) { colliders[collider] = collider.enabled; collider.enabled = false; }
                foreach (var canvas in GetComponentsInChildren<Canvas>(true)) { canvases[canvas] = canvas.enabled; canvas.enabled = false; }
            }
            else
            {
                foreach (var pair in renderers) if (pair.Key != null) pair.Key.enabled = pair.Value;
                foreach (var pair in colliders) if (pair.Key != null) pair.Key.enabled = pair.Value;
                foreach (var pair in canvases) if (pair.Key != null) pair.Key.enabled = pair.Value;
                renderers.Clear(); colliders.Clear(); canvases.Clear();
            }
        }
        private void OnDisable() => SetVisible(true);
    }
}
