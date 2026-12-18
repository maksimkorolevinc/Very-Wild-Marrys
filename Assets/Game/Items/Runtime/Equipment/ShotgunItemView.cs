using System.Collections.Generic;
using Interaction;
using Unity.Cinemachine;
using UnityEngine;
using VContainer;

/// <summary>
/// First-person shotgun presentation with Lockdown Protocol-inspired handling:
/// physical spring-damper barrel inertia (free-aim lag), ADS iron-sight alignment on RMB,
/// wall proximity pullback, spring recoil recovery, and stylized pellet tracers/impacts.
/// </summary>
public sealed class ShotgunItemView : MonoBehaviour,
    IEquippedItemView,
    IItemUseFeedback,
    IItemEmptyFeedback,
    IItemPauseView,
    IItemTickView,
    IWeaponAimFeedback,
    IWeaponMuzzleProvider,
    IWeaponShotVisualFeedback
{
    [Header("References")]
    [SerializeField] private GameObject shotgunModel;
    [SerializeField] private Transform firePoint;
    [SerializeField] private GameObject gunEffect;

    [Header("Poses (Local to CharCam)")]
    [SerializeField] private Vector3 hipLocalPosition = new(0.36f, -0.30f, 0.96f);
    [SerializeField] private Vector3 hipLocalEuler = new(1.2f, -1.6f, -1.5f);
    [SerializeField] private Vector3 adsLocalPosition = new(0f, -0.118f, 0.88f);
    [SerializeField] private Vector3 adsLocalEuler = new(0f, 0f, 0f);
    [SerializeField, Min(1f)] private float adsBlendSpeed = 12f;
    [SerializeField] private bool suppressCrosshairWhenEquipped = false;

    [Header("ADS Camera & Sensitivity")]
    [SerializeField, Range(0f, 30f)] private float adsFovZoom = 15f;
    [SerializeField, Range(0.15f, 1f)] private float adsCameraMotionScale = 0.35f;
    [SerializeField, Range(0.25f, 1f)] private float adsSensitivityMultiplier = 0.62f;

    [Header("Free-Aim & Barrel Inertia (Spring-Damper)")]
    [SerializeField] private float hipSwayYawGain = 0.72f;
    [SerializeField] private float hipSwayPitchGain = 0.62f;
    [SerializeField] private float hipMaxSwayYaw = 7.5f;
    [SerializeField] private float hipMaxSwayPitch = 5.5f;
    [SerializeField] private float adsMaxSwayYaw = 2.0f;
    [SerializeField] private float adsMaxSwayPitch = 1.5f;
    [SerializeField] private float swayRollFactor = 0.85f;
    [SerializeField] private float swayPositionFactor = 0.0045f;
    [SerializeField, Min(10f)] private float hipSwayStiffness = 78f;
    [SerializeField, Min(1f)] private float hipSwayDamping = 12.5f;
    [SerializeField, Min(10f)] private float adsSwayStiffness = 165f;
    [SerializeField, Min(1f)] private float adsSwayDamping = 21f;

    [Header("Movement Bob, Strafe & Idle Sway")]
    [SerializeField] private float walkBobAmountX = 0.014f;
    [SerializeField] private float walkBobAmountY = 0.016f;
    [SerializeField] private float walkBobFrequency = 9.5f;
    [SerializeField] private float strafeRollAngle = 3.2f;
    [SerializeField] private Vector3 sprintEulerOffset = new(6f, -11f, 8f);
    [SerializeField] private Vector3 sprintPosOffset = new(-0.04f, -0.05f, -0.04f);
    [SerializeField] private float idleSwayAmplitude = 0.45f;
    [SerializeField] private float idleSwayFrequency = 1.25f;

    [Header("Wall Proximity Pullback")]
    [SerializeField] private bool wallPullbackEnabled = true;
    [SerializeField, Min(0.2f)] private float wallCheckDistance = 1.02f;
    [SerializeField, Min(0.02f)] private float wallCheckRadius = 0.11f;
    [SerializeField] private Vector3 wallPullbackPos = new(0.03f, -0.06f, -0.34f);
    [SerializeField] private Vector3 wallPullbackEuler = new(-26f, -16f, 11f);
    [SerializeField, Min(1f)] private float wallBlendSpeed = 16f;

    [Header("Spring Recoil & Audio")]
    [SerializeField] private SoundData shootSound;
    [SerializeField] private SoundData emptyClickSound;
    [SerializeField] private float recoilDuration = 0.28f;
    [SerializeField] private float modelKickback = 0.18f;
    [SerializeField] private float modelPitchKick = 24f;
    [SerializeField] private float modelYawKick = 3.5f;
    [SerializeField] private float modelRollKick = 6.5f;
    [SerializeField, Min(20f)] private float recoilPosStiffness = 140f;
    [SerializeField, Min(2f)] private float recoilPosDamping = 17f;
    [SerializeField, Min(20f)] private float recoilRotStiffness = 125f;
    [SerializeField, Min(2f)] private float recoilRotDamping = 15f;
    [SerializeField] private float adsRecoilMultiplier = 0.72f;
    [SerializeField] private float fovPunchAmount = 4.5f;
    [SerializeField] private Vector3 fpCameraKickRot = new(-7.5f, 0f, 0f);
    [SerializeField] private Vector3 fpCameraKickPos = new(0f, -0.015f, -0.08f);
    [SerializeField] private float cameraVerticalRecoil = 5.4f;
    [SerializeField] private float randomHorizontalKick = 1.8f;
    [SerializeField] private float cameraShakeForce = 1.6f;

    [Header("Stylized Shot VFX")]
    [SerializeField] private bool spawnPelletTracers = true;
    [SerializeField] private float tracerDuration = 0.075f;
    [SerializeField] private float tracerStartWidth = 0.014f;
    [SerializeField] private float tracerEndWidth = 0.005f;
    [SerializeField] private Color tracerColor = new(1f, 0.92f, 0.68f, 0.85f);
    [SerializeField] private Color impactSparkColor = new(1f, 0.84f, 0.45f, 0.95f);
    [SerializeField] private Color impactDustColor = new(0.86f, 0.82f, 0.75f, 0.85f);

    private AudioService audioService;
    private CinemachineImpulseSource impulseSource;
    private IWeaponCameraFeedback cameraFeedback;
    private IViewRecoil viewRecoil;
    private Camera playerCamera;
    private PlayerMotor playerMotor;
    private Transform playerRoot;

    private SoundHandle shot;
    private bool isEquipped;
    private bool isPaused;
    private bool aimRequested;
    private float aimProgress;
    private float wallPush;
    private float bobPhase;
    private float idlePhase;
    private float sprintBlend;
    private float verticalVelocityOffset;

    // 2nd-order spring states (free-aim lag + recoil)
    private Vector2 freeAimAngles;
    private Vector2 freeAimVelocity;
    private Vector3 recoilPos;
    private Vector3 recoilPosVel;
    private Vector3 recoilRot;
    private Vector3 recoilRotVel;
    private float emptyClickTwist;
    private float emptyClickVel;
    private float muzzleFlashTimer;
    private Light muzzleFlashLight;

    // Active lightweight tracer & impact visuals
    private readonly List<TracerInstance> activeTracers = new();
    private Material tracerMaterial;

    private sealed class TracerInstance
    {
        public GameObject Root;
        public LineRenderer Line;
        public float Remaining;
        public float Duration;
    }

    public bool IsAiming => aimRequested && isEquipped && !isPaused;
    public float AimProgress => aimProgress;
    public float WallObstruction => wallPush;
    public bool SuppressesCrosshair => suppressCrosshairWhenEquipped && isEquipped;

    [Inject]
    public void Construct(
        AudioService configuredAudioService,
        IWeaponCameraFeedback configuredCameraFeedback,
        IViewRecoil configuredViewRecoil,
        Camera configuredCamera = null,
        PlayerMotor configuredMotor = null)
    {
        audioService = configuredAudioService;
        cameraFeedback = configuredCameraFeedback;
        viewRecoil = configuredViewRecoil;
        playerCamera = configuredCamera;
        playerMotor = configuredMotor;
        if (playerMotor != null)
            playerRoot = playerMotor.transform.root;
    }

    private void Awake()
    {
        impulseSource = GetComponent<CinemachineImpulseSource>();
        if (playerRoot == null)
        {
            var motor = GetComponentInParent<PlayerMotor>();
            if (motor != null)
            {
                playerMotor = motor;
                playerRoot = motor.transform.root;
            }
        }
        CreateMuzzleFlashLight();
    }

    public void ShowEquipped()
    {
        isEquipped = true;
        isPaused = false;
        aimRequested = false;
        aimProgress = 0f;
        wallPush = 0f;
        ResetSprings();
        if (shotgunModel != null)
        {
            shotgunModel.SetActive(true);
            ApplyModelTransform(0f);
        }
    }

    public void HideEquipped()
    {
        CancelPresentation();
        isEquipped = false;
        if (shotgunModel != null)
            shotgunModel.SetActive(false);
    }

    public void SetAiming(bool aiming)
    {
        aimRequested = aiming && isEquipped && !isPaused;
        if (!aimRequested)
            ClearCameraAimOverrides();
    }

    public void TickPresentation(float deltaTime)
    {
        if (!isEquipped || isPaused || shotgunModel == null)
            return;

        float dt = Mathf.Clamp(deltaTime, 0.0001f, 0.05f);

        UpdateWallPullback(dt);
        UpdateAimState(dt);
        UpdateFreeAimSpring(dt);
        UpdateRecoilSprings(dt);
        UpdateMovementAndIdle(dt);
        ApplyModelTransform(dt);
        UpdateMuzzleFlash(dt);
        UpdateTracers(dt);
    }

    public bool TryGetShotRay(
        Camera cameraRef,
        out Vector3 muzzlePosition,
        out Vector3 safeOrigin,
        out Vector3 barrelDirection)
    {
        Camera cam = cameraRef != null ? cameraRef : playerCamera;
        if (firePoint == null || shotgunModel == null)
        {
            if (cam != null)
            {
                Ray fallback = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                muzzlePosition = fallback.origin;
                safeOrigin = fallback.origin;
                barrelDirection = fallback.direction;
                return true;
            }
            muzzlePosition = transform.position;
            safeOrigin = transform.position;
            barrelDirection = transform.forward;
            return false;
        }

        // Physical barrel direction directly reflects live free-aim lag, recoil climb, and wall pullback.
        muzzlePosition = firePoint.position;
        safeOrigin = transform.position;

        // From ADS, firePoint.forward aligns straight down the sights + live sway/recoil.
        // From hip, blend slight convergence so close/mid hip shots match barrel feel without harsh parallax.
        Vector3 rawBarrelForward = firePoint.forward;
        if (aimProgress < 0.99f && wallPush < 0.25f)
        {
            // Compute the barrel's physical angular offset relative to the un-swayed hip pose
            Quaternion restHipRot = transform.rotation * Quaternion.Euler(hipLocalEuler);
            Quaternion physicalDelta = firePoint.rotation * Quaternion.Inverse(restHipRot);
            Vector3 hipWorldAimDir = physicalDelta * transform.forward;
            barrelDirection = Vector3.Slerp(hipWorldAimDir, rawBarrelForward, aimProgress).normalized;
        }
        else
        {
            barrelDirection = rawBarrelForward.normalized;
        }

        return true;
    }

    public void PlayUseFeedback()
    {
        TriggerShotRecoilAndAudio(IsAiming);
    }

    public void PlayShotVisuals(ShotPelletVisual[] pellets, int pelletCount, bool isAiming)
    {
        TriggerShotRecoilAndAudio(isAiming);

        if (spawnPelletTracers && pellets != null && pelletCount > 0)
        {
            Vector3 visualStart = firePoint != null ? firePoint.position : transform.position;
            for (int i = 0; i < pelletCount; i++)
            {
                ShotPelletVisual p = pellets[i];
                SpawnTracer(visualStart, p.End);
                if (p.HitSurface)
                    SpawnImpactBurst(p.End, p.HitNormal, p.HitActor);
            }
        }
    }

    private void TriggerShotRecoilAndAudio(bool isAiming)
    {
        if (shootSound != null && shootSound.clip != null && audioService != null)
        {
            shot.Stop();
            shot = audioService.CreateSound()
                .WithSoundData(shootSound)
                .WithRandomPitch()
                .With2D()
                .Play();
        }

        float adsScale = isAiming ? adsRecoilMultiplier : 1f;

        // Inject crisp physical velocity impulses into weapon spring-damper oscillators
        recoilPosVel += new Vector3(
            Random.Range(-0.08f, 0.08f),
            0.35f * adsScale,
            -modelKickback * 19f * adsScale);

        recoilRotVel += new Vector3(
            -modelPitchKick * 16f * adsScale,
            Random.Range(-modelYawKick, modelYawKick) * 14f * adsScale,
            Random.Range(-modelRollKick, modelRollKick) * 14f * adsScale);

        // Kick free-aim barrel upward too so follow-up shots physically climb unless controlled
        freeAimVelocity += new Vector2(
            Random.Range(-14f, 14f) * adsScale,
            34f * adsScale);

        if (fovPunchAmount > 0f)
            cameraFeedback?.PunchFov(fovPunchAmount * adsScale, recoilDuration * 0.65f);

        Vector3 targetRot = fpCameraKickRot * adsScale;
        targetRot.z += Random.Range(-randomHorizontalKick, randomHorizontalKick) * adsScale;
        cameraFeedback?.PlayWeaponRecoil(targetRot, fpCameraKickPos * adsScale, recoilDuration);
        impulseSource?.GenerateImpulse(cameraShakeForce * adsScale);

        viewRecoil?.AddRecoil(
            cameraVerticalRecoil * adsScale,
            Random.Range(-randomHorizontalKick, randomHorizontalKick) * adsScale);

        if (muzzleFlashLight != null)
        {
            muzzleFlashLight.enabled = true;
            muzzleFlashLight.intensity = 5.5f;
            muzzleFlashTimer = 0.065f;
        }

        if (gunEffect != null && firePoint != null)
        {
            GameObject smoke = Instantiate(gunEffect, firePoint.position, firePoint.rotation);
            SetLayerRecursive(smoke, 0);
            Destroy(smoke, 4f);
        }
    }

    public void PlayEmptyFeedback()
    {
        if (emptyClickSound != null && emptyClickSound.clip != null && audioService != null)
        {
            audioService.CreateSound()
                .WithSoundData(emptyClickSound)
                .WithRandomPitch()
                .With2D()
                .Play();
        }

        emptyClickVel += 55f;
        recoilPosVel.z -= 0.45f;
    }

    public void CancelPresentation()
    {
        aimRequested = false;
        aimProgress = 0f;
        wallPush = 0f;
        ClearCameraAimOverrides();
        ResetSprings();
        shot.Stop();
        if (muzzleFlashLight != null)
            muzzleFlashLight.enabled = false;
        CleanupTracers();
        if (shotgunModel != null)
        {
            shotgunModel.transform.localPosition = hipLocalPosition;
            shotgunModel.transform.localRotation = Quaternion.Euler(hipLocalEuler);
        }
    }

    public void SetPaused(bool paused)
    {
        isPaused = paused;
        if (paused)
        {
            aimRequested = false;
            ClearCameraAimOverrides();
        }
        shot.SetPaused(paused);
    }

    private readonly RaycastHit[] wallCastBuffer = new RaycastHit[16];

    private void UpdateWallPullback(float dt)
    {
        float targetPush = 0f;
        if (wallPullbackEnabled)
        {
            Vector3 dir = transform.forward;
            float backOffset = wallCheckRadius + 0.04f;
            Vector3 origin = transform.position - dir * backOffset;
            float castDistance = wallCheckDistance + backOffset;
            int mask = ~(1 << 8); // Exclude Hold layer
            int hitCount = Physics.SphereCastNonAlloc(origin, wallCheckRadius, dir, wallCastBuffer, castDistance, mask, QueryTriggerInteraction.Ignore);
            float nearest = wallCheckDistance;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = wallCastBuffer[i].collider;
                if (col == null) continue;
                if (playerRoot != null && col.transform.root == playerRoot) continue;
                float effectiveDist = Mathf.Max(0f, wallCastBuffer[i].distance - backOffset);
                if (effectiveDist < nearest)
                    nearest = effectiveDist;
            }
            if (nearest < wallCheckDistance)
                targetPush = Mathf.Clamp01(1f - (nearest / wallCheckDistance));
        }

        wallPush = Mathf.Lerp(wallPush, targetPush, 1f - Mathf.Exp(-wallBlendSpeed * dt));
    }

    private void UpdateAimState(float dt)
    {
        // Pushing barrel hard into a wall lowers ADS naturally
        bool canAimNow = aimRequested && wallPush < 0.55f;
        float targetAim = canAimNow ? 1f : 0f;
        aimProgress = Mathf.Lerp(aimProgress, targetAim, 1f - Mathf.Exp(-adsBlendSpeed * dt));
        if (aimProgress < 0.002f && targetAim == 0f)
            aimProgress = 0f;
        else if (aimProgress > 0.998f && targetAim == 1f)
            aimProgress = 1f;

        if (aimProgress > 0.001f)
        {
            cameraFeedback?.SetAimZoom(
                this,
                -adsFovZoom * aimProgress,
                Mathf.Lerp(1f, adsCameraMotionScale, aimProgress));
            viewRecoil?.SetLookSensitivityMultiplier(
                this,
                Mathf.Lerp(1f, adsSensitivityMultiplier, aimProgress));
        }
        else
        {
            ClearCameraAimOverrides();
        }
    }

    private void UpdateFreeAimSpring(float dt)
    {
        Vector2 lookDelta = viewRecoil != null ? viewRecoil.FrameLookDelta : Vector2.zero;

        // Barrel physically lags behind rapid mouse turns (free-aim feel)
        float aimFactor = Mathf.Lerp(1f, 0.34f, aimProgress);
        freeAimAngles.x -= lookDelta.x * hipSwayYawGain * aimFactor;
        freeAimAngles.y -= lookDelta.y * hipSwayPitchGain * aimFactor;

        float maxYaw = Mathf.Lerp(hipMaxSwayYaw, adsMaxSwayYaw, aimProgress);
        float maxPitch = Mathf.Lerp(hipMaxSwayPitch, adsMaxSwayPitch, aimProgress);
        freeAimAngles.x = Mathf.Clamp(freeAimAngles.x, -maxYaw, maxYaw);
        freeAimAngles.y = Mathf.Clamp(freeAimAngles.y, -maxPitch, maxPitch);

        float stiffness = Mathf.Lerp(hipSwayStiffness, adsSwayStiffness, aimProgress);
        float damping = Mathf.Lerp(hipSwayDamping, adsSwayDamping, aimProgress);

        // 2nd-order spring pull back toward neutral sight alignment
        Vector2 accel = -stiffness * freeAimAngles - damping * freeAimVelocity;
        freeAimVelocity += accel * dt;
        freeAimAngles += freeAimVelocity * dt;
        freeAimAngles.x = Mathf.Clamp(freeAimAngles.x, -maxYaw * 1.25f, maxYaw * 1.25f);
        freeAimAngles.y = Mathf.Clamp(freeAimAngles.y, -maxPitch * 1.25f, maxPitch * 1.25f);
    }

    private void UpdateRecoilSprings(float dt)
    {
        Vector3 posAccel = -recoilPosStiffness * recoilPos - recoilPosDamping * recoilPosVel;
        recoilPosVel += posAccel * dt;
        recoilPos += recoilPosVel * dt;

        Vector3 rotAccel = -recoilRotStiffness * recoilRot - recoilRotDamping * recoilRotVel;
        recoilRotVel += rotAccel * dt;
        recoilRot += recoilRotVel * dt;

        float clickAccel = -220f * emptyClickTwist - 22f * emptyClickVel;
        emptyClickVel += clickAccel * dt;
        emptyClickTwist += emptyClickVel * dt;
    }

    private void UpdateMovementAndIdle(float dt)
    {
        idlePhase += dt * idleSwayFrequency * Mathf.PI * 2f;

        bool sprinting = playerMotor != null && playerMotor.IsSprinting && aimProgress < 0.2f;
        sprintBlend = Mathf.Lerp(sprintBlend, sprinting ? 1f : 0f, 1f - Mathf.Exp(-10f * dt));

        float speed01 = playerMotor != null && playerMotor.grounded ? playerMotor.NormalizedMoveSpeed : 0f;
        if (speed01 > 0.05f)
            bobPhase += dt * walkBobFrequency * Mathf.Lerp(0.75f, 1.32f, speed01);

        float targetVelY = 0f;
        if (playerMotor != null && !playerMotor.grounded)
        {
            var rb = playerMotor.GetComponent<Rigidbody>();
            if (rb != null)
                targetVelY = Mathf.Clamp(-rb.linearVelocity.y * 0.006f, -0.055f, 0.055f);
        }
        verticalVelocityOffset = Mathf.Lerp(verticalVelocityOffset, targetVelY, 1f - Mathf.Exp(-12f * dt));
    }

    private void ApplyModelTransform(float dt)
    {
        if (shotgunModel == null) return;

        // Smooth S-curve for ADS pose
        float adsT = aimProgress * aimProgress * (3f - 2f * aimProgress);
        Vector3 basePos = Vector3.Lerp(hipLocalPosition, adsLocalPosition, adsT);
        Vector3 baseEuler = new Vector3(
            Mathf.LerpAngle(hipLocalEuler.x, adsLocalEuler.x, adsT),
            Mathf.LerpAngle(hipLocalEuler.y, adsLocalEuler.y, adsT),
            Mathf.LerpAngle(hipLocalEuler.z, adsLocalEuler.z, adsT));

        // Walk figure-8 bob + jump inertia + idle breathing (reduced in ADS and crouch)
        float motionScale = Mathf.Lerp(1f, 0.22f, adsT);
        if (playerMotor != null && playerMotor.IsCrouching)
            motionScale *= 0.65f;

        float speed01 = playerMotor != null && playerMotor.grounded ? playerMotor.NormalizedMoveSpeed : 0f;
        Vector3 bobPos = new Vector3(
            Mathf.Sin(bobPhase * 0.5f) * walkBobAmountX * speed01,
            -Mathf.Abs(Mathf.Sin(bobPhase)) * walkBobAmountY * speed01 + verticalVelocityOffset,
            0f) * motionScale;

        // Strafe roll
        float strafeRoll = 0f;
        if (playerMotor != null && playerCamera != null)
        {
            var rb = playerMotor.GetComponent<Rigidbody>();
            if (rb != null)
            {
                float rightSpeed = Vector3.Dot(rb.linearVelocity, playerCamera.transform.right);
                strafeRoll = -Mathf.Clamp(rightSpeed / 7.5f, -1f, 1f) * strafeRollAngle * motionScale;
            }
        }

        // Subtle organic breathing sway
        Vector3 idleRot = new Vector3(
            Mathf.Sin(idlePhase) * idleSwayAmplitude,
            Mathf.Cos(idlePhase * 0.65f) * idleSwayAmplitude * 0.7f,
            Mathf.Sin(idlePhase * 0.5f) * idleSwayAmplitude * 0.4f) * motionScale;

        // Free-aim lag offset (both rotation & slight positional parallax)
        Vector3 swayRot = new Vector3(
            -freeAimAngles.y,
            freeAimAngles.x,
            -freeAimAngles.x * swayRollFactor);
        Vector3 swayPos = new Vector3(
            freeAimAngles.x * swayPositionFactor * Mathf.Lerp(1f, 0.35f, adsT),
            freeAimAngles.y * swayPositionFactor * 0.75f * Mathf.Lerp(1f, 0.35f, adsT),
            0f);

        // Sprint cant (only outside ADS)
        float sprintFactor = sprintBlend * (1f - adsT);
        Vector3 sprintPos = sprintPosOffset * sprintFactor;
        Vector3 sprintRot = sprintEulerOffset * sprintFactor;

        // Wall obstruction pullback
        Vector3 wallPos = wallPullbackPos * wallPush;
        Vector3 wallRot = wallPullbackEuler * wallPush;

        Vector3 finalPos = basePos + bobPos + swayPos + sprintPos + wallPos + recoilPos;
        Vector3 finalEuler = baseEuler + idleRot + swayRot + sprintRot + wallRot + recoilRot;
        finalEuler.z += strafeRoll + emptyClickTwist;

        shotgunModel.transform.localPosition = finalPos;
        shotgunModel.transform.localRotation = Quaternion.Euler(finalEuler);
    }

    private void CreateMuzzleFlashLight()
    {
        if (firePoint == null) return;
        var lightGo = new GameObject("MuzzleFlashLight");
        lightGo.transform.SetParent(firePoint, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.05f, 0.35f);
        muzzleFlashLight = lightGo.AddComponent<Light>();
        muzzleFlashLight.type = LightType.Point;
        muzzleFlashLight.color = new Color(1f, 0.78f, 0.42f);
        muzzleFlashLight.range = 6.5f;
        muzzleFlashLight.intensity = 0f;
        muzzleFlashLight.shadows = LightShadows.None;
        muzzleFlashLight.enabled = false;
    }

    private void UpdateMuzzleFlash(float dt)
    {
        if (muzzleFlashLight == null || !muzzleFlashLight.enabled) return;
        muzzleFlashTimer -= dt;
        if (muzzleFlashTimer <= 0f)
        {
            muzzleFlashLight.enabled = false;
            muzzleFlashLight.intensity = 0f;
        }
        else
        {
            muzzleFlashLight.intensity = Mathf.Lerp(0f, 5.5f, muzzleFlashTimer / 0.065f);
        }
    }

    private void SpawnTracer(Vector3 start, Vector3 end)
    {
        if (tracerMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            tracerMaterial = new Material(shader);
            tracerMaterial.color = tracerColor;
        }

        var go = new GameObject("PelletTracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = tracerStartWidth;
        lr.endWidth = tracerEndWidth;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = tracerMaterial;
        lr.startColor = tracerColor;
        lr.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0.12f);

        activeTracers.Add(new TracerInstance
        {
            Root = go,
            Line = lr,
            Remaining = tracerDuration,
            Duration = Mathf.Max(0.01f, tracerDuration)
        });
    }

    private void SpawnImpactBurst(Vector3 point, Vector3 normal, bool hitActor)
    {
        var go = new GameObject("PelletImpact");
        go.transform.position = point + normal * 0.015f;
        go.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
        main.gravityModifier = 0.7f;
        main.startColor = hitActor ? impactSparkColor : impactDustColor;
        main.maxParticles = 10;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, hitActor ? (short)6 : (short)4) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = 0.02f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        if (tracerMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            tracerMaterial = new Material(shader);
        }
        renderer.sharedMaterial = tracerMaterial;

        ps.Play();
        Destroy(go, 0.6f);
    }

    private void UpdateTracers(float dt)
    {
        for (int i = activeTracers.Count - 1; i >= 0; i--)
        {
            var t = activeTracers[i];
            t.Remaining -= dt;
            if (t.Remaining <= 0f || t.Root == null)
            {
                if (t.Root != null) Destroy(t.Root);
                activeTracers.RemoveAt(i);
                continue;
            }
            float a = Mathf.Clamp01(t.Remaining / t.Duration);
            t.Line.startColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, tracerColor.a * a);
            t.Line.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, tracerColor.a * 0.15f * a);
        }
    }

    private void CleanupTracers()
    {
        for (int i = 0; i < activeTracers.Count; i++)
            if (activeTracers[i].Root != null) Destroy(activeTracers[i].Root);
        activeTracers.Clear();
    }

    private void ResetSprings()
    {
        freeAimAngles = Vector2.zero;
        freeAimVelocity = Vector2.zero;
        recoilPos = Vector3.zero;
        recoilPosVel = Vector3.zero;
        recoilRot = Vector3.zero;
        recoilRotVel = Vector3.zero;
        emptyClickTwist = 0f;
        emptyClickVel = 0f;
        sprintBlend = 0f;
        verticalVelocityOffset = 0f;
    }

    private void ClearCameraAimOverrides()
    {
        cameraFeedback?.ClearAimZoom(this);
        viewRecoil?.ClearLookSensitivityMultiplier(this);
    }

    private static void SetLayerRecursive(GameObject target, int layer)
    {
        target.layer = layer;
        Transform t = target.transform;
        for (int i = 0; i < t.childCount; i++)
            SetLayerRecursive(t.GetChild(i).gameObject, layer);
    }

    private void OnDisable() => CancelPresentation();

    private void OnDestroy()
    {
        CancelPresentation();
        if (tracerMaterial != null)
            Destroy(tracerMaterial);
    }
}
