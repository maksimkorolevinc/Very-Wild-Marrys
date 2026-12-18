
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

/// <summary>
/// Runtime owner of one-shot audio emitters and the authored background-music source.
/// This is an ordinary scene service owned by VContainer; there is no global Instance.
/// </summary>
public sealed class AudioService : MonoBehaviour
{
    private IObjectPool<SoundEmitter> soundEmitterPool;
    private readonly List<SoundEmitter> activeEmitters = new();
    public readonly Dictionary<SoundData, int> Counts = new();
    private readonly Dictionary<string, AudioClip> deferredClips = new();
    private readonly Dictionary<string, ResourceRequest> pendingClips = new();

    internal bool TryGetDeferredClip(string path, out AudioClip clip) =>
        deferredClips.TryGetValue(path, out clip) && clip != null;

    internal ResourceRequest RequestDeferredClip(string path)
    {
        if (pendingClips.TryGetValue(path, out var pending))
            return pending;

        var request = Resources.LoadAsync<AudioClip>(path);
        pendingClips.Add(path, request);
        request.completed += _ =>
        {
            if (this == null)
                return;

            pendingClips.Remove(path);
            if (request.asset is AudioClip clip && clip != null)
                deferredClips[path] = clip;
            else
                Debug.LogWarning($"Could not load deferred audio clip '{path}'.", this);
        };
        return request;
    }


    [SerializeField] private SoundEmitter soundEmitterPrefab;
    [SerializeField] private bool collectionCheck = true;
    [SerializeField] private int defaultCapacity = 10;
    [SerializeField] private int maxPoolSize = 100;
    [SerializeField] private int maxSoundInstances = 30;

    [SerializeField] private AudioSource music;
    


    public SoundBuilder CreateSound() => new SoundBuilder(this);

    private void Awake()
    {
        InitializePool();
    }

    private void InitializePool()
    {
        soundEmitterPool = new ObjectPool<SoundEmitter>(
            CreateSoundEmitter,
            OnTakeFromPool,
            OnReturnToPool,
            OnDestroyPoolObject,
            collectionCheck,
            defaultCapacity,
            maxPoolSize);
    }

    public bool CanPlaySound(SoundData data)
    {
        return !Counts.TryGetValue(data, out var count) || count < maxSoundInstances;
    }
    public SoundEmitter Get()
    {
        if (soundEmitterPool == null)
            InitializePool();

        return soundEmitterPool.Get();
    }

    public void ReturnToPool(SoundEmitter soundEmitter)
    {
        if (soundEmitter == null || soundEmitterPool == null)
            return;

        soundEmitterPool.Release(soundEmitter);
    }
    private SoundEmitter CreateSoundEmitter()
    {
        var soundEmitter = Instantiate(soundEmitterPrefab);
        soundEmitter.SetOwner(this);
        soundEmitter.gameObject.SetActive(false);
        return soundEmitter;
    }

    void OnDestroyPoolObject(SoundEmitter soundEmitter)
    {
        Destroy(soundEmitter.gameObject);
    }
    void OnReturnToPool(SoundEmitter soundEmitter)
    {
        if (Counts.TryGetValue(soundEmitter.Data, out var count))
        {
            Counts[soundEmitter.Data] -= count > 0 ? 1 : 0;
        }
        soundEmitter.gameObject.SetActive(false);
        activeEmitters.Remove(soundEmitter);
    }
    void OnTakeFromPool(SoundEmitter soundEmitter)
    {
        soundEmitter.gameObject.SetActive(true);
        activeEmitters.Add(soundEmitter);
    }

    public void PlayMusic()
    {
        if (music != null)
            music.volume = 1f;
    }

    public void StopMusic()
    {
        if (music != null)
            music.volume = 0f;
    }
    
}
