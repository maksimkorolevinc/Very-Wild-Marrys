using System;
using UnityEngine;

namespace Rendering.HoverOutline
{
    /// <summary>
    /// Небольшой runtime-registry между gameplay и URP Renderer Feature.
    ///
    /// HoverHighlightManager живёт в gameplay-коде и знает, НА КАКОЙ объект
    /// сейчас смотрит игрок. Renderer Feature, наоборот, вызывается самим URP
    /// и отвечает только за отрисовку. Этот registry позволяет им общаться без
    /// GameObject.Find, singleton'ов и прямой зависимости gameplay от render pass.
    /// </summary>
    public static class HoverOutlineRegistry
    {
        public readonly struct DrawItem
        {
            public readonly Renderer Renderer;
            public readonly int SubMeshCount;

            public DrawItem(Renderer renderer, int subMeshCount)
            {
                Renderer = renderer;
                SubMeshCount = Mathf.Max(1, subMeshCount);
            }
        }

        private static DrawItem[] drawItems = Array.Empty<DrawItem>();

        public static GameObject CurrentTarget { get; private set; }
        public static DrawItem[] DrawItems => drawItems;

        public static Color Color { get; private set; } = new(0.12f, 1f, 0.30f, 1f);
        public static float WidthPixels { get; private set; } = 4.5f;
        public static float Opacity { get; private set; } = 1f;
        public static float Softness { get; private set; } = 0.8f;
        public static float Intensity { get; private set; } = 1f;
        public static float FillOpacity { get; private set; } = 0.06f;

        /// <summary>
        /// Target remains selected during fade-in, including a frame with zero intensity.
        /// The renderer skips that invisible frame.
        /// </summary>
        public static bool HasTarget =>
            CurrentTarget != null &&
            drawItems != null &&
            drawItems.Length > 0;

        public static void SetTarget(GameObject target, Renderer[] renderers)
        {
            CurrentTarget = target;

            if (target == null || renderers == null || renderers.Length == 0)
            {
                drawItems = Array.Empty<DrawItem>();
                return;
            }

            // Snapshot создаётся только при СМЕНЕ highlighted-object, а не каждый
            // render frame. RenderGraph затем спокойно использует этот массив,
            // даже если gameplay сменит target уже на следующем кадре.
            drawItems = new DrawItem[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                drawItems[i] = new DrawItem(renderer, GetSubMeshCount(renderer));
            }
        }

        public static void SetVisuals(
            Color color,
            float widthPixels,
            float opacity,
            float softness,
            float intensity,
            float fillOpacity = 0.06f)
        {
            Color = color;
            WidthPixels = Mathf.Clamp(widthPixels, 0.5f, 16f);
            Opacity = Mathf.Clamp01(opacity);
            Softness = Mathf.Clamp01(softness);
            Intensity = Mathf.Max(0f, intensity);
            FillOpacity = Mathf.Clamp01(fillOpacity);
        }

        public static void SetIntensity(float intensity)
        {
            Intensity = Mathf.Max(0f, intensity);
        }

        public static void Clear()
        {
            CurrentTarget = null;
            drawItems = Array.Empty<DrawItem>();
            Intensity = 0f;
        }

        private static int GetSubMeshCount(Renderer renderer)
        {
            if (renderer == null)
                return 1;

            // MeshRenderer сам mesh не хранит — он лежит в MeshFilter.
            if (renderer is MeshRenderer)
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    return filter.sharedMesh.subMeshCount;
            }

            // Для персонажей / animated props mesh хранится прямо в SkinnedMeshRenderer.
            if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                return skinned.sharedMesh.subMeshCount;

            // Fallback для редких Renderer-типов.
            return Mathf.Max(1, renderer.sharedMaterials != null
                ? renderer.sharedMaterials.Length
                : 1);
        }
    }
}
