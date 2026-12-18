using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rendering.PlanarMirror
{
    /// <summary>
    /// Unity 6 URP RenderGraph-safe planar mirror reflection controller.
    /// Updates a hidden reflection camera in LateUpdate (after CinemachineBrain) only while
    /// the mirror is visible and in range of the active camera. Zero EditMode scene mutations.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Renderer))]
    public sealed class PlanarMirror : MonoBehaviour
    {
        [Tooltip("Local outward normal of the reflective surface (Vector3.back for Unity Quad).")]
        [SerializeField] private Vector3 localNormal = Vector3.back;
        [SerializeField, Range(128, 1024)] private int textureResolution = 384;
        [SerializeField, Min(1f)] private float maxRenderDistance = 12f;
        [SerializeField] private float clipPlaneOffset = 0.04f;
        [SerializeField] private float reflectionFarClip = 22f;
        [SerializeField] private LayerMask reflectionMask = ~0;
        [SerializeField] private bool excludeHoldLayer = true;
        [SerializeField] private bool excludeUiLayer = true;

        private static readonly int ReflectionTexId = Shader.PropertyToID("_ReflectionTex");
        private static readonly int HasReflectionId = Shader.PropertyToID("_HasReflection");

        private Renderer mirrorRenderer;
        private MaterialPropertyBlock propertyBlock;
        private Camera reflectionCamera;
        private RenderTexture reflectionTexture;
        private readonly Plane[] frustumPlanes = new Plane[6];
        private int lastWidth;
        private int lastHeight;
        private bool isRenderingThisFrame;
        private bool appliedHasReflection;
        private bool propertyBlockInitialized;
        private Camera cachedMainCamera;

        public bool IsRenderingReflection => isRenderingThisFrame;
        public RenderTexture ReflectionTexture => reflectionTexture;
        public Vector3 PlaneNormal => transform.TransformDirection(localNormal).normalized;
        public Camera ViewerCameraOverride { get; set; }

        private void Awake()
        {
            mirrorRenderer = GetComponent<Renderer>();
            propertyBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (mirrorRenderer == null) mirrorRenderer = GetComponent<Renderer>();
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            propertyBlockInitialized = false;
            ApplyPropertyBlock(false);
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            isRenderingThisFrame = false;
            ApplyPropertyBlock(false);
            ReleaseResources();
        }

        private void OnDestroy()
        {
            ReleaseResources();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            Camera viewer = ViewerCameraOverride;
            if (viewer == null)
            {
                if (cachedMainCamera == null || !cachedMainCamera.isActiveAndEnabled)
                    cachedMainCamera = Camera.main;
                viewer = cachedMainCamera;
            }
            UpdateForCamera(viewer);
        }

        /// <summary>
        /// Updates and enables/disables the planar reflection camera for the specified viewer camera.
        /// Can also be invoked explicitly in PlayMode tests or custom capture tools.
        /// </summary>
        public bool UpdateForCamera(Camera viewerCamera)
        {
            if (viewerCamera == null || mirrorRenderer == null || !mirrorRenderer.enabled)
            {
                SetCameraActive(false);
                return false;
            }

            Vector3 planePos = transform.position;
            Vector3 normal = PlaneNormal;
            Vector3 viewerPos = viewerCamera.transform.position;
            Vector3 delta = viewerPos - planePos;

            // Check distance & ensure viewer is in front of the mirror face (sqrMagnitude avoids sqrt)
            float signedDistance = Vector3.Dot(delta, normal);
            if (signedDistance <= 0.01f || delta.sqrMagnitude > maxRenderDistance * maxRenderDistance)
            {
                SetCameraActive(false);
                return false;
            }

            // Frustum visibility check before allocating or updating reflection resources
            GeometryUtility.CalculateFrustumPlanes(viewerCamera, frustumPlanes);
            if (!GeometryUtility.TestPlanesAABB(frustumPlanes, mirrorRenderer.bounds))
            {
                SetCameraActive(false);
                return false;
            }

            EnsureResources();
            if (reflectionCamera == null) return false;

            SyncTextureAspect(viewerCamera);

            // Exact mirror surface plane for reflection matrix (no offset so surface points map identically)
            float d = -Vector3.Dot(normal, planePos);
            Vector4 reflectionPlane = new Vector4(normal.x, normal.y, normal.z, d);
            Matrix4x4 reflectionMatrix = CalculateReflectionMatrix(reflectionPlane);

            reflectionCamera.CopyFrom(viewerCamera);
            reflectionCamera.farClipPlane = Mathf.Min(viewerCamera.farClipPlane, reflectionFarClip);
            reflectionCamera.targetTexture = reflectionTexture;
            reflectionCamera.depth = viewerCamera.depth - 10f;
            reflectionCamera.cullingMask = BuildEffectiveLayerMask();
            reflectionCamera.allowHDR = false;
            reflectionCamera.allowMSAA = false;

            // Position, orientation, and view matrix across exact mirror plane
            Vector3 reflectedPos = reflectionMatrix.MultiplyPoint(viewerPos);
            Vector3 reflectedFwd = reflectionMatrix.MultiplyVector(viewerCamera.transform.forward);
            Vector3 reflectedUp = reflectionMatrix.MultiplyVector(viewerCamera.transform.up);
            reflectionCamera.transform.SetPositionAndRotation(reflectedPos, Quaternion.LookRotation(reflectedFwd, reflectedUp));
            reflectionCamera.worldToCameraMatrix = viewerCamera.worldToCameraMatrix * reflectionMatrix;

            // Oblique near-clip plane prevents geometry behind the mirror wall from poking through
            Vector4 clipPlane = CameraSpacePlane(reflectionCamera, planePos, normal, 1f, clipPlaneOffset);
            reflectionCamera.projectionMatrix = viewerCamera.CalculateObliqueMatrix(clipPlane);

            SetCameraActive(true);
            return true;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflectionCamera)
                GL.invertCulling = true;
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == reflectionCamera)
                GL.invertCulling = false;
        }

        private void SetCameraActive(bool active)
        {
            isRenderingThisFrame = active;
            if (reflectionCamera != null && reflectionCamera.enabled != active)
                reflectionCamera.enabled = active;
            bool hasRef = active && reflectionTexture != null;
            if (!propertyBlockInitialized || appliedHasReflection != hasRef)
                ApplyPropertyBlock(active);
        }

        private void ApplyPropertyBlock(bool hasReflection)
        {
            if (mirrorRenderer == null || propertyBlock == null) return;
            bool effective = hasReflection && reflectionTexture != null;
            mirrorRenderer.GetPropertyBlock(propertyBlock);
            if (reflectionTexture != null) propertyBlock.SetTexture(ReflectionTexId, reflectionTexture);
            propertyBlock.SetFloat(HasReflectionId, effective ? 1f : 0f);
            mirrorRenderer.SetPropertyBlock(propertyBlock);
            appliedHasReflection = effective;
            propertyBlockInitialized = true;
        }

        private int BuildEffectiveLayerMask()
        {
            int mask = reflectionMask.value;
            if (excludeHoldLayer)
            {
                int hold = LayerMask.NameToLayer("Hold");
                if (hold >= 0) mask &= ~(1 << hold);
            }
            if (excludeUiLayer)
            {
                int ui = LayerMask.NameToLayer("UI");
                if (ui >= 0) mask &= ~(1 << ui);
            }
            return mask;
        }

        private void EnsureResources()
        {
            if (reflectionCamera == null)
            {
                var camGo = new GameObject($"PlanarMirrorCam_{name}")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                reflectionCamera = camGo.AddComponent<Camera>();
                reflectionCamera.enabled = false;
                reflectionCamera.cullingMask = BuildEffectiveLayerMask();
                reflectionCamera.depth = -10f;

                var urpData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
                urpData.renderPostProcessing = false;
                urpData.renderShadows = false;
            }

            if (reflectionTexture == null)
            {
                AllocateTexture(textureResolution, textureResolution);
            }
        }

        private void SyncTextureAspect(Camera viewerCamera)
        {
            float aspect = Mathf.Clamp(viewerCamera.aspect, 0.5f, 3f);
            int targetW = Mathf.Clamp(Mathf.RoundToInt(textureResolution * aspect), 128, 1280);
            int targetH = Mathf.Clamp(textureResolution, 128, 1024);
            if (reflectionTexture == null || Mathf.Abs(targetW - lastWidth) > 16 || Mathf.Abs(targetH - lastHeight) > 16)
            {
                AllocateTexture(targetW, targetH);
            }
        }

        private void AllocateTexture(int width, int height)
        {
            if (reflectionTexture != null)
            {
                if (reflectionCamera != null) reflectionCamera.targetTexture = null;
                reflectionTexture.Release();
                DestroyObjectSafe(reflectionTexture);
            }

            lastWidth = width;
            lastHeight = height;
            reflectionTexture = new RenderTexture(width, height, 16, RenderTextureFormat.Default)
            {
                name = $"PlanarMirrorRT_{name}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            reflectionTexture.Create();
            if (reflectionCamera != null) reflectionCamera.targetTexture = reflectionTexture;
            propertyBlockInitialized = false;
        }

        private void ReleaseResources()
        {
            if (reflectionCamera != null)
            {
                reflectionCamera.targetTexture = null;
                DestroyObjectSafe(reflectionCamera.gameObject);
                reflectionCamera = null;
            }

            if (reflectionTexture != null)
            {
                reflectionTexture.Release();
                DestroyObjectSafe(reflectionTexture);
                reflectionTexture = null;
            }
        }

        private static void DestroyObjectSafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign, float offset)
        {
            Vector3 offsetPos = pos + normal * offset;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cpos = m.MultiplyPoint(offsetPos);
            Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }

        private static Matrix4x4 CalculateReflectionMatrix(Vector4 plane)
        {
            Matrix4x4 mat = Matrix4x4.identity;
            mat.m00 = 1f - 2f * plane.x * plane.x;
            mat.m01 = -2f * plane.x * plane.y;
            mat.m02 = -2f * plane.x * plane.z;
            mat.m03 = -2f * plane.w * plane.x;

            mat.m10 = -2f * plane.y * plane.x;
            mat.m11 = 1f - 2f * plane.y * plane.y;
            mat.m12 = -2f * plane.y * plane.z;
            mat.m13 = -2f * plane.w * plane.y;

            mat.m20 = -2f * plane.z * plane.x;
            mat.m21 = -2f * plane.z * plane.y;
            mat.m22 = 1f - 2f * plane.z * plane.z;
            mat.m23 = -2f * plane.w * plane.z;

            mat.m30 = 0f;
            mat.m31 = 0f;
            mat.m32 = 0f;
            mat.m33 = 1f;
            return mat;
        }
    }
}
