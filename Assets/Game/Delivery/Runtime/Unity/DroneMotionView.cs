using UnityEngine;

namespace Delivery.Drone
{
    /// <summary>
    /// Animates the stylized toon delivery drone: spinning rotor "блины" (motion discs),
    /// comic body tilt/bob, cargo claws, and pause-aware wind/trail/drop toon VFX.
    /// </summary>
    public sealed class DroneMotionView : MonoBehaviour
    {
        [Header("Visual Hierarchy")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform[] rotorDiscs = new Transform[0];
        [SerializeField] private Transform clawLeft;
        [SerializeField] private Transform clawRight;
        [SerializeField] private Transform cargoAnchor;

        [Header("Toon Rotor Discs ('Блины')")]
        [SerializeField] private float baseRotorSpinDegPerSec = 1550f;
        [SerializeField] private float discWobbleFrequency = 22f;
        [SerializeField] private float discWobbleAmount = 0.055f;

        [Header("Comic Flight Feel")]
        [SerializeField] private float hoverBobAmplitude = 0.14f;
        [SerializeField] private float hoverBobFrequency = 4.2f;
        [SerializeField] private float clawOpenAngle = 48f;

        [Header("Toon VFX")]
        [SerializeField] private ParticleSystem rotorWindParticles;
        [SerializeField] private ParticleSystem speedTrailParticles;
        [SerializeField] private ParticleSystem dropBurstParticles;

        private float animTime;
        private float clawOpenProgress;
        private float clawTargetOpen;
        private float bouncePunch;
        private bool paused;
        private Vector3 baseVisualLocalPos;
        private Quaternion baseVisualLocalRot;
        private Vector3 baseVisualScale = Vector3.one;
        private Vector3[] baseRotorScales;
        private Quaternion baseClawLeftRot = Quaternion.identity;
        private Quaternion baseClawRightRot = Quaternion.identity;

        public Transform CargoAnchor => cargoAnchor != null ? cargoAnchor : transform;

        private void Awake()
        {
            if (visualRoot != null)
            {
                baseVisualLocalPos = visualRoot.localPosition;
                baseVisualLocalRot = visualRoot.localRotation;
                baseVisualScale = visualRoot.localScale;
            }
            baseRotorScales = new Vector3[rotorDiscs.Length];
            for (int i = 0; i < rotorDiscs.Length; i++)
                baseRotorScales[i] = rotorDiscs[i] != null ? rotorDiscs[i].localScale : Vector3.one;

            if (clawLeft != null) baseClawLeftRot = clawLeft.localRotation;
            if (clawRight != null) baseClawRightRot = clawRight.localRotation;
        }

        public void ResetVisual()
        {
            animTime = 0f;
            clawOpenProgress = 0f;
            clawTargetOpen = 0f;
            bouncePunch = 0f;
            paused = false;
            ApplyMotion(0f, 0f, 1f, 0f);
            SetTrailEmitting(true);
            SetWindEmitting(true);
        }

        public void SetClawsOpen(bool open) => clawTargetOpen = open ? 1f : 0f;

        public void TriggerDropFeedback()
        {
            bouncePunch = 1f;
            if (dropBurstParticles != null) dropBurstParticles.Emit(24);
        }

        public void SetTrailEmitting(bool active)
        {
            if (speedTrailParticles == null) return;
            var emission = speedTrailParticles.emission;
            emission.enabled = active;
            if (active && !speedTrailParticles.isPlaying) speedTrailParticles.Play();
        }

        public void SetWindEmitting(bool active)
        {
            if (rotorWindParticles == null) return;
            var emission = rotorWindParticles.emission;
            emission.enabled = active;
            if (active && !rotorWindParticles.isPlaying) rotorWindParticles.Play();
        }

        public void SetPaused(bool value)
        {
            paused = value;
            SetParticlePaused(rotorWindParticles, value);
            SetParticlePaused(speedTrailParticles, value);
            SetParticlePaused(dropBurstParticles, value);
        }

        public void ApplyMotion(float pitchDeg, float rollDeg, float rotorSpeedMultiplier, float deltaTime)
        {
            if (paused) return;
            animTime += deltaTime;

            // Spin the 4 toon rotor discs ("блины") rapidly in alternating directions + subtle comic squash pulse!
            float spinDelta = baseRotorSpinDegPerSec * Mathf.Max(0.25f, rotorSpeedMultiplier) * deltaTime;
            for (int i = 0; i < rotorDiscs.Length; i++)
            {
                var disc = rotorDiscs[i];
                if (disc == null) continue;
                float dir = (i % 2 == 0) ? 1f : -1f;
                disc.Rotate(0f, spinDelta * dir, 0f, Space.Self);

                float wob = Mathf.Sin(animTime * discWobbleFrequency + i * 1.57f) * discWobbleAmount;
                Vector3 baseScale = i < baseRotorScales.Length ? baseRotorScales[i] : Vector3.one;
                disc.localScale = new Vector3(
                    baseScale.x * (1f + wob),
                    baseScale.y * (1f - wob * 0.5f),
                    baseScale.z * (1f - wob * 0.6f));
            }

            // Smooth cargo claw open/close
            clawOpenProgress = Mathf.MoveTowards(clawOpenProgress, clawTargetOpen, deltaTime * 6.5f);
            float openEased = Mathf.SmoothStep(0f, 1f, clawOpenProgress);
            if (clawLeft != null)
                clawLeft.localRotation = baseClawLeftRot * Quaternion.Euler(0f, 0f, clawOpenAngle * openEased);
            if (clawRight != null)
                clawRight.localRotation = baseClawRightRot * Quaternion.Euler(0f, 0f, -clawOpenAngle * openEased);

            // Comic hover bob + drop recoil bounce + banking tilt
            if (bouncePunch > 0f) bouncePunch = Mathf.Max(0f, bouncePunch - deltaTime * 3.2f);
            float recoilY = Mathf.Sin(bouncePunch * Mathf.PI) * 0.35f;
            float recoilStretch = Mathf.Sin(bouncePunch * Mathf.PI * 2f) * bouncePunch * 0.14f;

            if (visualRoot != null)
            {
                float bob = Mathf.Sin(animTime * hoverBobFrequency) * hoverBobAmplitude;
                visualRoot.localPosition = baseVisualLocalPos + new Vector3(0f, bob + recoilY, 0f);
                visualRoot.localRotation = Quaternion.Euler(pitchDeg, 0f, rollDeg) * baseVisualLocalRot;
                visualRoot.localScale = new Vector3(
                    baseVisualScale.x * (1f - recoilStretch * 0.6f),
                    baseVisualScale.y * (1f + recoilStretch),
                    baseVisualScale.z * (1f - recoilStretch * 0.6f));
            }
        }

        private static void SetParticlePaused(ParticleSystem ps, bool value)
        {
            if (ps == null) return;
            if (value) ps.Pause(true);
            else if (ps.isPaused) ps.Play(true);
        }
    }
}
