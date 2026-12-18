using UnityEngine;
using VContainer;

namespace GameFlow
{
    /// <summary>
    /// UnityEvent-friendly facade. Pure GameSessionController не обязан быть
    /// MonoBehaviour только ради Button.OnClick или Timeline signal.
    /// </summary>
    public sealed class GameSessionFacade : MonoBehaviour
    {
        private GameSessionController _session;

        [Inject]
        public void Construct(GameSessionController session)
        {
            _session = session;
        }

        public void StartGame() => _session?.StartGame();
        public void PauseGame() => _session?.PauseGame();
        public void ResumeGame() => _session?.ResumeGame();
        public void TogglePause() => _session?.TogglePause();
        public void ReturnToMainMenu() => _session?.ReturnToMainMenu();
        public void GameOver() => _session?.EndGame(GameOverReason.Unknown);
    }
}
