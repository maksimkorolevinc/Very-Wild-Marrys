public readonly struct SoundHandle
{
    private readonly SoundEmitter emitter;
    private readonly uint generation;
    internal SoundHandle(SoundEmitter emitter, uint generation) { this.emitter = emitter; this.generation = generation; }
    public bool IsPlaying => emitter != null && emitter.Owns(generation);
    public void SetPaused(bool paused) { if (emitter != null) emitter.SetPaused(generation, paused); }
    public void Stop() { if (emitter != null) emitter.Stop(generation); }
}
