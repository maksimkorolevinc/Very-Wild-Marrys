using UnityEngine;

namespace Interaction
{
    public readonly struct ShotPelletVisual
    {
        public Vector3 Start { get; }
        public Vector3 End { get; }
        public bool HitSurface { get; }
        public Vector3 HitNormal { get; }
        public bool HitActor { get; }

        public ShotPelletVisual(Vector3 start, Vector3 end, bool hitSurface, Vector3 hitNormal, bool hitActor)
        {
            Start = start;
            End = end;
            HitSurface = hitSurface;
            HitNormal = hitNormal;
            HitActor = hitActor;
        }
    }

    public readonly struct WeaponReticleState
    {
        public bool Active { get; }
        public Vector3 BarrelOrigin { get; }
        public Vector3 BarrelDirection { get; }
        public float SpreadDegrees { get; }
        public float AimProgress { get; }
        public float WallObstruction { get; }

        public WeaponReticleState(
            bool active,
            Vector3 barrelOrigin,
            Vector3 barrelDirection,
            float spreadDegrees,
            float aimProgress,
            float wallObstruction)
        {
            Active = active;
            BarrelOrigin = barrelOrigin;
            BarrelDirection = barrelDirection;
            SpreadDegrees = spreadDegrees;
            AimProgress = aimProgress;
            WallObstruction = wallObstruction;
        }
    }

    public interface IWeaponAimFeedback : IWeaponAimState
    {
        float WallObstruction { get; }
        void SetAiming(bool aiming);
    }

    public interface IWeaponMuzzleProvider
    {
        bool TryGetShotRay(
            Camera playerCamera,
            out Vector3 muzzlePosition,
            out Vector3 safeOrigin,
            out Vector3 barrelDirection);
    }

    public interface IWeaponReticleProvider
    {
        bool TryGetReticleState(Camera playerCamera, out WeaponReticleState state);
    }

    public interface IWeaponShotVisualFeedback
    {
        void PlayShotVisuals(ShotPelletVisual[] pellets, int pelletCount, bool isAiming);
    }
}
