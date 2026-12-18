using UnityEngine;

namespace Rendering.HoverOutline
{
    /// <summary>Authored model selection when an interaction lives outside its visible model.</summary>
    public sealed class HoverHighlightTarget : MonoBehaviour
    {
        [SerializeField] private Renderer[] renderers;
        public Renderer[] Renderers => renderers;
    }
}
