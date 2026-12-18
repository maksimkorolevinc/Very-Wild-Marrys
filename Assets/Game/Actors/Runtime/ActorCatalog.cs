using System;
using System.Collections.Generic;
using UnityEngine;

namespace Actors
{
    /// <summary>
    /// Central content list of Actor definitions.
    ///
    /// EncounterCatalog answers "which situations may happen automatically?".
    /// ActorCatalog answers the simpler content question "which Actor types exist?".
    /// Keeping the two separate is useful for debug tools, shops/story spawning and
    /// future scenes where an Actor may be spawned without creating an Encounter.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ActorCatalog",
        menuName = "Very Wild Marry's/Actors/Actor Catalog")]
    public sealed class ActorCatalog : ScriptableObject
    {
        [SerializeField] private ActorDefinition[] actors =
            Array.Empty<ActorDefinition>();

        public IReadOnlyList<ActorDefinition> Actors => actors;

#if UNITY_EDITOR
        public void EditorConfigure(ActorDefinition[] configuredActors)
        {
            actors = configuredActors ?? Array.Empty<ActorDefinition>();
        }
#endif
    }
}
