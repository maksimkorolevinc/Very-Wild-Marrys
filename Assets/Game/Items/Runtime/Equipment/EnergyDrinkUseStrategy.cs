using Infrastructure.Unity.Player;
using UnityEngine;
using VContainer;

/// <summary>
/// Timed consumption strategy for the Energy Drink can.
/// After drinking completes, grants a 5-minute (300s) speed boost via PlayerSpeedBuffService.
/// </summary>
public sealed class EnergyDrinkUseStrategy : TimedItemStrategy
{
    [SerializeField, Min(1f)] private float buffDurationSeconds = 300f;
    [SerializeField, Min(1.05f)] private float speedMultiplier = 1.48f;

    private PlayerSpeedBuffService speedBuff;

    public float BuffDurationSeconds => buffDurationSeconds;
    public float SpeedMultiplier => speedMultiplier;

    [Inject]
    public void Construct(PlayerSpeedBuffService buffService) => speedBuff = buffService;

    protected override void BeginEffect() { }

    protected override void EndEffect(bool completed)
    {
        if (completed)
            speedBuff?.ApplyBoost(buffDurationSeconds, speedMultiplier);
    }
}
