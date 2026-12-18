using UnityEngine;

namespace Rendering.HoverOutline
{
    /// <summary>Conservative, pixel-aligned projection of the highlighted renderers.</summary>
    internal readonly struct HoverOutlineRegion
    {
        private const int SizeStep = 32;

        public Vector2Int Size { get; }
        public Vector4 ClipRect { get; }
        public Vector4 Crop { get; }

        private HoverOutlineRegion(RectInt pixels, Vector2Int screen)
        {
            Size = pixels.size;
            Vector2 min = new Vector2((float)pixels.xMin / screen.x, (float)pixels.yMin / screen.y) * 2f - Vector2.one;
            Vector2 max = new Vector2((float)pixels.xMax / screen.x, (float)pixels.yMax / screen.y) * 2f - Vector2.one;
            ClipRect = new Vector4(min.x, min.y, max.x, max.y);

            // Remap this rectangle's clip coordinates to [-1, 1] for the small mask viewport.
            Vector2 scale = new(2f / (max.x - min.x), 2f / (max.y - min.y));
            Vector2 bias = -(max + min) * .5f * scale;
            Crop = new Vector4(scale.x, scale.y, bias.x, bias.y);
        }

        public static bool TryCreate(Bounds bounds, Matrix4x4 viewProjection, Vector2Int screen, float outlineWidth, out HoverOutlineRegion region)
        {
            region = default;
            if (screen.x <= 0 || screen.y <= 0)
                return false;

            var min = Vector2.one * float.PositiveInfinity;
            var max = Vector2.one * float.NegativeInfinity;
            bool anyInFront = false;
            bool crossesNearPlane = false;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (i & 1) == 0 ? -1 : 1,
                    (i & 2) == 0 ? -1 : 1,
                    (i & 4) == 0 ? -1 : 1));
                Vector4 clip = viewProjection * new Vector4(corner.x, corner.y, corner.z, 1f);
                if (clip.w <= 0f || clip.z < -clip.w)
                {
                    crossesNearPlane = true;
                    continue;
                }

                anyInFront = true;
                Vector2 pixel = (new Vector2(clip.x, clip.y) * (.5f / clip.w) + Vector2.one * .5f) * (Vector2)screen;
                min = Vector2.Min(min, pixel);
                max = Vector2.Max(max, pixel);
            }

            if (!anyInFront)
                return false;

            if (crossesNearPlane)
            {
                // A perspective divide across the near plane can underestimate the silhouette.
                region = new HoverOutlineRegion(new RectInt(Vector2Int.zero, screen), screen);
                return true;
            }

            float padding = Mathf.Ceil(outlineWidth) + 2f;
            Vector2 screenMax = screen;
            var start = Vector2Int.FloorToInt(Vector2.Max(Vector2.zero, Vector2.Min(screenMax, min - Vector2.one * padding)));
            var end = Vector2Int.CeilToInt(Vector2.Max(Vector2.zero, Vector2.Min(screenMax, max + Vector2.one * padding)));
            if (end.x <= start.x || end.y <= start.y)
                return false;

            // Reuse render graph textures as the camera moves. Keep the viewport's pixel density.
            Vector2Int size = end - start;
            size.x = Mathf.Min(screen.x, RoundSize(size.x));
            size.y = Mathf.Min(screen.y, RoundSize(size.y));
            start = Vector2Int.Min(start, screen - size);
            region = new HoverOutlineRegion(new RectInt(start, size), screen);
            return true;
        }

        private static int RoundSize(int pixels) => ((pixels + SizeStep - 1) / SizeStep) * SizeStep;
    }
}
