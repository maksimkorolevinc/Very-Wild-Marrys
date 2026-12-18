using UnityEngine;
using VContainer;

/// <summary>
/// Use strategy for the portable Door Padlock item.
/// Aim at ANY Door in the store and press LMB (Primary Use) to hang & lock the padlock onto it.
/// Consumes the held padlock on successful placement.
/// </summary>
public sealed class PadlockUseStrategy : ItemUseStrategy
{
    [SerializeField] private GameObject attachedPadlockPrefab;
    [SerializeField] private SoundData attachSound;
    [SerializeField] private SoundData deniedSound;

    private PlayerLookDetector lookDetector;
    private DoorPadlockService padlockService;
    private AudioService audioService;
    private bool placed;

    public override bool IsComplete => placed;

    [Inject]
    public void Construct(
        PlayerLookDetector detector,
        DoorPadlockService service,
        AudioService audio)
    {
        lookDetector = detector;
        padlockService = service;
        audioService = audio;
    }

    public override void Activate()
    {
        placed = false;
    }

    public override void UsePressed()
    {
        if (placed || lookDetector == null || padlockService == null || attachedPadlockPrefab == null)
            return;

        RaycastHit? currentHit = lookDetector.CurrentHit;
        if (!currentHit.HasValue || currentHit.Value.collider == null)
        {
            PlaySound(deniedSound);
            return;
        }

        Door door = currentHit.Value.collider.GetComponentInParent<Door>();
        if (door == null || !padlockService.TryAttach(
                door,
                attachedPadlockPrefab,
                currentHit.Value.point,
                currentHit.Value.normal,
                out _))
        {
            PlaySound(deniedSound);
            return;
        }

        placed = true;
        PlaySound(attachSound);
    }

    private void PlaySound(SoundData sound)
    {
        if (sound == null || sound.clip == null || audioService == null) return;
        audioService.CreateSound().WithSoundData(sound).With2D().Play();
    }
}
