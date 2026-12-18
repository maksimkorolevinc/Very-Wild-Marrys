using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Unity perception adapter. It owns the knowledge of Camera/Physics so ActorBrain
    /// only asks the semantic question "can the player currently see me?".
    /// </summary>
    public sealed class ActorVisibilitySensor : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        private Camera cachedFallbackCamera;

        public bool IsVisible(Transform target, float fieldOfViewDegrees, float maxDistance)
        {
            if (target == null)
                return false;

            Camera camera = playerCamera;
            if (camera == null)
            {
                if (cachedFallbackCamera == null)
                    cachedFallbackCamera = Camera.main;
                camera = cachedFallbackCamera;
            }
            if (camera == null)
                return false;

            Transform view = camera.transform;
            Vector3 toTarget = target.position - view.position;
            float distance = toTarget.magnitude;

            if (distance <= 0.001f || distance > maxDistance)
                return false;

            Vector3 direction = toTarget / distance;
            if (Vector3.Angle(view.forward, direction) >= fieldOfViewDegrees * 0.5f)
                return false;

            if (!Physics.Raycast(view.position, direction, out RaycastHit hit, distance))
                return false;

            return hit.transform == target || hit.transform.IsChildOf(target);
        }
    }
}
