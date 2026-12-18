using UnityEngine;

public abstract class TimedItemStrategy : ItemUseStrategy
{
    [SerializeField, Min(0.01f)] private float duration = 8f;
    private float remaining;
    private bool running;
    private bool paused;
    public float Remaining => remaining;
    public override bool IsComplete => !running;
    public override void Activate()
    {
        remaining = Mathf.Max(0.01f, duration);
        running = true;
        paused = false;
        BeginEffect();
    }
    public override void Tick(float deltaTime)
    {
        if (!running || paused || deltaTime <= 0f) return;
        remaining = Mathf.Max(0f, remaining - deltaTime);
        if (remaining > 0f) return;
        running = false;
        EndEffect(true);
    }
    public override void SetPaused(bool value) => paused = value;
    public override void UsePressed() { }
    public override void CancelUse()
    {
        if (!running) return;
        running = false;
        EndEffect(false);
    }
    protected abstract void BeginEffect();
    protected abstract void EndEffect(bool completed);
}
