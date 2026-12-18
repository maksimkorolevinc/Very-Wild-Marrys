using UnityEngine;

public interface IWeaponCameraFeedback
{
    void PlayWeaponRecoil(Vector3 rotationKick, Vector3 positionKick, float duration);
    void PunchFov(float amount, float duration);
    void SetAimZoom(object owner, float fovOffset, float motionScale);
    void ClearAimZoom(object owner);
}
