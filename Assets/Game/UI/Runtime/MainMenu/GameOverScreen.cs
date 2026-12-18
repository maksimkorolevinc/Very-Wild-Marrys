using TMPro;
using GamePresentation;
using UnityEngine;

public class GameOverScreen : MonoBehaviour, IMenu
{
    [SerializeField] private CanvasGroup gameOverScreenCG;
    [SerializeField] private TextMeshProUGUI finalTimerText;
    [SerializeField] private VisibilityView visibility;
    
    public void Hide()
    {
        FadeTo(0f);
        gameOverScreenCG.interactable = false;
        gameOverScreenCG.blocksRaycasts = false;
    }

    public void Show()
    {
        FadeTo(1f);
        gameOverScreenCG.interactable = true;
        gameOverScreenCG.blocksRaycasts = true;
    }

    public void Exit()
    {
        Application.Quit();
    }

    public void SetFinalTimerText(TextMeshProUGUI text)
    {
        this.finalTimerText.text = text.text;
    }
    private void FadeTo(float alpha)
    {
        visibility?.SetVisible(alpha > 0f);
    }
}
