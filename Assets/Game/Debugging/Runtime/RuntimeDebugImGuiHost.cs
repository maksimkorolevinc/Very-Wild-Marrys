using System;
using UnityEngine;

namespace Debugging
{
    /// <summary>
    /// Isolated IMGUI host enabled only while RuntimeDebugOverlay is visible.
    /// Keeping this component disabled while hidden eliminates per-frame Unity IMGUI
    /// layout/repaint overhead and GUIUtility.BeginGUI GC allocations.
    /// </summary>
    internal sealed class RuntimeDebugImGuiHost : MonoBehaviour
    {
        private Action _onGuiCallback;

        public void Bind(Action onGuiCallback)
        {
            _onGuiCallback = onGuiCallback;
        }

        private void OnGUI()
        {
            _onGuiCallback?.Invoke();
        }
    }
}
