using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Delivery
{
    internal sealed class TruckSkidTracks
    {
        private const float HoldSeconds = 3f;
        private const float LifeSeconds = 6.5f;

        private sealed class Stroke
        {
            public LineRenderer Line;
            public float LastContact;
        }

        private struct WheelContact
        {
            public bool HasPoint;
            public Vector3 Point;
            public Stroke Stroke;
        }

        private readonly Transform worldParent;
        private readonly Material material;
        private readonly WheelContact[] contacts;
        private readonly List<Stroke> strokes = new();
        private float time;

        public TruckSkidTracks(Transform worldParent, Material material, int wheelCount)
        {
            this.worldParent = worldParent;
            this.material = material;
            contacts = new WheelContact[wheelCount];
        }

        public void AddContact(int wheel, Vector3 position, Vector3 groundNormal)
        {
            ref var contact = ref contacts[wheel];
            Vector3 point = position + groundNormal * 0.023f;
            Vector3 delta = point - contact.Point;
            if (!contact.HasPoint || delta.sqrMagnitude > 2.25f || Mathf.Abs(delta.y) > 0.15f)
            {
                contact = new WheelContact { HasPoint = true, Point = point };
                return;
            }
            if (delta.sqrMagnitude < 0.0225f) return;

            var stroke = contact.Stroke;
            if (stroke == null || stroke.Line == null || stroke.Line.positionCount >= 96)
            {
                if (strokes.Count >= 12) return;
                stroke = CreateStroke(contact.Point);
                contact.Stroke = stroke;
            }

            var line = stroke.Line;
            int index = line.positionCount++;
            line.SetPosition(index, point);
            stroke.LastContact = time;
            contact.Point = point;
        }

        public void EndContact(int wheel) => contacts[wheel] = default;

        public void Tick(float delta)
        {
            time += delta;
            for (int i = strokes.Count - 1; i >= 0; i--)
            {
                var stroke = strokes[i];
                float age = time - stroke.LastContact;
                if (age >= LifeSeconds || stroke.Line == null)
                {
                    Remove(stroke);
                    strokes.RemoveAt(i);
                    continue;
                }

                float opacity = 1f - Mathf.SmoothStep(0f, 1f, (age - HoldSeconds) / (LifeSeconds - HoldSeconds));
                stroke.Line.startColor = new Color(1, 1, 1, 0.73f * opacity);
                stroke.Line.endColor = new Color(1, 1, 1, 0.88f * opacity);
            }
        }

        public void Clear()
        {
            foreach (var stroke in strokes) Remove(stroke);
            strokes.Clear();
            System.Array.Clear(contacts, 0, contacts.Length);
            time = 0f;
        }

        private Stroke CreateStroke(Vector3 firstPoint)
        {
            var node = new GameObject("Truck Skid Mark");
            node.transform.SetParent(worldParent, false);
            node.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var line = node.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Tile;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.widthMultiplier = 0.51f;
            line.numCornerVertices = 2;
            line.positionCount = 1;
            line.SetPosition(0, firstPoint);
            var stroke = new Stroke { Line = line, LastContact = time };
            strokes.Add(stroke);
            return stroke;
        }

        private static void Remove(Stroke stroke)
        {
            if (stroke.Line == null) return;
            stroke.Line.enabled = false;
            Object.Destroy(stroke.Line.gameObject);
        }
    }
}
