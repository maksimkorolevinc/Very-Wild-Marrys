using Interaction;
using Surveillance;
using UnityEngine;
using VContainer;

[DisallowMultipleComponent]
public sealed class EquippedItem : MonoBehaviour, IUsableItem, ISecondaryUsable
{
    [SerializeField] private MonoBehaviour useStrategySource;
    [SerializeField] private MonoBehaviour viewSource;
    [SerializeField] private Transform releasePoint;
    private IItemUseStrategy strategy;
    private IEquippedItemView view;
    private ConductRegistry conduct;
    private ItemDefinition definition;
    public bool IsEquipped { get; private set; }
    public bool IsComplete => strategy != null && strategy.IsComplete;
    public bool IsValid => strategy != null;
    public IWeaponAimState AimState => (view as IWeaponAimState) ?? (strategy as IWeaponAimState);
    public IWeaponReticleProvider ReticleProvider => (strategy as IWeaponReticleProvider) ?? (view as IWeaponReticleProvider);
    public float ReleaseDuration => (view as IItemReleaseView)?.ReleaseDuration ?? 0f;
    public Vector3 ReleasePosition => (releasePoint != null ? releasePoint : transform).position;
    [Inject] public void Construct(ConductRegistry registry) => conduct = registry;
    private void Awake()
    {
        strategy = useStrategySource as IItemUseStrategy;
        view = viewSource as IEquippedItemView;
        strategy?.SetFeedback(viewSource as IItemUseFeedback);
    }
    public void Configure(ItemDefinition item) => definition = item;
    public void Equip()
    {
        if (IsEquipped || !IsValid) return;
        IsEquipped = true;
        strategy.Activate();
        if (definition != null && definition.Conduct != null) conduct?.Begin(this, definition.Conduct);
        view?.ShowEquipped();
    }
    public void Unequip()
    {
        if (!IsEquipped) return;
        IsEquipped = false;
        strategy.CancelUse();
        conduct?.End(this);
        view?.HideEquipped();
    }
    public void Tick(float deltaTime)
    {
        if (!IsEquipped || strategy == null || strategy.IsComplete) return;
        strategy.Tick(deltaTime);
        (view as IItemTickView)?.TickPresentation(deltaTime);
        if (strategy.IsComplete) (view as IItemCompletionView)?.OnCompleted();
    }
    public void SetPaused(bool paused)
    {
        strategy?.SetPaused(paused);
        (view as IItemPauseView)?.SetPaused(paused);
    }
    public void UsePressed() { if (IsEquipped) strategy?.UsePressed(); }
    public void UseReleased() { if (IsEquipped) strategy?.UseReleased(); }
    public void SecondaryUsePressed() { if (IsEquipped && strategy is ISecondaryUsable secondary) secondary.SecondaryUsePressed(); }
    public void SecondaryUseReleased() { if (IsEquipped && strategy is ISecondaryUsable secondary) secondary.SecondaryUseReleased(); }
    public void CancelUse() => strategy?.CancelUse();
    private void OnDestroy()
    {
        strategy?.CancelUse();
        conduct?.End(this);
        view?.CancelPresentation();
    }
}
