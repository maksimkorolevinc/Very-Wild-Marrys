using System.Collections.Generic;
using Infrastructure.Unity.Input;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public class SettingsMenu : MonoBehaviour
{
    public AudioMixer mixer;

    [SerializeField] private TMP_Dropdown resolutionDropdown;
    [SerializeField] private CanvasGroup settingsCanvasGroup;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private PlayerInputRouter inputRouter;
    
    private Resolution[] resolutions;
    private bool isVisible;

    private void Awake()
    {
        if (settingsCanvasGroup == null)
            settingsCanvasGroup = GetComponent<CanvasGroup>();

        SetUpDropdown();
        if (fullscreenToggle != null)
            fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        Hide();
    }

    private void OnEnable() => inputRouter?.SetCancelHandler(this, TryClose);
    private void OnDisable() => inputRouter?.SetCancelHandler(this, null);

    private bool TryClose()
    {
        if (!isVisible)
            return false;

        if (resolutionDropdown != null && resolutionDropdown.IsExpanded)
        {
            resolutionDropdown.Hide();
            return true;
        }

        Hide();
        return true;
    }

    private void SetUpDropdown()
    {
        resolutions = Screen.resolutions;
        
        resolutionDropdown.ClearOptions();

        int currentResIndex = 0;

        List<string> options = new List<string>();
        for (int i = 0; i < resolutions.Length; i++)
        {
            string option = resolutions[i].width + "x" + resolutions[i].height;
            options.Add(option);
            if (resolutions[i].width == Screen.currentResolution.width && resolutions[i].height == Screen.currentResolution.height)
            {
                currentResIndex = i;
            }
        }
        resolutionDropdown.AddOptions(options);
        resolutionDropdown.SetValueWithoutNotify(currentResIndex);
        resolutionDropdown.RefreshShownValue();
    }

    public void SetMasterVolume(float volume)
    {
        mixer.SetFloat("MasterVolume", volume);
    }
    public void SetSFXVolume(float volume)
    {
        mixer.SetFloat("SFXVolume", volume);
    }
    public void SetMusicVolume(float volume)
    {
        mixer.SetFloat("MusicVolume", volume);
    }

    public void SetFullScreen(bool isFullScreen)
    {
        Screen.fullScreen = isFullScreen;
    }

    public void SetResolution(int resolutionIndex)
    {
        if (resolutions == null || resolutionIndex < 0 || resolutionIndex >= resolutions.Length)
            return;
        Screen.SetResolution(resolutions[resolutionIndex].width, resolutions[resolutionIndex].height, Screen.fullScreen);
    }

    public void Show()
    {
        SetVisible(true);
    }

    public void Hide()
    {
        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        isVisible = visible;

        if (settingsCanvasGroup == null) return;

        settingsCanvasGroup.alpha = visible ? 1f : 0f;
        settingsCanvasGroup.interactable = visible;
        settingsCanvasGroup.blocksRaycasts = visible;

        if (visible)
            transform.SetAsLastSibling();
        else if (resolutionDropdown != null && resolutionDropdown.IsExpanded)
            resolutionDropdown.Hide();
    }

}
