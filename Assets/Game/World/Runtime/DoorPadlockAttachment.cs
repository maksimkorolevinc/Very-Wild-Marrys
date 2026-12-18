using DG.Tweening;
using Interaction;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Runtime padlock attached to ANY Door in the store.
/// Locks the door, carves a NavMeshObstacle to block NPCs/Thieves, and lets the player
/// press F on the padlock to toggle lock/unlock with a shackle animation.
/// </summary>
[DisallowMultipleComponent]
public sealed class DoorPadlockAttachment : MonoBehaviour, IInteractionTarget
{
    [SerializeField] private Transform shackleTransform;
    [SerializeField] private float unlockedShackleLift = 0.045f;
    [SerializeField] private SoundData toggleSound;

    private Door targetDoor;
    private NavMeshObstacle doorwayObstacle;
    private AudioService audioService;
    private Vector3 shackleLockedLocalPos;
    private bool shackleCaptured;
    private Tween shackleTween;

    public Door TargetDoor => targetDoor;
    public bool IsLocked => targetDoor != null && targetDoor.IsLocked;
    public bool CanInteract => isActiveAndEnabled && targetDoor != null && (targetDoor.IsLocked || targetDoor.CanLock);
    public InteractionAction Action => IsLocked ? InteractionAction.Unlock : InteractionAction.Lock;

    private void Awake()
    {
        CaptureShackle();
    }

    private void CaptureShackle()
    {
        if (shackleCaptured) return;
        if (shackleTransform == null)
            shackleTransform = FindChildByName(transform, "Shackle");
        if (shackleTransform != null)
        {
            shackleLockedLocalPos = shackleTransform.localPosition;
            shackleCaptured = true;
        }
    }

    public void Attach(Door door, AudioService audio)
    {
        CaptureShackle();
        targetDoor = door;
        audioService = audio;

        if (targetDoor == null) return;

        // Close door immediately if currently open, then lock it.
        if (targetDoor.IsOpen)
            targetDoor.SetOpen(false, true);
        targetDoor.SetLocked(true);

        EnsureNavMeshObstacle();
        targetDoor.LockChanged += RefreshVisualAndObstacle;
        RefreshVisualAndObstacle();

        // Satisfying comic pop-in punch when hung on the door!
        Vector3 finalScale = transform.localScale;
        transform.localScale = finalScale * 0.35f;
        transform.DOScale(finalScale, 0.24f)
            .SetEase(Ease.OutBack)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    public bool TryInteract()
    {
        if (!CanInteract) return false;
        bool changed = targetDoor.SetLocked(!targetDoor.IsLocked);
        if (changed && audioService != null && toggleSound != null && toggleSound.clip != null)
            audioService.CreateSound().WithSoundData(toggleSound).WithPosition(transform.position).Play();
        return changed;
    }

    public void DetachAndUnlock()
    {
        if (targetDoor != null)
        {
            targetDoor.LockChanged -= RefreshVisualAndObstacle;
            if (targetDoor.IsLocked)
                targetDoor.SetLocked(false);
        }

        if (doorwayObstacle != null)
            Destroy(doorwayObstacle.gameObject);
        doorwayObstacle = null;
        Destroy(gameObject);
    }

    private void EnsureNavMeshObstacle()
    {
        if (doorwayObstacle != null || targetDoor == null) return;
        Collider doorCol = targetDoor.GetComponentInChildren<Collider>();
        if (doorCol == null) return;

        var obstacleGo = new GameObject($"PadlockObstacle_{targetDoor.name}");
        obstacleGo.transform.position = doorCol.bounds.center;
        obstacleGo.transform.rotation = Quaternion.identity;

        var obstacle = obstacleGo.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        Vector3 bSize = doorCol.bounds.size;
        obstacle.size = new Vector3(
            Mathf.Max(0.8f, bSize.x + 0.25f),
            Mathf.Max(2.2f, bSize.y),
            Mathf.Max(0.8f, bSize.z + 0.25f));
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
        doorwayObstacle = obstacle;
    }

    private void RefreshVisualAndObstacle()
    {
        bool locked = IsLocked;
        if (doorwayObstacle != null)
            doorwayObstacle.enabled = locked;

        if (shackleTransform != null && shackleCaptured)
        {
            shackleTween?.Kill();
            Vector3 targetPos = shackleLockedLocalPos + (locked ? Vector3.zero : Vector3.up * unlockedShackleLift);
            shackleTween = shackleTransform.DOLocalMove(targetPos, 0.18f)
                .SetEase(locked ? Ease.InBack : Ease.OutBack)
                .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
        }
    }

    private void OnDestroy()
    {
        shackleTween?.Kill();
        if (targetDoor != null)
            targetDoor.LockChanged -= RefreshVisualAndObstacle;
        if (doorwayObstacle != null)
            Destroy(doorwayObstacle.gameObject);
    }

    private static Transform FindChildByName(Transform root, string targetName)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName) return child;
            Transform nested = FindChildByName(child, targetName);
            if (nested != null) return nested;
        }
        return null;
    }
}
