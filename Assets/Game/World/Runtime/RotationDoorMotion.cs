using DG.Tweening;
using UnityEngine;

public sealed class RotationDoorMotion : DoorMotion
{
    [SerializeField] private Vector3 axis = Vector3.up;
    [SerializeField] private float openAngle = 90f;
    private Quaternion closedRotation;
    private float currentAngle;
    protected override void CaptureClosedPose() { closedRotation = hinge.localRotation; currentAngle = 0f; }
    private void ApplyAngle(float angle)
    {
        currentAngle = angle;
        hinge.localRotation = closedRotation * Quaternion.AngleAxis(angle, axis.normalized);
    }
    protected override void ApplyPose(bool open) => ApplyAngle(open ? openAngle : 0f);
    protected override Tween AnimatePose(bool open) =>
        DOTween.To(() => currentAngle, ApplyAngle, open ? openAngle : 0f, duration).SetTarget(hinge);
}
