using UnityEngine;
using UnityEngine.UI;

namespace UI.Hud
{
    /// <summary>
    /// Crisp vector lightning bolt graphic for the Energy Drink speed buff HUD icon.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SpeedBoltGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float w = r.width;
            float h = r.height;
            float x0 = r.x;
            float y0 = r.y;

            // Classic comic zigzag lightning bolt (2 overlapping triangles + quad = 7 vertices)
            Vector2 p0 = new(x0 + w * 0.58f, y0 + h * 0.98f); // top tip
            Vector2 p1 = new(x0 + w * 0.16f, y0 + h * 0.44f); // mid-left outer
            Vector2 p2 = new(x0 + w * 0.48f, y0 + h * 0.44f); // mid-center inner
            Vector2 p3 = new(x0 + w * 0.36f, y0 + h * 0.02f); // bottom tip
            Vector2 p4 = new(x0 + w * 0.84f, y0 + h * 0.56f); // mid-right outer
            Vector2 p5 = new(x0 + w * 0.52f, y0 + h * 0.56f); // mid-center upper

            Color32 col = color;
            AddVert(vh, p0, col);
            AddVert(vh, p1, col);
            AddVert(vh, p2, col);
            AddVert(vh, p3, col);
            AddVert(vh, p4, col);
            AddVert(vh, p5, col);

            // Upper shard: p0 -> p1 -> p5 and p1 -> p2 -> p5
            vh.AddTriangle(0, 1, 5);
            vh.AddTriangle(1, 2, 5);
            // Lower shard: p5 -> p2 -> p4 and p2 -> p3 -> p4
            vh.AddTriangle(5, 2, 4);
            vh.AddTriangle(2, 3, 4);
        }

        private static void AddVert(VertexHelper vh, Vector2 pos, Color32 col)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = pos;
            v.color = col;
            vh.AddVert(v);
        }
    }
}
