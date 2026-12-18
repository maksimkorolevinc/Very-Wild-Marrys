using UnityEngine;
using System;
using UnityEngine.Audio;

[System.Serializable]
public class SoundData
{
    public AudioClip clip;
    public AudioMixerGroup MixerGroup;
    public bool loop;
    public bool playOnAwake;

    [SerializeField] private string deferredClipPath;
    public string DeferredClipPath => deferredClipPath;
}
