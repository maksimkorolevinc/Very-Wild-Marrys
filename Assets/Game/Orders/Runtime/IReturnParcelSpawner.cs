using UnityEngine;
namespace Orders
{
    public interface IReturnParcelSpawner
    {
        WorldOrderBox SpawnReturnParcel(int orderId, Vector3 position, Quaternion rotation);
    }
}
