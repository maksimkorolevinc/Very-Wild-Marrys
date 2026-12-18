using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

/// <summary>
/// URP Renderer Feature: Screen-Space Cavity & Curvature.
/// Add this to your URP Renderer asset (e.g., PC_Renderer).
/// </summary>
public class ScreenSpaceCavityFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        [Header("General")]
        public RenderPassEvent renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;

        [Header("Cavity (Edge Darkening)")]
        [Range(1f, 20f)]
        public float cavityRadius = 4f;
        [Range(0f, 5f)]
        public float cavityIntensity = 1.5f;
        public Color cavityColor = new Color(0.0f, 0.0f, 0.0f, 1.0f);
        [Range(4, 32)]
        public int cavitySamples = 12;

        [Header("Curvature (Convex/Concave Highlights)")]
        [Range(0f, 10f)]
        public float curvatureIntensity = 2f;
        public Color curvatureHighlightColor = new Color(1f, 1f, 1f, 1f);
        public Color curvatureValleyColor = new Color(0.5f, 0.5f, 0.5f, 1f);

        [Header("Low-Poly Hand-Drawn Outline")]
        public bool outlineEnabled = true;
        public Color outlineColor = new Color(0.025f, 0.018f, 0.012f, 0.95f);
        [Range(0.5f, 4f)]
        public float outlineThickness = 1.25f;
        [Range(0.0005f, 0.1f)]
        public float outlineDepthThreshold = 0.012f;
        [Range(0.01f, 1f)]
        public float outlineNormalThreshold = 0.16f;
        [Range(0f, 0.5f)]
        public float outlineWobble = 0.12f;
        [Range(2f, 64f)]
        public float outlineWobbleScale = 18f;
        [Range(0f, 0.5f)]
        public float outlineInkVariation = 0.1f;

        [Header("Distance Fade")]
        public float fadeStart = 30f;
        public float fadeEnd = 80f;

        [Header("Debug")]
        public DebugMode debugMode = DebugMode.Off;
    }

    public enum DebugMode
    {
        Off,
        Cavity,
        Curvature,
        Both
    }

    public Settings settings = new Settings();

    private ScreenSpaceCavityPass cavityPass;
    private Material cavityMaterial;

    public override void Create()
    {
        var shader = Shader.Find("Hidden/ScreenSpaceCavity");
        if (shader == null)
        {
            Debug.LogWarning("ScreenSpaceCavity: Shader 'Hidden/ScreenSpaceCavity' not found.");
            return;
        }

        cavityMaterial = CoreUtils.CreateEngineMaterial(shader);
        cavityPass = new ScreenSpaceCavityPass(cavityMaterial, settings);
        cavityPass.renderPassEvent = settings.renderPassEvent;
        cavityPass.requiresIntermediateTexture = true;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (cavityPass == null || cavityMaterial == null) return;
        if (renderingData.cameraData.cameraType == CameraType.Preview) return;

        cavityPass.UpdateSettings(settings);
        cavityPass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
        cavityPass.requiresIntermediateTexture = true;
        renderer.EnqueuePass(cavityPass);
    }

    protected override void Dispose(bool disposing)
    {
        if (cavityMaterial != null)
        {
            CoreUtils.Destroy(cavityMaterial);
            cavityMaterial = null;
        }
    }
}
