using DG.Tweening;
using UnityEngine;

/// <summary>Spreads a curtain along the local X axis of its fixed rail endpoint.</summary>
public sealed class CurtainMotion : DoorMotion
{
    [SerializeField, Min(1f)] private float closedWidthMultiplier = 3.4f;
    private float openScaleX;
    private float closedScaleX;

    protected override void CaptureClosedPose()
    {
        openScaleX = hinge.localScale.x;
        closedScaleX = openScaleX * closedWidthMultiplier;
    }

    protected override void ApplyPose(bool open)
    {
        Vector3 scale = hinge.localScale;
        scale.x = open ? openScaleX : closedScaleX;
        hinge.localScale = scale;
    }

    protected override Tween AnimatePose(bool open) =>
        hinge.DOScaleX(open ? openScaleX : closedScaleX, duration);
}
