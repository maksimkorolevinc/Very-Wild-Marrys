using System;
using System.Collections.Generic;
using System.Linq;
using Core;

namespace GameFlow
{
    /// <summary>
    /// Explicit session boundary for scene-lifetime services whose DATA belongs to
    /// one run. This is a transitional substitute for a child LifetimeScope and is
    /// deliberately tiny: it only knows the reset contract, never concrete systems.
    /// </summary>
    public sealed class SessionResetFeature : IOrderedGameSessionFeature
    {
        private readonly IReadOnlyList<ISessionResettable> _resettables;

        public int Order => -10000;

        public SessionResetFeature(IEnumerable<ISessionResettable> resettables)
        {
            _resettables = resettables?.ToArray()
                ?? Array.Empty<ISessionResettable>();
        }

        public void StartSession()
        {
            for (int i = 0; i < _resettables.Count; i++)
                _resettables[i].ResetSessionState();
        }

        public void PauseSession() { }
        public void ResumeSession() { }
        public void StopSession() { }
    }
}
