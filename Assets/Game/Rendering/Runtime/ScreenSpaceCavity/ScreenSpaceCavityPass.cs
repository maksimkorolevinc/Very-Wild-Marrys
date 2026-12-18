using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

/// <summary>
/// Render pass using URP 17 RenderGraph API for screen-space cavity/curvature.
/// </summary>
public class ScreenSpaceCavityPass : ScriptableRenderPass
{
    private Material material;
    private ScreenSpaceCavityFeature.Settings settings;

    // Shader property IDs
    private static readonly int CavityRadiusID       = Shader.PropertyToID("_CavityRadius");
    private static readonly int CavityIntensityID    = Shader.PropertyToID("_CavityIntensity");
    private static readonly int CavityColorID        = Shader.PropertyToID("_CavityColor");
    private static readonly int CavitySamplesID      = Shader.PropertyToID("_CavitySamples");
    private static readonly int CurvatureIntensityID = Shader.PropertyToID("_CurvatureIntensity");
    private static readonly int CurvatureHighlightID = Shader.PropertyToID("_CurvatureHighlightColor");
    private static readonly int CurvatureValleyID    = Shader.PropertyToID("_CurvatureValleyColor");
    private static readonly int OutlineEnabledID     = Shader.PropertyToID("_OutlineEnabled");
    private static readonly int OutlineColorID       = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineThicknessID   = Shader.PropertyToID("_OutlineThickness");
    private static readonly int OutlineDepthID       = Shader.PropertyToID("_OutlineDepthThreshold");
    private static readonly int OutlineNormalID      = Shader.PropertyToID("_OutlineNormalThreshold");
    private static readonly int OutlineWobbleID      = Shader.PropertyToID("_OutlineWobble");
    private static readonly int OutlineWobbleScaleID = Shader.PropertyToID("_OutlineWobbleScale");
    private static readonly int OutlineInkID         = Shader.PropertyToID("_OutlineInkVariation");
    private static readonly int FadeStartID          = Shader.PropertyToID("_FadeStart");
    private static readonly int FadeEndID            = Shader.PropertyToID("_FadeEnd");

    public ScreenSpaceCavityPass(Material material, ScreenSpaceCavityFeature.Settings settings)
    {
        this.material = material;
        this.settings = settings;
        profilingSampler = new ProfilingSampler("ScreenSpaceCavity");
        ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
    }

    public void UpdateSettings(ScreenSpaceCavityFeature.Settings newSettings)
    {
        settings = newSettings;
    }

    private void UpdateMaterialProperties()
    {
        if (material == null) return;

        material.SetFloat(CavityRadiusID, settings.cavityRadius);
        material.SetFloat(CavityIntensityID, settings.cavityIntensity);
        material.SetColor(CavityColorID, settings.cavityColor);
        material.SetInt(CavitySamplesID, settings.cavitySamples);
        material.SetFloat(CurvatureIntensityID, settings.curvatureIntensity);
        material.SetColor(CurvatureHighlightID, settings.curvatureHighlightColor);
        material.SetColor(CurvatureValleyID, settings.curvatureValleyColor);
        material.SetFloat(OutlineEnabledID, settings.outlineEnabled ? 1f : 0f);
        material.SetColor(OutlineColorID, settings.outlineColor);
        material.SetFloat(OutlineThicknessID, settings.outlineThickness);
        material.SetFloat(OutlineDepthID, settings.outlineDepthThreshold);
        material.SetFloat(OutlineNormalID, settings.outlineNormalThreshold);
        material.SetFloat(OutlineWobbleID, settings.outlineWobble);
        material.SetFloat(OutlineWobbleScaleID, settings.outlineWobbleScale);
        material.SetFloat(OutlineInkID, settings.outlineInkVariation);
        material.SetFloat(FadeStartID, settings.fadeStart);
        material.SetFloat(FadeEndID, settings.fadeEnd);

        // Debug keywords
        material.DisableKeyword("_DEBUG_CAVITY");
        material.DisableKeyword("_DEBUG_CURVATURE");
        material.DisableKeyword("_DEBUG_BOTH");
        switch (settings.debugMode)
        {
            case ScreenSpaceCavityFeature.DebugMode.Cavity:
                material.EnableKeyword("_DEBUG_CAVITY");
                break;
            case ScreenSpaceCavityFeature.DebugMode.Curvature:
                material.EnableKeyword("_DEBUG_CURVATURE");
                break;
            case ScreenSpaceCavityFeature.DebugMode.Both:
                material.EnableKeyword("_DEBUG_BOTH");
                break;
        }
    }

    // ── RenderGraph path (URP 17 / Unity 6) ──
    private class PassData
    {
        public Material material;
        public TextureHandle source;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        if (material == null) return;

        UpdateMaterialProperties();

        var resourceData = frameData.Get<UniversalResourceData>();
        var cameraData   = frameData.Get<UniversalCameraData>();

        // Always sample from cameraColor and write to the active target.
        // This keeps the effect working when the final destination is the backbuffer.
        var source = resourceData.cameraColor;
        var destination = resourceData.activeColorTexture;

        if (!source.IsValid() || !destination.IsValid())
            return;

        // Create a temporary texture
        var desc = renderGraph.GetTextureDesc(source);
        desc.name = "_ScreenSpaceCavityTemp";
        desc.clearBuffer = false;

        TextureHandle tempTexture = renderGraph.CreateTexture(desc);

        // Pass 1: Blit source → temp with cavity effect
        using (var builder = renderGraph.AddRasterRenderPass<PassData>("ScreenSpaceCavity_Apply", out var passData, profilingSampler))
        {
            passData.material = material;
            passData.source   = source;

            builder.UseTexture(source, AccessFlags.Read);
            if (resourceData.cameraDepthTexture.IsValid())
                builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
            if (resourceData.cameraNormalsTexture.IsValid())
                builder.UseTexture(resourceData.cameraNormalsTexture, AccessFlags.Read);
            builder.SetRenderAttachment(tempTexture, 0, AccessFlags.Write);

            builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
            {
                Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, 0);
            });
        }

        // Pass 2: Copy temp → active target (can be the backbuffer)
        using (var builder = renderGraph.AddRasterRenderPass<PassData>("ScreenSpaceCavity_Copy", out var passData, profilingSampler))
        {
            passData.source = tempTexture;

            builder.UseTexture(tempTexture, AccessFlags.Read);
            builder.SetRenderAttachment(destination, 0, AccessFlags.Write);

            builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
            {
                Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1, 1, 0, 0), 0, false);
            });
        }
    }
}
