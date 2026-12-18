using System.Collections.Generic;
using Core;

namespace Surveillance
{
    public sealed class ConductRegistry : ISessionResettable
    {
        private readonly Dictionary<object, ConductDefinition> active = new();
        public IReadOnlyDictionary<object, ConductDefinition> Active => active;
        public void Begin(object run, ConductDefinition conduct) { if (run != null && conduct != null) active[run] = conduct; }
        public void End(object run) { if (run != null) active.Remove(run); }
        public void ResetSessionState() => active.Clear();
    }
}
