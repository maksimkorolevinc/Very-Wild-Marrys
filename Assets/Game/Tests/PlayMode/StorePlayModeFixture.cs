#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Debugging;
using GameFlow;
using Infrastructure.Unity.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using VContainer;

public abstract class StorePlayModeFixture
{
    private static readonly string[] PreferenceKeys = {
        "EncounterAutomatic", "EventAutomatic", "TruckAutomatic", "PrepareActorDependencies",
        "IgnoreManualEventRestrictions", "FreezeReputation", "FreezeStress" };
    private readonly Dictionary<string, int?> savedPreferences = new();
    protected GameSessionController session;
    protected GameLifetimeScope scope;
    protected PlayerItemController items;
    private InputSettings.BackgroundBehavior inputBackground;
    private InputSettings.EditorInputBehaviorInPlayMode inputEditorBehavior;

    [UnitySetUp]
    public IEnumerator Prepare()
    {
        inputBackground = InputSystem.settings.backgroundBehavior;
        inputEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        foreach (string option in PreferenceKeys)
        {
            string key = "VWM.DebugLab." + option;
            savedPreferences[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null;
            PlayerPrefs.SetInt(key, option.StartsWith("Freeze") ? 1 : 0);
        }
        PlayerPrefs.Save();
        Time.timeScale = 1f;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Game/Scenes/Game/Store.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var scopes = Object.FindObjectsByType<GameLifetimeScope>();
        Assert.AreEqual(1, scopes.Length, "A Store test must use the newly loaded scene's single lifetime scope.");
        scope = scopes[0];
        Assert.NotNull(scope);
        session = scope.Container.Resolve<GameSessionController>();
        items = Object.FindAnyObjectByType<PlayerItemController>();
        session.StartGame();
        Object.FindAnyObjectByType<RuntimeDebugOverlay>()?.SetVisible(false);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        session?.ReturnToMainMenu();
        InputSystem.settings.backgroundBehavior = inputBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = inputEditorBehavior;
        foreach (var pair in savedPreferences)
            if (pair.Value.HasValue) PlayerPrefs.SetInt(pair.Key, pair.Value.Value);
            else PlayerPrefs.DeleteKey(pair.Key);
        PlayerPrefs.Save(); savedPreferences.Clear();
        Time.timeScale = 1f;
        yield return null;
    }

    protected static T Reference<T>(Object owner, string field) where T : Object =>
        new SerializedObject(owner).FindProperty(field).objectReferenceValue as T;

    protected static void UseInputDevice(InputDevice device) =>
        Object.FindAnyObjectByType<Infrastructure.Unity.Input.PlayerInputRouter>().Input.asset.devices = new[] { device };
}
#endif
