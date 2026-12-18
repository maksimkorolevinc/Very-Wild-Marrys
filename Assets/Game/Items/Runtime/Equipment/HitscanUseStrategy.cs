using System.Collections.Generic;
using Interaction;
using UnityEngine;
using VContainer;

public sealed class HitscanUseStrategy : ItemUseStrategy, IWeaponReticleProvider
{
    [Header("Ballistics")]
    [SerializeField, Min(0f)] private float fireRate = 0.48f;
    [SerializeField, Min(0f)] private float range = 38f;
    [SerializeField] private LayerMask hitMask = ~0;
    [SerializeField, Min(0f)] private float damage = 75f;
    [SerializeField, Min(0f)] private float knockbackSpeed = 9f;
    [SerializeField, Min(1)] private int pelletCount = 1;
    [SerializeField, Range(0f, 20f)] private float hipSpreadAngle = 5.8f;
    [SerializeField, Range(0f, 15f)] private float adsSpreadAngle = 2.2f;
    [SerializeField, Range(0f, 10f)] private float moveSpreadBonus = 2.0f;
    [SerializeField, Range(0f, 12f)] private float airSpreadBonus = 3.2f;
    [SerializeField, Range(0.3f, 1f)] private float crouchSpreadMultiplier = 0.78f;
    [SerializeField, Range(0f, 6f)] private float bloomPerShot = 1.6f;
    [SerializeField, Min(0.1f)] private float bloomRecoverySpeed = 4.5f;
    [SerializeField, Range(0f, 12f)] private float maxBloom = 5.5f;

    [Header("Distance Falloff & Physics")]
    [SerializeField, Min(0f)] private float falloffStartDistance = 7f;
    [SerializeField, Min(0.1f)] private float falloffEndDistance = 24f;
    [SerializeField, Range(0.05f, 1f)] private float minFalloffMultiplier = 0.25f;
    [SerializeField, Min(0f)] private float physicsImpulsePerPellet = 2.4f;

    [Header("Ammo")]
    [SerializeField] private ResourceDefinition ammoResource;
    [SerializeField, Min(0)] private int ammoPerShot = 1;
    [SerializeField, Min(0f)] private float emptyClickCooldown = 0.25f;

    private Camera playerCamera;
    private ResourceInventory resources;
    private PlayerMotor playerMotor;
    private Transform playerRoot;

    private float cooldown;
    private float currentBloom;
    private bool isAiming;

    private readonly Dictionary<IHitReceiver, AggregatedHit> aggregatedHits = new();
    private ShotPelletVisual[] pelletVisualBuffer = new ShotPelletVisual[16];

    private struct AggregatedHit
    {
        public float Damage;
        public Vector3 Knockback;
    }

    public ResourceDefinition AmmoResource => ammoResource;
    public int AmmoPerShot => ammoPerShot;
    public bool IsAiming => isAiming;
    public float CurrentSpreadDegrees => ComputeSpreadAngle();

    public bool TryGetReticleState(Camera cameraOverride, out WeaponReticleState state)
    {
        Camera cam = cameraOverride != null ? cameraOverride : playerCamera;
        if (Feedback is IWeaponMuzzleProvider muzzleProvider &&
            muzzleProvider.TryGetShotRay(cam, out Vector3 muzzlePos, out Vector3 safeOrigin, out Vector3 barrelDir))
        {
            float aimProgress = Feedback is IWeaponAimFeedback aimFeedback
                ? aimFeedback.AimProgress
                : (isAiming ? 1f : 0f);
            float wallObs = Feedback is IWeaponAimFeedback wallFeedback
                ? wallFeedback.WallObstruction
                : 0f;

            state = new WeaponReticleState(
                active: true,
                barrelOrigin: safeOrigin,
                barrelDirection: barrelDir,
                spreadDegrees: ComputeSpreadAngle(),
                aimProgress: aimProgress,
                wallObstruction: wallObs);
            return true;
        }

        state = default;
        return false;
    }

    [Inject]
    public void Construct(Camera camera, ResourceInventory inventory = null, PlayerMotor motor = null)
    {
        playerCamera = camera;
        resources = inventory;
        playerMotor = motor;
        if (playerMotor != null)
            playerRoot = playerMotor.transform.root;
    }

    public override void Activate()
    {
        isAiming = false;
        currentBloom = 0f;
        (Feedback as IWeaponAimFeedback)?.SetAiming(false);
    }

    public override void Tick(float deltaTime)
    {
        cooldown = Mathf.Max(0f, cooldown - deltaTime);
        if (currentBloom > 0f)
            currentBloom = Mathf.Max(0f, currentBloom - bloomRecoverySpeed * deltaTime);
    }

    public override void SetPaused(bool paused)
    {
        if (paused && isAiming)
            SetAimState(false);
    }

