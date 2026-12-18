namespace Interaction
{
    /// <summary>Semantic availability of hand actions, without an Input System dependency.</summary>
    public interface IHandsUseAvailability
    {
        bool CanUseHands { get; }
    }
}
