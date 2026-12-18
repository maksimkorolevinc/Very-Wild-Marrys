using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.GameFlow
{
    /// <summary>
    /// Session-level audio presentation. Contains no gameplay or lifecycle rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameSessionAudioFeedback : MonoBehaviour
    {
        [SerializeField] private SoundData gameOverSound;
        private AudioService audioService;

        [Inject]
        public void Construct(AudioService configuredAudioService)
        {
            audioService = configuredAudioService;
        }

        public void PlayGameOver()
        {
            if (gameOverSound == null || gameOverSound.clip == null)
                return;

            audioService?.CreateSound()
                .WithSoundData(gameOverSound)
                .With2D()
                .Play();
        }
    }
}
