using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure.Unity.Interaction
{
    /// <summary>Releases world physics and owns collision suppression until it clears the thrower.</summary>
    public sealed class WorldThrowMotion : MonoBehaviour
    {
        private readonly List<Collider> ignored = new();
        private Collider thrower;

        public static void Launch(GameObject item, Vector3 origin, Vector3 velocity, Collider ignore = null, Ray? aim = null)
        {
            if (item == null || !item.TryGetComponent<Rigidbody>(out var body)) return;
            var motion = item.GetComponent<WorldThrowMotion>() ?? item.AddComponent<WorldThrowMotion>();
            motion.RestoreCollisions();
            item.transform.SetParent(null, true);
            item.transform.position = origin;
            var colliders = aim.HasValue || ignore != null ? item.GetComponentsInChildren<Collider>(true) : null;
            if (aim is Ray aimRay)
            {
                origin = ResolveAimedOrigin(origin, aimRay, body, colliders, ignore);
                item.transform.position = origin;
            }
            body.position = origin;
            body.isKinematic = false;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.zero;
            motion.thrower = ignore;
            if (ignore == null) return;
            foreach (var collider in colliders)
            {
                if (collider == ignore || Physics.GetIgnoreCollision(collider, ignore)) continue;
                Physics.IgnoreCollision(collider, ignore, true);
                motion.ignored.Add(collider);
            }
        }

        private static Vector3 ResolveAimedOrigin(Vector3 heldOrigin, Ray aim, Rigidbody body, Collider[] colliders, Collider ignore)
        {
            float depth = Vector3.Dot(heldOrigin - aim.origin, aim.direction);
            if (depth <= 0f) return heldOrigin;

            // Equipment may just have been activated and moved out of its mount.
            Physics.SyncTransforms();
            Bounds bounds = default;
            bool hasBounds = false;
            foreach (var collider in colliders)
            {
                if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != body) continue;
                var shape = collider.bounds;
                if (shape.size.sqrMagnitude == 0f) continue;
                if (hasBounds) bounds.Encapsulate(shape);
                else bounds = shape;
                hasBounds = true;
            }
            if (!hasBounds) return aim.GetPoint(depth);

            Vector3 centerOffset = bounds.center - heldOrigin;
            float safeDepth = depth;
            var hits = Physics.BoxCastAll(aim.origin + centerOffset, bounds.extents, aim.direction,
                Quaternion.identity, depth, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                var obstacle = hit.collider;
                if (obstacle == null || obstacle == ignore || obstacle.attachedRigidbody == body ||
                    Physics.GetIgnoreLayerCollision(body.gameObject.layer, obstacle.gameObject.layer))
                    continue;

                safeDepth = Mathf.Min(safeDepth, hit.distance - Physics.defaultContactOffset);
            }
            return safeDepth > 0f ? aim.GetPoint(safeDepth) : heldOrigin;
        }

        private void FixedUpdate()
        {
            if (thrower == null || !thrower.enabled || !thrower.gameObject.activeInHierarchy)
            { RestoreCollisions(); return; }
            foreach (var collider in ignored)
                if (collider != null && collider.enabled && collider.bounds.Intersects(thrower.bounds)) return;
            RestoreCollisions();
        }

        private void RestoreCollisions()
        {
            if (thrower != null)
                foreach (var collider in ignored)
                    if (collider != null) Physics.IgnoreCollision(collider, thrower, false);
            ignored.Clear(); thrower = null;
        }
        private void OnDisable() => RestoreCollisions();
        private void OnDestroy() => RestoreCollisions();
    }
}
