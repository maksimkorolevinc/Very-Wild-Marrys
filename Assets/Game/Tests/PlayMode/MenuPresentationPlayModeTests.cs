#if UNITY_EDITOR
using System.Collections;
using GameFlow;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class MenuPresentationPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator PauseSettingsReturnToPauseAndConsumeEscape()
    {
        var canvas = Object.FindAnyObjectByType<UIManager>().transform;
        var pause = canvas.Find("In game/PauseMenu");
        var settings = canvas.Find("Settings").GetComponent<CanvasGroup>();
        var openSettings = pause.Find("Toon Card/LR4 Settings Button").GetComponent<Button>();
        var closeSettings = settings.transform.Find("Toon Card/Close Settings Button").GetComponent<Button>();
        var resume = pause.Find("Toon Card/LR4 Continue Button").GetComponent<Button>();
        var keyboard = InputSystem.AddDevice<Keyboard>();
        UseInputDevice(keyboard);

        try
        {
            session.PauseGame();
            yield return null;
            Assert.IsTrue(pause.gameObject.activeInHierarchy);
            Assert.IsFalse(settings.blocksRaycasts);

            openSettings.onClick.Invoke();
            Assert.IsTrue(settings.blocksRaycasts);
            closeSettings.onClick.Invoke();
            Assert.IsFalse(settings.blocksRaycasts);
            Assert.AreEqual(GameSessionState.Paused, session.State);

            openSettings.onClick.Invoke();
            Assert.IsTrue(settings.blocksRaycasts);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            Assert.IsFalse(settings.blocksRaycasts);
            Assert.AreEqual(GameSessionState.Paused, session.State, "Escape closes the topmost screen first.");

            resume.onClick.Invoke();
            Assert.AreEqual(GameSessionState.Playing, session.State);
            Assert.IsFalse(pause.gameObject.activeInHierarchy);

            session.ReturnToMainMenu();
            var main = canvas.Find("In game/Main Menu").GetComponent<CanvasGroup>();
            Assert.IsTrue(main.gameObject.activeInHierarchy && main.interactable && main.blocksRaycasts);
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
        }
    }
}
#endif
