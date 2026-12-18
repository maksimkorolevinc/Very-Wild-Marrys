using UnityEngine;
namespace Actors
{
    [CreateAssetMenu(menuName = "Game/Actors/Animation")]
    public sealed class ActorAnimationDefinition : ScriptableObject
    {
        [SerializeField] private string stateName;
        [SerializeField, Min(0f)] private float transitionDuration = 0.1f;
        [SerializeField, Min(0f)] private float referenceMoveSpeed;
        public string StateName => stateName;
        public float TransitionDuration => transitionDuration;
        public float ReferenceMoveSpeed => referenceMoveSpeed;
    }
}
