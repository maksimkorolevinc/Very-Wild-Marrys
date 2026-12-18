using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Splines;

namespace Delivery
{
    public enum DeliveryTruckState
    {
        Idle,
        Approaching,
        Unloading,
        Waiting,
        Leaving
    }

    public sealed class TruckController : MonoBehaviour, IDeliveryTruck
    {
        public event Action ReadyToUnload;
        public event Action DeliveryCompleted;

        [SerializeField] private GameObject truckRoot;
        [SerializeField] private GameObject door;
        [SerializeField] private SplineAnimate spline;

        [Header("Route")]
        [SerializeField, Min(0f)] private float unloadSplineTime = 6.3f;
        [SerializeField, Min(0f)] private float waitBeforeLeaving = 10f;
        [SerializeField, Min(0.05f)] private float brakeLeadSplineTime = 0.43f;
        [SerializeField, Min(0.1f)] private float driftDuration = 1.23f;
        [SerializeField, Min(0f)] private float rollbackDistance = 0.55f;

        private Coroutine routine;
        private TruckMotionView presentationPrefab;
        private TruckMotionView presentation;
        private Pose lastPose;
        private bool paused;

        public bool IsBusy => routine != null;
        public DeliveryTruckState State { get; private set; } = DeliveryTruckState.Idle;
        public string CurrentStateName => State.ToString();

        public void SetPresentation(TruckMotionView prefab) => presentationPrefab = prefab;

        private void Awake()
        {
            if (truckRoot != null) truckRoot.SetActive(false);
        }

        public void StartDelivery()
        {
            if (IsBusy || !isActiveAndEnabled) return;
            State = DeliveryTruckState.Approaching;
            routine = StartCoroutine(DeliveryRoutine());
        }

        public void Pause()
        {
            paused = true;
            if (presentation != null) presentation.SetPaused(true);
        }

        public void Resume()
        {
            paused = false;
            if (presentation != null) presentation.SetPaused(false);
        }

        public void Cancel()
        {
            if (routine != null) StopCoroutine(routine);
            paused = false;
            HideTruck();
        }

        private void OnDisable() => Cancel();

        private IEnumerator DeliveryRoutine()
        {
            if (spline != null) spline.PlayOnAwake = false;
            if (truckRoot != null) truckRoot.SetActive(true);
            if (door != null) door.SetActive(true);
            if (presentation == null && presentationPrefab != null && truckRoot != null)
            {
                presentation = Instantiate(presentationPrefab, truckRoot.transform);
                presentation.AttachTracks(transform);
                if (truckRoot.TryGetComponent<MeshRenderer>(out var oldModel)) oldModel.enabled = false;
            }
            if (presentation != null) presentation.SetPaused(paused);

            yield return null;
            var dock = default(Pose);
            if (spline != null)
            {
                spline.Restart(false);
                dock = SampleRoute(unloadSplineTime);
                yield return Approach(dock);
            }
            else
            {
                while (paused) yield return null;
            }

            if (door != null) door.SetActive(false);
            State = DeliveryTruckState.Unloading;
            ReadyToUnload?.Invoke();
            if (State != DeliveryTruckState.Unloading) yield break;

            State = DeliveryTruckState.Waiting;
            yield return Animate(waitBeforeLeaving, null);
            while (paused) yield return null;
            if (door != null) door.SetActive(true);
            State = DeliveryTruckState.Leaving;
            if (spline != null) yield return Depart(dock);

            HideTruck();
            DeliveryCompleted?.Invoke();
        }

        private IEnumerator Approach(Pose dock)
        {
            float brakeAt = Mathf.Max(0f, unloadSplineTime - brakeLeadSplineTime);
            Pose entry = SampleTravel(brakeAt);
            lastPose = SampleTravel(0f);

            yield return Animate(brakeAt * 0.90f, (t, delta) =>
            {
                float travel = t + 0.095f * (t - Mathf.Pow(t, 7f));
                ApplyPose(SampleTravel(brakeAt * travel), delta);
            });

            float turn = Mathf.Sign(Vector3.SignedAngle(entry.forward, dock.forward, Vector3.up));
            yield return Animate(driftDuration, (t, delta) =>
            {
                float travel = t * (1.45f + t * (0.1f - 0.55f * t));
                Pose pose = SampleTravel(Mathf.Lerp(brakeAt, unloadSplineTime, travel));
                pose.rotation = Quaternion.Slerp(pose.rotation, dock.rotation, Mathf.SmoothStep(0f, 1f, (travel - 0.82f) / 0.18f));
                float bell = Mathf.Sin(Mathf.PI * t);
                float skid = bell * bell;
                ApplyPose(pose, delta, yaw: turn * 31f * skid, pitch: 3.1f * bell,
                    roll: turn * 4.2f * skid, slip: skid);
            });
            yield return Animate(0.23f, (t, delta) =>
                ApplyPose(dock, delta, pitch: -Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 1.6f));
        }

