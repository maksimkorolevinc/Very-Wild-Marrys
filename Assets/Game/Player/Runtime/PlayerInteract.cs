using UnityEngine;
using Interaction;
using Infrastructure.Unity.Interaction;
using GamePresentation;
using Infrastructure.Unity.Input;
using Infrastructure.Unity.Player;

public class PlayerInteract : MonoBehaviour
{
    [SerializeField] private VisibilityView promptView;
    [SerializeField] private InteractionHintIcon promptIcon;
    [SerializeField] private PlayerLookDetector lookDetector;

    [Header("Input")]
    [SerializeField] private PlayerInputRouter inputRouter;
    private PlayerItemController playerHands;

    private void Awake()
    {
        if (inputRouter == null)
            inputRouter = GetComponentInParent<PlayerInputRouter>();
        playerHands = GetComponentInParent<PlayerItemController>();

    }
    private void OnEnable()
    {
        if (inputRouter != null) inputRouter.InteractPressed += OnInteract;
    }
    private void OnDisable()
    {
        if (inputRouter != null) inputRouter.InteractPressed -= OnInteract;
        promptView?.SetVisible(false, true);
    }

    private void Update()
    {
        CheckForInteraction();
    }

    private void OnInteract()
    {
        if (inputRouter != null && inputRouter.HandsBlocked) return;
        if (lookDetector == null) return;

        if (lookDetector.CurrentEquipmentPickup is IEquipmentPickup equipmentPickup)
        {
            playerHands?.TryEquip(equipmentPickup);
            return;
        }

        IInteractionTarget target = lookDetector.CurrentInteractionTarget;
        if (target == null) return;

        // Target performs the final availability check because its state may have
        // changed since the detector's raycast earlier in the frame.
        target.TryInteract();
    }

    private void CheckForInteraction()
    {
        if (lookDetector == null || inputRouter != null && inputRouter.HandsBlocked)
        {
            promptView?.SetVisible(false);
            return;
        }

        InteractionAction? action = lookDetector.CurrentEquipmentPickup != null
            ? InteractionAction.Equip
            : lookDetector.CurrentInteractionTarget?.Action;
        if (action.HasValue)
            promptIcon?.Show(action.Value);
        promptView?.SetVisible(action.HasValue);
    }
}
