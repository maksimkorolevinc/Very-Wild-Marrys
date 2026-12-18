using UnityEngine;
using VContainer;

public sealed class DoorView : MonoBehaviour
{
    [SerializeField] private DoorMotion motion;
    [SerializeField] private AudioClip[] openSounds, closeSounds;
    [SerializeField] private SoundData openSound, closeSound;
    private AudioService audio;
    public bool IsMoving => motion != null && motion.IsMoving;
    [Inject] public void Construct(AudioService service) => audio = service;

    public void SetOpen(bool open, bool immediate)
    {
        motion?.Move(open, immediate);
        if (immediate) return;
        var clips = open ? openSounds : closeSounds;
        var data = open ? openSound : closeSound;
        if (clips != null && clips.Length > 0)
            audio?.CreateSound().WithSoundData(data).WithClip(clips[Random.Range(0, clips.Length)]).WithPosition(transform.position).Play();
    }
}
