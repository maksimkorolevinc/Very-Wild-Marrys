namespace Interaction
{
    /// <summary>
    /// Narrow capability that marks a world object as currently carryable.
    /// Physical Unity details intentionally stay outside the Interaction
    /// assembly so this contract remains engine-independent.
    /// </summary>
    public interface IHoldable
    {
        bool CanHold { get; }
    }
}
