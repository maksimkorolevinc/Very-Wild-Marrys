using System.Collections;
using GamePresentation;
using DialogueSystem;
using GameFlow;
using Infrastructure.Unity.Input;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.GameFlow
{
    [DisallowMultipleComponent]
    public sealed class GameSessionPresenter : MonoBehaviour
    {
        [Header("Start flow")]
        [SerializeField] private bool isTutorial = true;
        [SerializeField] private bool startOnAwake;
        [SerializeField] private GameObject introCharacter;
        [SerializeField] private GameSessionAudioFeedback feedback;
        [SerializeField] private DialoguePresenter tutorialPresenter;
        [SerializeField] private DialogueDefinition tutorialDialogue;

        [Header("Presentation facts")]
        [SerializeField] private EventChannel toMainMenu;
        [SerializeField] private EventChannel pauseGame;
        [SerializeField] private EventChannel resumeGame;
        [SerializeField] private EventChannel gameOver;
        [SerializeField] private EventChannel gameStartedTut;
        [SerializeField] private EventChannel gameStartedNoTut;

        private GameSessionController session;
        private CursorController cursorController;
        private GameSessionState lastState;
        private Coroutine transitionRoutine;
        private bool awaitingIntro;
        [SerializeField] private VisibilityView visibility;

        [Inject]
        public void Construct(
            GameSessionController configuredSession,
            CursorController configuredCursorController)
        {
            session = configuredSession;
            cursorController = configuredCursorController;
        }

        private void Start()
        {
            if (session == null)
            {
                Debug.LogError("[VWM:GameFlow] GameSessionPresenter was not injected.");
                return;
            }

            lastState = session.State;
            session.StateChanged += OnStateChanged;
            UnlockCursor();

            if (startOnAwake)
                StartLevel();
        }

        private void OnDestroy()
        {
            if (session != null)
                session.StateChanged -= OnStateChanged;
            StopWaitingForIntro();
        }

        private void OnDisable()
        {
            CancelIntro();
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        public void StartLevel()
        {
            if (session == null || awaitingIntro || transitionRoutine != null ||
                session.State != GameSessionState.MainMenu && session.State != GameSessionState.GameOver) return;

            if (isTutorial && tutorialPresenter != null && tutorialDialogue != null && tutorialDialogue.Lines.Count > 0)
            {
                if (tutorialPresenter.IsBusy) return;
                awaitingIntro = true;
                tutorialPresenter.Ended += OnIntroDialogueEnd;
                gameStartedTut?.Invoke(new Empty());
                if (awaitingIntro) tutorialPresenter.Play(tutorialDialogue);
                return;
            }

            gameStartedNoTut?.Invoke(new Empty());
            Play(false);
        }

        public void OnIntroDialogueEnd()
        {
            if (!awaitingIntro) return;
            StopWaitingForIntro();
            gameStartedNoTut?.Invoke(new Empty());
            Play(false);
        }

        private void StopWaitingForIntro()
        {
            awaitingIntro = false;
            if (tutorialPresenter != null) tutorialPresenter.Ended -= OnIntroDialogueEnd;
        }

        private void CancelIntro()
        {
            bool wasAwaiting = awaitingIntro;
            StopWaitingForIntro();
            if (wasAwaiting) tutorialPresenter?.Cancel();
        }

        public void Play(bool withTutorial)
        {
            if (transitionRoutine != null)
                StopCoroutine(transitionRoutine);

            transitionRoutine = StartCoroutine(StartGameRoutine(withTutorial));
        }

        public void PauseGame() => session?.PauseGame();
        public void ResumeGame() => session?.ResumeGame();
        public void TogglePause() => session?.TogglePause();
        public void GameOver() => session?.EndGame(GameOverReason.Unknown);

        public void ReturnToMainMenu()
        {
            CancelIntro();
            if (transitionRoutine != null)
                StopCoroutine(transitionRoutine);

            transitionRoutine = StartCoroutine(ReturnToMainMenuRoutine());
        }

        public void OnCutsceneEnd() => UnlockCursor();
        public void FadeIn() => FadeTo(0f);
        public void FadeOut() => FadeTo(1f);
        private void FadeTo(float alpha)
        {
            visibility?.SetVisible(alpha > 0f);
        }

        public void UnlockCursor()
        {
            cursorController?.SetSessionLocked(false);
        }

        public void LockCursor()
        {
            cursorController?.SetSessionLocked(true);
        }

        private IEnumerator StartGameRoutine(bool withTutorial)
        {
            FadeOut();
            yield return new WaitForSecondsRealtime(1.5f);

            if (withTutorial)
            {
                gameStartedTut?.Invoke(new Empty());
                UnlockCursor();
            }
            else
            {
                if (introCharacter != null)
                    introCharacter.SetActive(false);

                session?.StartGame();
            }

            FadeIn();
            transitionRoutine = null;
        }

        private IEnumerator ReturnToMainMenuRoutine()
        {
            FadeOut();
            yield return new WaitForSecondsRealtime(1.5f);
            session?.ReturnToMainMenu();
            FadeIn();
            transitionRoutine = null;
        }

        private void OnStateChanged(GameSessionState state)
        {
            GameSessionState previous = lastState;
            lastState = state;

            switch (state)
            {
                case GameSessionState.Playing:
                    LockCursor();
                    if (previous == GameSessionState.Paused)
                        resumeGame?.Invoke(new Empty());
                    break;
                case GameSessionState.Paused:
                    pauseGame?.Invoke(new Empty());
                    UnlockCursor();
                    break;
                case GameSessionState.GameOver:
                    CancelIntro();
                    gameOver?.Invoke(new Empty());
                    feedback?.PlayGameOver();
                    UnlockCursor();
                    break;
                case GameSessionState.MainMenu:
                    CancelIntro();
                    if (previous != GameSessionState.MainMenu)
                        toMainMenu?.Invoke(new Empty());
                    UnlockCursor();
                    break;
            }
        }
    }
}
