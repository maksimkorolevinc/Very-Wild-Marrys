using DG.Tweening;
using UnityEngine;

public abstract class DoorMotion : MonoBehaviour
{
    [SerializeField] protected Transform hinge;
    [SerializeField, Min(0f)] protected float duration = 0.5f;
    [SerializeField] protected Ease ease = Ease.OutBack;
    private Tween motion;
    private bool initialized;
    public bool IsMoving => motion != null && motion.IsActive() && motion.IsPlaying();

    public void Move(bool open, bool immediate)
    {
        if (!initialized)
        {
            if (hinge == null) hinge = transform;
            CaptureClosedPose();
            initialized = true;
        }
        motion?.Kill();
        motion = null;
        if (immediate || duration <= 0f) ApplyPose(open);
        else motion = AnimatePose(open).SetEase(ease);
    }

    protected abstract void CaptureClosedPose();
    protected abstract void ApplyPose(bool open);
    protected abstract Tween AnimatePose(bool open);
    private void OnDisable() { motion?.Kill(); motion = null; }
}
