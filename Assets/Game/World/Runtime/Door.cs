using Interaction;
using UnityEngine;
using System.Collections.Generic;
public sealed class Door : MonoBehaviour, IInteractionTarget
{
    [SerializeField] private DoorView view;
    [SerializeField] private bool initiallyOpen;
    [SerializeField] private bool locked;
    [SerializeField, Min(0f)] private float autoCloseSeconds;
    private float openElapsed;
    private readonly HashSet<object> openRequests = new();
    public bool IsOpen { get; private set; }
    public bool IsLocked => locked;
    public bool CanInteract => !locked && view != null && !view.IsMoving;
    public InteractionAction Action => IsOpen ? InteractionAction.CloseDoor : InteractionAction.OpenDoor;
    public bool CanLock => !locked && !IsOpen && view != null && !view.IsMoving && openRequests.Count == 0;
    public event System.Action LockChanged;
    private void Awake() { IsOpen = initiallyOpen && !locked; view?.SetOpen(IsOpen, true); }
    public bool TryInteract() => CanInteract && SetOpen(!IsOpen);
    public bool SetOpen(bool open, bool immediate = false)
    {
        if (locked || view == null) return false;
        if (!open && openRequests.Count > 0) return false;
        if (open == IsOpen)
        {
            if (immediate) view.SetOpen(open, true);
            return false;
        }
        IsOpen = open; openElapsed = 0f; view.SetOpen(open, immediate); return true;
    }
    public bool RequestOpen(object owner, bool required, bool immediate = false)
    {
        if (owner == null) return false;
        if (required) { openRequests.Add(owner); return SetOpen(true, immediate); }
        if (!openRequests.Remove(owner))
        {
            if (immediate && openRequests.Count == 0 && !IsOpen) view?.SetOpen(false, true);
            return false;
        }
        if (openRequests.Count > 0) return false;
        return SetOpen(false, immediate);
    }
    public bool SetLocked(bool value)
    {
        if (value == locked || (value && !CanLock)) return false;
        locked = value;
        LockChanged?.Invoke();
        if (!value && openRequests.Count > 0) SetOpen(true);
        return true;
    }
    private void Update()
    {
        if (!IsOpen || autoCloseSeconds <= 0f || openRequests.Count > 0) return;
        openElapsed += Time.deltaTime;
        if (openElapsed >= autoCloseSeconds) SetOpen(false);
    }
}
