using UnityEngine;
namespace Actors
{
    [CreateAssetMenu(menuName = "Game/Actors/Standard Outcomes")]
    public sealed class ActorOutcomeSet : ScriptableObject
    {
        [SerializeField] private ActorOutcomeDefinition success, failure, neutral;
        public ActorOutcomeDefinition Success => success;
        public ActorOutcomeDefinition Failure => failure;
        public ActorOutcomeDefinition Neutral => neutral;
    }
}
