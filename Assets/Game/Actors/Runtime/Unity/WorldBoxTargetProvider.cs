using Actors;
using Core;
using Interaction;
using Orders;
using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure.Unity
{
    /// <summary>
    /// Provider физических order boxes для Pig/Thief.
    /// WorldBoxRegistry отвечает за discovery, IHoldable — за доступность pickup.
    /// </summary>
    public sealed class WorldBoxTargetProvider : IBoxTargetProvider
    {
        private readonly WorldBoxRegistry _registry;
        private readonly IRandomSource _random;
        private readonly WarehousePadlock _warehousePadlock;

        // Reservation lives in the provider, not in WorldOrderBox. The physical box
        // should not know which AI currently plans to use it.
        private readonly Dictionary<WorldOrderBox, string> _reservations = new();

        public WorldBoxTargetProvider(
            WorldBoxRegistry registry,
            IRandomSource random,
            WarehousePadlock warehousePadlock = null)
        {
            _registry = registry;
            _random = random;
            _warehousePadlock = warehousePadlock;
        }

        public IBoxTarget AcquireRandom(string reservationOwnerId, bool forTheft = false)
        {
            _registry.Cleanup();
            CleanupReservations();

            if (_registry.Boxes.Count == 0 ||
                string.IsNullOrWhiteSpace(reservationOwnerId))
                return null;

            var available = new List<WorldOrderBox>(_registry.Boxes.Count);

            for (int i = 0; i < _registry.Boxes.Count; i++)
            {
                WorldOrderBox candidate = _registry.Boxes[i];

                if (candidate == null || candidate.IsRemoved || candidate.Purpose != WorldBoxPurpose.Shipment || _reservations.ContainsKey(candidate))
                    continue;
                if (IsProtected(candidate, forTheft))
                    continue;

                IHoldable holdable = candidate.GetComponent<IHoldable>();
                if (holdable != null && !holdable.CanHold)
                    continue;

                available.Add(candidate);
            }

            if (available.Count == 0)
                return null;

            WorldOrderBox box = available[_random.Range(0, available.Count)];
            _reservations[box] = reservationOwnerId;

            return new Target(this, box, reservationOwnerId, forTheft);
        }

        private bool IsProtected(WorldOrderBox box, bool forTheft) =>
            forTheft && _warehousePadlock != null && _warehousePadlock.Protects(box.transform.position);

        private bool IsReservedBy(WorldOrderBox box, string owner)
        {
            return box != null &&
                   _reservations.TryGetValue(box, out string currentOwner) &&
                   currentOwner == owner;
        }

        private void Release(WorldOrderBox box, string owner)
        {
            if (!IsReservedBy(box, owner))
                return;

            _reservations.Remove(box);
        }

        private void CleanupReservations()
        {
            var dead = new List<WorldOrderBox>();

            foreach (KeyValuePair<WorldOrderBox, string> pair in _reservations)
            {
                if (pair.Key == null)
                    dead.Add(pair.Key);
            }

            for (int i = 0; i < dead.Count; i++)
                _reservations.Remove(dead[i]);
        }

        private sealed class Target : IBoxTarget
        {
            private readonly WorldBoxTargetProvider _ownerProvider;
            private readonly WorldOrderBox _worldBox;
            private readonly string _reservationOwnerId;
            private readonly Rigidbody _body;
            private readonly Collider _collider;
            private readonly IHoldable _holdable;
            private readonly bool _forTheft;

            public Transform Transform =>
                _worldBox != null ? _worldBox.transform : null;

            public bool IsValid =>
                _worldBox != null && !_worldBox.IsRemoved &&
                _ownerProvider.IsReservedBy(_worldBox, _reservationOwnerId) &&
                !_ownerProvider.IsProtected(_worldBox, _forTheft);

            public Target(
                WorldBoxTargetProvider ownerProvider,
                WorldOrderBox box,
                string reservationOwnerId,
                bool forTheft)
            {
                _ownerProvider = ownerProvider;
                _worldBox = box;
                _reservationOwnerId = reservationOwnerId;
                _forTheft = forTheft;
                _body = box.GetComponent<Rigidbody>();
                _collider = box.GetComponent<Collider>();
                _holdable = box.GetComponent<IHoldable>();
            }

            public bool Attach(
                Transform carrier,
                Vector3 localPosition,
                bool colliderAsTrigger)
            {
                if (!IsValid || carrier == null)
                    return false;

                if (_holdable != null && !_holdable.CanHold)
                {
                    ReleaseReservation();
                    return false;
                }

                _worldBox.transform.SetParent(carrier, false);
                _worldBox.transform.SetLocalPositionAndRotation(localPosition, Quaternion.identity);

                if (_body != null)
                    _body.isKinematic = true;

                if (_collider != null)
                    _collider.isTrigger = colliderAsTrigger;

                return true;
            }

            public void Drop()
            {
                if (_worldBox == null)
                    return;

                _worldBox.transform.SetParent(null, true);

                if (_body != null)
                    _body.isKinematic = false;

                if (_collider != null)
                    _collider.isTrigger = false;

                // После Drop коробка снова доступна другим Actor'ам.
                ReleaseReservation();
            }

            public void ConsumeOrRemove()
            {
                if (_worldBox != null)
                {
                    ReleaseReservation();
                    _worldBox.Remove(WorldBoxRemovalReason.Consumed);
                }
            }

            public void ReleaseReservation()
            {
                _ownerProvider.Release(_worldBox, _reservationOwnerId);
            }
        }
    }
}
