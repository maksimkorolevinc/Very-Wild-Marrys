using System.Collections.Generic;
using Core;
using GameFlow;
using UnityEngine;

/// <summary>
/// Session-scoped owner of runtime padlocks placed by the player onto ANY Door in the store.
/// Ensures at most one padlock per door and cleans up / unlocks all runtime padlocks on session stop/reset.
/// </summary>
public sealed class DoorPadlockService : IGameSessionFeature, ISessionResettable
{
    private readonly Dictionary<Door, DoorPadlockAttachment> attachments = new();
    private readonly AudioService audioService;

    public int ActivePadlockCount
    {
        get
        {
            PruneDestroyed();
            return attachments.Count;
        }
    }

    public DoorPadlockService(AudioService audio)
    {
        audioService = audio;
    }

    public bool HasPadlock(Door door)
    {
        PruneDestroyed();
        return door != null && attachments.TryGetValue(door, out var existing) && existing != null;
    }

    public bool CanAttach(Door door)
    {
        if (door == null || !door.isActiveAndEnabled) return false;
        if (HasPadlock(door)) return false;
        if (door.IsLocked) return false;
        return true;
    }

    public bool TryAttach(
        Door door,
        GameObject attachmentPrefab,
        Vector3 hitPoint,
        Vector3 hitNormal,
        out DoorPadlockAttachment created)
    {
        created = null;
        if (!CanAttach(door) || attachmentPrefab == null) return false;

        // Close the door cleanly before mounting so the padlock attaches to the closed pose!
        if (door.IsOpen)
            door.SetOpen(false, true);

        Collider doorCol = door.GetComponentInChildren<Collider>();
        Vector3 mountPos = hitPoint;
        Vector3 outward = hitNormal.sqrMagnitude > 0.01f ? hitNormal.normalized : door.transform.forward;

        if (doorCol != null)
        {
            Bounds b = doorCol.bounds;
            // Clamp mount height into the comfortable chest/handle band of the door
            float minY = b.min.y + b.size.y * 0.25f;
            float maxY = b.min.y + b.size.y * 0.72f;
            mountPos = doorCol.ClosestPoint(hitPoint);
            mountPos.y = Mathf.Clamp(mountPos.y, minY, maxY);
            // Offset slightly proud of the door face so it never Z-fights
            mountPos += outward * 0.036f;
        }

        // Flatten normal horizontally so the padlock hangs upright vertically!
        Vector3 flatNormal = new Vector3(outward.x, 0f, outward.z);
        if (flatNormal.sqrMagnitude < 0.001f)
            flatNormal = Vector3.forward;
        Quaternion mountRot = Quaternion.LookRotation(-flatNormal.normalized, Vector3.up);

        GameObject instance = Object.Instantiate(attachmentPrefab, mountPos, mountRot, door.transform);
        instance.name = $"Padlock_{door.name}";
        if (!instance.TryGetComponent<DoorPadlockAttachment>(out var attachment))
            attachment = instance.AddComponent<DoorPadlockAttachment>();

        attachment.Attach(door, audioService);
        attachments[door] = attachment;
        created = attachment;
        return true;
    }

    public void StartSession() => ResetSessionState();
    public void PauseSession() { }
    public void ResumeSession() { }
    public void StopSession() => ResetSessionState();

    public void ResetSessionState()
    {
        var copy = new List<DoorPadlockAttachment>(attachments.Values);
        attachments.Clear();
        for (int i = 0; i < copy.Count; i++)
        {
            if (copy[i] != null)
                copy[i].DetachAndUnlock();
        }
    }

    private void PruneDestroyed()
    {
        List<Door> dead = null;
        foreach (var kv in attachments)
        {
            if (kv.Key == null || kv.Value == null)
                (dead ??= new List<Door>()).Add(kv.Key);
        }
        if (dead == null) return;
        for (int i = 0; i < dead.Count; i++)
            attachments.Remove(dead[i]);
    }
}
