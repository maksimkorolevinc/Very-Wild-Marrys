using System;
using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure.Unity.Input
{
    /// <summary>
    /// Sole owner of Unity's global Cursor state. Session presentation decides the
    /// default lock mode; temporary UI surfaces request an unlock by identity.
    /// </summary>
    public sealed class CursorController
    {
        private readonly HashSet<object> unlockRequests = new();
        private bool sessionRequestsLock;

        public void SetSessionLocked(bool locked)
        {
            sessionRequestsLock = locked;
            Apply();
        }

        public void SetUnlocked(object owner, bool unlocked)
        {
            if (owner == null)
                throw new ArgumentNullException(nameof(owner));

            if (unlocked)
                unlockRequests.Add(owner);
            else
                unlockRequests.Remove(owner);

            Apply();
        }

        private void Apply()
        {
            bool shouldLock = sessionRequestsLock && unlockRequests.Count == 0;
            Cursor.lockState = shouldLock ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !shouldLock;
        }
    }
}
