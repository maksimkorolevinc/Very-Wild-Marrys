using UnityEngine;
using VContainer;

public sealed class JumpBoostStrategy : TimedItemStrategy
{
    [SerializeField, Min(1f)] private float velocityMultiplier = 1.5f;
    private IJumpModifierSink modifiers;
    [Inject] public void Construct(IJumpModifierSink sink) => modifiers = sink;
    protected override void BeginEffect() => modifiers?.SetJumpMultiplier(this, velocityMultiplier);
    protected override void EndEffect(bool completed) => modifiers?.RemoveJumpMultiplier(this);
}
