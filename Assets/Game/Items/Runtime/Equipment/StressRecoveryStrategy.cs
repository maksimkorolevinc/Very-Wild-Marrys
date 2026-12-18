using UnityEngine;
using VContainer;

public sealed class StressRecoveryStrategy : TimedItemStrategy
{
    [SerializeField, Min(0f)] private float recoveryPerSecond;
    [SerializeField, Min(0f)] private float recoveryOnCompletion;
    private IStressController stress;
    [Inject] public void Construct(IStressController stressController) => stress = stressController;
    protected override void BeginEffect() => stress?.SetRecoveryRate(this, recoveryPerSecond);
    protected override void EndEffect(bool completed)
    {
        stress?.RemoveRecoveryRate(this);
        if (completed && recoveryOnCompletion > 0f) stress?.AddStress(-recoveryOnCompletion);
    }
}
