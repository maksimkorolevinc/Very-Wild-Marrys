using Actors;
using Interaction;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FittingRoomCurtain : MonoBehaviour, IActorSpotVisitListener, IInteractionTarget
{
    [SerializeField] private DoorMotion motion;
    private ActorSpotVisitPhase visitPhase;

    public bool IsOpen { get; private set; } = true;
    public bool CanInteract => isActiveAndEnabled && visitPhase == ActorSpotVisitPhase.Available &&
        motion != null && !motion.IsMoving;
    public InteractionAction Action => IsOpen ? InteractionAction.CloseDoor : InteractionAction.OpenDoor;

    public bool TryInteract()
    {
        if (!CanInteract) return false;
        SetOpen(!IsOpen, immediate: false);
        return true;
    }

    public void SetVisitPhase(ActorSpotVisitPhase phase, bool immediate)
    {
        visitPhase = phase;
        SetOpen(phase != ActorSpotVisitPhase.Visiting, immediate || !isActiveAndEnabled);
    }

    private void OnEnable() => SetOpen(IsOpen, immediate: true);
    private void OnDisable() => SetOpen(IsOpen, immediate: true);

    private void SetOpen(bool open, bool immediate)
    {
        if (!immediate && IsOpen == open) return;
        IsOpen = open;
        if (motion != null) motion.Move(open, immediate);
    }
}
