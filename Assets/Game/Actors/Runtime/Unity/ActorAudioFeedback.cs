using System.Collections;
using Actors;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Actors
{
    /// <summary>
    /// Per-actor audio presentation for IActorFeedback facts.
    /// Sound selection belongs to the prefab; brains remain unaware of audio implementation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActorAudioFeedback : MonoBehaviour, IActorFeedback
    {
        [SerializeField] private SoundData orderScannedSound;
        [SerializeField] private SoundData hitSound;
        [SerializeField] private SoundData angrySound;
        [SerializeField] private SoundData grabSound;
        [SerializeField] private SoundData eatSound;
        private AudioService audioService;

        [Inject]
        public void Construct(AudioService configuredAudioService)
        {
            audioService = configuredAudioService;
        }

        public void PlayOrderScanned() => Play(orderScannedSound);
        public void PlayHit() => Play(hitSound);
        public void PlayAngry() => Play(angrySound);
        public void PlayGrab() => Play(grabSound);
        public void PlayEat() => Play(eatSound);

        private void Play(SoundData sound)
        {
            if (sound == null || audioService == null)
                return;

            if (sound.clip != null)
            {
                PlayResolved(sound, sound.clip);
                return;
            }

            string path = sound.DeferredClipPath;
            if (!isActiveAndEnabled || string.IsNullOrEmpty(path))
                return;

            audioService.TryGetDeferredClip(path, out var clip);
            if (clip != null && clip.loadState == AudioDataLoadState.Loaded)
                PlayResolved(sound, clip);
            else
                StartCoroutine(PlayDeferred(sound, clip));
        }

        private IEnumerator PlayDeferred(SoundData sound, AudioClip clip)
        {
            if (clip == null)
            {
                var request = audioService.RequestDeferredClip(sound.DeferredClipPath);
                while (!request.isDone)
                    yield return null;
                clip = request.asset as AudioClip;
            }

            if (clip == null)
                yield break;
            if (clip.loadState == AudioDataLoadState.Unloaded && !clip.LoadAudioData())
                yield break;
            while (clip != null && clip.loadState == AudioDataLoadState.Loading)
                yield return null;

            if (isActiveAndEnabled && audioService != null && clip != null && clip.loadState == AudioDataLoadState.Loaded)
                PlayResolved(sound, clip);
        }

        private void PlayResolved(SoundData sound, AudioClip clip)
        {
            audioService?.CreateSound()
                .WithSoundData(sound)
                .WithClip(clip)
                .WithPosition(transform.position)
                .Play();
        }

        private void OnDisable() => StopAllCoroutines();
    }
}

