using System;
using System.Collections;
using System.Collections.Generic;
using Core;
using GameFlow;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using VContainer;

namespace Delivery.Drone
{
    public enum DroneDeliveryState
    {
        Idle,
        Countdown,
        Inbound,
        Dropping,
        Departing
    }

    /// <summary>
    /// Orchestrates shop drone deliveries: 10s countdown timer, spline flight path with comic banking,
    /// stylized crate drop, and full session pause/reset cleanup.
    /// </summary>
    public sealed class DroneDeliveryService : MonoBehaviour, IGameSessionFeature, ISessionResettable
    {
        [Header("Scene & Prefabs")]
        [SerializeField] private SplineContainer flightSpline;
        [SerializeField] private DroneMotionView dronePrefab;
        [SerializeField] private DroneDeliveryCrate cratePrefab;
        [SerializeField] private SoundData arrivalChime;

        [Header("Timing")]
        [SerializeField, Min(0.5f)] private float deliveryDelaySeconds = 10f;
        [SerializeField, Min(0.5f)] private float inboundDuration = 3.2f;
        [SerializeField, Min(0.1f)] private float hoverBeforeDropDuration = 0.45f;
        [SerializeField, Min(0.1f)] private float hoverAfterDropDuration = 0.42f;
        [SerializeField, Min(0.5f)] private float departDuration = 2.6f;
        [SerializeField, Range(0.2f, 0.8f)] private float dropSplineT = 0.5f;
        [SerializeField, Min(0f)] private float crateDropScatterRadius = 0.85f;

        private readonly Queue<List<ShopOffer>> orderQueue = new();
        private readonly List<DroneDeliveryCrate> activeCrates = new();
        private readonly List<GameObject> spawnedItems = new();

        private IObjectResolver resolver;
        private AudioService audioService;
        private DroneMotionView droneInstance;
        private Coroutine activeRoutine;
        private bool running;
        private bool paused;
        private int dropSequenceIndex;

        public event Action StateChanged;

        public DroneDeliveryState State { get; private set; } = DroneDeliveryState.Idle;
        public float CountdownRemaining { get; private set; }
        public float DeliveryDelaySeconds => deliveryDelaySeconds;
        public int QueuedOrders => orderQueue.Count;
        public bool HasActiveDelivery => State != DroneDeliveryState.Idle;
        public DroneMotionView ActiveDrone => droneInstance;
        public IReadOnlyList<DroneDeliveryCrate> ActiveCrates => activeCrates;
        public IReadOnlyList<GameObject> SpawnedItems => spawnedItems;

        [Inject]
        public void Construct(IObjectResolver objectResolver, AudioService audio)
        {
            resolver = objectResolver;
            audioService = audio;
        }

        public bool EnqueueOrder(IReadOnlyList<ShopOffer> items)
        {
            if (items == null || items.Count == 0) return false;
            var copy = new List<ShopOffer>(items.Count);
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null) copy.Add(items[i]);
            if (copy.Count == 0) return false;

            orderQueue.Enqueue(copy);
            if (activeRoutine == null && isActiveAndEnabled)
                activeRoutine = StartCoroutine(ProcessQueueRoutine());
            else
                StateChanged?.Invoke();
            return true;
        }

        public void StartSession()
        {
            running = true;
            paused = false;
        }

        public void PauseSession()
        {
            paused = true;
            if (droneInstance != null) droneInstance.SetPaused(true);
            for (int i = activeCrates.Count - 1; i >= 0; i--)
                if (activeCrates[i] != null) activeCrates[i].SetPaused(true);
        }

        public void ResumeSession()
        {
            paused = false;
            if (droneInstance != null) droneInstance.SetPaused(false);
            for (int i = activeCrates.Count - 1; i >= 0; i--)
                if (activeCrates[i] != null) activeCrates[i].SetPaused(false);
        }

        public void StopSession()
        {
            running = false;
            ResetSessionState();
        }

