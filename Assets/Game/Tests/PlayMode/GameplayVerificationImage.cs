#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

public static class GameplayVerificationImage
{
    public static IEnumerator Capture(string name)
    {
        string folder = Environment.GetEnvironmentVariable("VWM_VERIFICATION_DIRECTORY");
        if (string.IsNullOrEmpty(folder)) yield break;
        var camera = Camera.main;
        var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new InvalidOperationException("The active pipeline cannot capture the camera stack.");
            // Batch mode does not continuously render Game view. Warm the temporal
            // history at the current pose before recording motion blur/TAA output.
            for (int frame = 0; frame < 6; frame++)
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
                yield return null;
            }
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
            Directory.CreateDirectory(folder); File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
        }
        finally { RenderTexture.active = previous; UnityEngine.Object.Destroy(pixels); RenderTexture.ReleaseTemporary(target); }
    }
}
#endif
