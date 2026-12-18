using Interaction;
using UnityEngine;
using VContainer;

/// <summary>
/// Procedural first-person licking/sucking presentation for the equipped Lollipop.
/// Rhythmic lift-to-mouth, playful swirl/lick bob, and pullback cycle so the player
/// clearly sees the lollipop being sucked rather than held statically.
/// </summary>
public sealed class LollipopLickItemView : MonoBehaviour,
    IEquippedItemView,
    IItemTickView,
    IItemPauseView,
    IItemCompletionView
{
    [SerializeField] private GameObject model;
    [SerializeField] private Transform animatedPivot;
    [SerializeField] private ParticleSystem sparkleVfx;
    [SerializeField] private SoundData activationSound;
    [SerializeField] private SoundData completionSound;

    [Header("Licking Motion")]
    [SerializeField, Min(0.3f)] private float cycleSeconds = 1.25f;
    [SerializeField] private Vector3 mouthOffset = new(-0.14f, -0.02f, -0.16f);
    [SerializeField] private Vector3 mouthEulerOffset = new(24f, 18f, 34f);
    [SerializeField] private float lickBobAmplitude = 0.026f;
    [SerializeField] private float lickRollAmplitude = 14f;

    private AudioService audioService;
    private SoundHandle activationHandle;
    private Vector3 restLocalPos;
    private Quaternion restLocalRot = Quaternion.identity;
    private Vector3 restLocalScale = Vector3.one;
    private bool baseCaptured;
    private bool visible;
    private bool paused;
    private float elapsed;
    private float nextSparkleAt;

    public float Elapsed => elapsed;

    [Inject] public void Construct(AudioService service) => audioService = service;

    private void Awake()
    {
        CaptureBasePose();
    }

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
        nextSparkleAt = 0.35f;
        visible = true;
        paused = false;

        if (model != null) model.SetActive(true);
        ApplyPose(0f);

        if (audioService != null && activationSound != null && activationSound.clip != null)
            activationHandle = audioService.CreateSound().WithSoundData(activationSound).With2D().Play();
    }

    public void TickPresentation(float deltaTime)
    {
        if (!visible || paused || deltaTime <= 0f) return;
        elapsed += deltaTime;
        ApplyPose(elapsed);

        if (sparkleVfx != null && elapsed >= nextSparkleAt)
        {
            sparkleVfx.Emit(4);
            nextSparkleAt = elapsed + cycleSeconds * 0.5f;
        }
    }

    private void ApplyPose(float time)
    {
        Transform pivot = ResolvePivot();
        if (pivot == null) return;

        // Smooth asymmetric cycle: lift toward mouth, hold & lick/bob twice, pull back to rest
        float phase = (time % cycleSeconds) / cycleSeconds;
        float approach;
        if (phase < 0.28f)
        {
            float t = phase / 0.28f;
            approach = t * t * (3f - 2f * t);
        }
        else if (phase < 0.76f)
        {
            approach = 1f;
        }
        else
        {
            float t = (phase - 0.76f) / 0.24f;
            approach = 1f - (t * t * (3f - 2f * t));
        }

        // Playful double-lick dip & twist while near the mouth
        float lickWave = approach > 0.65f ? Mathf.Sin((phase - 0.28f) / 0.48f * Mathf.PI * 4f) : 0f;
        float bob = lickWave * lickBobAmplitude * approach;
        float twist = lickWave * lickRollAmplitude * approach;

        Vector3 offset = mouthOffset * approach + new Vector3(bob * 0.4f, bob, -bob * 0.6f);
        Quaternion rotDelta = Quaternion.Euler(
            mouthEulerOffset.x * approach + twist * 0.5f,
            mouthEulerOffset.y * approach,
            mouthEulerOffset.z * approach + twist);

        pivot.localPosition = restLocalPos + offset;
        pivot.localRotation = restLocalRot * rotDelta;
        pivot.localScale = restLocalScale;
    }

    public void OnCompleted()
    {
        if (sparkleVfx != null) sparkleVfx.Emit(12);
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
        if (sparkleVfx != null)
        {
            if (value) sparkleVfx.Pause(true);
            else if (sparkleVfx.isPaused) sparkleVfx.Play(true);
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
