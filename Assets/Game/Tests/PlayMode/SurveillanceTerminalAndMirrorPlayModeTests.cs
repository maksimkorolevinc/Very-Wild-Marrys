#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Infrastructure.Unity.Interaction;
using Infrastructure.Unity.Surveillance;
using Localization;
using NUnit.Framework;
using Rendering.PlanarMirror;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class SurveillanceTerminalAndMirrorPlayModeTests : StorePlayModeFixture
{
    private const string CaptureDir = "Temp/SurveillanceMirrorVerify";

    [UnityTest]
    public IEnumerator ComputerCamerasTab_RendersAllSurveillanceFeedsAndResetsOnExit()
    {
        Directory.CreateDirectory(CaptureDir);
        var originalLanguage = GameLocale.Language;
        GameLocale.SetLanguage(GameLanguage.Russian);
        try
        {

        var focusInteraction = Object.FindAnyObjectByType<WorldFocusInteraction>();
        var focusView = Object.FindAnyObjectByType<WorldFocusView>();
        var surveillance = Object.FindAnyObjectByType<TerminalSurveillanceView>();
        Assert.NotNull(focusInteraction);
        Assert.NotNull(focusView);
        Assert.NotNull(surveillance, "TerminalSurveillanceView must exist on OrderComputerScreen.");
        Assert.AreEqual(4, surveillance.CameraCount, "All 4 Store surveillance cameras must be registered.");
        Assert.AreEqual(TerminalSurveillanceView.Tab.Orders, surveillance.ActiveTab);

        Assert.IsTrue(focusInteraction.TryInteract(), "Opening the order computer must succeed.");
        yield return new WaitForSecondsRealtime(0.95f);

        CaptureScreen("01_terminal_orders_tab.png");

        var camerasTabBtn = Reference<Button>(surveillance, "camerasTabButton");
        var camCodeText = Reference<TMP_Text>(surveillance, "cameraCodeText");
        var camZoneText = Reference<TMP_Text>(surveillance, "cameraZoneText");
        var tsText = Reference<TMP_Text>(surveillance, "timestampText");
        var camButtons = new UnityEditor.SerializedObject(surveillance).FindProperty("cameraButtons");

        Assert.NotNull(camerasTabBtn);
        camerasTabBtn.onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.40f);

        Assert.AreEqual(TerminalSurveillanceView.Tab.Cameras, surveillance.ActiveTab);
        Assert.NotNull(surveillance.FeedTexture);
        Assert.IsTrue(HasColorVariation(surveillance.FeedTexture), "CAM 01 feed texture must contain live rendered pixels.");
        Assert.AreEqual("CAM 01", camCodeText.text);
        Assert.IsFalse(string.IsNullOrWhiteSpace(tsText.text));
        StringAssert.Contains("ЗАЛ", camZoneText.text);
        CaptureScreen("02_terminal_cam01_lobby.png");

        // Switch through CAM 02, CAM 03, CAM 04
        for (int i = 1; i < 4; i++)
        {
            var btn = camButtons.GetArrayElementAtIndex(i).objectReferenceValue as Button;
            Assert.NotNull(btn);
            btn.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.38f);
            Assert.AreEqual(i, surveillance.SelectedCameraIndex);
            Assert.AreEqual($"CAM 0{i + 1}", camCodeText.text);
            Assert.IsTrue(HasColorVariation(surveillance.FeedTexture), $"CAM 0{i + 1} feed texture must render live pixels.");
            CaptureScreen($"0{i + 2}_terminal_cam0{i + 1}.png");
        }

        // Verify English localization switch on camera zone label
        GameLocale.SetLanguage(GameLanguage.English);
        yield return null;
        StringAssert.Contains("ENTRANCE", camZoneText.text);

        // Exiting focus must reset back to Orders tab
        focusView.RequestClose();
        yield return null;
        Assert.IsFalse(focusView.IsFocused);
        Assert.AreEqual(TerminalSurveillanceView.Tab.Orders, surveillance.ActiveTab);
        }
        finally
        {
            GameLocale.SetLanguage(originalLanguage);
        }
    }

    [UnityTest]
    public IEnumerator FittingRoomMirrors_RenderLivePlanarReflectionsWhenVisible()
    {
        Directory.CreateDirectory(CaptureDir);

        var mirrors = Object.FindObjectsByType<PlanarMirror>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(mirrors.Length, 2, "At least the two fitting room mirrors must have PlanarMirror.");

        var cabin1 = mirrors.FirstOrDefault(m => m.transform.parent != null && m.transform.parent.name == "Cabin1_Mirror");
        var cabin2 = mirrors.FirstOrDefault(m => m.transform.parent != null && m.transform.parent.name == "Cabin2_Mirror");
        var bathroom = mirrors.FirstOrDefault(m => m.transform.parent != null && m.transform.parent.name == "Bathroom_Mirror");
        Assert.NotNull(cabin1, "Cabin1_Mirror must have PlanarMirror.");
        Assert.NotNull(cabin2, "Cabin2_Mirror must have PlanarMirror.");

        // Move a temporary viewer camera (or position main camera's target) to look straight into Cabin 1 & Cabin 2 mirrors
        var testCamGo = new GameObject("MirrorTestViewerCam");
        try
        {
            var viewerCam = testCamGo.AddComponent<Camera>();
            viewerCam.fieldOfView = 58f;
            viewerCam.nearClipPlane = 0.08f;
            viewerCam.farClipPlane = 100f;
            viewerCam.aspect = 960f / 540f;
            viewerCam.cullingMask = ~(1 << LayerMask.NameToLayer("Hold"));
            viewerCam.depth = 50f;

            cabin1.ViewerCameraOverride = viewerCam;
            cabin2.ViewerCameraOverride = viewerCam;
            if (bathroom != null) bathroom.ViewerCameraOverride = viewerCam;

            // Stand inside Fitting Room 1 looking at Cabin1_Mirror (slightly angled to see curtain + bin + room!)
            testCamGo.transform.position = new Vector3(-29.75f, 3.25f, -20.85f);
            testCamGo.transform.LookAt(new Vector3(-30.01f, 3.35f, -18.31f), Vector3.up);
            Assert.IsTrue(cabin1.UpdateForCamera(viewerCam), "Cabin1_Mirror must activate reflection when viewed from inside Cabin 1.");
            yield return new WaitForEndOfFrame();
            Assert.NotNull(cabin1.ReflectionTexture);
            Assert.IsTrue(HasColorVariation(cabin1.ReflectionTexture), "Cabin1_Mirror reflection texture must contain real rendered reflection pixels.");
            CaptureCamera(viewerCam, "06_cabin1_mirror_live.png");

            // Stand behind Cabin1_Mirror -> must cull and NOT render reflection!
            testCamGo.transform.position = new Vector3(-30.01f, 3.25f, -16.5f);
            testCamGo.transform.LookAt(new Vector3(-30.01f, 3.35f, -18.31f), Vector3.up);
            Assert.IsFalse(cabin1.UpdateForCamera(viewerCam), "Mirror must not render when viewer is behind the mirror plane.");

            // Stand inside Fitting Room 2 looking at Cabin2_Mirror
            testCamGo.transform.position = new Vector3(-25.25f, 3.25f, -20.85f);
            testCamGo.transform.LookAt(new Vector3(-25.50f, 3.35f, -18.31f), Vector3.up);
            Assert.IsTrue(cabin2.UpdateForCamera(viewerCam), "Cabin2_Mirror must activate reflection when viewed from inside Cabin 2.");
            yield return new WaitForEndOfFrame();
            Assert.IsTrue(HasColorVariation(cabin2.ReflectionTexture), "Cabin2_Mirror reflection texture must contain real rendered reflection pixels.");
            CaptureCamera(viewerCam, "07_cabin2_mirror_live.png");

            if (bathroom != null)
            {
                testCamGo.transform.position = new Vector3(-31.7f, 4.15f, -35.6f);
                testCamGo.transform.LookAt(new Vector3(-33.91f, 4.35f, -35.84f), Vector3.up);
                Assert.IsTrue(bathroom.UpdateForCamera(viewerCam));
                yield return new WaitForEndOfFrame();
                CaptureCamera(viewerCam, "08_bathroom_mirror_live.png");
            }
        }
        finally
        {
            cabin1.ViewerCameraOverride = null;
            cabin2.ViewerCameraOverride = null;
            if (bathroom != null) bathroom.ViewerCameraOverride = null;
            Object.Destroy(testCamGo);
        }
    }

    private static bool HasColorVariation(RenderTexture rt)
    {
        if (rt == null) return false;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;

        var pixels = tex.GetPixels32();
        Object.Destroy(tex);
        if (pixels.Length == 0) return false;

        int minLuma = 255;
        int maxLuma = 0;
        int step = Mathf.Max(1, pixels.Length / 2000);
        for (int i = 0; i < pixels.Length; i += step)
        {
            int l = (pixels[i].r * 3 + pixels[i].g * 6 + pixels[i].b) / 10;
            if (l < minLuma) minLuma = l;
            if (l > maxLuma) maxLuma = l;
        }
        return (maxLuma - minLuma) > 20;
    }

    private static void CaptureScreen(string fileName)
    {
        var cam = Camera.main;
        if (cam != null) CaptureCamera(cam, fileName);
    }

    private static void CaptureCamera(Camera cam, string fileName)
    {
        int w = 960;
        int h = 540;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(CaptureDir, fileName), tex.EncodeToPNG());
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        Object.Destroy(tex);
        rt.Release();
        Object.Destroy(rt);
    }
}
#endif