    public override void SecondaryUsePressed() => SetAimState(true);

    public override void SecondaryUseReleased() => SetAimState(false);

    public override void CancelUse()
    {
        SetAimState(false);
        currentBloom = 0f;
    }

    public override void UsePressed()
    {
        if (cooldown > 0f) return;

        if (ammoResource != null && ammoPerShot > 0 && resources != null)
        {
            if (!resources.TrySpend(ammoResource, ammoPerShot))
            {
                cooldown = emptyClickCooldown;
                (Feedback as IItemEmptyFeedback)?.PlayEmptyFeedback();
                return;
            }
        }

        cooldown = fireRate;
        int shots = Mathf.Max(1, pelletCount);
        if (pelletVisualBuffer.Length < shots)
            pelletVisualBuffer = new ShotPelletVisual[shots];

        int recordedVisuals = 0;
        aggregatedHits.Clear();

        if (TryResolveBaseRay(out Vector3 muzzleOrigin, out Vector3 safeOrigin, out Vector3 baseDirection))
        {
            // Check if a wall sits between camera/shoulder and the physical barrel muzzle to prevent wall-clipping shots.
            bool barrelObstructed = TryFindObstruction(safeOrigin, muzzleOrigin, out RaycastHit obstructionHit);
            float spreadAngle = ComputeSpreadAngle();
            float damagePerPellet = damage / shots;
            float knockbackPerPellet = knockbackSpeed / shots;

            for (int i = 0; i < shots; i++)
            {
                Vector3 pelletDir = ApplySpread(baseDirection, spreadAngle, i, shots);

                if (barrelObstructed)
                {
                    RecordHit(obstructionHit, pelletDir, damagePerPellet, knockbackPerPellet, 0f,
                        ref recordedVisuals, safeOrigin);
                    continue;
                }

                if (TryRaycastIgnoringPlayer(muzzleOrigin, pelletDir, range, out RaycastHit hit))
                {
                    RecordHit(hit, pelletDir, damagePerPellet, knockbackPerPellet, hit.distance,
                        ref recordedVisuals, muzzleOrigin);
                }
                else
                {
                    pelletVisualBuffer[recordedVisuals++] = new ShotPelletVisual(
                        muzzleOrigin,
                        muzzleOrigin + pelletDir * Mathf.Min(range, 28f),
                        hitSurface: false,
                        hitNormal: -pelletDir,
                        hitActor: false);
                }
            }

            foreach (var kvp in aggregatedHits)
            {
                Vector3 kb = kvp.Value.Knockback;
                kvp.Key.ReceiveHit(new Hit(
                    kvp.Value.Damage,
                    new System.Numerics.Vector3(kb.x, kb.y, kb.z),
                    fromPlayer: true));
            }
        }

        currentBloom = Mathf.Min(maxBloom, currentBloom + bloomPerShot);

        if (Feedback is IWeaponShotVisualFeedback shotVisuals)
            shotVisuals.PlayShotVisuals(pelletVisualBuffer, recordedVisuals, isAiming);
        else
            Feedback?.PlayUseFeedback();
    }

    private void SetAimState(bool aiming)
    {
        if (isAiming == aiming) return;
        isAiming = aiming;
        (Feedback as IWeaponAimFeedback)?.SetAiming(isAiming);
    }

    private bool TryResolveBaseRay(out Vector3 muzzleOrigin, out Vector3 safeOrigin, out Vector3 baseDirection)
    {
        if (Feedback is IWeaponMuzzleProvider muzzleProvider &&
            muzzleProvider.TryGetShotRay(playerCamera, out muzzleOrigin, out safeOrigin, out baseDirection))
        {
            return true;
        }

        if (playerCamera != null)
        {
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            muzzleOrigin = ray.origin;
            safeOrigin = ray.origin;
            baseDirection = ray.direction;
            return true;
        }

        muzzleOrigin = Vector3.zero;
        safeOrigin = Vector3.zero;
        baseDirection = Vector3.forward;
        return false;
    }

    private float ComputeSpreadAngle()
    {
        if (pelletCount <= 1 && hipSpreadAngle <= 0.001f && adsSpreadAngle <= 0.001f)
            return 0f;

        float aimProgress = Feedback is IWeaponAimFeedback aimFeedback
            ? aimFeedback.AimProgress
            : (isAiming ? 1f : 0f);

        float spread = Mathf.Lerp(hipSpreadAngle, adsSpreadAngle, aimProgress);
        spread += currentBloom * Mathf.Lerp(1f, 0.55f, aimProgress);

        if (playerMotor != null)
        {
            spread += playerMotor.NormalizedMoveSpeed * moveSpreadBonus * Mathf.Lerp(1f, 0.5f, aimProgress);
            if (!playerMotor.grounded)
                spread += airSpreadBonus;
            if (playerMotor.IsCrouching)
                spread *= crouchSpreadMultiplier;
        }

        return Mathf.Max(0f, spread);
    }

