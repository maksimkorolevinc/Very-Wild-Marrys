#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DialogueSystem;
using GameFlow;
using Infrastructure.Unity;
using Localization;
using NUnit.Framework;
using Orders;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class LocalizationPlayModeTests : StorePlayModeFixture
{
    private GameLanguage previousLanguage;
    private int? previousPreference;

    [SetUp]
    public void SaveLanguage()
    {
        previousLanguage = GameLocale.Language;
        previousPreference = PlayerPrefs.HasKey(GameLocale.PreferenceKey)
            ? PlayerPrefs.GetInt(GameLocale.PreferenceKey) : null;
    }

    [TearDown]
    public void RestoreLanguage()
    {
        GameLocale.SetLanguage(previousLanguage);
        if (previousPreference.HasValue)
            PlayerPrefs.SetInt(GameLocale.PreferenceKey, previousPreference.Value);
        else
            PlayerPrefs.DeleteKey(GameLocale.PreferenceKey);
        PlayerPrefs.Save();
    }

    [UnityTest]
    public IEnumerator LanguageButtonsUpdateBothMenusAndSaveTheChoice()
    {
        Assert.AreEqual(previousPreference == (int)GameLanguage.English ? GameLanguage.English : GameLanguage.Russian,
            GameLocale.Language, "The session should start with the saved language or Russian.");
        var canvas = Object.FindAnyObjectByType<UIManager>().transform;
        var settings = Object.FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include);
        var selector = settings.GetComponentInChildren<LanguageSettingView>(true);
        var ru = Reference<Button>(selector, "russian");
        var en = Reference<Button>(selector, "english");
        var main = canvas.Find("In game/Main Menu/Toon Card/Menu Elements");
        var play = Caption(main.Find("PlayButton"));
        var language = Caption(settings.transform.Find("Toon Card/Language Text"));
        var mouse = Caption(settings.transform.Find("Toon Card/Mouse Sensivity Text"));
        GameLocale.SetLanguage(GameLanguage.Russian);

        session.ReturnToMainMenu();
        main.Find("Settings Button").GetComponent<Button>().onClick.Invoke();
        Assert.IsTrue(settings.GetComponent<CanvasGroup>().blocksRaycasts);
        Assert.AreEqual("Язык", language.text);
        en.onClick.Invoke();
        yield return null;
        Assert.AreEqual("Language", language.text);
        Assert.AreEqual("Mouse Sensitivity", mouse.text);
        Assert.AreEqual("Play", play.text);
        Assert.AreEqual((int)GameLanguage.English, PlayerPrefs.GetInt(GameLocale.PreferenceKey));

        settings.Hide();
        session.StartGame();
        session.PauseGame();
        yield return null;
        var pause = canvas.Find("In game/PauseMenu/Toon Card");
        Assert.AreEqual("Resume", Caption(pause.Find("LR4 Continue Button")).text);
        pause.Find("LR4 Settings Button").GetComponent<Button>().onClick.Invoke();
        ru.onClick.Invoke();
        yield return null;
        Assert.AreEqual(GameSessionState.Paused, session.State);
        Assert.AreEqual("Язык", language.text);
        Assert.AreEqual("Продолжить", Caption(pause.Find("LR4 Continue Button")).text);
        Assert.AreEqual((int)GameLanguage.Russian, PlayerPrefs.GetInt(GameLocale.PreferenceKey));
    }

    [UnityTest]
    public IEnumerator AnOpenDialogueAndReturnKeepTheirStateWhileTextAndSignsChange()
    {
        GameLocale.SetLanguage(GameLanguage.Russian);
        var presenter = Object.FindAnyObjectByType<DialoguePresenter>();
        var definition = AssetDatabase.LoadAssetAtPath<DialogueDefinition>("Assets/Game/Dialogue/Content/Customer/PickupDialogue.asset");
        var computer = Object.FindAnyObjectByType<OrderComputerView>();
        var number = Reference<TMP_Text>(computer, "orderNumber");
        var status = Reference<TMP_Text>(computer, "statusText");
        var returnButton = Reference<Button>(computer, "returnButton");
        var feedback = Object.FindAnyObjectByType<ActionFeedbackView>();
        var speaker = Reference<TMP_Text>(presenter, "speakerText");
        var body = Reference<TMP_Text>(presenter, "bodyText");
        var signs = Object.FindAnyObjectByType<LocalizedWorldSigns>();
        var visit = new DeskSession(CustomerSessionId.New(), "locale-test", 431, DeskRequestType.Return);

        presenter.Play(definition);
        presenter.Advance();
        computer.ShowRequest(new DeskDisplayData(visit));
        feedback.Show(ActionFeedbackResult.Failure);
        Assert.AreEqual("ВОЗВРАТ ТОВАРА", status.text);
        Assert.AreEqual("Покупатель", speaker.text);
        Assert.AreEqual("0431", number.text);
        Assert.IsFalse(presenter.IsTyping);
        AssertWorldSigns(signs, false);

        GameLocale.SetLanguage(GameLanguage.English);
        Assert.AreEqual("Customer", speaker.text);
        Assert.AreEqual(definition.Lines[0].BodyText.English, body.text);
        Assert.IsTrue(presenter.IsBusy);
        Assert.IsFalse(presenter.IsTyping);
        Assert.AreEqual("ORDER RETURN", status.text);
        Assert.AreEqual("Process Return", Caption(returnButton.transform).text);
        Assert.AreEqual("0431", number.text);
        Assert.AreEqual("FAILED", Reference<TMP_Text>(feedback, "label").text);
        Assert.AreEqual(1, feedback.ShowCount);
        AssertWorldSigns(signs, true);
        presenter.CancelImmediately();
        yield return null;
    }

    private static TMP_Text Caption(Transform node) => node.GetComponentInChildren<TMP_Text>(true);

    private static void AssertWorldSigns(LocalizedWorldSigns group, bool english)
    {
        var serialized = new SerializedObject(group);
        var prints = serialized.FindProperty("prints");
        Assert.Greater(prints.arraySize, 0);
        for (int i = 0; i < prints.arraySize; i++)
        {
            var slot = prints.GetArrayElementAtIndex(i);
            var renderer = (Renderer)slot.FindPropertyRelative("surface").objectReferenceValue;
            var expected = slot.FindPropertyRelative(english ? "english" : "russian").objectReferenceValue;
            Assert.AreEqual(expected, renderer.sharedMaterials[slot.FindPropertyRelative("materialSlot").intValue]);
        }

        var decals = Object.FindObjectsByType<LocalizedDecal>();
        Assert.That(decals.Length, Is.GreaterThanOrEqualTo(2));
        foreach (var decal in decals)
            Assert.AreEqual(Reference<Material>(decal, english ? "english" : "russian"),
                decal.GetComponent<DecalProjector>().material);

        var originals = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)
            .Where(renderer => renderer.name is "ExitLabel" or "ExitLabel (1)" or "WCLabel").ToArray();
        Assert.AreEqual(3, originals.Length);
        Assert.IsTrue(originals.All(renderer => renderer.enabled));
    }
}
#endif


