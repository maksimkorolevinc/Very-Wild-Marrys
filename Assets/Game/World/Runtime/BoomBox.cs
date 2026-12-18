using UnityEngine;
using Interaction;
using VContainer;

public class BoomBox : MonoBehaviour, IInteractionTarget
{
    public AudioClip[] tracks;
    private AudioSource audioSource;
    private bool isPlaying = false;
    public bool canInteract { get; set; }
    public bool CanInteract => canInteract;
    public InteractionAction Action => isPlaying ? InteractionAction.PauseMusic : InteractionAction.PlayMusic;

    [SerializeField] private SoundData switchSound;
    private AudioService audioService;

    [Inject]
    public void Construct(AudioService configuredAudioService)
    {
        audioService = configuredAudioService;
    }

    private void Start()
    {
        canInteract = true;
        audioSource = GetComponent<AudioSource>();
    }

    public void Interact()
    {
        audioService?.CreateSound()
            .WithSoundData(switchSound)
            .WithRandomPitch()
            .WithPosition(transform.position)
            .WithVolume(0.7f)
            .Play();
        if (isPlaying)
        {
            audioService?.PlayMusic();
            audioSource.Pause();
        }
        else
        {
            audioService?.StopMusic();
            audioSource.clip = tracks[Random.Range(0, tracks.Length)];
            audioSource.Play();
        }

        isPlaying = !isPlaying;
    }

    public bool TryInteract()
    {
        if (!CanInteract)
            return false;

        Interact();
        return true;
    }
}
