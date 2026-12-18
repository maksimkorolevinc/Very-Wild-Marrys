using System;
using UnityEngine;

namespace Actors
{
    public sealed class ActorRagdoll : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Collider standingCollider;
        [SerializeField] private ActorLifetime lifetime;
        [SerializeField] private GameObject physicsRoot;
        [SerializeField] private Rigidbody pelvis;
        [SerializeField] private Transform[] poseBones = Array.Empty<Transform>();
        [SerializeField] private Rigidbody[] bodies = Array.Empty<Rigidbody>();
        [SerializeField] private Collider[] shapes = Array.Empty<Collider>();
        [SerializeField, Min(0.1f)] private float visibleSeconds = 8f;
        private float remaining;

        public bool IsActive { get; private set; }

        public void Activate(Vector3 motion, Vector3 knockback)
        {
            if (IsActive) return;
            IsActive = true;
            remaining = visibleSeconds;

            for (int i = 0; i < bodies.Length; i++)
                bodies[i].transform.SetPositionAndRotation(poseBones[i].position, poseBones[i].rotation);
            for (int i = 1; i < bodies.Length; i++)
            {
                var joint = bodies[i].GetComponent<CharacterJoint>();
                joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(
                    joint.transform.TransformPoint(joint.anchor));
            }

            animator.enabled = false;
            standingCollider.enabled = false;
            foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                skin.updateWhenOffscreen = true;

            physicsRoot.SetActive(true);
            foreach (var shape in shapes)
                shape.enabled = true;
            for (int first = 0; first < shapes.Length; first++)
                for (int second = first + 1; second < shapes.Length; second++)
                    Physics.IgnoreCollision(shapes[first], shapes[second]);
            Physics.SyncTransforms();

            Vector3 direction = knockback.normalized;
            Vector3 inheritedMotion = motion - direction * Mathf.Min(Vector3.Dot(motion, direction), 0f);
            Vector3 launch = inheritedMotion + knockback + Vector3.up * (knockback.magnitude * 0.23f);
            Vector3 spin = Vector3.Cross(Vector3.up, knockback) * 0.24f;
            Vector3 pivot = pelvis.worldCenterOfMass;
            foreach (var body in bodies)
            {
                body.isKinematic = false;
                body.linearVelocity = launch + Vector3.Cross(spin, body.worldCenterOfMass - pivot);
                body.angularVelocity = spin;
            }
        }

        private void Update()
        {
            if (!IsActive) return;
            remaining -= Time.deltaTime;
            if (remaining <= 0f) lifetime.Despawn();
        }

        private void LateUpdate()
        {
            if (!IsActive) return;

            // Keep each limb's local offset when a collision pulls its physics joint apart.
            poseBones[0].position = pelvis.transform.position;
            for (int i = 0; i < poseBones.Length; i++)
                poseBones[i].rotation = bodies[i].transform.rotation;
        }
    }
}
