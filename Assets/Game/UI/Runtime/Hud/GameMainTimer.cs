using GameFlow;
using GamePresentation;
using TMPro;
using UnityEngine;
using VContainer;

/// <summary>
/// Scene presentation for the authoritative GameTimerService.
/// This component never owns gameplay time; it only formats it and reacts to
/// GameSessionController state changes.
/// </summary>
public sealed class GameMainTimer : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI text;
    [SerializeField] private GameOverScreen gameOverScreen;

    private GameTimerService timer;
    private GameSessionController session;
    [SerializeField] private VisibilityView visibility;

    [Inject]
    public void Construct(
        GameTimerService configuredTimer,
        GameSessionController configuredSession)
    {
        Unsubscribe();

        timer = configuredTimer;
        session = configuredSession;

        timer.Changed += OnTimeChanged;
        session.StateChanged += OnSessionStateChanged;

        OnTimeChanged(timer.CurrentTime);
        ApplySessionState(session.State, immediate: true);
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (timer != null)
            timer.Changed -= OnTimeChanged;

        if (session != null)
            session.StateChanged -= OnSessionStateChanged;
    }

    private void OnTimeChanged(float seconds)
    {
        if (text == null)
            return;

        int minutes = Mathf.FloorToInt(seconds / 60f);
        int wholeSeconds = Mathf.FloorToInt(seconds % 60f);
        text.text = $"{minutes:00}:{wholeSeconds:00}";
    }

    private void OnSessionStateChanged(GameSessionState state)
    {
        ApplySessionState(state, immediate: false);
    }

    private void ApplySessionState(GameSessionState state, bool immediate)
    {
        switch (state)
        {
            case GameSessionState.Playing:
            case GameSessionState.Paused:
                SetVisible(true, immediate);
                break;

            case GameSessionState.GameOver:
                OnTimeChanged(timer?.CurrentTime ?? 0f);
                if (gameOverScreen != null && text != null)
                    gameOverScreen.SetFinalTimerText(text);
                SetVisible(false, immediate);
                break;

            case GameSessionState.MainMenu:
            case GameSessionState.Starting:
                SetVisible(false, immediate);
                break;
        }
    }

    private void SetVisible(bool visible, bool immediate)
    {
        visibility?.SetVisible(visible, immediate);
    }
}
