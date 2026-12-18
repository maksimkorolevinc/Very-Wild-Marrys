using UnityEngine;
using UnityEngine.UI;
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ActionResultGraphic : MaskableGraphic
{
    [SerializeField] private ActionFeedbackResult result;
    [SerializeField, Range(0f, 1f)] private float progress = 1f;
    [SerializeField, Min(1f)] private float thickness = 5f;
    public float Progress { get => progress; set { progress = Mathf.Clamp01(value); SetVerticesDirty(); } }
    public ActionFeedbackResult Result { get => result; set { result = value; SetVerticesDirty(); } }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        if (result == ActionFeedbackResult.Failure)
        {
            Vector2 offset = new(0.28f * rect.width, 0.28f * rect.height);
            Vector2 firstStart = rect.center - offset, firstEnd = rect.center + offset;
            Vector2 secondStart = rect.center + new Vector2(-offset.x, offset.y);
            Vector2 secondEnd = rect.center + new Vector2(offset.x, -offset.y);
            Line(mesh, firstStart, Vector2.Lerp(firstStart, firstEnd, Mathf.Clamp01(progress * 2f)));
            if (progress > 0.5f) Line(mesh, secondStart, Vector2.Lerp(secondStart, secondEnd, (progress - 0.5f) * 2f));
            return;
        }
        Vector2 first = rect.center + new Vector2(-0.32f * rect.width, 0f);
        Vector2 corner = rect.center + new Vector2(-0.09f * rect.width, -0.22f * rect.height);
        Vector2 end = rect.center + new Vector2(0.34f * rect.width, 0.26f * rect.height);
        Line(mesh, first, Vector2.Lerp(first, corner, Mathf.Clamp01(progress / 0.35f)));
        if (progress > 0.35f) Line(mesh, corner, Vector2.Lerp(corner, end, (progress - 0.35f) / 0.65f));
    }
    private void Line(VertexHelper mesh, Vector2 start, Vector2 end)
    {
        if ((end - start).sqrMagnitude < 0.0001f) return;
        Vector2 normal = new Vector2(-(end - start).y, (end - start).x).normalized * thickness * 0.5f;
        int index = mesh.currentVertCount;
        mesh.AddVert(start - normal, color, Vector2.zero); mesh.AddVert(start + normal, color, Vector2.zero);
        mesh.AddVert(end + normal, color, Vector2.zero); mesh.AddVert(end - normal, color, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2); mesh.AddTriangle(index, index + 2, index + 3);
    }
}
public enum ActionFeedbackResult { Success, Failure }
