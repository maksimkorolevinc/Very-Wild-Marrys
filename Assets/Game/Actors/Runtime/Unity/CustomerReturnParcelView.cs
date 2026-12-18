using Actors;
using Orders;
using Infrastructure.Unity.Interaction;
using UnityEngine;
using VContainer;
namespace Infrastructure.Unity
{
    /// <summary>Owns the one returned parcel shown by a customer's visit.</summary>
    public sealed class CustomerReturnParcelView : MonoBehaviour, ICustomerReturnPresentation
    {
        [SerializeField] private Transform throwOrigin;
        [SerializeField] private Collider thrower;
        [SerializeField, Min(0f)] private float throwSpeed = 3.5f;
        [SerializeField] private float arcLift = 1.2f;
        private IReturnParcelSpawner spawner;
        private WorldOrderBox parcel;
        [Inject] public void Construct(IReturnParcelSpawner spawner) => this.spawner = spawner;
        public void ShowReturn(int orderId, Transform player)
        {
            if (parcel != null || spawner == null || player == null) return;
            Vector3 origin = throwOrigin != null ? throwOrigin.position : transform.position + Vector3.up;
            Vector3 direction = (player.position - origin).normalized;
            parcel = spawner.SpawnReturnParcel(orderId, origin, transform.rotation);
            if (parcel != null) WorldThrowMotion.Launch(parcel.gameObject, origin, direction * throwSpeed + Vector3.up * arcLift, thrower);
        }
        public void ClearReturn()
        {
            if (parcel != null) parcel.Remove(WorldBoxRemovalReason.SessionCleanup);
            parcel = null;
        }
        private void OnDisable() => ClearReturn();
    }
}
