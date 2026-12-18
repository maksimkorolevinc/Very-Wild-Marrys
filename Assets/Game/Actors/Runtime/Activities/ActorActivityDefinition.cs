using UnityEngine;
namespace Actors
{
    [CreateAssetMenu(menuName = "Game/Actors/Activity")]
    public sealed class ActorActivityDefinition : ScriptableObject
    {
        [SerializeField] private ActorActivity prefab;
        [SerializeField, Min(0f)] private float weight = 1f;
        [SerializeField] private bool oncePerActor;
        public ActorActivity Prefab => prefab;
        public float Weight => weight;
        public bool OncePerActor => oncePerActor;
    }
}
