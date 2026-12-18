public interface IStressController
{
    float CurrentStress { get; }
    float MaxStress { get; }
    void AddStress(float delta);
    void SetRecoveryRate(object owner, float recoveryPerSecond);
    void RemoveRecoveryRate(object owner);
}
