using System.Collections.Generic;
using Interaction;
using UnityEngine;

public sealed class MeleeUseStrategy : ItemUseStrategy
{
    [SerializeField] private float attackRange = 4f;
    [SerializeField] private float attackOffset = 1f;
    [SerializeField] private LayerMask hitMask = ~0;
    [SerializeField, Min(0f)] private float damage = 50f;
    private readonly HashSet<IHitReceiver> hitTargets = new();
    private readonly Collider[] overlapBuffer = new Collider[32];
    public override void UsePressed()
    {
        hitTargets.Clear();
        Vector3 center = transform.position + transform.forward * attackOffset;
        int hitCount = Physics.OverlapSphereNonAlloc(center, attackRange, overlapBuffer, hitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            var collider = overlapBuffer[i];
            if (collider == null) continue;
            var receiver = collider.GetComponentInParent<IHitReceiver>();
            if (receiver != null && hitTargets.Add(receiver)) receiver.ReceiveHit(new Hit(damage, System.Numerics.Vector3.Zero, fromPlayer: true));
        }
        Feedback?.PlayUseFeedback();
    }
}
