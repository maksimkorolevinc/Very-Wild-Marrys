using UnityEngine;

public interface IViewRecoil
{
    Vector2 FrameLookDelta { get; }
    void AddRecoil(float verticalRecoil, float horizontalRecoil = 0f);
    void SetLookSensitivityMultiplier(object owner, float multiplier);
    void ClearLookSensitivityMultiplier(object owner);
}
