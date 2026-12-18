public interface ISpeedModifierSink
{
    float EffectiveMaxSpeed { get; }
    void SetSpeedMultiplier(object owner, float multiplier);
    void RemoveSpeedMultiplier(object owner);
}
