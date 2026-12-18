using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Rendering.HoverOutline
{
    /// <summary>Renders the selected object's screen-space silhouette over the gameplay camera.</summary>
    public sealed class HoverOutlineFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public sealed class Settings
        {
            [Tooltip("Render after post-processing so that the outline stays sharp.")]
            public RenderPassEvent renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

            public bool ignorePreviewCamera = true;
        }

        public Settings settings = new();

        [SerializeField] private Shader maskShader;
        [SerializeField] private ComputeShader lineExtentsShader;
        [SerializeField] private Shader silhouetteShader;
        [SerializeField] private Shader compositeShader;

        private Material maskMaterial;
        private Material silhouetteMaterial;
        private Material compositeMaterial;
        private HoverOutlinePass pass;

        public override void Create()
        {
            Dispose(true);
            if (maskShader == null || compositeShader == null)
                return;

            maskMaterial = CoreUtils.CreateEngineMaterial(maskShader);
            compositeMaterial = CoreUtils.CreateEngineMaterial(compositeShader);

            // The PC renderer supports compute. A renderer without compute can still draw the raw outline.
            if (SystemInfo.supportsComputeShaders && lineExtentsShader != null && silhouetteShader != null)
                silhouetteMaterial = CoreUtils.CreateEngineMaterial(silhouetteShader);

            pass = new HoverOutlinePass(maskMaterial, lineExtentsShader, silhouetteMaterial, compositeMaterial);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pass == null || !HoverOutlineRegistry.HasTarget || HoverOutlineRegistry.Intensity <= 0f)
                return;

            // The Hold camera and Scene View must not draw another copy of the gameplay outline.
            var camera = renderingData.cameraData;
            if (camera.renderType != CameraRenderType.Base ||
                (camera.cameraType != CameraType.Game &&
                 (camera.cameraType != CameraType.Preview || settings.ignorePreviewCamera)))
                return;

            pass.renderPassEvent = settings.renderPassEvent;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            pass = null;
            CoreUtils.Destroy(maskMaterial);
            CoreUtils.Destroy(silhouetteMaterial);
            CoreUtils.Destroy(compositeMaterial);
            maskMaterial = null;
            silhouetteMaterial = null;
            compositeMaterial = null;
        }

        private sealed class HoverOutlinePass : ScriptableRenderPass
        {
            private static readonly ProfilingSampler MaskSampler = new("VWM Hover Outline - Mask");
            private static readonly ProfilingSampler ExtentsSampler = new("VWM Hover Outline - Line Extents");
            private static readonly ProfilingSampler ResolveSampler = new("VWM Hover Outline - Silhouette");
            private static readonly ProfilingSampler CompositeSampler = new("VWM Hover Outline - Composite");

            private static readonly int CropId = Shader.PropertyToID("_VWMHoverCrop");
            private static readonly int MaskId = Shader.PropertyToID("_HoverMask");
            private static readonly int MaskSizeId = Shader.PropertyToID("_HoverMaskSize");
            private static readonly int MaskHeightId = Shader.PropertyToID("_HoverMaskHeight");
            private static readonly int LineExtentsId = Shader.PropertyToID("_HoverLineExtents");
            private static readonly int ClipRectId = Shader.PropertyToID("_HoverClipRect");
            private static readonly int TexelSizeId = Shader.PropertyToID("_HoverMaskTexelSize");
            private static readonly int ColorId = Shader.PropertyToID("_OutlineColor");
            private static readonly int OutlineId = Shader.PropertyToID("_OutlineParameters");
            private static readonly int FillOpacityId = Shader.PropertyToID("_FillOpacity");

            private readonly Material maskMaterial;
            private readonly ComputeShader lineExtentsShader;
            private readonly int lineExtentsKernel;
            private readonly Material silhouetteMaterial;
            private readonly Material compositeMaterial;
            private readonly MaterialPropertyBlock silhouetteProperties = new();
            private readonly MaterialPropertyBlock compositeProperties = new();

            public HoverOutlinePass(Material mask, ComputeShader extents, Material silhouette, Material composite)
            {
                maskMaterial = mask;
                lineExtentsShader = extents;
                silhouetteMaterial = silhouette;
                compositeMaterial = composite;
                if (silhouette != null)
                    lineExtentsKernel = extents.FindKernel("FindLineExtents");
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var destination = frameData.Get<UniversalResourceData>().activeColorTexture;
                var camera = frameData.Get<UniversalCameraData>();
                var items = HoverOutlineRegistry.DrawItems;
                if (!destination.IsValid() || camera.xrRendering || !TryGetBounds(items, out var bounds))
                    return;

                float width = HoverOutlineRegistry.WidthPixels;
                var screenSize = new Vector2Int(camera.camera.pixelWidth, camera.camera.pixelHeight);
                var viewProjection = camera.GetProjectionMatrix() * camera.GetViewMatrix();
                if (!HoverOutlineRegion.TryCreate(bounds, viewProjection, screenSize, width, out var region))
                    return;

                var mask = RecordMask(graph, region, items);
                if (silhouetteMaterial != null)
                    mask = RecordSilhouette(graph, region.Size, mask);

                RecordComposite(graph, destination, mask, region, width);
            }

            private TextureHandle RecordMask(RenderGraph graph, HoverOutlineRegion region, HoverOutlineRegistry.DrawItem[] items)
            {
                var mask = graph.CreateTexture(MaskDescriptor(region.Size, "Hover mask", true));
                using var builder = graph.AddRasterRenderPass<MaskData>(MaskSampler.name, out var data, MaskSampler);
                data.material = maskMaterial;
                data.items = items;
                data.crop = region.Crop;
                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (MaskData data, RasterGraphContext ctx) =>
                {
                    ctx.cmd.SetGlobalVector(CropId, data.crop);
                    foreach (var item in data.items)
                    {
                        if (!CanDraw(item.Renderer))
                            continue;

                        for (int subMesh = 0; subMesh < item.SubMeshCount; subMesh++)
                            ctx.cmd.DrawRenderer(item.Renderer, data.material, subMesh, 0);
                    }
                });
                return mask;
            }

            private TextureHandle RecordSilhouette(RenderGraph graph, Vector2Int size, TextureHandle mask)
            {
                var extents = graph.CreateBuffer(new BufferDesc(size.x + size.y, 2 * sizeof(uint)) { name = "Hover line extents" });
                using (var builder = graph.AddComputePass<ExtentsData>(ExtentsSampler.name, out var data, ExtentsSampler))
                {
                    data.shader = lineExtentsShader;
                    data.kernel = lineExtentsKernel;
                    data.size = size;
                    data.mask = mask;
                    data.extents = extents;
                    builder.UseTexture(mask, AccessFlags.Read);
                    builder.UseBuffer(extents, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (ExtentsData data, ComputeGraphContext ctx) =>
                    {
                        ctx.cmd.SetComputeVectorParam(data.shader, MaskSizeId, new Vector4(data.size.x, data.size.y, 0, 0));
                        ctx.cmd.SetComputeTextureParam(data.shader, data.kernel, MaskId, data.mask);
                        ctx.cmd.SetComputeBufferParam(data.shader, data.kernel, LineExtentsId, data.extents);
                        ctx.cmd.DispatchCompute(data.shader, data.kernel, Mathf.Max(data.size.x, data.size.y), 2, 1);
                    });
                }

                var silhouette = graph.CreateTexture(MaskDescriptor(size, "Hover silhouette"));
                using (var builder = graph.AddRasterRenderPass<SilhouetteData>(ResolveSampler.name, out var data, ResolveSampler))
                {
                    data.material = silhouetteMaterial;
                    data.properties = silhouetteProperties;
                    data.extents = extents;
                    data.height = size.y;
                    builder.UseBuffer(extents, AccessFlags.Read);
                    builder.SetRenderAttachment(silhouette, 0, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (SilhouetteData data, RasterGraphContext ctx) =>
                    {
                        data.properties.SetBuffer(LineExtentsId, data.extents);
                        data.properties.SetFloat(MaskHeightId, data.height);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1, data.properties);
                    });
                }
                return silhouette;
            }

            private void RecordComposite(RenderGraph graph, TextureHandle destination, TextureHandle mask, HoverOutlineRegion region, float width)
            {
                using var builder = graph.AddRasterRenderPass<CompositeData>(CompositeSampler.name, out var data, CompositeSampler);
                data.material = compositeMaterial;
                data.properties = compositeProperties;
                data.mask = mask;
                data.clipRect = region.ClipRect;
                data.texelSize = new Vector4(1f / region.Size.x, 1f / region.Size.y, 0, 0);
                data.color = HoverOutlineRegistry.Color;
                data.outline = new Vector4(width, HoverOutlineRegistry.Opacity, HoverOutlineRegistry.Softness, HoverOutlineRegistry.Intensity);
                data.fill = HoverOutlineRegistry.FillOpacity;

                builder.UseTexture(mask, AccessFlags.Read);
                // The GPU blends into the active color attachment and preserves pixels outside the rectangle.
                builder.SetRenderAttachment(destination, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (CompositeData data, RasterGraphContext ctx) =>
                {
                    data.properties.SetTexture(MaskId, data.mask);
                    data.properties.SetVector(ClipRectId, data.clipRect);
                    data.properties.SetVector(TexelSizeId, data.texelSize);
                    // Keep the numeric color from Hover.mat, without a second sRGB conversion.
                    data.properties.SetVector(ColorId, data.color);
                    data.properties.SetVector(OutlineId, data.outline);
                    data.properties.SetFloat(FillOpacityId, data.fill);
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 6, 1, data.properties);
                });
            }

            private static TextureDesc MaskDescriptor(Vector2Int size, string name, bool clear = false) => new(size.x, size.y)
            {
                name = name,
                colorFormat = GraphicsFormat.R8_UNorm,
                clearBuffer = clear,
                clearColor = Color.black,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            private static bool CanDraw(Renderer renderer) =>
                renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy;

            private static bool TryGetBounds(HoverOutlineRegistry.DrawItem[] items, out Bounds bounds)
            {
                bounds = default;
                bool found = false;
                foreach (var item in items)
                {
                    if (!CanDraw(item.Renderer))
                        continue;

                    if (found)
                        bounds.Encapsulate(item.Renderer.bounds);
                    else
                        bounds = item.Renderer.bounds;
                    found = true;
                }
                return found;
            }

            private sealed class MaskData
            {
                public Material material;
                public HoverOutlineRegistry.DrawItem[] items;
                public Vector4 crop;
            }

            private sealed class ExtentsData
            {
                public ComputeShader shader;
                public int kernel;
                public Vector2Int size;
                public TextureHandle mask;
                public BufferHandle extents;
            }

            private sealed class SilhouetteData
            {
                public Material material;
                public MaterialPropertyBlock properties;
                public BufferHandle extents;
                public int height;
            }

            private sealed class CompositeData
            {
                public Material material;
                public MaterialPropertyBlock properties;
                public TextureHandle mask;
                public Vector4 clipRect;
                public Vector4 texelSize;
                public Color color;
                public Vector4 outline;
                public float fill;
            }
        }
    }
}
