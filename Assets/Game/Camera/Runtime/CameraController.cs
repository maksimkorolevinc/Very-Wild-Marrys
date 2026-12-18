using System;
using System.Collections.Generic;
using Actors;
using Localization;
using UnityEngine;
using Surveillance;

[DisallowMultipleComponent]
public class CameraController : MonoBehaviour, ISurveillanceCamera
{
    [Tooltip("Optional identifier for debugging.")]
    public string cameraId;

    [Header("Surveillance Feed")]
    [Tooltip("Authored viewpoint for the CCTV monitor feed. Falls back to watching the camera zones.")]
    [SerializeField] private Transform feedOrigin;
    [SerializeField, Range(45f, 115f)] private float feedFieldOfView = 84f;
    [SerializeField] private LocalizedText feedLabel;
    [SerializeField] private bool alertOnIntruder;

    [SerializeField] private GameObject light;
    
    [SerializeField] private List<CameraZone> zones = new List<CameraZone>();

    private int playerZoneCount;
    private bool intruderDetected;
    private float nextIntruderCheckAt;

    Transform ISurveillanceCamera.Transform => transform;
    public bool PlayerInsideZone => playerZoneCount > 0;
    public bool AlertOnIntruder => alertOnIntruder;
    public bool HasIntruderAlert => alertOnIntruder && intruderDetected;
    public event Action<CameraController, bool> IntruderAlertChanged;
    public float FeedFieldOfView => feedFieldOfView;

    public int SortOrder
    {
        get
        {
            if (int.TryParse(cameraId, out int parsed)) return parsed;
            return int.MaxValue;
        }
    }

    public string FeedLabel
    {
        get
        {
            string value = feedLabel.Value;
            if (!string.IsNullOrWhiteSpace(value)) return value;
            return string.IsNullOrWhiteSpace(cameraId) ? name : $"CAM {cameraId}";
        }
    }

    public void GetFeedPose(out Vector3 position, out Quaternion rotation)
    {
        if (feedOrigin != null)
        {
            position = feedOrigin.position;
            rotation = feedOrigin.rotation;
            return;
        }

        Vector3 origin = transform.position;
        if (TryGetComponent<Renderer>(out var renderer)) origin = renderer.bounds.center;

        Vector3 target = origin + transform.forward * 6f + Vector3.down * 2.2f;
        if (zones != null && zones.Count > 0)
        {
            Vector3 sum = Vector3.zero;
            int valid = 0;
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i] != null && zones[i].TryGetComponent<Collider>(out var col))
                {
                    sum += col.bounds.center;
                    valid++;
                }
            }
            if (valid > 0)
            {
                target = sum / valid;
                target.y = Mathf.Min(target.y, 2.35f);
            }
        }

        Vector3 dir = target - origin;
        if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
        dir.Normalize();
        position = origin + dir * 0.55f + Vector3.down * 0.18f;
        rotation = Quaternion.LookRotation(dir, Vector3.up);
    }

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(cameraId)) cameraId = name;
        
        zones.Clear();
        GetComponentsInChildren(includeInactive: true, result: zones);
        foreach (var z in zones)
        {
            if (z == null) continue;
            z.SetParentCamera(this);
        }

        playerZoneCount = 0;
        intruderDetected = false;
    }

    private void Update()
    {
        if (!alertOnIntruder) return;
        if (Time.unscaledTime < nextIntruderCheckAt) return;
        nextIntruderCheckAt = Time.unscaledTime + 0.12f;
        EvaluateIntruderPresence();
    }

    public bool EvaluateIntruderPresence()
    {
        bool found = false;
        var activeThieves = ThiefBrain.ActiveThieves;
        if (alertOnIntruder && zones != null && zones.Count > 0 && activeThieves.Count > 0)
        {
            foreach (var thief in activeThieves)
            {
                if (thief == null || !thief.isActiveAndEnabled || thief.IsFinished) continue;
                Vector3 probe = thief.transform.position + Vector3.up * 0.8f;
                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i] != null && zones[i].ContainsPoint(probe))
                    {
                        found = true;
                        break;
                    }
                }
                if (found) break;
            }
        }

        if (found != intruderDetected)
        {
            intruderDetected = found;
            IntruderAlertChanged?.Invoke(this, intruderDetected);
        }
        return intruderDetected;
    }

    public void ClearIntruderAlert()
    {
        if (!intruderDetected) return;
        intruderDetected = false;
        IntruderAlertChanged?.Invoke(this, false);
    }

    public void LightOn()
    {
        if (light != null) light.SetActive(true);
        //else Debug.LogWarning($"[CameraController] LightOn called but no light assigned on '{name}'.");
    }

    public void LightOff()
    {
        if (light != null) light.SetActive(false);
        //else Debug.LogWarning($"[CameraController] LightOff called but no light assigned on '{name}'.");
    }
    
    public IReadOnlyList<CameraZone> Zones => zones;

    public void NotifyPlayerEntered() => playerZoneCount++;

    public void NotifyPlayerExited()
    {
        playerZoneCount = Mathf.Max(0, playerZoneCount - 1);
    }
}
