using Interaction;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using Core;
using System;
using System.Collections.Generic;
using Object = UnityEngine.Object;

namespace Infrastructure.Unity.Player
{
    /// <summary>
    /// Durable creation boundary for equipped item prefabs. PlayerItemController owns the slot;
    /// this factory owns VContainer-aware prefab construction and validation only.
    /// </summary>
    public sealed class EquippedItemFactory : ISessionResettable, IDisposable
    {
        private readonly IObjectResolver resolver;
        private readonly List<GameObject> droppedObjects = new();

        public EquippedItemFactory(IObjectResolver resolver)
        {
            this.resolver = resolver;
        }

        public bool TryCreate(
            ItemDefinition definition,
            Transform parent,
            out GameObject instance,
            out IUsableItem item)
        {
            instance = null;
            item = null;

            if (definition == null || definition.EquippedPrefab == null || parent == null)
                return false;

            instance = resolver.Instantiate(definition.EquippedPrefab, parent);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            item = instance.GetComponent<IUsableItem>();
            if (item is EquippedItem host) host.Configure(definition);
            if (item != null)
                return true;

            Debug.LogError(
                $"[VWM:Item] Equipped prefab '{definition.EquippedPrefab.name}' must expose IUsableItem on its root.",
                instance);
            Object.Destroy(instance);
            instance = null;
            return false;
        }

        public void Drop(ItemDefinition definition, Vector3 position, bool exhausted, Ray view, Collider thrower = null, float? speed = null)
        {
            if (definition.WorldPrefab == null) return;
            var dropped = resolver.Instantiate(definition.WorldPrefab, position, Quaternion.identity);
            droppedObjects.Add(dropped);
            dropped.GetComponent<EquipmentPickup>()?.Release(position, exhausted, view, thrower, speed);
        }

        public void ResetSessionState()
        {
            foreach (var dropped in droppedObjects) if (dropped != null) Object.Destroy(dropped);
            droppedObjects.Clear();
        }
        public void Dispose() => ResetSessionState();

        public void Destroy(GameObject instance)
        {
            if (instance != null)
                Object.Destroy(instance);
        }
    }
}
