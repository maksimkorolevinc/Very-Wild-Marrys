using UnityEngine;

namespace Delivery
{
    public sealed class TruckMotionView : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private Transform[] frontWheels;
        [SerializeField] private Transform[] rearWheels;
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private Material skidMaterial;
        [SerializeField, Min(0.1f)] private float wheelRadius = 1f;
        [SerializeField] private LayerMask groundMask = ~0;

        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private readonly System.Random random = new System.Random();
        private float frontSpin, rearSpin, steer, bank, nextPuff;
        private bool paused;
        private TruckSkidTracks tracks;

        internal void AttachTracks(Transform worldParent)
        {
            tracks = new TruckSkidTracks(worldParent, skidMaterial, rearWheels.Length);
        }

        internal void ApplyMotion(float distance, float steering, float pitch, float roll, float slip, float burnout, float delta)
        {
            bank = Mathf.MoveTowards(bank, roll, delta * 70f);
            body.localRotation = Quaternion.Euler(pitch, 0f, bank);
            float spin = distance / wheelRadius * Mathf.Rad2Deg;
            frontSpin = Mathf.Repeat(frontSpin + spin * (1f - slip * 0.6f), 360f);
            rearSpin = Mathf.Repeat(rearSpin + spin * (1f - slip * 0.45f) + burnout * delta * 1320f, 360f);
            steer = Mathf.MoveTowards(steer, steering, delta * 190f);

            foreach (var wheel in frontWheels) wheel.localRotation = Quaternion.Euler(frontSpin, steer, 0f);
            foreach (var wheel in rearWheels) wheel.localRotation = Quaternion.AngleAxis(rearSpin, Vector3.right);

            if (slip < 0.16f)
            {
                nextPuff = 0f;
                for (int i = 0; i < rearWheels.Length; i++) tracks?.EndContact(i);
                return;
            }
            if (delta <= 0f) return;

            nextPuff -= delta;
            bool emit = nextPuff <= 0f;
            if (emit) nextPuff = Mathf.Lerp(0.13f, 0.047f, slip);
            for (int i = 0; i < rearWheels.Length; i++)
            {
                if (!TryGetGround(rearWheels[i].position, out var ground))
                {
                    tracks?.EndContact(i);
                    continue;
                }

                tracks?.AddContact(i, ground.point, ground.normal);
                if (emit) EmitPuff(ground.point, Mathf.Sign(rearWheels[i].localPosition.x), slip);
            }
        }

        private bool TryGetGround(Vector3 axle, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(axle + Vector3.up * 0.3f, Vector3.down, groundHits,
                wheelRadius + 0.85f, groundMask, QueryTriggerInteraction.Ignore);
            float minDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.distance >= minDistance || hit.normal.y < 0.7f || hit.transform.IsChildOf(transform.parent)) continue;
                minDistance = hit.distance;
                nearest = hit;
            }
            return nearest.collider != null;
        }

        private void EmitPuff(Vector3 contact, float side, float slip)
        {
            float variation = (float)random.NextDouble();
            Vector3 outward = transform.right * side;
            var particle = new ParticleSystem.EmitParams
            {
                position = contact + Vector3.up * 0.27f + outward * 0.24f - transform.forward * 0.15f,
                velocity = outward * (1f + variation * 1.25f) - transform.forward * (0.9f + variation * 1.7f)
                    + Vector3.up * (0.7f + variation * 0.8f),
                startLifetime = Mathf.Lerp(0.54f, 0.96f, variation),
                startSize = Mathf.Lerp(0.64f, 1.52f, slip) * Mathf.Lerp(0.68f, 1.14f, variation),
                startColor = Color.Lerp(new Color(0.63f, 0.68f, 0.71f), new Color(0.99f, 0.91f, 0.78f), variation),
                rotation = Mathf.Lerp(-26f, 26f, variation),
                angularVelocity = Mathf.Lerp(-52f, 52f, variation)
            };
            dust.Emit(particle, 1);
        }

        internal void SetPaused(bool paused)
        {
            this.paused = paused;
            if (!gameObject.activeInHierarchy) return;
            if (paused) dust.Pause();
            else dust.Play();
        }

        internal void Clear()
        {
            frontSpin = rearSpin = steer = bank = nextPuff = 0f;
            body.localRotation = Quaternion.identity;
            foreach (var wheel in frontWheels) wheel.localRotation = Quaternion.identity;
            foreach (var wheel in rearWheels) wheel.localRotation = Quaternion.identity;
            tracks?.Clear();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void LateUpdate()
        {
            if (!paused && Time.deltaTime > 0f) tracks?.Tick(Time.deltaTime);
        }

        private void OnDestroy() => tracks?.Clear();
    }
}