    private static Vector3 ApplySpread(Vector3 forward, float coneAngleDeg, int pelletIndex, int totalPellets)
    {
        if (coneAngleDeg <= 0.001f)
            return forward;

        // First pellet stays closer to the center core for reliable sight-picture feedback; rest fill an even disk.
        float radialFactor;
        float theta;
        if (totalPellets > 1 && pelletIndex == 0)
        {
            radialFactor = Random.Range(0f, 0.25f);
            theta = Random.Range(0f, Mathf.PI * 2f);
        }
        else if (totalPellets > 1)
        {
            float ringFraction = (pelletIndex - 0.5f) / (totalPellets - 1);
            radialFactor = Mathf.Clamp01(Mathf.Sqrt(ringFraction) * Random.Range(0.75f, 1.05f));
            float baseAngle = (pelletIndex * 2.3999632f); // Golden-angle spiral for organic even buckshot spread
            theta = baseAngle + Random.Range(-0.32f, 0.32f);
        }
        else
        {
            radialFactor = Mathf.Sqrt(Random.value);
            theta = Random.Range(0f, Mathf.PI * 2f);
        }

        float deflectionRad = coneAngleDeg * radialFactor * Mathf.Deg2Rad;
        Vector3 right = Vector3.Cross(forward, Vector3.up);
        if (right.sqrMagnitude < 0.0001f)
            right = Vector3.Cross(forward, Vector3.right);
        right.Normalize();
        Vector3 up = Vector3.Cross(right, forward).normalized;

        Vector3 offset = (right * Mathf.Cos(theta) + up * Mathf.Sin(theta)) * Mathf.Sin(deflectionRad);
        return (forward * Mathf.Cos(deflectionRad) + offset).normalized;
    }

    private float EvaluateFalloff(float distance)
    {
        if (distance <= falloffStartDistance || falloffEndDistance <= falloffStartDistance)
            return 1f;
        float t = Mathf.InverseLerp(falloffStartDistance, falloffEndDistance, distance);
        return Mathf.Lerp(1f, minFalloffMultiplier, t);
    }

    private bool TryFindObstruction(Vector3 safeOrigin, Vector3 muzzleOrigin, out RaycastHit hit)
    {
        hit = default;
        Vector3 delta = muzzleOrigin - safeOrigin;
        float dist = delta.magnitude;
        if (dist < 0.05f) return false;
        return TryRaycastIgnoringPlayer(safeOrigin, delta / dist, dist, out hit);
    }

    private readonly RaycastHit[] raycastBuffer = new RaycastHit[32];

    private bool TryRaycastIgnoringPlayer(Vector3 origin, Vector3 direction, float maxDist, out RaycastHit bestHit)
    {
        bestHit = default;
        int effectiveMask = hitMask.value & ~(1 << 8); // Never hit Hold-layer viewmodel colliders
        int hitCount = Physics.RaycastNonAlloc(origin, direction, raycastBuffer, maxDist, effectiveMask, QueryTriggerInteraction.Ignore);
        if (hitCount == 0)
            return false;

        float nearest = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = raycastBuffer[i].collider;
            if (col == null) continue;
            if (playerRoot != null && col.transform.root == playerRoot) continue;
            if (raycastBuffer[i].distance < nearest)
            {
                nearest = raycastBuffer[i].distance;
                bestHit = raycastBuffer[i];
                found = true;
            }
        }
        return found;
    }

    private void RecordHit(
        RaycastHit hit,
        Vector3 pelletDir,
        float basePelletDamage,
        float basePelletKnockback,
        float distance,
        ref int recordedVisuals,
        Vector3 visualStart)
    {
        float falloff = EvaluateFalloff(distance);
        float finalDamage = basePelletDamage * falloff;
        Vector3 finalKnockback = pelletDir * (basePelletKnockback * Mathf.Lerp(0.55f, 1f, falloff));

        IHitReceiver receiver = hit.collider.GetComponentInParent<IHitReceiver>();
        if (receiver != null)
        {
            aggregatedHits.TryGetValue(receiver, out AggregatedHit existing);
            existing.Damage += finalDamage;
            existing.Knockback += finalKnockback;
            aggregatedHits[receiver] = existing;
        }
        else if (physicsImpulsePerPellet > 0f && hit.rigidbody != null && !hit.rigidbody.isKinematic)
        {
            hit.rigidbody.AddForceAtPosition(
                pelletDir * (physicsImpulsePerPellet * falloff),
                hit.point,
                ForceMode.Impulse);
        }

        pelletVisualBuffer[recordedVisuals++] = new ShotPelletVisual(
            visualStart,
            hit.point,
            hitSurface: true,
            hitNormal: hit.normal,
            hitActor: receiver != null);
    }
}
