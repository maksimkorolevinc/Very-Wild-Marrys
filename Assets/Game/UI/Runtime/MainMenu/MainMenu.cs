using UnityEngine;
using GamePresentation;
using Infrastructure.Unity.GameFlow;
public class MainMenu : MonoBehaviour, IMenu
{
    [Header("UI Root (optional)")]
    [SerializeField] private CanvasGroup menuRoot;
    [SerializeField] private GameSessionPresenter sessionPresentation;
    [SerializeField] private VisibilityView visibility;
    
    public void Play()
    {
        sessionPresentation?.StartLevel();
    }
    
    public void Show()
    {
        FadeTo(1f);
        menuRoot.interactable = true;
        menuRoot.blocksRaycasts = true;
    }

    public void Hide()
    {
        FadeTo(0f);
        menuRoot.interactable = false;
        menuRoot.blocksRaycasts = false;
    }
    
    public void Exit()
    {
        Application.Quit();
    }

    private void FadeTo(float alpha)
    {
        visibility?.SetVisible(alpha > 0f);
    }
    
    
}
