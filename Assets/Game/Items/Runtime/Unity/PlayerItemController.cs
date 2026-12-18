using System.Collections.Generic;
using Core;
using GameFlow;
using Interaction;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Player
{
    public sealed class PlayerItemController : MonoBehaviour, IOrderedGameSessionFeature, ISessionResettable
    {
        [SerializeField] private HeldObjectController heldObjects;
        [SerializeField] private Transform equipmentMount;
        [SerializeField] private Transform playerView;
        [SerializeField] private Collider holderCollider;
        [SerializeField, Min(0.1f)] private float throwChargeDuration = .45f;
        [SerializeField, Min(0f)] private float chargedThrowSpeed = 14f;

        private const float TapReleaseSeconds = .07f;
        private EquippedItemFactory factory;
        private ResourceInventory resources;
        private readonly List<ActiveItem> active = new();
        private ActiveItem hand;
        private bool running, paused;
        private GameObject chargeTarget;
        private float chargeSeconds;
        private sealed class ActiveItem
        {
            public ItemDefinition Definition;
            public GameObject Instance;
            public EquippedItem Item;
            public IEquipmentPickup Pickup;
        }
        public int Order => -9000;
        public bool IsHoldingObject => heldObjects != null && heldObjects.IsHoldingObject;
        public bool HasEquippedItem => hand != null;
        public IWeaponAimState CurrentAimState => running && !paused && !IsHoldingObject ? hand?.Item.AimState : null;
        public IWeaponReticleProvider CurrentWeaponReticle => running && !paused && !IsHoldingObject ? hand?.Item.ReticleProvider : null;
        public bool IsHandLocked => hand != null && hand.Definition != null && hand.Definition.UninterruptibleWhileActive && !hand.Item.IsComplete;
        private GameObject Throwable => IsHoldingObject ? heldObjects.HeldObject :
            hand != null && (hand.Pickup is EquipmentPickup || hand.Definition.WorldPrefab != null) ? hand.Instance : null;
        public bool IsChargingThrow => running && !paused && chargeTarget != null && chargeTarget == Throwable;
        public float ThrowCharge => IsChargingThrow ? Mathf.InverseLerp(TapReleaseSeconds, throwChargeDuration, chargeSeconds) : 0f;
        public int ActiveItemCount => active.Count;
        [Inject] public void Construct(EquippedItemFactory itemFactory, ResourceInventory inventory)
        { factory = itemFactory; resources = inventory; }
        private void Awake()
        {
            if (equipmentMount == null) equipmentMount = transform;
        }
        public bool TryEquip(IEquipmentPickup pickup) =>
            pickup != null && pickup.CanEquip && TryAcquire(pickup.Definition, pickup);
        public bool TryAcquire(ItemDefinition definition, IEquipmentPickup pickup = null)
        {
            if (!running || paused || definition == null || !definition.IsEquippable || factory == null || resources == null) return false;
            if (definition.Occupancy == ItemOccupancy.Hands && IsHandLocked) return false;
            if (definition.Occupancy == ItemOccupancy.None && !definition.AllowParallelCopies && active.Exists(item => item.Definition == definition)) return false;
            if (!resources.CanSpend(definition.Resource, definition.ResourceCost)) return false;
            if (!factory.TryCreate(definition, equipmentMount, out GameObject instance, out IUsableItem created)) return false;
            if (created is not EquippedItem item || !item.IsValid) { factory.Destroy(instance); return false; }
            item.Configure(definition);
            if (!resources.TrySpend(definition.Resource, definition.ResourceCost)) { factory.Destroy(instance); return false; }
            if (definition.Occupancy == ItemOccupancy.Hands)
            {
                CancelThrowCharge();
                heldObjects?.Release(false);
                Release(hand, true);
            }
            var acquired = new ActiveItem { Definition = definition, Instance = instance, Item = item, Pickup = pickup };
            active.Add(acquired);
            if (definition.Occupancy == ItemOccupancy.Hands) hand = acquired;
            pickup?.SetEquipped(true, playerView.position);
            item.Equip();
            return true;
        }
        private void Update()
        {
            if (!running || paused) return;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var current = active[i];
                current.Item.Tick(Time.deltaTime);
                if (current.Item.IsComplete) Release(current, current.Definition.DropOnCompletion);
            }
        }
        private void Release(ActiveItem current, bool drop, float? speed = null)
        {
            if (current == null || !active.Remove(current)) return;
            if (hand == current)
            {
                hand = null;
                CancelThrowCharge();
            }
            Vector3 origin = current.Item.ReleasePosition;
            current.Item.Unequip();
            if (drop)
            {
                var view = new Ray(playerView.position, playerView.forward);
                if (speed.HasValue && heldObjects?.AimRay is Ray aim) view = aim;
                if (current.Pickup is EquipmentPickup pickup)
                    pickup.Release(origin, current.Definition.ConsumedOnActivation, view, holderCollider, speed);
                else if (current.Definition.WorldPrefab != null)
                    factory.Drop(current.Definition, origin, current.Definition.ConsumedOnActivation, view, holderCollider, speed);
            }
            else if (current.Pickup is Component component)
                Destroy(component.gameObject);
            float delay = current.Item.ReleaseDuration;
            current.Instance.transform.SetParent(equipmentMount, true);
            Destroy(current.Instance, Mathf.Max(0f, delay));
        }
        public void UnequipCurrent()
        {
            if (IsHandLocked) return;
            Release(hand, true);
        }
        public void PrimaryUsePressed()
        {
            if (running && !paused && !IsHoldingObject) hand?.Item.UsePressed();
        }
        public void PrimaryUseReleased() => hand?.Item.UseReleased();
        public void SecondaryUsePressed()
        {
            if (running && !paused && !IsHoldingObject) hand?.Item.SecondaryUsePressed();
        }
        public void SecondaryUseReleased() => hand?.Item.SecondaryUseReleased();
        public void GrabPressed(bool allowChargedThrow = true)
        {
            if (!running || paused || IsHandLocked) return;
            if (IsHoldingObject || hand != null)
            {
                if (allowChargedThrow && !IsChargingThrow)
                {
                    chargeTarget = Throwable;
                    chargeSeconds = 0f;
                }
                return;
            }
            heldObjects?.TryPickUpLookTarget();
        }

        public void TickThrowCharge(float delta)
        {
            if (IsChargingThrow)
                chargeSeconds = Mathf.Min(throwChargeDuration, chargeSeconds + delta);
            else CancelThrowCharge();
        }

        public void ReleaseThrow()
        {
            if (IsHandLocked)
            {
                CancelThrowCharge();
                return;
            }
            bool canThrow = IsChargingThrow;
            float speed = ThrowCharge * chargedThrowSpeed;
            CancelThrowCharge();
            if (!canThrow) return;
            if (IsHoldingObject) heldObjects.TryThrow(speed);
            else Release(hand, true, speed);
        }

        public void CancelThrowCharge()
        {
            chargeTarget = null;
            chargeSeconds = 0f;
        }
        public void TickHeldObject(Vector2 delta, bool rotate) => heldObjects?.Tick(delta, rotate);
        public void StartSession() { running = true; paused = false; }
        public void PauseSession() { paused = true; CancelThrowCharge(); foreach (var item in active) item.Item.SetPaused(true); }
        public void ResumeSession() { paused = false; foreach (var item in active) item.Item.SetPaused(false); }
        public void StopSession() { running = false; ResetSessionState(); }
        public void ResetSessionState()
        {
            CancelThrowCharge();
            for (int i = active.Count - 1; i >= 0; i--) Release(active[i], !active[i].Definition.ConsumedOnActivation);
            heldObjects?.Release(false);
            paused = false;
        }
        private void OnDestroy()
        {
            foreach (var current in active) if (current.Instance != null) Destroy(current.Instance);
            active.Clear();
        }
    }
}
