namespace Interaction
{
    /// <summary>
    /// Optional lifecycle capability for objects that need to react to being
    /// picked up or released. The pickup coordinator does not need to know the
    /// concrete item type that owns this state.
    /// </summary>
    public interface IHoldLifecycle
    {
        void OnHoldStarted();
        void OnHoldEnded();
    }
}
