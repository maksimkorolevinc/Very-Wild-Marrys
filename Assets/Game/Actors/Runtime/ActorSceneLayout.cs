using System;
using UnityEngine;
namespace Actors
{
    public sealed class ActorSceneLayout : MonoBehaviour
    {
        [Serializable] public struct SpotGroup { public ActorSpotCategory category; public Transform[] points; }
        [SerializeField] private SpotGroup[] groups = Array.Empty<SpotGroup>();
        public Transform[] GetPoints(ActorSpotCategory category)
        {
            foreach (var group in groups) if (group.category == category) return group.points ?? Array.Empty<Transform>();
            return Array.Empty<Transform>();
        }
    }
}
