namespace Interaction
{
    public interface ICleanable
    {
        bool CanClean { get; }
        float Progress { get; }
        bool Clean(float seconds);
    }
}
