using System;
using System.Collections.Generic;
using UnityEngine;
using Interaction;

/// <summary>
/// Single-raycast detector attached to the player camera.
/// Checks the colliders along the look ray and exposes the closest eligible hit.
/// All interaction scripts read from this instead of doing their own raycasts.
/// </summary>
public class PlayerLookDetector : MonoBehaviour
{
    [SerializeField] private float detectRange = 5f;
    [SerializeField] private LayerMask detectionMask = ~0;

    private static readonly IComparer<RaycastHit> HitDistanceComparer =
        Comparer<RaycastHit>.Create(static (a, b) => a.distance.CompareTo(b.distance));

    private RaycastHit[] hits = new RaycastHit[16];
    private Transform playerRoot;
    private RaycastHit? hit;
    private bool lookingAtPickup, lookingAtInteractable;
    private IInteractionTarget interactionTarget;
    private GameObject pickup;
    private IHoldable holdable;

    public Ray AimRay => new(transform.position, transform.forward);
    
    /// <summary>
    /// The hit from this frame, while its collider remains available.
    /// </summary>
    public RaycastHit? CurrentHit
    {
        get
        {
            var collider = hit?.collider;
            return collider != null && collider.enabled && collider.gameObject.activeInHierarchy ? hit : null;
        }
        private set => hit = value;
    }
    
    /// <summary>
    /// True if looking at an available IHoldable capability.
    /// </summary>
    public bool IsLookingAtPickup
    {
        get => lookingAtPickup && CurrentHoldable != null;
        private set => lookingAtPickup = value;
    }
    
    /// <summary>
    /// True if looking at an object with an IInteractionTarget capability.
    /// </summary>
    public bool IsLookingAtInteractable
    {
        get => lookingAtInteractable && CurrentInteractionTarget != null;
        private set => lookingAtInteractable = value;
    }
    
    /// <summary>
    /// The interaction capability the player is looking at, or null.
    /// </summary>
    public IInteractionTarget CurrentInteractionTarget
    {
        get => CurrentHit.HasValue && interactionTarget is Component target && target != null ? interactionTarget : null;
        private set => interactionTarget = value;
    }
    public IEquipmentPickup CurrentEquipmentPickup
    {
        get
        {
            var equipment = CurrentHit?.collider.GetComponentInParent<IEquipmentPickup>();
            return equipment is Component component && component != null && equipment.CanEquip ? equipment : null;
        }
    }
    public ICleanable CurrentCleanable
    {
        get
        {
            var cleanable = CurrentHit?.collider.GetComponentInParent<ICleanable>();
            return cleanable is Component component && component != null && cleanable.CanClean ? cleanable : null;
        }
    }
    
    /// <summary>
    /// Root GameObject that owns the current IHoldable capability, or null.
    /// </summary>
    public GameObject CurrentPickup
    {
        get => CurrentHoldable != null ? pickup : null;
        private set => pickup = value;
    }

    /// <summary>
    /// Hold capability currently targeted by the detector.
    /// </summary>
    public IHoldable CurrentHoldable
    {
        get => CurrentHit.HasValue && holdable is Component target && target != null ? holdable : null;
        private set => holdable = value;
    }
    
    /// <summary>
    /// True if looking at any actionable object (pickup or interactable).
    /// </summary>
    public bool IsLookingAtAnything => IsLookingAtPickup || IsLookingAtInteractable || CurrentEquipmentPickup != null || CurrentCleanable != null;

    private void Awake()
    {
        PlayerMotor movement = GetComponentInParent<PlayerMotor>();
        playerRoot = movement != null ? movement.transform : transform.root;
    }
    
    private void Update()
    {
        // Reset state
        IsLookingAtPickup = false;
        IsLookingAtInteractable = false;
        CurrentInteractionTarget = null;
        CurrentPickup = null;
        CurrentHoldable = null;
        CurrentHit = null;
        
        // Read all hits so non-actionable trigger volumes and the player's own colliders
        // cannot randomly steal focus from a valid object behind them. Solid world
        // geometry still blocks interaction, so we do not allow interacting through walls.
        Ray aim = AimRay;
        int hitCount = Physics.RaycastNonAlloc(aim, hits, detectRange, detectionMask,
            QueryTriggerInteraction.Collide);
        // A full buffer can omit the nearest collider. Grow and repeat until it fits every hit.
        while (hitCount == hits.Length)
        {
            Array.Resize(ref hits, hits.Length * 2);
            hitCount = Physics.RaycastNonAlloc(aim, hits, detectRange, detectionMask,
                QueryTriggerInteraction.Collide);
        }

        if (hitCount > 1)
            Array.Sort(hits, 0, hitCount, HitDistanceComparer);

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = hits[i];

            if (hit.collider == null)
                continue;

            Transform hitTransform = hit.transform;

            // The camera sits inside the player hierarchy; never let our own body,
            // held models or helper colliders become an occluder for interaction.
            if (playerRoot != null && hitTransform.IsChildOf(playerRoot))
                continue;

            CurrentHit = hit;
            
            // Pickup detection is capability-only. Unity tags no longer decide
            // whether an object can be carried.
            IHoldable holdable = hitTransform.GetComponentInParent<IHoldable>();
            if (holdable is Component holdableComponent && holdable.CanHold)
            {
                IsLookingAtPickup = true;
                CurrentHoldable = holdable;
                CurrentPickup = holdableComponent.gameObject;
            }
            
            // Detection knows only the narrow interaction capability. Concrete item
            // type and the reason it may be unavailable remain inside the target.
            // The capability can live on the root while the ray hits any child collider.
            IInteractionTarget target = hitTransform.GetComponentInParent<IInteractionTarget>();
            if (target != null && target.CanInteract)
            {
                IsLookingAtInteractable = true;
                CurrentInteractionTarget = target;
            }

            if (IsLookingAtAnything)
                return;

            // Ignore helper trigger volumes that do not expose an interaction capability.
            // A real solid collider remains an occluder, preserving normal line-of-sight.
            if (hit.collider.isTrigger)
            {
                CurrentHit = null;
                continue;
            }

            return;
        }
    }
}
