using Interaction;
using UnityEngine;

namespace Infrastructure.Unity.Interaction
{
    /// <summary>
    /// Unity authoring adapter that gives a Rigidbody object the IHoldable
    /// capability. Carry mechanics remain owned by the player pickup system.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(Collider))]
    public sealed class RigidbodyHoldable : MonoBehaviour, IHoldable
    {
        private Rigidbody _body;
        private Collider _collider;

        public bool CanHold =>
            enabled &&
            gameObject.activeInHierarchy &&
            _body != null &&
            !_body.isKinematic &&
            _collider != null &&
            _collider.enabled &&
            !_collider.isTrigger;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
        }
    }
}
