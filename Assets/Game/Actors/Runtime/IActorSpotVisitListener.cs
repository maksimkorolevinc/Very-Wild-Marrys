namespace Actors
{
    public enum ActorSpotVisitPhase { Available, Approaching, Visiting }

    /// <summary>Optional presentation on a reserved destination or one of its parents.</summary>
    public interface IActorSpotVisitListener
    {
        void SetVisitPhase(ActorSpotVisitPhase phase, bool immediate);
    }
}
