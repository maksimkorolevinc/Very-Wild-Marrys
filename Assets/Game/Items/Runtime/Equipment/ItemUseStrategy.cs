using Interaction;
using UnityEngine;

public abstract class ItemUseStrategy : MonoBehaviour, IItemUseStrategy, ISecondaryUsable
{
    protected IItemUseFeedback Feedback { get; private set; }
    public virtual bool IsComplete => false;
    public void SetFeedback(IItemUseFeedback feedback) => Feedback = feedback;
    public virtual void Activate() { }
    public virtual void Tick(float deltaTime) { }
    public virtual void SetPaused(bool paused) { }
    public abstract void UsePressed();
    public virtual void UseReleased() { }
    public virtual void SecondaryUsePressed() { }
    public virtual void SecondaryUseReleased() { }
    public virtual void CancelUse() { }
}
