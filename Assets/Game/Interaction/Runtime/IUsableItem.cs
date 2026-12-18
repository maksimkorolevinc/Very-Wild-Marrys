namespace Interaction
{
    public enum ItemOccupancy { Hands, None }

    public interface IUsableItem
    {
        bool IsEquipped { get; }
        bool IsComplete { get; }
        void Equip();
        void Unequip();
        void UsePressed();
        void UseReleased();
        void CancelUse();
        void Tick(float deltaTime);
        void SetPaused(bool paused);
    }
    public interface IItemUseStrategy
    {
        bool IsComplete { get; }
        void SetFeedback(IItemUseFeedback feedback);
        void Activate();
        void Tick(float deltaTime);
        void SetPaused(bool paused);
        void UsePressed();
        void UseReleased();
        void CancelUse();
    }
    public interface IEquippedItemView
    {
        void ShowEquipped();
        void HideEquipped();
        void CancelPresentation();
    }
    public interface IItemUseFeedback { void PlayUseFeedback(); }
    public interface IItemEmptyFeedback { void PlayEmptyFeedback(); }
    public interface IItemCompletionView { void OnCompleted(); }
    public interface IItemPauseView { void SetPaused(bool paused); }
    public interface IItemReleaseView { float ReleaseDuration { get; } }
    public interface IItemTickView { void TickPresentation(float deltaTime); }

    public interface ISecondaryUsable
    {
        void SecondaryUsePressed();
        void SecondaryUseReleased();
    }

    public interface IWeaponAimState
    {
        bool IsAiming { get; }
        float AimProgress { get; }
        bool SuppressesCrosshair { get; }
    }
}
