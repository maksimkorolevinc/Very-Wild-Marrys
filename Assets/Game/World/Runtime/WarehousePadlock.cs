using Core;
using Interaction;
using UnityEngine;
using UnityEngine.AI;

public sealed class WarehousePadlock : MonoBehaviour, IInteractionTarget, ISessionResettable
{
    [SerializeField] private Door door;
    [SerializeField] private SkinnedMeshRenderer lockModel;
    [SerializeField] private NavMeshObstacle doorwayObstacle;
    [SerializeField] private Transform protectedVolume;

    public bool CanInteract => isActiveAndEnabled && door != null && (door.IsLocked || door.CanLock);
    public InteractionAction Action => door != null && door.IsLocked ? InteractionAction.Unlock : InteractionAction.Lock;

    public bool TryInteract() => CanInteract && door.SetLocked(!door.IsLocked);

    public bool Protects(Vector3 position)
    {
        if (door == null || !door.IsLocked || protectedVolume == null) return false;
        var point = protectedVolume.InverseTransformPoint(position);
        return Mathf.Abs(point.x) <= .5f && Mathf.Abs(point.y) <= .5f && Mathf.Abs(point.z) <= .5f;
    }

    public void ResetSessionState()
    {
        if (door != null) door.SetLocked(false);
    }

    private void OnEnable()
    {
        if (door != null) door.LockChanged += RefreshLock;
        RefreshLock();
    }

    private void OnDisable()
    {
        if (door != null) door.LockChanged -= RefreshLock;
        if (doorwayObstacle != null) doorwayObstacle.enabled = false;
    }

    private void RefreshLock()
    {
        bool locked = door != null && door.IsLocked;
        if (doorwayObstacle != null) doorwayObstacle.enabled = locked;
        if (lockModel != null && lockModel.sharedMesh != null && lockModel.sharedMesh.blendShapeCount > 0)
            lockModel.SetBlendShapeWeight(0, locked ? 0f : 100f);
    }
}
