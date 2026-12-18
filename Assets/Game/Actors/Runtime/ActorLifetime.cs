using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Owns the Unity lifetime of one Actor GameObject. Brains decide WHEN an actor
    /// is finished; this adapter alone knows HOW the Unity object is destroyed.
    /// </summary>
    public sealed class ActorLifetime : MonoBehaviour
    {
        private bool despawnRequested;

        public void Despawn()
        {
            if (despawnRequested)
                return;

            despawnRequested = true;
            Destroy(gameObject);
        }
    }
}
