using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;
[RequireComponent(typeof(AudioSource))]
public sealed class SoundEmitter : MonoBehaviour
{
    public SoundData Data { get; private set; }
    private AudioSource source;
    private Coroutine completion;
    private AudioService owner;
    private uint generation;
    private bool active, paused;
    private void Awake() => source = GetComponent<AudioSource>();
    public void SetOwner(AudioService service) => owner = service;
    public void Init(SoundData data, AudioClip clipOverride = null)
    {
        generation++; active = false; paused = false; Data = data;
        source.clip = clipOverride != null ? clipOverride : data.clip;
        source.loop = data.loop; source.outputAudioMixerGroup = data.MixerGroup;
        source.playOnAwake = false; source.pitch = 1f; source.volume = 1f; source.spatialBlend = 1f;
    }
    public SoundHandle Play()
    {
        if (completion != null) StopCoroutine(completion);
        active = true; source.Play(); completion = StartCoroutine(WaitForCompletion(generation));
        return new SoundHandle(this, generation);
    }
    internal bool Owns(uint token) => active && token == generation;
    internal void SetPaused(uint token, bool value)
    {
        if (!Owns(token) || paused == value) return;
        paused = value; if (paused) source.Pause(); else source.UnPause();
    }
    internal void Stop(uint token) { if (Owns(token)) Stop(); }
    public void Stop()
    {
        if (!active) return;
        active = false; paused = false;
        if (completion != null) { StopCoroutine(completion); completion = null; }
        source.Stop(); owner?.ReturnToPool(this);
    }
    private IEnumerator WaitForCompletion(uint token)
    {
        yield return null;
        while (Owns(token) && (paused || source.isPlaying)) yield return null;
        if (!Owns(token)) yield break;
        active = false; completion = null; owner?.ReturnToPool(this);
    }
    internal void ResetForPool()
    {
        active = false;
        paused = false;
        if (completion != null)
        {
            StopCoroutine(completion);
            completion = null;
        }

        source.Stop();
        source.clip = null;
        source.outputAudioMixerGroup = null;
        Data = null;
    }

    public void WithRandomPitch(float min = -0.05f, float max = 0.05f) => source.pitch += Random.Range(min, max);
    public void With2D() => source.spatialBlend = 0f;
    public void WithVolume(float volume) => source.volume = volume;
}
