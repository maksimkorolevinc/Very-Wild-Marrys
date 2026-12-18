using System;
using UnityEngine;
namespace Actors
{
    public enum ActorPose { Idle, Walk, Carry, ShowPhone, HidePhone, Eat }
    public sealed class ActorAnimationView : MonoBehaviour
    {
        [Serializable]
        public struct Binding
        {
            public ActorPose pose;
            public ActorAnimationDefinition animation;
            public ActorAnimationDefinition standingAnimation;
            public ActorAnimationDefinition fasterAnimation;
            [Min(0f)] public float fasterAtSpeed;
        }
        [SerializeField] private Animator animator;
        [SerializeField] private Binding[] bindings = Array.Empty<Binding>();
        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkingStartSpeed = 0.1f;
        [SerializeField, Min(0f)] private float walkingStopSpeed = 0.05f;
        private NavigationMotor navigation;
        private ActorAnimationDefinition current;
        private Binding movement;
        private bool movementRequested, moving;

        private void Awake() => navigation = GetComponent<NavigationMotor>();

        public void Play(ActorPose pose)
        {
            var binding = FindBinding(pose);
            if (binding.animation == null) return;
            if (pose == ActorPose.Walk || pose == ActorPose.Carry) RequestMovement(binding);
            else Play(binding.animation);
        }

        public void Play(ActorAnimationDefinition animation)
        {
            movementRequested = false;
            movement = default;
            moving = false;
            SetPlaybackSpeed(1f);
            Apply(animation);
        }

        public void PlayMovement(ActorAnimationDefinition walking = null, ActorAnimationDefinition standing = null)
        {
            var binding = FindBinding(ActorPose.Walk);
            if (walking != null && walking != binding.animation) binding = new Binding { animation = walking };
            if (standing != null) binding.standingAnimation = standing;
            RequestMovement(binding);
        }

        private void RequestMovement(Binding binding)
        {
            binding.standingAnimation ??= FindBinding(ActorPose.Idle).animation;
            if (movementRequested && movement.animation == binding.animation &&
                movement.standingAnimation == binding.standingAnimation &&
                movement.fasterAnimation == binding.fasterAnimation && movement.fasterAtSpeed == binding.fasterAtSpeed) return;
            movement = binding;
            movementRequested = true;
            UpdateMovement();
        }

        private void Update()
        {
            if (movementRequested) UpdateMovement();
        }

        private void UpdateMovement()
        {
            if (navigation == null || navigation.IsPaused) return;
            float threshold = moving ? walkingStopSpeed : Mathf.Max(walkingStartSpeed, walkingStopSpeed);
            float speed = navigation.MovementSpeed;
            moving = speed > threshold;
            var animation = moving ? movement.animation : movement.standingAnimation;
            if (moving && movement.fasterAnimation != null && movement.fasterAtSpeed > 0f)
            {
                float fasterThreshold = current == movement.fasterAnimation ? movement.fasterAtSpeed * 0.9f : movement.fasterAtSpeed;
                if (speed >= fasterThreshold) animation = movement.fasterAnimation;
            }

            float referenceSpeed = animation != null ? animation.ReferenceMoveSpeed : 0f;
            SetPlaybackSpeed(moving && referenceSpeed > 0f ? speed / referenceSpeed : 1f);
            Apply(animation);
        }

        private Binding FindBinding(ActorPose pose)
        {
            foreach (var binding in bindings) if (binding.pose == pose) return binding;
            return default;
        }

        private void SetPlaybackSpeed(float speed)
        {
            if (animator != null) animator.speed = speed;
        }

        private void Apply(ActorAnimationDefinition animation)
        {
            if (animator == null || animation == null || animation == current || string.IsNullOrWhiteSpace(animation.StateName)) return;
            current = animation;
            int hash = Animator.StringToHash(animation.StateName);
            if (animation.TransitionDuration == 0f) animator.Play(hash, -1, 0f);
            else animator.CrossFade(hash, animation.TransitionDuration);
        }

        private void OnDisable()
        {
            current = null;
            movement = default;
            movementRequested = moving = false;
            SetPlaybackSpeed(1f);
        }
    }
}