        public void ResetSessionState()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }

            orderQueue.Clear();
            paused = false;
            CountdownRemaining = 0f;
            dropSequenceIndex = 0;

            if (droneInstance != null)
            {
                Destroy(droneInstance.gameObject);
                droneInstance = null;
            }

            for (int i = activeCrates.Count - 1; i >= 0; i--)
                if (activeCrates[i] != null) Destroy(activeCrates[i].gameObject);
            activeCrates.Clear();

            for (int i = spawnedItems.Count - 1; i >= 0; i--)
                if (spawnedItems[i] != null) Destroy(spawnedItems[i]);
            spawnedItems.Clear();

            SetState(DroneDeliveryState.Idle);
        }

        private void OnDisable()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            if (droneInstance != null)
            {
                if (Application.isPlaying) Destroy(droneInstance.gameObject);
                else DestroyImmediate(droneInstance.gameObject);
                droneInstance = null;
            }
            SetState(DroneDeliveryState.Idle);
        }

        private IEnumerator ProcessQueueRoutine()
        {
            while (orderQueue.Count > 0)
            {
                var order = orderQueue.Dequeue();

                // Phase 1: Countdown timer (10s default, freezes cleanly on pause!)
                CountdownRemaining = Mathf.Max(0.1f, deliveryDelaySeconds);
                SetState(DroneDeliveryState.Countdown);
                while (CountdownRemaining > 0f)
                {
                    yield return null;
                    if (paused || Time.deltaTime <= 0f) continue;
                    CountdownRemaining = Mathf.Max(0f, CountdownRemaining - Time.deltaTime);
                    StateChanged?.Invoke();
                }

                // Phase 2: Spawn Drone + Carry preview crate along spline
                if (dronePrefab == null || flightSpline == null || cratePrefab == null)
                {
                    Debug.LogError("[VWM:DroneDelivery] Drone prefab, crate prefab, or flight spline is missing.");
                    continue;
                }

                EnsureDrone();
                droneInstance.gameObject.SetActive(true);
                droneInstance.ResetVisual();

                // Attach the big delivery crate under the drone's cargo claws during inbound flight!
                DroneDeliveryCrate crate = Instantiate(cratePrefab, droneInstance.CargoAnchor.position, Quaternion.identity);
                crate.Configure(order, resolver, audioService, OnCrateSpawnedItem, OnCrateRemoved);
                if (crate.TryGetComponent<Rigidbody>(out var crateRb)) crateRb.isKinematic = true;
                crate.transform.SetParent(droneInstance.CargoAnchor, false);
                crate.transform.localPosition = new Vector3(0f, -0.78f, 0f);
                crate.transform.localRotation = Quaternion.identity;
                activeCrates.Add(crate);

                // Inbound comic S-curve swoop along spline (0 -> dropSplineT)
                SetState(DroneDeliveryState.Inbound);
                if (arrivalChime != null && arrivalChime.clip != null && audioService != null)
                {
                    SampleSpline(dropSplineT, out Vector3 dropHoverPos, out _);
                    audioService.CreateSound().WithSoundData(arrivalChime).WithPosition(dropHoverPos).Play();
                }

                Vector3 prevForward = Vector3.forward;
                SampleSpline(0f, out Vector3 startPos, out Vector3 startFwd);
                prevForward = startFwd;
                droneInstance.transform.SetPositionAndRotation(startPos, Quaternion.LookRotation(startFwd, Vector3.up));
                droneInstance.transform.localScale = Vector3.one * 0.01f;

                yield return RunTimed(inboundDuration, (t, dt) =>
                {
                    // Comic ease-in-out with gentle arrival overshoot brake!
                    float eased = EaseInOutBackLight(t);
                    float splineU = Mathf.Clamp(Mathf.Lerp(0f, dropSplineT, eased), 0f, dropSplineT);
                    SampleSpline(splineU, out Vector3 pos, out Vector3 fwd);

                    // Smooth distance scale-in from high in the sky (0 -> 1 over first 38% of descent)
                    float scaleT = Mathf.Clamp01(t / 0.38f);
                    float scaleFactor = 1f - Mathf.Pow(1f - scaleT, 3f);
                    droneInstance.transform.localScale = Vector3.one * Mathf.Max(0.01f, scaleFactor);

                    // Compute banking roll from turn rate & forward pitch from speed!
                    float yawTurn = Vector3.SignedAngle(prevForward, fwd, Vector3.up);
                    float turnRate = dt > 0.0001f ? yawTurn / dt : 0f;
                    float bankRoll = Mathf.Clamp(-turnRate * 0.28f, -26f, 26f);
                    float speedFactor = Mathf.Sin(t * Mathf.PI); // peaks mid-flight, brakes on hover
                    float pitch = Mathf.Lerp(-8f, 18f, speedFactor);

                    droneInstance.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
                    droneInstance.ApplyMotion(pitch, bankRoll, 1.0f + speedFactor * 0.55f, dt);
                    prevForward = fwd;
                });

                droneInstance.transform.localScale = Vector3.one;

                // Phase 3: Hover, open claws, release crate with comic recoil & toon burst!
                SetState(DroneDeliveryState.Dropping);
                SampleSpline(dropSplineT, out Vector3 hoverPos, out Vector3 hoverFwd);
                droneInstance.SetTrailEmitting(false);

                yield return RunTimed(hoverBeforeDropDuration, (t, dt) =>
                {
                    float sway = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 7f;
                    droneInstance.transform.SetPositionAndRotation(hoverPos, Quaternion.LookRotation(hoverFwd, Vector3.up));
                    droneInstance.ApplyMotion(sway * 0.5f, sway, 1.05f, dt);
                });

                // Open claws & drop crate!
                droneInstance.SetClawsOpen(true);
                droneInstance.TriggerDropFeedback();

                if (crate != null)
                {
                    crate.transform.SetParent(null, true);
                    // Slight scatter when multiple orders arrive so crates don't stack directly on top of each other
                    float scatterAngle = (dropSequenceIndex++ * 137.5f) * Mathf.Deg2Rad;
                    Vector3 scatter = dropSequenceIndex > 1
                        ? new Vector3(Mathf.Cos(scatterAngle), 0f, Mathf.Sin(scatterAngle)) * (crateDropScatterRadius * 0.55f)
                        : Vector3.zero;
                    crate.BeginDrop(scatter + Vector3.down * 2.2f);
                }

                yield return RunTimed(hoverAfterDropDuration, (t, dt) =>
                {
                    droneInstance.transform.SetPositionAndRotation(hoverPos, Quaternion.LookRotation(hoverFwd, Vector3.up));
                    droneInstance.ApplyMotion(-10f * (1f - t), 0f, 1.35f, dt);
                });

                // Phase 4: Depart smoothly up into the sky along second half of spline (dropSplineT -> 1.0)
                SetState(DroneDeliveryState.Departing);
                droneInstance.SetClawsOpen(false);
                droneInstance.SetTrailEmitting(true);
                prevForward = hoverFwd;

                yield return RunTimed(departDuration, (t, dt) =>
                {
                    float eased = t * t * (2.2f - 1.2f * t);
                    float splineU = Mathf.Clamp(Mathf.Lerp(dropSplineT, 1f, eased), dropSplineT, 1f);
                    SampleSpline(splineU, out Vector3 pos, out Vector3 fwd);

                    // Smooth distance scale-out high into the distant sky (1 -> 0 over final 40% of climb)
                    float shrinkT = Mathf.Clamp01((t - 0.60f) / 0.40f);
                    float scaleFactor = 1f - shrinkT * shrinkT * shrinkT;
                    droneInstance.transform.localScale = Vector3.one * Mathf.Max(0.001f, scaleFactor);

                    float yawTurn = Vector3.SignedAngle(prevForward, fwd, Vector3.up);
                    float turnRate = dt > 0.0001f ? yawTurn / dt : 0f;
                    float bankRoll = Mathf.Clamp(-turnRate * 0.25f, -24f, 24f);
                    float pitch = Mathf.Lerp(6f, 22f, Mathf.Sin(t * Mathf.PI * 0.5f));

                    droneInstance.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
                    droneInstance.ApplyMotion(pitch, bankRoll, 1.35f + t * 0.35f, dt);
                    prevForward = fwd;
                });

                if (droneInstance != null)
                {
                    droneInstance.transform.localScale = Vector3.one;
                    droneInstance.gameObject.SetActive(false);
                }
            }

            CountdownRemaining = 0f;
            activeRoutine = null;
            SetState(DroneDeliveryState.Idle);
        }

        private IEnumerator RunTimed(float duration, Action<float, float> step)
        {
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.01f, duration);
            step?.Invoke(0f, 0f);
            while (elapsed < safeDuration)
            {
                yield return null;
                if (paused || Time.deltaTime <= 0f) continue;
                float dt = Mathf.Min(Time.deltaTime, safeDuration - elapsed);
                elapsed += dt;
                step?.Invoke(Mathf.Clamp01(elapsed / safeDuration), dt);
            }
        }

        private void EnsureDrone()
        {
            if (droneInstance != null) return;
            droneInstance = Instantiate(dronePrefab);
            droneInstance.name = "ActiveDeliveryDrone";
        }

        private void SampleSpline(float t, out Vector3 position, out Vector3 forward)
        {
            float clamped = Mathf.Clamp01(t);
            flightSpline.Evaluate(clamped, out float3 pos, out float3 tangent, out _);
            position = (Vector3)pos;
            Vector3 flatTan = new Vector3(tangent.x, 0f, tangent.z);
            forward = flatTan.sqrMagnitude > 0.0001f ? flatTan.normalized : Vector3.forward;
        }

        private static float EaseInOutBackLight(float t)
        {
            // Smooth comic swoop-in with a subtle buoyant settle at the drop point
            float smooth = t * t * (3f - 2f * t);
            float overshoot = Mathf.Sin(t * Mathf.PI) * 0.045f * t;
            return Mathf.Clamp01(smooth + overshoot);
        }

        private void OnCrateSpawnedItem(GameObject item)
        {
            if (item != null) spawnedItems.Add(item);
        }

        private void OnCrateRemoved(DroneDeliveryCrate crate)
        {
            activeCrates.Remove(crate);
        }

        private void SetState(DroneDeliveryState next)
        {
            State = next;
            StateChanged?.Invoke();
        }
    }
}
