using DG.Tweening;
using UnityEngine;
using System.Collections.Generic;

[DisallowMultipleComponent]
public class GrabJellyBounce : MonoBehaviour
{
    [Header("Impact")]
    [SerializeField] private float minImpactSpeed = 1.2f;
    [SerializeField] private float maxImpactSpeed = 8f;

    [Header("Jelly Bounce")]
    [SerializeField] private float squashDuration = 0.14f;
    [SerializeField] private float recoverDuration = 0.24f;
    [SerializeField] private float squashAmount = 0.06f;
    [SerializeField] private float stretchMultiplier = 0.5f;
    [SerializeField] private float maxPerPartDelay = 0.02f;
    [SerializeField] private float perPartAmountJitter = 0.15f;
    [SerializeField] private float perPartDurationJitter = 0.12f;
    [SerializeField] private float triggerCooldown = 0.08f;

    private readonly List<VisualPart> visualParts = new();
    private Sequence currentSequence;
    private Rigidbody body;
    private float nextAllowedTime;

    private struct VisualPart
    {
        public Transform Transform;
        public Vector3 InitialScale;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        CacheVisualParts();
    }

    private void OnEnable()
    {
        CacheVisualParts();
    }

    private void OnDisable()
    {
        currentSequence?.Kill();
        RestoreAllScales();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (body == null || body.isKinematic) return;
        if (Time.time < nextAllowedTime) return;
        if (visualParts.Count == 0) return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < minImpactSpeed) return;

        float normalizedImpact = Mathf.InverseLerp(minImpactSpeed, Mathf.Max(minImpactSpeed, maxImpactSpeed), impactSpeed);
        float baseSquash = Mathf.Lerp(squashAmount * 0.5f, squashAmount, normalizedImpact);

        currentSequence?.Kill();
        RestoreAllScales();

        currentSequence = DOTween.Sequence();
        int seed = GetEntityId().GetHashCode();

        for (int i = 0; i < visualParts.Count; i++)
        {
            var part = visualParts[i];
            if (part.Transform == null) continue;

            float amountJitter = RangeFromSeed(seed, i, -perPartAmountJitter, perPartAmountJitter);
            float durationJitter = RangeFromSeed(seed + 37, i, -perPartDurationJitter, perPartDurationJitter);
            float delay = RangeFromSeed(seed + 71, i, 0f, maxPerPartDelay);

            float partSquash = Mathf.Max(0.005f, baseSquash * (1f + amountJitter));
            float partSquashDuration = Mathf.Max(0.05f, squashDuration * (1f + durationJitter));
            float partRecoverDuration = Mathf.Max(0.08f, recoverDuration * (1f + durationJitter * 0.8f));

            Vector3 squashScale = new Vector3(
                part.InitialScale.x * (1f + partSquash),
                part.InitialScale.y * (1f - partSquash * stretchMultiplier),
                part.InitialScale.z * (1f + partSquash));

            Sequence partSequence = DOTween.Sequence();
            partSequence.Append(part.Transform.DOScale(squashScale, partSquashDuration).SetEase(Ease.OutSine));
            partSequence.Append(part.Transform.DOScale(part.InitialScale, partRecoverDuration).SetEase(Ease.OutCubic));

            currentSequence.Insert(delay, partSequence);
        }

        currentSequence.OnKill(RestoreAllScales);
        currentSequence.OnComplete(RestoreAllScales);

        nextAllowedTime = Time.time + triggerCooldown;
    }

    private void CacheVisualParts()
    {
        visualParts.Clear();
        var used = new HashSet<Transform>();
        var renderers = GetComponentsInChildren<Renderer>(true);

        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            Transform t = renderer.transform;
            if (!used.Add(t)) continue;

            visualParts.Add(new VisualPart
            {
                Transform = t,
                InitialScale = t.localScale
            });
        }
    }

    private void RestoreAllScales()
    {
        for (int i = 0; i < visualParts.Count; i++)
        {
            var part = visualParts[i];
            if (part.Transform != null)
            {
                part.Transform.localScale = part.InitialScale;
            }
        }
    }

    private static float RangeFromSeed(int seed, int index, float min, float max)
    {
        float raw = Mathf.Abs(Mathf.Sin((seed * 0.001f) + (index * 1.618f)));
        return Mathf.Lerp(min, max, raw);
    }
}
