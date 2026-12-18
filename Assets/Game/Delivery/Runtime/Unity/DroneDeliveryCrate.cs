using System;
using System.Collections.Generic;
using DG.Tweening;
using Interaction;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Delivery.Drone
{
    /// <summary>
    /// Big stylized supply crate dropped by the delivery drone.
    /// Has NO OrderId and NO BoxHealth (completely separate from WorldOrderBox).
    /// Press F to pop the lid flaps open with toon VFX and launch ordered items out!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DroneDeliveryCrate : MonoBehaviour, IInteractionTarget
    {
        [Header("Visuals & Flaps")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform lidFlapLeft;
        [SerializeField] private Transform lidFlapRight;
        [SerializeField] private Transform itemSpawnOrigin;
        [SerializeField] private Collider crateCollider;
        [SerializeField] private Rigidbody crateBody;

        [Header("Toon VFX")]
        [SerializeField] private ParticleSystem landingDustVfx;
        [SerializeField] private ParticleSystem landingStarsVfx;
        [SerializeField] private ParticleSystem idleBeaconVfx;
        [SerializeField] private ParticleSystem openPuffVfx;
        [SerializeField] private ParticleSystem openStarsVfx;
        [SerializeField] private ParticleSystem openConfettiVfx;

        [Header("Audio")]
        [SerializeField] private SoundData landSound;
        [SerializeField] private SoundData openSound;

        [Header("Tuning")]
        [SerializeField] private float flapOpenAngle = 132f;
        [SerializeField] private float popUpSpeedMin = 4.6f;
        [SerializeField] private float popUpSpeedMax = 6.2f;
        [SerializeField] private float popOutSpeedMin = 1.6f;
        [SerializeField] private float popOutSpeedMax = 3.1f;
        [SerializeField] private float despawnDelayAfterOpen = 1.75f;

        private readonly List<ShopOffer> payload = new();
        private IObjectResolver resolver;
        private AudioService audioService;
        private Action<GameObject> onItemSpawned;
        private Action<DroneDeliveryCrate> onCrateRemoved;
        private Sequence activeSequence;
        private Vector3 baseVisualScale = Vector3.one;
        private bool landed;
        private bool opened;
        private bool paused;
        private float fallElapsed;

        public bool HasLanded => landed;
        public bool IsOpened => opened;
        public int PayloadCount => payload.Count;
        public bool CanInteract => landed && !opened;
        public InteractionAction Action => InteractionAction.TakeSupplies;

        private void Awake()
        {
            if (visualRoot != null) baseVisualScale = visualRoot.localScale;
            if (crateCollider == null) crateCollider = GetComponent<Collider>();
            if (crateBody == null) crateBody = GetComponent<Rigidbody>();
        }

        public void Configure(
            IReadOnlyList<ShopOffer> orderedItems,
            IObjectResolver objectResolver,
            AudioService audio,
            Action<GameObject> spawnedItemCallback,
            Action<DroneDeliveryCrate> removedCallback)
        {
            payload.Clear();
            if (orderedItems != null)
            {
                for (int i = 0; i < orderedItems.Count; i++)
                    if (orderedItems[i] != null) payload.Add(orderedItems[i]);
            }

            resolver = objectResolver;
            audioService = audio;
            onItemSpawned = spawnedItemCallback;
            onCrateRemoved = removedCallback;
            landed = false;
            opened = false;
            fallElapsed = 0f;

            if (idleBeaconVfx != null) idleBeaconVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void BeginDrop(Vector3 initialVelocity)
        {
            landed = false;
            fallElapsed = 0f;
            if (crateBody != null)
            {
                crateBody.isKinematic = false;
                crateBody.useGravity = true;
                crateBody.linearVelocity = initialVelocity;
                crateBody.angularVelocity = new Vector3(0.4f, 1.2f, -0.3f);
            }
        }

        public void SetPaused(bool value)
        {
            paused = value;
            if (crateBody != null)
            {
                if (value)
                {
                    crateBody.isKinematic = true;
                }
                else if (!landed && !opened)
                {
                    crateBody.isKinematic = false;
                }
            }

            if (activeSequence != null)
            {
                if (value) activeSequence.Pause();
                else activeSequence.Play();
            }

            SetParticlePaused(landingDustVfx, value);
            SetParticlePaused(landingStarsVfx, value);
            SetParticlePaused(idleBeaconVfx, value);
            SetParticlePaused(openPuffVfx, value);
            SetParticlePaused(openStarsVfx, value);
            SetParticlePaused(openConfettiVfx, value);
        }

        private void Update()
        {
            if (paused || landed || opened) return;
            fallElapsed += Time.deltaTime;
            // Safety fallback if crate settles near ground without a fresh collision trigger
            if (fallElapsed > 0.35f && (transform.position.y <= 0.12f || (crateBody != null && crateBody.linearVelocity.sqrMagnitude < 0.04f && fallElapsed > 0.9f)))
            {
                MarkLanded();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (landed || opened) return;
            if (collision.collider != null && !collision.collider.isTrigger)
                MarkLanded();
        }

        public void ForceLandAtGround(float groundY = 0f)
        {
            Vector3 p = transform.position;
            p.y = groundY;
            transform.position = p;
            MarkLanded();
        }

        private void MarkLanded()
        {
            if (landed) return;
            landed = true;

            // Straighten upright cleanly on the pavement so flaps & hover outline look crisp!
            Vector3 euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            if (crateBody != null)
            {
                crateBody.linearVelocity = Vector3.zero;
                crateBody.angularVelocity = Vector3.zero;
                crateBody.isKinematic = true;
            }

            // Comic squash-and-stretch landing thud!
            if (visualRoot != null)
            {
                activeSequence?.Kill();
                activeSequence = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDestroy);
                activeSequence.Append(visualRoot.DOScale(new Vector3(baseVisualScale.x * 1.24f, baseVisualScale.y * 0.72f, baseVisualScale.z * 1.24f), 0.09f).SetEase(Ease.OutQuad));
                activeSequence.Append(visualRoot.DOScale(new Vector3(baseVisualScale.x * 0.92f, baseVisualScale.y * 1.12f, baseVisualScale.z * 0.92f), 0.13f).SetEase(Ease.OutQuad));
                activeSequence.Append(visualRoot.DOScale(baseVisualScale, 0.14f).SetEase(Ease.OutBack));
            }

            if (landingDustVfx != null) landingDustVfx.Emit(22);
            if (landingStarsVfx != null) landingStarsVfx.Emit(10);
            if (idleBeaconVfx != null) idleBeaconVfx.Play();
            PlayOneShot(landSound);
        }

        public bool TryInteract()
        {
            if (!CanInteract) return false;
            opened = true;

            if (idleBeaconVfx != null) idleBeaconVfx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (crateCollider != null) crateCollider.enabled = false;

            PlayOneShot(openSound);

            // Juicy comic pop-open sequence: squash anticipation -> lid flaps fling wide + toon explosion + items pop out!
            activeSequence?.Kill();
            activeSequence = DOTween.Sequence().SetLink(gameObject, LinkBehaviour.KillOnDestroy);

            if (visualRoot != null)
            {
                activeSequence.Append(visualRoot.DOScale(
                    new Vector3(baseVisualScale.x * 1.18f, baseVisualScale.y * 0.78f, baseVisualScale.z * 1.18f),
                    0.10f).SetEase(Ease.InQuad));
            }

            activeSequence.AppendCallback(() =>
            {
                if (openPuffVfx != null) openPuffVfx.Emit(26);
                if (openStarsVfx != null) openStarsVfx.Emit(18);
                if (openConfettiVfx != null) openConfettiVfx.Emit(28);
                SpawnPayloadItems();
            });

            if (visualRoot != null)
            {
                activeSequence.Append(visualRoot.DOScale(
                    new Vector3(baseVisualScale.x * 0.92f, baseVisualScale.y * 1.16f, baseVisualScale.z * 0.92f),
                    0.12f).SetEase(Ease.OutBack));
                activeSequence.Append(visualRoot.DOScale(baseVisualScale, 0.16f).SetEase(Ease.OutBounce));
            }

            // Hinge flaps open simultaneously right when the burst fires!
            if (lidFlapLeft != null)
                activeSequence.Insert(0.10f, lidFlapLeft.DOLocalRotate(new Vector3(0f, 0f, -flapOpenAngle), 0.34f).SetEase(Ease.OutBack));
            if (lidFlapRight != null)
                activeSequence.Insert(0.10f, lidFlapRight.DOLocalRotate(new Vector3(0f, 0f, flapOpenAngle), 0.34f).SetEase(Ease.OutBack));

            activeSequence.AppendInterval(Mathf.Max(0.4f, despawnDelayAfterOpen));
            activeSequence.AppendCallback(() =>
            {
                if (openPuffVfx != null) openPuffVfx.Emit(14);
            });
            if (visualRoot != null)
                activeSequence.Append(visualRoot.DOScale(Vector3.zero, 0.24f).SetEase(Ease.InBack));
            activeSequence.OnComplete(() =>
            {
                onCrateRemoved?.Invoke(this);
                Destroy(gameObject);
            });

            return true;
        }

        private void SpawnPayloadItems()
        {
            Vector3 origin = itemSpawnOrigin != null ? itemSpawnOrigin.position : transform.position + Vector3.up * 0.65f;
            int count = payload.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                var offer = payload[i];
                GameObject prefab = offer != null ? offer.DeliveryPrefab : null;
                if (prefab == null) continue;

                float angle = count == 1
                    ? UnityEngine.Random.Range(0f, Mathf.PI * 2f)
                    : (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.28f, 0.28f);

                Vector3 horizDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 spawnPos = origin + horizDir * 0.16f + Vector3.up * (0.08f * i);
                Quaternion spawnRot = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

                GameObject instance = resolver != null
                    ? resolver.Instantiate(prefab, spawnPos, spawnRot)
                    : Instantiate(prefab, spawnPos, spawnRot);

                if (instance.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.isKinematic = false;
                    rb.useGravity = true;
                    float upSpeed = UnityEngine.Random.Range(popUpSpeedMin, popUpSpeedMax);
                    float outSpeed = UnityEngine.Random.Range(popOutSpeedMin, popOutSpeedMax);
                    rb.linearVelocity = horizDir * outSpeed + Vector3.up * upSpeed;
                    rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 5.5f;
                }

                // Fun cartoon pop-in scale punch on the spawned item!
                Vector3 targetScale = instance.transform.localScale;
                instance.transform.localScale = targetScale * 0.25f;
                instance.transform.DOScale(targetScale, 0.28f)
                    .SetEase(Ease.OutBack)
                    .SetLink(instance, LinkBehaviour.KillOnDestroy);

                onItemSpawned?.Invoke(instance);
            }
        }

        private void PlayOneShot(SoundData sound)
        {
            if (sound == null || sound.clip == null) return;
            if (audioService != null)
                audioService.CreateSound().WithSoundData(sound).WithPosition(transform.position).WithRandomPitch().Play();
            else
                AudioSource.PlayClipAtPoint(sound.clip, transform.position, 0.85f);
        }

        private static void SetParticlePaused(ParticleSystem ps, bool value)
        {
            if (ps == null) return;
            if (value) ps.Pause(true);
            else if (ps.isPaused) ps.Play(true);
        }

        private void OnDisable()
        {
            activeSequence?.Kill();
            activeSequence = null;
        }

        private void OnDestroy()
        {
            activeSequence?.Kill();
            activeSequence = null;
        }
    }
}
