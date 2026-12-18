using GameplayTags;
using UnityEngine;

namespace Encounters
{
    /// <summary>
    /// Обратная Strategy: Encounter разрешён только пока указанный GameplayTag активен.
    /// </summary>
    [CreateAssetMenu(
        fileName = "HasTag",
        menuName = "Very Wild Marry's/Encounters/Conditions/Has Tag")]
    public sealed class HasTagCondition : EncounterCondition
    {
        [SerializeField] private GameplayTag tag;
        public GameplayTag Tag => tag;
    }
}
