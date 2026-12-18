using System.Collections.Generic;
using System.Linq;

namespace Surveillance
{
    /// <summary>
    /// Read-only registry камер, собранный VContainer из scene adapters.
    /// </summary>
    public sealed class SurveillanceRegistry
    {
        private readonly IReadOnlyList<ISurveillanceCamera> _cameras;

        public IReadOnlyList<ISurveillanceCamera> Cameras => _cameras;

        public SurveillanceRegistry(
            ISurveillanceCamera[] cameras)
        {
            _cameras = cameras?.Where(c => c != null).ToArray()
                ?? System.Array.Empty<ISurveillanceCamera>();
        }
    }
}
