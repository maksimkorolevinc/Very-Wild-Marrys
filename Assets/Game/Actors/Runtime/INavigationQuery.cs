using Core;
using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Pure navigation question asked by Actor behaviour. It deliberately exposes
    /// no NavMeshAgent and no Unity NavMesh API. Implementations may use NavMesh,
    /// a grid, authored graph or a test fake without changing ActorBrain.
    /// </summary>
    public interface INavigationQuery
    {
        bool TryResolveReachablePoint(
            Vector3 origin,
            Vector3 requested,
            int areaMask,
            out Vector3 resolved);

        bool TryGetRandomReachablePoint(
            Vector3 origin,
            Vector3 center,
            float minRadius,
            float maxRadius,
            int areaMask,
            IRandomSource random,
            out Vector3 destination,
            int attempts = 12);
    }
}
