using Actors;
using Core;
using UnityEngine;
using UnityEngine.AI;

namespace Infrastructure.Unity
{
    /// <summary>
    /// Unity implementation of navigation queries. NavigationMotor owns the agent;
    /// this service only answers path/reachability questions and mutates nothing.
    /// </summary>
    public sealed class UnityNavigationQuery : INavigationQuery
    {
        public bool TryResolveReachablePoint(
            Vector3 origin,
            Vector3 requested,
            int areaMask,
            out Vector3 resolved)
        {
            if (TryCandidate(origin, requested, 1.25f, areaMask, out resolved))
                return true;

            const int directions = 12;
            float[] radii = { 1.5f, 2.5f, 3.5f, 5f };

            for (int r = 0; r < radii.Length; r++)
            {
                float radius = radii[r];

                for (int i = 0; i < directions; i++)
                {
                    float angle = i * Mathf.PI * 2f / directions;
                    Vector3 candidate = requested + new Vector3(
                        Mathf.Cos(angle) * radius,
                        0f,
                        Mathf.Sin(angle) * radius);

                    if (TryCandidate(origin, candidate, 1f, areaMask, out resolved))
                        return true;
                }
            }

            resolved = requested;
            return false;
        }

        public bool TryGetRandomReachablePoint(
            Vector3 origin,
            Vector3 center,
            float minRadius,
            float maxRadius,
            int areaMask,
            IRandomSource random,
            out Vector3 destination,
            int attempts = 12)
        {
            destination = origin;
            if (random == null)
                return false;

            float min = Mathf.Max(0f, Mathf.Min(minRadius, maxRadius));
            float max = Mathf.Max(min + 0.1f, Mathf.Max(minRadius, maxRadius));
            int safeAttempts = Mathf.Clamp(attempts, 1, 32);

            for (int i = 0; i < safeAttempts; i++)
            {
                float angle = random.Range(0f, Mathf.PI * 2f);
                float distance = random.Range(min, max);
                Vector3 candidate = center + new Vector3(
                    Mathf.Cos(angle) * distance,
                    0f,
                    Mathf.Sin(angle) * distance);

                if (TryCandidate(origin, candidate, 2f, areaMask, out destination))
                    return true;
            }

            return false;
        }

        private static bool TryCandidate(
            Vector3 origin,
            Vector3 candidate,
            float sampleRadius,
            int areaMask,
            out Vector3 resolved)
        {
            resolved = candidate;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, sampleRadius, areaMask))
                return false;

            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(origin, hit.position, areaMask, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                return false;

            resolved = hit.position;
            return true;
        }
    }
}
