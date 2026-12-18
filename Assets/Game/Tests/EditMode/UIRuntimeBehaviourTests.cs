using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Unity.Cinemachine;

public class UIRuntimeBehaviourTests
{
    [Test]
    public void ShowMainUI_RevealsGameplayCanvasGroup()
    {
        var uiObject = new GameObject("UI Manager");
        var mainMenuObject = new GameObject("Main Menu");
        var gameOverObject = new GameObject("Game Over");
        var gameplayObject = new GameObject("General Gameplay");

        try
        {
            var uiManager = uiObject.AddComponent<UIManager>();
            var playerCamera = uiObject.AddComponent<CinemachineCamera>();
            var mainMenu = mainMenuObject.AddComponent<MainMenu>();
            var gameOverScreen = gameOverObject.AddComponent<GameOverScreen>();
            var mainMenuGroup = mainMenuObject.AddComponent<CanvasGroup>();
            var gameOverGroup = gameOverObject.AddComponent<CanvasGroup>();
            var gameplayGroup = gameplayObject.AddComponent<CanvasGroup>();

            gameplayGroup.alpha = 0f;
            gameplayGroup.interactable = false;
            gameplayGroup.blocksRaycasts = false;

            SetPrivateField(mainMenu, "menuRoot", mainMenuGroup);
            SetPrivateField(gameOverScreen, "gameOverScreenCG", gameOverGroup);
            SetPrivateField(uiManager, "mainMenu", mainMenu);
            SetPrivateField(uiManager, "playerCamera", playerCamera);
            SetPrivateField(uiManager, "gameOverScreen", gameOverScreen);
            SetPrivateField(uiManager, "generalGamePlayUI", gameplayObject);

            uiManager.ShowMainUI();

            Assert.AreEqual(1f, gameplayGroup.alpha);
            Assert.IsTrue(gameplayGroup.interactable);
            Assert.IsTrue(gameplayGroup.blocksRaycasts);
        }
        finally
        {
            Object.DestroyImmediate(uiObject);
            Object.DestroyImmediate(mainMenuObject);
            Object.DestroyImmediate(gameOverObject);
            Object.DestroyImmediate(gameplayObject);
        }
    }

    [Test]
    public void StressBarView_UsesRectWidth()
    {
        var playerObject = new GameObject("Player");
        var stressImageObject = new GameObject("Stress Bar");

        try
        {
            var playerStress = playerObject.AddComponent<PlayerStress>();
            var view = playerObject.AddComponent<StressBarView>();
            var stressImage = stressImageObject.AddComponent<Image>();
            stressImage.rectTransform.sizeDelta = new Vector2(200f, 20f);

            SetPrivateField(view, "stressBar", stressImage);
            view.Refresh(0f);

            Assert.AreEqual(Image.Type.Simple, stressImage.type);
            Assert.AreEqual(0f, stressImage.rectTransform.sizeDelta.x, 0.001f);
        }
        finally
        {
            Object.DestroyImmediate(playerObject);
            Object.DestroyImmediate(stressImageObject);
        }
    }

    [Test]
    public void StressBarView_UpdatesFillAndColor()
    {
        var playerObject = new GameObject("Player");
        var stressImageObject = new GameObject("Stress Bar");

        try
        {
            var playerStress = playerObject.AddComponent<PlayerStress>();
            var view = playerObject.AddComponent<StressBarView>();
            var stressImage = stressImageObject.AddComponent<Image>();
            stressImage.rectTransform.sizeDelta = new Vector2(200f, 20f);
            var emptyColor = new Color(0.847f, 0.416f, 0.369f, 1f);
            var fullColor = new Color(0.847f, 0.69f, 0.267f, 1f);

            SetPrivateField(view, "stressBar", stressImage);
            SetPrivateField(view, "emptyStressColor", emptyColor);
            SetPrivateField(view, "fullStressColor", fullColor);
            view.Refresh(0f);

            playerStress.SetStress(50f);
            view.Refresh(playerStress.CurrentStress / playerStress.MaxStress);

            Assert.AreEqual(100f, stressImage.rectTransform.sizeDelta.x, 0.001f);
            AssertColorEquals(Color.Lerp(fullColor, emptyColor, 0.5f), stressImage.color);
        }
        finally
        {
            Object.DestroyImmediate(playerObject);
            Object.DestroyImmediate(stressImageObject);
        }
    }

    [Test]
    public void ReputationView_UsesRectHeightForVerticalBar()
    {
        var viewObject = new GameObject("Reputation");
        var reputationImageObject = new GameObject("Image");

        try
        {
            var view = viewObject.AddComponent<ReputationView>();
            var reputationImage = reputationImageObject.AddComponent<Image>();
            reputationImage.rectTransform.sizeDelta = new Vector2(48f, 260f);

            SetPrivateField(view, "reputationFillImage", reputationImage);
            InvokePrivateMethod(view, "Start");

            Assert.AreEqual(Image.Type.Simple, reputationImage.type);
            Assert.AreEqual(260f, reputationImage.rectTransform.sizeDelta.y, 0.001f);
        }
        finally
        {
            Object.DestroyImmediate(viewObject);
            Object.DestroyImmediate(reputationImageObject);
        }
    }

    [Test]
    public void CameraIndicator_NormalizesOversizedIndicatorGraphic()
    {
        var pivotObject = new GameObject("IndicatorPivot", typeof(RectTransform));
        var indicatorObject = new GameObject("Indicator", typeof(RectTransform));

        try
        {
            var cameraIndicator = pivotObject.AddComponent<CameraIndicator>();
            var indicatorRect = indicatorObject.GetComponent<RectTransform>();
            indicatorRect.SetParent(pivotObject.transform, false);
            indicatorRect.anchoredPosition = new Vector2(0f, 658.69f);
            indicatorRect.sizeDelta = new Vector2(100f, 100f);
            indicatorRect.localScale = Vector3.one * 7.34f;

            SetPrivateField(cameraIndicator, "indicatorPivot", pivotObject.transform);
            InvokePrivateMethod(cameraIndicator, "Start");

            Assert.AreEqual(Vector3.one, indicatorRect.localScale);
            Assert.AreEqual(new Vector2(72f, 72f), indicatorRect.sizeDelta);
            Assert.AreEqual(new Vector2(0f, 260f), indicatorRect.anchoredPosition);
        }
        finally
        {
            Object.DestroyImmediate(pivotObject);
        }
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(field, $"Field '{fieldName}' was not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static void InvokePrivateMethod(object target, string methodName)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method, $"Method '{methodName}' was not found on {target.GetType().Name}.");
        method.Invoke(target, null);
    }

    private static void AssertColorEquals(Color expected, Color actual)
    {
        Assert.AreEqual(expected.r, actual.r, 0.001f);
        Assert.AreEqual(expected.g, actual.g, 0.001f);
        Assert.AreEqual(expected.b, actual.b, 0.001f);
        Assert.AreEqual(expected.a, actual.a, 0.001f);
    }
}