        private IEnumerator Depart(Pose dock)
        {
            var rolledBack = new Pose(dock.position - dock.forward * rollbackDistance, dock.rotation);
            yield return Animate(0.36f, (t, delta) =>
                ApplyPose(new Pose(Vector3.Lerp(dock.position, rolledBack.position, Mathf.SmoothStep(0f, 1f, t)), dock.rotation),
                    delta, pitch: 0.9f * Mathf.Sin(t * Mathf.PI)));
            yield return Animate(0.21f, (t, delta) =>
                ApplyPose(rolledBack, delta, pitch: -1.8f * Mathf.SmoothStep(0f, 1f, t), slip: 0.9f, burnout: 1f));

            float speed = Mathf.Max(0.1f, spline.MaxSpeed);
            float end = Mathf.Max(unloadSplineTime, spline.Duration - 0.01f);
            float launchEnd = Mathf.Min(end, unloadSplineTime + 0.55f);
            yield return Animate(0.93f, (t, delta) =>
            {
                float distance = Mathf.Lerp(-rollbackDistance, (launchEnd - unloadSplineTime) * speed, t * t);
                Pose pose = distance < 0f
                    ? new Pose(dock.position + dock.forward * distance, dock.rotation)
                    : SampleTravel(unloadSplineTime + distance / speed);
                pose.rotation = Quaternion.Slerp(dock.rotation, pose.rotation, Mathf.SmoothStep(0f, 1f, distance / 2f));
                float slip = 1f - Mathf.SmoothStep(0f, 1f, t / 0.66f);
                ApplyPose(pose, delta, yaw: 5.2f * Mathf.Sin(t * Mathf.PI * 2f) * slip,
                    pitch: -1.8f * (1f - t), slip: slip, burnout: slip);
            });
            yield return Animate((end - launchEnd) / 1.24f, (t, delta) =>
                ApplyPose(SampleTravel(Mathf.Lerp(launchEnd, end, t)), delta));
        }

        private IEnumerator Animate(float duration, Action<float, float> sample)
        {
            float elapsed = 0f;
            sample?.Invoke(0f, 0f);
            while (elapsed < duration)
            {
                yield return null;
                if (paused || Time.deltaTime <= 0f) continue;
                float delta = Mathf.Min(Time.deltaTime, duration - elapsed);
                elapsed += delta;
                sample?.Invoke(elapsed / duration, delta);
            }
        }

        private Pose SampleRoute(float time)
        {
            spline.ElapsedTime = time;
            return new Pose(spline.transform.position, spline.transform.rotation);
        }

        private Pose SampleTravel(float time)
        {
            Pose pose = SampleRoute(time);
            var route = spline.Container;
            if (route.Splines.Count != 1 || !route.Spline.Closed) return pose;

            // Aim across the axles so the cab eases into a bend between spline knots.
            float progress = spline.NormalizedTime + spline.StartOffset;
            float radius = 2.8f / Mathf.Max(1f, route.Spline.GetLength());
            Vector3 front = route.EvaluatePosition(Mathf.Repeat(progress + radius, 1f));
            Vector3 rear = route.EvaluatePosition(Mathf.Repeat(progress - radius, 1f));
            return new Pose(pose.position, Quaternion.LookRotation(front - rear, pose.up));
        }

        private void ApplyPose(Pose pose, float delta, float yaw = 0f, float pitch = 0f, float roll = 0f,
            float slip = 0f, float burnout = 0f)
        {
            Transform root = spline.transform;
            root.SetPositionAndRotation(pose.position, pose.rotation * Quaternion.Euler(0f, yaw, 0f));
            if (presentation != null)
            {
                Vector3 travel = pose.position - lastPose.position;
                float distance = Vector3.Dot(travel, pose.forward);
                float turn = Vector3.SignedAngle(lastPose.forward, pose.forward, Vector3.up);
                float steer = Mathf.Clamp(turn * (7.8f / Mathf.Max(0.12f, travel.magnitude)) - yaw, -27f, 27f);
                float turnRate = delta > 0f ? turn / delta : 0f;
                float cornerBank = Mathf.Clamp(turnRate * 0.095f, -5.8f, 5.8f);
                presentation.ApplyMotion(distance, steer, pitch, Mathf.Clamp(roll + cornerBank, -8f, 8f), slip, burnout, delta);
            }
            lastPose = pose;
        }

        private void HideTruck()
        {
            if (presentation != null) presentation.Clear();
            if (truckRoot != null) truckRoot.SetActive(false);
            routine = null;
            State = DeliveryTruckState.Idle;
        }

#if UNITY_EDITOR
        public void EditorConfigure(GameObject configuredTruckRoot, GameObject configuredDoor,
            SplineAnimate configuredSpline, float configuredWaitBeforeLeaving)
        {
            truckRoot = configuredTruckRoot;
            door = configuredDoor;
            spline = configuredSpline;
            waitBeforeLeaving = configuredWaitBeforeLeaving;
        }
#endif
    }
}
