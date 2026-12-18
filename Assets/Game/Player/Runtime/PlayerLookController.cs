using System.Collections.Generic;
using Infrastructure.Unity.Input;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerLookController : MonoBehaviour, IViewRecoil
{
    [SerializeField] private Transform playerCam;
    [SerializeField] private Transform orientation;
    [SerializeField] private PlayerInputRouter inputRouter;
    [SerializeField] private PlayerMotor motor;
    [SerializeField] private FPCameraFeel cameraFeel;

    [Header("Look")]
    [SerializeField] private float sensitivity = 10f;
    [SerializeField] private float sensMultiplier = 1f;

    [Header("Recoil Smoothing")]
    [SerializeField, Min(1f)] private float recoilKickSpeed = 28f;

    private readonly Dictionary<object, float> sensitivityModifiers = new();
    private float xRotation;
    private float desiredYaw;
    private Vector2 pendingRecoil;
    private Vector2 frameLookDelta;

    public Vector2 FrameLookDelta => frameLookDelta;

    private void Awake()
    {
        if (inputRouter == null)
            inputRouter = GetComponentInParent<PlayerInputRouter>();
        if (motor == null)
            motor = GetComponentInParent<PlayerMotor>();
        if (cameraFeel == null && playerCam != null)
            cameraFeel = playerCam.GetComponent<FPCameraFeel>() ?? playerCam.GetComponentInChildren<FPCameraFeel>(true);

        if (playerCam != null)
        {
            Vector3 initial = playerCam.localRotation.eulerAngles;
            xRotation = NormalizePitch(initial.x);
            desiredYaw = initial.y;
        }
    }

    private void Update()
    {
        frameLookDelta = Vector2.zero;

        if (motor == null || !motor.ControlsEnabled ||
            inputRouter == null || playerCam == null || orientation == null)
        {
            pendingRecoil = Vector2.zero;
            return;
        }

        // R temporarily transfers mouse delta to the held-world-object motor.
        if (inputRouter.RotatePressed)
            return;

        float effectiveSensMultiplier = sensMultiplier * ComputeSensitivityModifier();
        Vector2 lookInput = inputRouter.Look;
        float mouseX = lookInput.x * sensitivity * Time.fixedDeltaTime * effectiveSensMultiplier;
        float mouseY = lookInput.y * sensitivity * Time.fixedDeltaTime * effectiveSensMultiplier;
        frameLookDelta = new Vector2(mouseX, mouseY);

        // Apply pending weapon recoil over a short, snappy spring-like ramp instead of a 1-frame snap.
        Vector2 recoilStep = Vector2.zero;
        if (pendingRecoil.sqrMagnitude > 0.0001f)
        {
            float blend = 1f - Mathf.Exp(-recoilKickSpeed * Time.deltaTime);
            recoilStep = pendingRecoil * blend;
            pendingRecoil -= recoilStep;
            if (pendingRecoil.sqrMagnitude < 0.0004f)
            {
                recoilStep += pendingRecoil;
                pendingRecoil = Vector2.zero;
            }
        }

        cameraFeel?.SetLookDelta(frameLookDelta);
        desiredYaw += mouseX + recoilStep.x;
        xRotation = Mathf.Clamp(xRotation - mouseY - recoilStep.y, -90f, 90f);
        ApplyLook();
    }

    public void AddRecoil(float verticalRecoil, float horizontalRecoil = 0f)
    {
        if (playerCam == null || orientation == null)
            return;

        // Instant initial punch (35%) + rapid snappy follow-through (65%) for weighty weapon kick.
        float immediateV = verticalRecoil * 0.35f;
        float immediateH = horizontalRecoil * 0.35f;
        pendingRecoil.y += verticalRecoil - immediateV;
        pendingRecoil.x += horizontalRecoil - immediateH;

        xRotation = Mathf.Clamp(xRotation - immediateV, -90f, 90f);
        desiredYaw += immediateH;
        ApplyLook();
    }

    public void SetLookSensitivityMultiplier(object owner, float multiplier)
    {
        if (owner == null) return;
        float clamped = Mathf.Clamp(multiplier, 0.1f, 2f);
        if (Mathf.Approximately(clamped, 1f))
            sensitivityModifiers.Remove(owner);
        else
            sensitivityModifiers[owner] = clamped;
    }

    public void ClearLookSensitivityMultiplier(object owner)
    {
        if (owner == null) return;
        sensitivityModifiers.Remove(owner);
    }

    private float ComputeSensitivityModifier()
    {
        float result = 1f;
        foreach (float modifier in sensitivityModifiers.Values)
            result *= modifier;
        return result;
    }

    private void ApplyLook()
    {
        Quaternion lookRotation = Quaternion.Euler(xRotation, desiredYaw, 0f);
        if (cameraFeel != null && cameraFeel.transform == playerCam)
            cameraFeel.SetLookRotation(lookRotation);
        else
            playerCam.localRotation = lookRotation;

        orientation.localRotation = Quaternion.Euler(0f, desiredYaw, 0f);
    }

    private static float NormalizePitch(float degrees)
    {
        return degrees > 180f ? degrees - 360f : degrees;
    }
}
