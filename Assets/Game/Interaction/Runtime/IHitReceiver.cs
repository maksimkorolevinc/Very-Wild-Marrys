using System.Numerics;

namespace Interaction
{
    public readonly struct Hit
    {
        public float Damage { get; }
        public Vector3 KnockbackVelocity { get; }
        public bool FromPlayer { get; }

        public Hit(float damage) : this(damage, Vector3.Zero) { }

        public Hit(float damage, Vector3 knockbackVelocity, bool fromPlayer = false)
        {
            Damage = System.Math.Max(0f, damage);
            KnockbackVelocity = knockbackVelocity;
            FromPlayer = fromPlayer;
        }
    }
    public interface IHitReceiver { void ReceiveHit(Hit hit); }
}
