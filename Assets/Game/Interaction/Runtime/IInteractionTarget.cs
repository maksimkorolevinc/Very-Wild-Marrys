namespace Interaction
{
    public enum InteractionAction
    {
        Interact,
        OpenDoor,
        CloseDoor,
        Equip,
        UseTerminal,
        Lock,
        Unlock,
        PlayMusic,
        PauseMusic,
        TakeSupplies
    }

    /// <summary>
    /// Smallest capability required by player interaction.
    /// The caller knows neither the concrete item type nor why interaction may be blocked.
    /// </summary>
    public interface IInteractionTarget
    {
        bool CanInteract { get; }
        InteractionAction Action { get; }

        /// <summary>
        /// Attempts the interaction and reports whether it was accepted.
        /// Availability may change between detection and input, so execution rechecks it.
        /// </summary>
        bool TryInteract();
    }
}
