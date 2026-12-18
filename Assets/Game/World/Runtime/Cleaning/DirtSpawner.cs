using System.Collections.Generic;
using Core;
using GameFlow;
using UnityEngine;
using VContainer;
namespace WorldCleaning
{
    /// <summary>Owns floor placement and dirt lifetime for one game session.</summary>
    public sealed class DirtSpawner : MonoBehaviour, IGameSessionFeature
    {
        [SerializeField] private DirtSpawnSettings settings;
        [SerializeField] private Collider[] floorSurfaces;
        [SerializeField] private DirtPatch[] initialPatches;
        private readonly List<DirtPatch> spawned = new();
        private IDomainEventBus events;
        private bool running, paused;
        public DirtSpawnSettings Settings => settings;
        public int SpawnedCount => spawned.Count;
        [Inject] public void Construct(IDomainEventBus eventBus) => events = eventBus;
        public bool TryGetFloor(Vector3 position, out RaycastHit floor)
        {
            floor = default;
            if (!running || paused || floorSurfaces == null) return false;
            var ray = new Ray(position + Vector3.up * 2f, Vector3.down);
            float nearest = float.PositiveInfinity;
            foreach (var surface in floorSurfaces)
                if (surface != null && surface.enabled && surface.Raycast(ray, out var hit, 5f) && hit.distance < nearest)
                { floor = hit; nearest = hit.distance; }
            return nearest < float.PositiveInfinity;
        }
        public bool TrySpawn(Vector3 position, float yaw)
        {
            if (settings == null || settings.Prefab == null || !TryGetFloor(position, out var floor)) return false;
            // Projector forward points down, and its depth starts just above the floor.
            var rotation = Quaternion.FromToRotation(Vector3.forward, -floor.normal) * Quaternion.Euler(0f, 0f, yaw);
            var patch = Instantiate(settings.Prefab, floor.point + floor.normal * 0.25f, rotation, transform);
            patch.Cleaned += ReleasePatch;
            patch.BeginSession(events, settings.CleaningSeconds); spawned.Add(patch);
            return true;
        }
        public void StartSession()
        {
            StopSession(); running = true;
            if (initialPatches != null) foreach (var patch in initialPatches)
                if (patch != null) patch.BeginSession(events, settings != null ? settings.CleaningSeconds : 3f);
        }
        public void PauseSession() => paused = true;
        public void ResumeSession() => paused = false;
        public void StopSession()
        {
            running = paused = false;
            foreach (var patch in spawned) if (patch != null)
            {
                patch.Cleaned -= ReleasePatch; patch.EndSession(); Destroy(patch.gameObject);
            }
            spawned.Clear();
            if (initialPatches != null) foreach (var patch in initialPatches) if (patch != null) patch.EndSession();
        }
        private void OnDestroy() => StopSession();
        private void ReleasePatch(DirtPatch patch)
        {
            patch.Cleaned -= ReleasePatch;
            spawned.Remove(patch);
            Destroy(patch.gameObject);
        }
    }
}
