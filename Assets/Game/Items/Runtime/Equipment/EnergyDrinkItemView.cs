using Interaction;
using UnityEngine;
using VContainer;

/// <summary>
/// Procedural first-person drinking presentation for the Energy Drink can:
/// snaps tab, lifts and tilts the can in a comic gulp, and pops neon-mint fizz particles on completion.
/// </summary>
public sealed class EnergyDrinkItemView : MonoBehaviour,
    IEquippedItemView,
    IItemTickView,
    IItemPauseView,
    IItemCompletionView
{
    [SerializeField] private GameObject model;
    [SerializeField] private Transform animatedPivot;
    [SerializeField] private ParticleSystem fizzVfx;
    [SerializeField] private SoundData activationSound;
    [SerializeField] private SoundData completionSound;
    [SerializeField, Min(0.5f)] private float drinkDuration = 1.8f;

    private AudioService audioService;
    private SoundHandle activationHandle;
    private Vector3 restLocalPos;
    private Quaternion restLocalRot = Quaternion.identity;
    private Vector3 restLocalScale = Vector3.one;
    private bool baseCaptured;
    private bool visible;
    private bool paused;
    private float elapsed;
    private bool popBurstDone;

    [Inject] public void Construct(AudioService service) => audioService = service;

    private void Awake() => CaptureBasePose();

    private void CaptureBasePose()
    {
        if (baseCaptured) return;
        Transform pivot = ResolvePivot();
        if (pivot == null) return;
        restLocalPos = pivot.localPosition;
        restLocalRot = pivot.localRotation;
        restLocalScale = pivot.localScale;
        baseCaptured = true;
    }

    private Transform ResolvePivot() => animatedPivot != null ? animatedPivot : (model != null ? model.transform : transform);

    public void ShowEquipped()
    {
        CaptureBasePose();
        activationHandle.Stop();
        elapsed = 0f;
        popBurstDone = false;
        visible = true;
        paused = false;

        if (model != null) model.SetActive(true);
        ApplyPose(0f);

        if (fizzVfx != null) fizzVfx.Emit(10);
        if (audioService != null && activationSound != null && activationSound.clip != null)
            activationHandle = audioService.CreateSound().WithSoundData(activationSound).With2D().Play();
    }

    public void TickPresentation(float deltaTime)
    {
        if (!visible || paused || deltaTime <= 0f) return;
        elapsed += deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.2f, drinkDuration));
        ApplyPose(t);

        if (!popBurstDone && t >= 0.45f)
        {
            popBurstDone = true;
            if (fizzVfx != null) fizzVfx.Emit(14);
        }
    }

    private void ApplyPose(float t)
    {
        Transform pivot = ResolvePivot();
        if (pivot == null) return;

        // 0..0.28 lift to mouth, 0.28..0.82 gulp with energetic bob, 0.82..1.0 lower with squash punch
        float lift;
        if (t < 0.28f)
        {
            float u = t / 0.28f;
            lift = u * u * (3f - 2f * u);
        }
        else if (t < 0.82f)
        {
            lift = 1f;
        }
        else
        {
            float u = (t - 0.82f) / 0.18f;
            lift = 1f - u * u * (3f - 2f * u);
        }

        float gulpBob = t >= 0.28f && t <= 0.82f ? Mathf.Sin((t - 0.28f) / 0.54f * Mathf.PI * 4f) * 0.018f : 0f;
        Vector3 offset = new Vector3(-0.15f, 0.05f + gulpBob, -0.14f) * lift;
        Quaternion rot = Quaternion.Euler(-58f * lift, 12f * lift, 22f * lift);

        pivot.localPosition = restLocalPos + offset;
        pivot.localRotation = restLocalRot * rot;
        pivot.localScale = restLocalScale;
    }

    public void OnCompleted()
    {
        if (fizzVfx != null) fizzVfx.Emit(24);
        if (audioService != null && completionSound != null && completionSound.clip != null)
            audioService.CreateSound().WithSoundData(completionSound).With2D().Play();
    }

    public void HideEquipped()
    {
        visible = false;
        activationHandle.Stop();
        RestorePose();
        if (model != null) model.SetActive(false);
    }

    public void CancelPresentation() => HideEquipped();

    public void SetPaused(bool value)
    {
        paused = value;
        activationHandle.SetPaused(value);
        if (fizzVfx != null)
        {
            if (value) fizzVfx.Pause(true);
            else if (fizzVfx.isPaused) fizzVfx.Play(true);
        }
    }

    private void RestorePose()
    {
        if (!baseCaptured) return;
        Transform pivot = ResolvePivot();
        if (pivot == null) return;
        pivot.localPosition = restLocalPos;
        pivot.localRotation = restLocalRot;
        pivot.localScale = restLocalScale;
    }

    private void OnDisable()
    {
        activationHandle.Stop();
        RestorePose();
    }
}
