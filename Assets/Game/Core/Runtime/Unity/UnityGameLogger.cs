using Core;
using UnityEngine;

namespace Infrastructure.Unity
{
    /// <summary>
    /// Production logger для новых модулей.
    ///
    /// Все сообщения получают единый prefix [VWM:<category>], поэтому в Unity Console
    /// можно быстро фильтровать, например: VWM:Orders или VWM:GameEvent.
    /// </summary>
    public sealed class UnityGameLogger : IGameLogger
    {
        public void Info(string category, string message)
        {
            Debug.Log(Format(category, message));
        }

        public void Warning(string category, string message)
        {
            Debug.LogWarning(Format(category, message));
        }

        public void Error(string category, string message)
        {
            Debug.LogError(Format(category, message));
        }

        private static string Format(string category, string message)
        {
            string safeCategory = string.IsNullOrWhiteSpace(category)
                ? "General"
                : category;

            return $"[VWM:{safeCategory}] {message}";
        }
    }
}
