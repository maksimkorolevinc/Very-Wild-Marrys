using Interaction;
using UnityEngine;
using VContainer;

/// <summary>
/// Progressive bite-stage presentation for edible consumables (e.g. waffle ice cream cone).
/// Owns its stage meshes, bite-recoil spring, crunch audio, and stylized toon crumb bursts,
/// advancing strictly from simulation delta via IItemTickView so pause/cancel stay exact.
/// </summary>
public sealed class BiteConsumableItemView : MonoBehaviour,
    IEquippedItemView, IItemPauseView, IItemCompletionView, IItemTickView, IItemReleaseView
{
    [SerializeField] private GameObject modelRoot;
    [SerializeField] private Transform visualBounceTarget;
    [SerializeField] private GameObject[] biteStages;
    [SerializeField] private float[] biteTimes = { 0.72f, 1.52f, 2.32f, 3.12f };
    [SerializeField] private Animator animator;
    [SerializeField] private string activationTrigger = "Eat";
    [SerializeField] private SoundData biteSound;
    [SerializeField] private ParticleSystem crumbParticles;
    [SerializeField, Min(1)] private int crumbsPerBite = 16;
    [SerializeField, Min(1)] private int finalBiteCrumbs = 26;
    [SerializeField, Min(0f)] private float completionReleaseDelay = 0.55f;

    private AudioService audio;
    private SoundHandle activeSound;
    private float animatorSpeed = 1f;
    private float elapsed;
    private int currentStage;
    private bool showing;
    private bool paused;
    private bool completed;
    private float punchTimer;
    private Vector3 baseVisualScale = Vector3.one;
    private bool cachedBaseScale;

    public float ReleaseDuration => completed ? completionReleaseDelay : 0f;

    [Inject]
    public void Construct(AudioService service) => audio = service;

    private void CacheBaseScale()
    {
        if (cachedBaseScale || visualBounceTarget == null) return;
        baseVisualScale = visualBounceTarget.localScale;
        cachedBaseScale = true;
    }

    public void ShowEquipped()
    {
        CacheBaseScale();
        activeSound.Stop();
        showing = true;
        paused = false;
        completed = false;
        elapsed = 0f;
        currentStage = 0;
        punchTimer = 0f;

        if (modelRoot != null) modelRoot.SetActive(true);
        if (visualBounceTarget != null) visualBounceTarget.localScale = baseVisualScale;
        ApplyStage(0);

        if (crumbParticles != null)
            crumbParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (animator != null)
        {
            animatorSpeed = animator.speed == 0f ? 1f : animator.speed;
            animator.speed = animatorSpeed;
            animator.Rebind();
            if (!string.IsNullOrEmpty(activationTrigger))
                animator.SetTrigger(activationTrigger);
        }
    }

    public void TickPresentation(float deltaTime)
    {
        if (!showing || paused || deltaTime <= 0f) return;
        elapsed += deltaTime;

        if (biteTimes != null)
        {
            while (currentStage < biteTimes.Length && elapsed >= biteTimes[currentStage])
            {
                currentStage++;
                bool isFinal = biteStages == null || currentStage >= biteStages.Length;
                ApplyStage(currentStage);
                TriggerBiteFeedback(isFinal);
            }
        }

        if (punchTimer > 0f && visualBounceTarget != null)
        {
            punchTimer = Mathf.Max(0f, punchTimer - deltaTime);
            float t = punchTimer / 0.14f;
            float squash = Mathf.Sin(t * Mathf.PI) * 0.14f;
            visualBounceTarget.localScale = new Vector3(
                baseVisualScale.x * (1f + squash),
                baseVisualScale.y * (1f - squash * 0.85f),
                baseVisualScale.z * (1f + squash));
            if (punchTimer <= 0f) visualBounceTarget.localScale = baseVisualScale;
        }
    }

    public void OnCompleted()
    {
        completed = true;
        int finalIndex = biteStages != null ? biteStages.Length : 0;
        if (currentStage < finalIndex)
        {
            currentStage = finalIndex;
            ApplyStage(currentStage);
            TriggerBiteFeedback(true);
        }
        else
        {
            ApplyStage(finalIndex);
        }
    }

    public void HideEquipped()
    {
        showing = false;
        if (!completed)
        {
            activeSound.Stop();
            if (crumbParticles != null)
                crumbParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (modelRoot != null) modelRoot.SetActive(false);
        }
        else
        {
            // Keep modelRoot active briefly for final toon crumbs to finish falling; hide all cone meshes!
            ApplyStage(biteStages != null ? biteStages.Length : 0);
        }
    }

    public void CancelPresentation()
    {
        completed = false;
        HideEquipped();
    }

    public void SetPaused(bool value)
    {
        paused = value;
        if (animator != null) animator.speed = paused ? 0f : animatorSpeed;
        activeSound.SetPaused(paused);
        if (crumbParticles != null)
        {
            if (paused) crumbParticles.Pause(true);
            else crumbParticles.Play(true);
        }
    }

    private void ApplyStage(int stageIndex)
    {
        if (biteStages == null) return;
        for (int i = 0; i < biteStages.Length; i++)
        {
            if (biteStages[i] != null)
                biteStages[i].SetActive(i == stageIndex);
        }
    }

    private void TriggerBiteFeedback(bool isFinal)
    {
        punchTimer = 0.14f;
        if (crumbParticles != null)
            crumbParticles.Emit(isFinal ? finalBiteCrumbs : crumbsPerBite);

        if (audio != null && biteSound != null && biteSound.clip != null)
        {
            activeSound.Stop();
            activeSound = audio.CreateSound()
                .WithSoundData(biteSound)
                .With2D()
                .WithRandomPitch()
                .Play();
        }
    }

    private void OnDisable()
    {
        activeSound.Stop();
    }
}
