using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class UIManager : MonoBehaviour
{
    [SerializeField] private MainMenu mainMenu;
    [SerializeField] private GameOverScreen gameOverScreen;

    [SerializeField] private CinemachineCamera playerCamera;
    [SerializeField] private CinemachineCamera mainMenuCamera;
    [SerializeField] private CinemachineCamera gameOverCamera;
    [SerializeField] private GameObject generalGamePlayUI;
    private CinemachineCamera[] allCameras;
    
    [SerializeField] private Volume gameplayVolume;

    private void Awake()
    {
        allCameras = new CinemachineCamera[] { playerCamera, mainMenuCamera, gameOverCamera };
    }

    public void ShowMainMenu()
    {
        CinemachinExtensions.SwitchTo(mainMenuCamera, allCameras);
        
        mainMenu.Show();
        gameOverScreen.Hide();
        SetGameplayUIVisible(false);
        
        SetBlurEnabled(gameplayVolume, true);
    }

    public void ShowMainUI()
    {
        CinemachinExtensions.SwitchTo(playerCamera, allCameras);
        
        mainMenu.Hide();
        gameOverScreen.Hide();
        SetGameplayUIVisible(true);

        
        SetBlurEnabled(gameplayVolume, false);
    }

    public void ShowGameOverScreen()
    {
        CinemachinExtensions.SwitchTo(gameOverCamera, allCameras);
        
        mainMenu.Hide();
        gameOverScreen.Show();
        SetGameplayUIVisible(false);

        
        SetBlurEnabled(gameplayVolume, false);
    }
    
    private void SetBlurEnabled(Volume volume, bool enabled)
    {
        if (volume == null || volume.profile == null) return;
        if (volume.profile.TryGet(out DepthOfField dof))
            dof.focusDistance.value = enabled ? 0.1f : 100f;
    }

    private void SetGameplayUIVisible(bool visible)
    {
        if (generalGamePlayUI == null) return;

        generalGamePlayUI.SetActive(true);

        if (generalGamePlayUI.TryGetComponent(out CanvasGroup canvasGroup))
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
            return;
        }

        generalGamePlayUI.SetActive(visible);
    }
}
