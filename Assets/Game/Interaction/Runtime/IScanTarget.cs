namespace Interaction
{
    /// <summary>
    /// Narrow capability for something that can accept a scanner action.
    /// The scanner does not need to know whether the target represents an order,
    /// a phone, or another future scan interaction.
    /// </summary>
    public interface IScanTarget
    {
        bool CanScan { get; }
        bool TryScan();
    }
}
