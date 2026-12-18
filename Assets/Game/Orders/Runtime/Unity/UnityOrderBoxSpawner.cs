using Core;
using Orders;
using TMPro;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using System.Collections.Generic;
using GameFlow;

namespace Infrastructure.Unity
{
    /// <summary>
    /// Unity Adapter для IOrderBoxSpawner.
    /// Здесь находятся Instantiate, scene spawn points и TMP label —
    /// OrderShipmentService остаётся чистым application code.
    /// </summary>
    public sealed class UnityOrderBoxSpawner
        : MonoBehaviour, IOrderBoxSpawner, IReturnParcelSpawner, IGameSessionFeature
    {
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private GameObject boxPrefab;
        [SerializeField] private Transform runtimeParent;

        private IObjectResolver _resolver;
        private IRandomSource _random;
        private readonly List<WorldOrderBox> createdBoxes = new();

        public int Capacity => spawnPoints?.Length ?? 0;

        [Inject]
        public void Construct(
            IObjectResolver resolver,
            IRandomSource random)
        {
            _resolver = resolver;
            _random = random;
        }

        public void SpawnBox(int orderId, int slotIndex)
        {
            if (_resolver == null ||
                boxPrefab == null ||
                spawnPoints == null ||
                spawnPoints.Length == 0)
            {
                Debug.LogError(
                    "[UnityOrderBoxSpawner] Missing resolver/prefab/spawn points.",
                    this);
                return;
            }

            // Slot приходит из OrderShipmentService. Clamp — последняя защита на
            // случай прямого вызова adapter'а с некорректным индексом.
            int safeIndex = Mathf.Clamp(slotIndex, 0, spawnPoints.Length - 1);
            Transform point = spawnPoints[safeIndex];

            if (point == null)
            {
                Debug.LogError(
                    $"[UnityOrderBoxSpawner] Shipment slot {safeIndex} is null.",
                    this);
                return;
            }

            CreateBoxInstance(
                orderId,
                point.position,
                point.rotation,
                registeredVisual: false);
        }

        /// <summary>
        /// Debug-only spatial shortcut. Использует ТОТ ЖЕ production prefab и тот же
        /// VContainer resolver, но позиция задаётся тестером, а не кузовом.
        /// Поэтому debug-box полностью участвует в WorldBoxRegistry/OrderRepository.
        /// </summary>
        public WorldOrderBox DebugSpawnBoxAt(
            int orderId,
            Vector3 position,
            Quaternion rotation,
            bool registeredVisual)
        {
            return CreateBoxInstance(
                orderId,
                position,
                rotation,
                registeredVisual);
        }

        private WorldOrderBox CreateBoxInstance(
            int orderId,
            Vector3 position,
            Quaternion rotation,
            bool registeredVisual,
            WorldBoxPurpose purpose = WorldBoxPurpose.Shipment)
        {
            if (_resolver == null || boxPrefab == null)
            {
                Debug.LogError(
                    "[UnityOrderBoxSpawner] Missing resolver or order-box prefab.",
                    this);
                return null;
            }

            GameObject instance = _resolver.Instantiate(
                boxPrefab,
                runtimeParent);

            instance.transform.SetPositionAndRotation(
                position,
                rotation);

            WorldOrderBox worldBox =
                instance.GetComponent<WorldOrderBox>();

            if (worldBox == null)
            {
                Debug.LogError(
                    "[UnityOrderBoxSpawner] Order-box prefab requires WorldOrderBox.",
                    instance);
                Destroy(instance);
                return null;
            }

            worldBox.Initialize(orderId, purpose);
            if (purpose == WorldBoxPurpose.Shipment) worldBox.SetRegisteredVisual(registeredVisual);
            createdBoxes.RemoveAll(box => box == null); createdBoxes.Add(worldBox);

            TextMeshProUGUI label =
                instance.GetComponentInChildren<TextMeshProUGUI>(true);

            if (label != null)
                label.text = orderId.ToString();

            return worldBox;
        }

        public void RemoveAllBoxes()
        {
            foreach (var box in createdBoxes) if (box != null) box.Remove(WorldBoxRemovalReason.SessionCleanup);
            createdBoxes.Clear();
        }

        public void StartSession() { }
        public void PauseSession() { }
        public void ResumeSession() { }
        public void StopSession() => RemoveAllBoxes();

        public WorldOrderBox SpawnReturnParcel(int orderId, Vector3 position, Quaternion rotation) =>
            CreateBoxInstance(orderId, position, rotation, false, WorldBoxPurpose.ReturnedItem);

#if UNITY_EDITOR
        public void EditorConfigure(
            Transform[] configuredSpawnPoints,
            GameObject configuredBoxPrefab,
            Transform configuredRuntimeParent)
        {
            spawnPoints = configuredSpawnPoints;
            boxPrefab = configuredBoxPrefab;
            runtimeParent = configuredRuntimeParent;
        }
#endif
    }
}
