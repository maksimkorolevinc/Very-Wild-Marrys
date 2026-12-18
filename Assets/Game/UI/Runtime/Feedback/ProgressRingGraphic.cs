using UnityEngine;
using UnityEngine.UI;
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ProgressRingGraphic : MaskableGraphic
{
    [SerializeField, Range(0f, 1f)] private float progress = 1f;
    [SerializeField, Min(1f)] private float thickness = 3f;
    public float Progress { get => progress; set { progress = Mathf.Clamp01(value); SetVerticesDirty(); } }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear(); if (progress <= 0f) return;
        float outer = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
        float inner = Mathf.Max(0f, outer - thickness);
        int steps = Mathf.Max(1, Mathf.CeilToInt(96 * progress));
        Vector2 center = rectTransform.rect.center;
        for (int step = 0; step <= steps; step++)
        {
            float angle = Mathf.PI * 0.5f - progress * Mathf.PI * 2f * step / steps;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.AddVert(center + direction * inner, color, Vector2.zero);
            mesh.AddVert(center + direction * outer, color, Vector2.one);
            if (step == 0) continue;
            int index = step * 2;
            mesh.AddTriangle(index - 2, index - 1, index); mesh.AddTriangle(index, index - 1, index + 1);
        }
    }
}
