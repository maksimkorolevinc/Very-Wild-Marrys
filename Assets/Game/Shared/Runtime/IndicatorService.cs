using UnityEngine;
using DG.Tweening;
using System.Collections.Generic;
using Actors;
using VContainer;

/// <summary>
/// Manages showing visual indicators (exclamation marks, etc.) above world objects.
/// Tracks active indicators per target to prevent spam.
/// </summary>
public sealed class IndicatorService : MonoBehaviour, IActorIndicatorService
{
    [Header("Indicator Settings")]
    [SerializeField] private GameObject indicatorPrefab;
    [SerializeField] private SoundData indicatorSound;
    [SerializeField] private float maxSizeMultiplier = 1f;
    
    [Header("Animation")]
    [SerializeField] private float duration = 1.5f;
    [SerializeField] private float popInDuration = 0.3f;
    [SerializeField] private float fadeOutDuration = 0.3f;
    private AudioService audioService;

    [Inject]
    public void Construct(AudioService configuredAudioService)
    {
        audioService = configuredAudioService;
    }
    
    private sealed class Indicator
    {
        public GameObject View;
        public Sequence Animation;
    }
    private readonly Dictionary<Transform, Indicator> active = new();
    
    public void ShowIndicator(Transform target, float heightOffset = 3.5f, float sizeMult = 1f, Vector3 offset = default)
    {
        if (!isActiveAndEnabled || indicatorPrefab == null || target == null) return;
        
        // Prevent duplicate indicators on the same target
        if (active.ContainsKey(target)) return;
        
        // Spawn above target with offset
        Vector3 spawnPos = target.position + Vector3.up * heightOffset + offset;
        GameObject indicator = Instantiate(indicatorPrefab, spawnPos, Quaternion.identity, target);
        
        // Ensure CanvasGroup exists for fade
        var canvasGroup = indicator.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = indicator.AddComponent<CanvasGroup>();
        
        // Save original scale, then set to zero for pop-in
        Transform indicatorTransform = indicator.transform;
        Vector3 originalScale = indicatorTransform.localScale;
        indicatorTransform.localScale = Vector3.zero;
        canvasGroup.alpha = 1f;
        
        // Play sound
        if (indicatorSound != null)
        {
            audioService?.CreateSound()
                .WithSoundData(indicatorSound)
                .WithPosition(target.position)
                .WithRandomPitch()
                .Play();
        }
        
        float safeSizeMultiplier = Mathf.Clamp(sizeMult, 0.1f, Mathf.Max(0.1f, maxSizeMultiplier));

        // Animate: pop in -> wait -> fade out -> destroy
        Sequence seq = DOTween.Sequence();
        seq.Append(indicatorTransform.DOScale(originalScale * safeSizeMultiplier, popInDuration).SetEase(Ease.OutBack));
        seq.AppendInterval(Mathf.Max(0f, duration - popInDuration - fadeOutDuration));
        seq.Append(canvasGroup.DOFade(0f, fadeOutDuration));
        var indicatorRun = new Indicator { View = indicator, Animation = seq };
        active.Add(target, indicatorRun);
        seq.SetAutoKill(true).SetLink(indicator, LinkBehaviour.KillOnDisable).OnKill(() =>
        {
            if (active.TryGetValue(target, out var current) && ReferenceEquals(current, indicatorRun)) active.Remove(target);
            if (indicator != null) Destroy(indicator);
        });
    }

    public void Show(Transform target) => ShowIndicator(target);

    private void Clear()
    {
        var owned = new List<Indicator>(active.Values); active.Clear();
        foreach (var indicator in owned)
        {
            indicator.Animation?.Kill();
            if (indicator.View != null) Destroy(indicator.View);
        }
    }
    private void OnDisable() => Clear();
    private void OnDestroy() => Clear();
}
