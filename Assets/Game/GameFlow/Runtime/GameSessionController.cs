using System;
using System.Collections.Generic;
using System.Linq;
using Core;

namespace GameFlow
{
    public enum GameSessionState
    {
        MainMenu,
        Starting,
        Playing,
        Paused,
        GameOver
    }

    public enum GameOverReason
    {
        Unknown,
        ReputationLost,
        StressOverload,
        PlayerDied,
        TimeExpired
    }

    /// <summary>
    /// Любая подсистема, которая должна стартовать/останавливаться вместе
    /// с игровой сессией, реализует этот маленький lifecycle contract.
    ///
    /// Поэтому GameSessionController не знает конкретно про Truck/Encounter/Timer.
    /// </summary>
    public interface IGameSessionFeature
    {
        void StartSession();
        void PauseSession();
        void ResumeSession();
        void StopSession();
    }

    /// <summary>
    /// Optional ordering contract for the rare feature whose position in the
    /// session transaction has a real semantic reason. Unordered features use 0.
    /// </summary>
    public interface IOrderedGameSessionFeature : IGameSessionFeature
    {
        int Order { get; }
    }

    /// <summary>
    /// Новый "GameManager", но без God Object обязанностей.
    /// Он управляет ТОЛЬКО макро-состоянием сессии.
    /// </summary>
    public sealed class GameSessionController
    {
        public event Action<GameSessionState> StateChanged;
        public event Action<GameOverReason> GameEnded;

        private readonly IReadOnlyList<IGameSessionFeature> _features;
        private readonly IGameLogger _logger;

        public GameSessionState State { get; private set; } =
            GameSessionState.MainMenu;

        public GameOverReason LastGameOverReason { get; private set; } =
            GameOverReason.Unknown;

        public GameSessionController(
            IEnumerable<IGameSessionFeature> features,
            IGameLogger logger = null)
        {
            _features = features?
                .OrderBy(feature =>
                    feature is IOrderedGameSessionFeature ordered
                        ? ordered.Order
                        : 0)
                .ToArray()
                ?? Array.Empty<IGameSessionFeature>();
            _logger = logger ?? NullGameLogger.Instance;
        }

        public void StartGame()
        {
            if (State != GameSessionState.MainMenu &&
                State != GameSessionState.GameOver)
                return;

            ChangeState(GameSessionState.Starting);

            int startedCount = 0;

            try
            {
                for (; startedCount < _features.Count; startedCount++)
                    _features[startedCount].StartSession();
            }
            catch (Exception exception)
            {
                // Starting a run is a transaction: never leave half the features
                // running when a later feature fails.
                for (int i = startedCount - 1; i >= 0; i--)
                {
                    try { _features[i].StopSession(); }
                    catch { /* preserve the original startup exception */ }
                }

                _logger.Error("GameFlow", $"Session startup failed: {exception}");
                ChangeState(GameSessionState.MainMenu);
                throw;
            }

            LastGameOverReason = GameOverReason.Unknown;
            ChangeState(GameSessionState.Playing);
        }

        public void PauseGame()
        {
            if (State != GameSessionState.Playing)
                return;

            for (int i = 0; i < _features.Count; i++)
                _features[i].PauseSession();

            ChangeState(GameSessionState.Paused);
        }

        public void ResumeGame()
        {
            if (State != GameSessionState.Paused)
                return;

            for (int i = 0; i < _features.Count; i++)
                _features[i].ResumeSession();

            ChangeState(GameSessionState.Playing);
        }

        public void TogglePause()
        {
            if (State == GameSessionState.Playing)
                PauseGame();
            else if (State == GameSessionState.Paused)
                ResumeGame();
        }

        public void EndGame(GameOverReason reason)
        {
            if (State == GameSessionState.GameOver)
                return;

            for (int i = 0; i < _features.Count; i++)
                _features[i].StopSession();

            LastGameOverReason = reason;
            ChangeState(GameSessionState.GameOver);
            GameEnded?.Invoke(reason);
        }

        public void ReturnToMainMenu()
        {
            if (State == GameSessionState.Playing ||
                State == GameSessionState.Paused)
            {
                for (int i = 0; i < _features.Count; i++)
                    _features[i].StopSession();
            }

            ChangeState(GameSessionState.MainMenu);
        }

        private void ChangeState(GameSessionState next)
        {
            if (State == next)
                return;

            GameSessionState previous = State;
            State = next;

            _logger.Info(
                "GameFlow",
                $"Session state: {previous} -> {next}.");

            StateChanged?.Invoke(next);
        }
    }
}
