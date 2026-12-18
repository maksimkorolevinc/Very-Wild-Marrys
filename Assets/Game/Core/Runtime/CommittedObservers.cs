using System;
namespace Core
{
    /// <summary>Facts are published after commit; every observer runs and failures remain visible.</summary>
    public static class CommittedObservers
    {
        public static void Notify<T>(Delegate[] listeners, T value, IGameLogger logger, string category)
        {
            if (listeners == null) return;
            foreach (var raw in listeners)
            {
                if (raw is not Action<T> listener) continue;
                try { listener(value); }
                catch (Exception error) { logger.Error(category, $"Observer of {typeof(T).Name} failed after commit: {error}"); }
            }
        }
    }
}
