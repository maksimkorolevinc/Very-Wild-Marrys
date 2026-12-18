using System;
using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure.Unity.Input
{
    /// <summary>
    /// Sole runtime owner of the generated InputSystem_Actions wrapper.
    /// Unity Input System stops at this boundary. Gameplay receives semantic events
    /// and values and never needs InputAction.CallbackContext.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class PlayerInputRouter : MonoBehaviour, global::Interaction.IHandsUseAvailability
    {
        private InputSystem_Actions _input;
        private readonly HashSet<object> _gameplayBlockers = new();
        private bool _sessionAllowsGameplay;
        private readonly HashSet<object> handBlockers = new();
        private readonly Dictionary<object, Func<bool>> handBlockQueries = new();
        private readonly Dictionary<object, Func<bool>> cancelHandlers = new();
        public bool HandsBlocked
        {
            get
            {
                if (handBlockers.Count > 0) return true;
                foreach (var query in handBlockQueries.Values) if (query()) return true;
                return false;
            }
        }
        public bool CanUseHands => _sessionAllowsGameplay && _gameplayBlockers.Count == 0 && !HandsBlocked;
        public void SetHandsBlocked(object owner, bool blocked)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (blocked) handBlockers.Add(owner); else handBlockers.Remove(owner);
        }
        public void SetHandsBlockQuery(object owner, Func<bool> query)
        {
            if (query == null) handBlockQueries.Remove(owner); else handBlockQueries[owner] = query;
        }

        public void SetCancelHandler(object owner, Func<bool> handler)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (handler == null) cancelHandlers.Remove(owner); else cancelHandlers[owner] = handler;
        }

        public InputSystem_Actions Input => _input;
        public InputSystem_Actions.PlayerActions Player => _input.Player;
        public InputSystem_Actions.UIActions UI => _input.UI;

        public Vector2 Move => _input == null ? Vector2.zero : _input.Player.Move.ReadValue<Vector2>();
        public Vector2 Look => _input == null ? Vector2.zero : _input.Player.Look.ReadValue<Vector2>();
        public Vector2 PointerPosition => _input == null ? Vector2.zero : _input.UI.Point.ReadValue<Vector2>();
        public bool SprintPressed => _input != null && _input.Player.Sprint.IsPressed();
        public bool CrouchPressed => _input != null && _input.Player.Crouch.IsPressed();
        public bool RotatePressed => _input != null && _input.Player.Rotate.IsPressed();
        public bool SecondaryUseHeld => _input != null && _input.Player.SecondaryUse.IsPressed();
        public bool JumpPressedThisFrame => _input != null && _input.Player.Jump.WasPressedThisFrame();
        public bool DialogueContinuePressedThisFrame => _input != null && _input.Dialogue.enabled &&
            _input.Dialogue.Continue.WasPressedThisFrame();
        public bool DialogueDismissPressedThisFrame => _input != null && _input.Dialogue.enabled &&
            _input.Dialogue.Dismiss.WasPressedThisFrame();

        public event Action PrimaryUsePressed;
        public event Action PrimaryUseReleased;
        public event Action SecondaryUsePressed;
        public event Action SecondaryUseReleased;
        public event Action GrabPressed;
        public event Action GrabReleased;
        public bool GrabPressedWithE { get; private set; }
        public event Action InteractPressed;
        public event Action PhonePressed;
        public event Action CancelPressed;

        private void Awake()
        {
            _input = new InputSystem_Actions();
            _input.UI.Enable();
            BindSemanticInput();

            // Main menu / scene bootstrap must never receive gameplay input before
            // GameSessionController explicitly enters Playing.
            _sessionAllowsGameplay = false;
            RefreshGameplayInput();
        }

        private void OnDestroy()
        {
            UnbindSemanticInput();
            _input?.Disable();
            _input?.Dispose();
            _input = null;
        }

        public void SetSessionGameplayEnabled(bool enabled)
        {
            _sessionAllowsGameplay = enabled;
            RefreshGameplayInput();
        }

        public void SetDialogueChoicesEnabled(bool enabled)
        {
            if (_input == null || _input.Dialogue.enabled == enabled)
                return;

            if (enabled)
                _input.Dialogue.Enable();
            else
                _input.Dialogue.Disable();
        }

        /// <summary>
        /// Adds/removes an independent gameplay-input blocker. A caller can never
        /// accidentally re-enable input that is still blocked by the session or
        /// another UI surface.
        /// </summary>
        public void SetGameplayBlocked(object owner, bool blocked)
        {
            if (owner == null)
                throw new ArgumentNullException(nameof(owner));

            if (blocked)
                _gameplayBlockers.Add(owner);
            else
                _gameplayBlockers.Remove(owner);

            RefreshGameplayInput();
        }

        private void RefreshGameplayInput()
        {
            if (_input == null)
                return;

            if (_sessionAllowsGameplay && _gameplayBlockers.Count == 0)
                _input.Player.Enable();
            else
                _input.Player.Disable();
        }

        private void BindSemanticInput()
        {
            _input.Player.Attack.started += OnPrimaryUseStarted;
            _input.Player.Attack.canceled += OnPrimaryUseCanceled;
            _input.Player.SecondaryUse.started += OnSecondaryUseStarted;
            _input.Player.SecondaryUse.canceled += OnSecondaryUseCanceled;
            _input.Player.Grab.performed += OnGrabPerformed;
            _input.Player.Grab.canceled += OnGrabCanceled;
            _input.Player.Use.performed += OnInteractPerformed;
            _input.Player.Phone.performed += OnPhonePerformed;
            _input.UI.Cancel.performed += OnCancelPerformed;
        }

        private void UnbindSemanticInput()
        {
            if (_input == null)
                return;

            _input.Player.Attack.started -= OnPrimaryUseStarted;
            _input.Player.Attack.canceled -= OnPrimaryUseCanceled;
            _input.Player.SecondaryUse.started -= OnSecondaryUseStarted;
            _input.Player.SecondaryUse.canceled -= OnSecondaryUseCanceled;
            _input.Player.Grab.performed -= OnGrabPerformed;
            _input.Player.Grab.canceled -= OnGrabCanceled;
            _input.Player.Use.performed -= OnInteractPerformed;
            _input.Player.Phone.performed -= OnPhonePerformed;
            _input.UI.Cancel.performed -= OnCancelPerformed;
        }

        private void OnPrimaryUseStarted(UnityEngine.InputSystem.InputAction.CallbackContext _) => PrimaryUsePressed?.Invoke();
        private void OnPrimaryUseCanceled(UnityEngine.InputSystem.InputAction.CallbackContext _) => PrimaryUseReleased?.Invoke();
        private void OnSecondaryUseStarted(UnityEngine.InputSystem.InputAction.CallbackContext _) => SecondaryUsePressed?.Invoke();
        private void OnSecondaryUseCanceled(UnityEngine.InputSystem.InputAction.CallbackContext _) => SecondaryUseReleased?.Invoke();
        private void OnGrabPerformed(UnityEngine.InputSystem.InputAction.CallbackContext context)
        {
            GrabPressedWithE = context.control is UnityEngine.InputSystem.Controls.KeyControl key &&
                key.keyCode == UnityEngine.InputSystem.Key.E;
            GrabPressed?.Invoke();
        }

        private void OnGrabCanceled(UnityEngine.InputSystem.InputAction.CallbackContext context)
        {
            if (GrabPressedWithE) GrabReleased?.Invoke();
            GrabPressedWithE = false;
        }
        private void OnInteractPerformed(UnityEngine.InputSystem.InputAction.CallbackContext _) => InteractPressed?.Invoke();
        private void OnPhonePerformed(UnityEngine.InputSystem.InputAction.CallbackContext _) => PhonePressed?.Invoke();
        private void OnCancelPerformed(UnityEngine.InputSystem.InputAction.CallbackContext _)
        {
            // Snapshot permits a focused view to release its own registration inside the callback.
            foreach (var handler in new List<Func<bool>>(cancelHandlers.Values))
                if (handler()) return;
            CancelPressed?.Invoke();
        }
    }
}
