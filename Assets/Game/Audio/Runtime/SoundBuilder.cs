using UnityEngine;

public class SoundBuilder
{
    private readonly AudioService audioService;
    private SoundData soundData;
    private AudioClip clipOverride;
    private Vector3 position = Vector3.zero;
    private bool randomPitch;
    private float volume = 1f;
    private bool is2D = false;
    
    public SoundBuilder(AudioService audioService)
    {
        this.audioService = audioService;
    }

    public SoundBuilder WithSoundData(SoundData soundData)
    {
        this.soundData = soundData;
        return this;
    }

    public SoundBuilder WithClip(AudioClip clip)
    {
        clipOverride = clip;
        return this;
    }

    public SoundBuilder WithPosition(Vector3 position)
    {
        this.position = position;
        return this;
    }

    public SoundBuilder WithRandomPitch()
    {
        this.randomPitch = true;
        return this;
    }

    public SoundBuilder With2D()
    {
        this.is2D = true;
        return this;
    }

    public SoundBuilder WithVolume(float volume)
    {
        this.volume = volume;
        return this;
    }

    public SoundHandle Play()
    {
        if (soundData == null || (clipOverride == null && soundData.clip == null) || audioService == null)
            return default;

        if (!audioService.CanPlaySound(soundData)) return default;

        SoundEmitter soundEmitter = audioService.Get();
        soundEmitter.Init(soundData, clipOverride);
        soundEmitter.transform.position = position;
        soundEmitter.transform.parent = audioService.transform;
        soundEmitter.WithVolume(volume);

        if (randomPitch)
        {
            soundEmitter.WithRandomPitch();
        }

        if (audioService.Counts.TryGetValue(soundData, out var count))
        {
            audioService.Counts[soundData] = count + 1;
        }
        else
        {
            audioService.Counts[soundData] = 1;
        }
        

        if (is2D)
        {
            soundEmitter.With2D();
        }
        return soundEmitter.Play();
    }
}
