using System;
using GameFlow;
using Infrastructure.Unity.Input;

namespace Infrastructure.Unity.Interaction
{
    /// <summary>Owns one focused world interface and releases its controls on every exit path.</summary>
    public sealed class PlayerFocusSession : IOrderedGameSessionFeature, IDisposable
    {
        private readonly PlayerInputRouter input;
        private readonly IPlayerMovementControl movement;
        private readonly CursorController cursor;
        private WorldFocusView current;
        private bool running, paused, ownsControls;
        public int Order => -8700;
        public bool IsOpen => ownsControls;
        public bool CanOpen => running && !paused && !ownsControls && !input.HandsBlocked;

        public PlayerFocusSession(PlayerInputRouter input, IPlayerMovementControl movement, CursorController cursor)
        {
            this.input = input;
            this.movement = movement;
            this.cursor = cursor;
            input.SetCancelHandler(this, TryClose);
        }

        public bool TryOpen(WorldFocusView view)
        {
            if (!CanOpen || view == null || !view.isActiveAndEnabled || !view.IsConfigured) return false;
            current = view;
            ownsControls = true;
            try
            {
                current.CloseRequested += Close;
                input.SetHandsBlocked(this, true);
                input.SetGameplayBlocked(this, true);
                movement.SetMovementBlocked(this, true);
                cursor.SetUnlocked(this, true);
                view.SetFocused(true);
            }
            catch { Close(); throw; }
            return true;
        }

        public void Close()
        {
            if (!ownsControls) return;
            ownsControls = false;
            var view = current;
            current = null;
            try
            {
                if (view != null)
                {
                    view.CloseRequested -= Close;
                    view.SetFocused(false);
                }
            }
            finally
            {
                input.SetGameplayBlocked(this, false);
                input.SetHandsBlocked(this, false);
                movement.SetMovementBlocked(this, false);
                cursor.SetUnlocked(this, false);
            }
        }

        public void CloseIfOwnedBy(WorldFocusView view) { if (current == view) Close(); }
        private bool TryClose() { if (!IsOpen) return false; Close(); return true; }
        public void StartSession() { running = true; paused = false; }
        public void PauseSession() { paused = true; Close(); }
        public void ResumeSession() => paused = false;
        public void StopSession() { running = false; Close(); }
        public void Dispose() { Close(); input.SetCancelHandler(this, null); }
    }
}
