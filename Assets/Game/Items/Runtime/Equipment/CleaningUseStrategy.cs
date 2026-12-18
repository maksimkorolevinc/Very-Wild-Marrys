using Interaction;
using UnityEngine;
using VContainer;
public sealed class CleaningUseStrategy : ItemUseStrategy
{
    [SerializeField, Min(0.1f)] private float cleaningRange = 3f;
    [SerializeField] private ItemUseStrategy fallbackUse;
    private PlayerLookDetector look;
    private IHandsUseAvailability availability;
    private bool held, paused;
    public override bool IsComplete => fallbackUse != null && fallbackUse.IsComplete;
    private ICleaningUseFeedback View => Feedback as ICleaningUseFeedback;
    [Inject] public void Construct(PlayerLookDetector detector, IHandsUseAvailability hands) { look = detector; availability = hands; }
    private ICleanable Target => availability != null && availability.CanUseHands &&
        look != null && look.CurrentHit is { } hit && hit.distance <= cleaningRange ? look.CurrentCleanable : null;
    public override void Activate() { fallbackUse?.SetFeedback(Feedback); fallbackUse?.Activate(); }
    public override void UsePressed()
    {
        if (paused) return;
        held = Target != null;
        if (!held) fallbackUse?.UsePressed();
    }
    public override void UseReleased() { held = false; fallbackUse?.UseReleased(); View?.ShowCleaning(Target != null, false, Target?.Progress ?? 0f); }
    public override void Tick(float deltaTime)
    {
        if (paused) return;
        fallbackUse?.Tick(deltaTime);
        if (availability == null || !availability.CanUseHands) held = false;
        var target = Target;
        bool cleaning = held && target != null && target.CanClean;
        if (cleaning && target.Clean(deltaTime)) { held = false; target = null; cleaning = false; }
        View?.ShowCleaning(target != null, cleaning, target?.Progress ?? 0f);
    }
    public override void SetPaused(bool value) { paused = value; fallbackUse?.SetPaused(value); }
    public override void CancelUse() { held = false; View?.ShowCleaning(false, false, 0f); fallbackUse?.CancelUse(); }
}
