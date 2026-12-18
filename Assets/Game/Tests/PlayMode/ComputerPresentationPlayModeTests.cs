#if UNITY_EDITOR
using System.Collections;
using Infrastructure.Unity;
using Infrastructure.Unity.Interaction;
using NUnit.Framework;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class ComputerPresentationPlayModeTests : StorePlayModeFixture
{
    [UnityTest]
    public IEnumerator ResizingTheScreenFitsTheLayoutAndCamera()
    {
        var computer = Object.FindAnyObjectByType<OrderComputerView>();
        var root = (RectTransform)computer.transform;
        var background = (RectTransform)root.Find("Screen Background");
        Vector2 original = root.sizeDelta;
        Assert.IsTrue(Object.FindAnyObjectByType<WorldFocusInteraction>().TryInteract());
        try
        {
            root.sizeDelta = new Vector2(original.x * 1.4f, original.y * 0.75f);
            Canvas.ForceUpdateCanvases(); yield return new WaitForSecondsRealtime(0.9f);
            var corners = new Vector3[4]; background.GetWorldCorners(corners);
            foreach (var point in corners)
            {
                Vector3 screen = Camera.main.WorldToViewportPoint(point);
                Assert.That(screen.x, Is.InRange(0f, 1f)); Assert.That(screen.y, Is.InRange(0f, 1f));
                Assert.Greater(screen.z, 0f);
            }
            var content = (RectTransform)background.Find("Screen Content");
            foreach (RectTransform group in content)
            {
                group.GetWorldCorners(corners);
                foreach (var point in corners)
                {
                    Vector3 local = background.InverseTransformPoint(point);
                    Assert.That(local.x, Is.InRange(background.rect.xMin - 1f, background.rect.xMax + 1f), group.name);
                    Assert.That(local.y, Is.InRange(background.rect.yMin - 1f, background.rect.yMax + 1f), group.name);
                }
            }
            foreach (var text in content.GetComponentsInChildren<TMP_Text>(true))
                Assert.IsTrue(text.enableAutoSizing, text.name + " must resize its text together with its parent.");
            var overlay = background.Find("VHS Overlay").GetComponent<Graphic>();
            Assert.IsFalse(overlay.raycastTarget); Assert.IsTrue(overlay.material.shader.isSupported);
        }
        finally { root.sizeDelta = original; Canvas.ForceUpdateCanvases(); }
    }

    [UnityTest]
    public IEnumerator FocusedCameraFollowsTheCursorSmoothlyAndRecentersOnExit()
    {
        var view = Object.FindAnyObjectByType<WorldInterfaceCameraView>();
        var cameraView = view.GetComponent<CinemachineCamera>();
        var screen = Reference<RectTransform>(view, "screen");
        Quaternion neutral = Quaternion.LookRotation(screen.forward, screen.up);
        var mouse = InputSystem.AddDevice<Mouse>();
        UseInputDevice(mouse);
        try
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width, Screen.height) * 0.5f }); InputSystem.Update();
            Assert.IsTrue(Object.FindAnyObjectByType<WorldFocusInteraction>().TryInteract());
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Less(Quaternion.Angle(neutral, cameraView.transform.rotation), 0.1f);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * 0.95f, Screen.height * 0.9f) }); InputSystem.Update();
            yield return null;
            float initial = Quaternion.Angle(neutral, cameraView.transform.rotation);
            yield return new WaitForSecondsRealtime(0.4f);
            float settled = Quaternion.Angle(neutral, cameraView.transform.rotation);
            Assert.Greater(settled, 0.3f); Assert.Less(settled, 2f); Assert.Less(initial, settled);
            Reference<Button>(Object.FindAnyObjectByType<WorldFocusView>(), "backButton").onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.Less(Quaternion.Angle(neutral, cameraView.transform.rotation), 0.1f);
        }
        finally { InputSystem.RemoveDevice(mouse); }
    }
}
#endif
