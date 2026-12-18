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
    public override void UsePressed()
    {
        hitTargets.Clear();
        Vector3 center = transform.position + transform.forward * attackOffset;
        foreach (var collider in Physics.OverlapSphere(center, attackRange, hitMask, QueryTriggerInteraction.Ignore))
        {
            var receiver = collider.GetComponentInParent<IHitReceiver>();
            if (receiver != null && hitTargets.Add(receiver)) receiver.ReceiveHit(new Hit(damage, System.Numerics.Vector3.Zero, fromPlayer: true));
        }
        Feedback?.PlayUseFeedback();
    }
}
