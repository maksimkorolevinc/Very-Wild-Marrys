using System;
using System.Collections.Generic;
using Infrastructure.Unity.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Infrastructure.Unity.Player
{
    public sealed class PlayerItemInput : MonoBehaviour
    {
        [Serializable] private struct ItemAction
        {
            public InputActionReference action;
            public ItemDefinition item;
        }
        [SerializeField] private PlayerInputRouter inputRouter;
        [SerializeField] private PlayerItemController hands;
        [SerializeField] private ItemAction[] itemActions;
        private readonly List<(InputAction action, Action<InputAction.CallbackContext> callback)> bindings = new();
        private bool secondaryUseActive;
        private void OnEnable()
        {
            if (inputRouter == null) return;
            inputRouter.PrimaryUsePressed += OnPrimaryUsePressed;
            inputRouter.PrimaryUseReleased += OnPrimaryUseReleased;
            inputRouter.SecondaryUsePressed += OnSecondaryUsePressed;
            inputRouter.SecondaryUseReleased += OnSecondaryUseReleased;
            inputRouter.GrabPressed += OnGrabPressed;
            inputRouter.GrabReleased += OnGrabReleased;
            BindItems();
        }
        private void Start() => BindItems();
        private void BindItems()
        {
            if (bindings.Count > 0 || inputRouter?.Input == null || itemActions == null) return;
            foreach (var binding in itemActions)
            {
                if (binding.action == null || binding.item == null) continue;
                var runtimeAction = inputRouter.Input.asset.FindAction(binding.action.action.id);
                if (runtimeAction == null) continue;
                var definition = binding.item;
                Action<InputAction.CallbackContext> callback = _ => { if (!inputRouter.HandsBlocked) hands?.TryAcquire(definition); };
                runtimeAction.performed += callback;
                bindings.Add((runtimeAction, callback));
            }
        }
        private void OnDisable()
        {
            if (inputRouter != null)
            {
                inputRouter.PrimaryUsePressed -= OnPrimaryUsePressed;
                inputRouter.PrimaryUseReleased -= OnPrimaryUseReleased;
                inputRouter.SecondaryUsePressed -= OnSecondaryUsePressed;
                inputRouter.SecondaryUseReleased -= OnSecondaryUseReleased;
                inputRouter.GrabPressed -= OnGrabPressed;
                inputRouter.GrabReleased -= OnGrabReleased;
            }
            foreach (var binding in bindings) binding.action.performed -= binding.callback;
            bindings.Clear();
            ReleaseSecondaryIfActive();
            hands?.CancelThrowCharge();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                ReleaseSecondaryIfActive();
                hands?.CancelThrowCharge();
            }
        }

        private void Update()
        {
            if (inputRouter == null || hands == null) return;
            bool canUse = inputRouter.CanUseHands;
            bool rotating = canUse && inputRouter.RotatePressed;
            hands.TickHeldObject(inputRouter.Look, rotating);
            if (canUse && !rotating) hands.TickThrowCharge(Time.deltaTime);
            else
            {
                hands.CancelThrowCharge();
                ReleaseSecondaryIfActive();
            }
        }
        private void OnPrimaryUsePressed() { if (!inputRouter.HandsBlocked) hands?.PrimaryUsePressed(); }
        private void OnPrimaryUseReleased() => hands?.PrimaryUseReleased();
        private void OnSecondaryUsePressed()
        {
            if (inputRouter == null || !inputRouter.CanUseHands || inputRouter.RotatePressed) return;
            secondaryUseActive = true;
            hands?.SecondaryUsePressed();
        }
        private void OnSecondaryUseReleased() => ReleaseSecondaryIfActive();
        private void ReleaseSecondaryIfActive()
        {
            if (!secondaryUseActive) return;
            secondaryUseActive = false;
            hands?.SecondaryUseReleased();
        }
        private void OnGrabPressed()
        {
            if (inputRouter.CanUseHands && !inputRouter.RotatePressed)
                hands?.GrabPressed(inputRouter.GrabPressedWithE);
        }

        private void OnGrabReleased()
        {
            if (inputRouter.CanUseHands && !inputRouter.RotatePressed) hands?.ReleaseThrow();
            else hands?.CancelThrowCharge();
        }
    }
}
