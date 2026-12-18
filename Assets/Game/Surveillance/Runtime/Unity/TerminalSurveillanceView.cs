using System;
using System.Collections.Generic;
using Infrastructure.Unity.Interaction;
using Localization;
using Surveillance;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using VContainer;

namespace Infrastructure.Unity.Surveillance
{
    /// <summary>
    /// Owns the Orders / Cameras tab switching and live CCTV VHS feed on OrderComputerScreen.
    /// Renders only while the computer is focused and the Cameras tab is active.
    /// </summary>
    public sealed class TerminalSurveillanceView : MonoBehaviour
    {
        public enum Tab { Orders = 0, Cameras = 1 }

        [Header("Focus & Tab Roots")]
        [SerializeField] private WorldFocusView focusView;
        [SerializeField] private GameObject[] ordersTabObjects = Array.Empty<GameObject>();
        [SerializeField] private CanvasGroup returnButtonGroup;
        [SerializeField] private GameObject camerasTabRoot;

        [Header("Tab Buttons")]
        [SerializeField] private Button ordersTabButton;
        [SerializeField] private Image ordersTabFill;
        [SerializeField] private Button camerasTabButton;
        [SerializeField] private Image camerasTabFill;
        [SerializeField] private Color activeTabColor = new(0.725f, 0.937f, 0.765f, 1f);
        [SerializeField] private Color inactiveTabColor = new(1f, 0.969f, 0.910f, 1f);

        [Header("CCTV Feed Display")]
        [SerializeField] private RawImage feedImage;
        [SerializeField] private Material cctvMaterialTemplate;
        [SerializeField] private TMP_Text cameraCodeText;
        [SerializeField] private TMP_Text cameraZoneText;
        [SerializeField] private TMP_Text timestampText;
        [SerializeField] private Graphic recDotGraphic;
        [SerializeField] private Button[] cameraButtons = Array.Empty<Button>();
        [SerializeField] private Image[] cameraButtonFills = Array.Empty<Image>();
        [SerializeField] private TMP_Text[] cameraButtonLabels = Array.Empty<TMP_Text>();
        [SerializeField] private Color activeCameraColor = new(0.725f, 0.937f, 0.765f, 1f);
        [SerializeField] private Color inactiveCameraColor = new(0.878f, 0.757f, 0.980f, 1f);

        [Header("Feed Settings")]
        [SerializeField, Range(256, 1280)] private int feedWidth = 640;
        [SerializeField, Range(144, 720)] private int feedHeight = 360;
        [SerializeField, Range(5f, 60f)] private float targetFps = 24f;
        [SerializeField, Range(0f, 0.5f)] private float switchStaticDuration = 0.22f;

        private static readonly int StaticBurstId = Shader.PropertyToID("_StaticBurst");
        private static readonly int EffectTimeId = Shader.PropertyToID("_EffectTime");

        private readonly List<CameraController> cameras = new();
        private SurveillanceRegistry registry;
        private Camera feedCamera;
        private RenderTexture feedTexture;
        private Material runtimeMaterial;
        private Tab activeTab = Tab.Orders;
        private int selectedCameraIndex;
        private float effectTime;
        private float staticBurstRemaining;
        private float nextRenderTime;
        private float recBlinkTimer;
        private int lastDisplayedSecond = -1;
        private bool listenersBound;

        public Tab ActiveTab => activeTab;
        public int SelectedCameraIndex => selectedCameraIndex;
        public int CameraCount => cameras.Count;
        public bool IsFeedRendering => feedCamera != null && feedCamera.enabled;
        public RenderTexture FeedTexture => feedTexture;

        [Inject]
        public void Construct(SurveillanceRegistry surveillanceRegistry)
        {
            registry = surveillanceRegistry;
            RebuildCameraList();
            if (isActiveAndEnabled)
            {
                RefreshCameraButtons();
                RefreshFeedTarget();
            }
        }

        private void OnEnable()
        {
            RebuildCameraList();
            BindListeners();
            GameLocale.Changed += RefreshLocalizedTexts;
            if (focusView != null) focusView.FocusChanged += OnFocusChanged;
            SetTab(Tab.Orders, triggerStatic: false);
            RefreshCameraButtons();
            RefreshLocalizedTexts();
        }

        private void OnDisable()
        {
            GameLocale.Changed -= RefreshLocalizedTexts;
            if (focusView != null) focusView.FocusChanged -= OnFocusChanged;
            UnbindListeners();
            SetTab(Tab.Orders, triggerStatic: false);
            ReleaseFeedResources();
        }

        private void OnDestroy()
        {
            ReleaseFeedResources();
        }

        public void SelectOrdersTab() => SetTab(Tab.Orders, triggerStatic: false);

        public void SelectCamerasTab() => SetTab(Tab.Cameras, triggerStatic: true);

        public void SelectCamera(int index)
        {
            if (cameras.Count == 0) return;
            int clamped = Mathf.Clamp(index, 0, cameras.Count - 1);
            bool changed = clamped != selectedCameraIndex;
            selectedCameraIndex = clamped;
            if (changed || activeTab == Tab.Cameras)
            {
                staticBurstRemaining = switchStaticDuration;
                nextRenderTime = 0f;
            }
            RefreshCameraButtons();
            RefreshFeedTarget();
            RefreshLocalizedTexts();
            RenderFeedImmediateIfActive();
        }

        private void SetTab(Tab tab, bool triggerStatic)
        {
            activeTab = tab;
            bool showCameras = tab == Tab.Cameras;

            for (int i = 0; i < ordersTabObjects.Length; i++)
            {
                if (ordersTabObjects[i] != null) ordersTabObjects[i].SetActive(!showCameras);
            }

            if (returnButtonGroup != null)
            {
                returnButtonGroup.alpha = showCameras ? 0f : 1f;
                returnButtonGroup.interactable = !showCameras;
                returnButtonGroup.blocksRaycasts = !showCameras;
            }

            if (camerasTabRoot != null) camerasTabRoot.SetActive(showCameras);

            if (ordersTabFill != null) ordersTabFill.color = showCameras ? inactiveTabColor : activeTabColor;
            if (camerasTabFill != null) camerasTabFill.color = showCameras ? activeTabColor : inactiveTabColor;

            if (showCameras)
            {
                EnsureFeedResources();
                if (triggerStatic) staticBurstRemaining = switchStaticDuration;
                nextRenderTime = 0f;
                lastDisplayedSecond = -1;
                RefreshCameraButtons();
                RefreshFeedTarget();
                RefreshLocalizedTexts();
                UpdateTimestamp();
                UpdateFeedCameraActiveState();
                RenderFeedImmediateIfActive();
            }
            else
            {
                UpdateFeedCameraActiveState();
            }
        }

        private void Update()
        {
            if (activeTab != Tab.Cameras) return;

            bool focused = focusView == null || focusView.IsFocused;
            if (!focused)
            {
                UpdateFeedCameraActiveState();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            effectTime += dt;

            if (staticBurstRemaining > 0f)
                staticBurstRemaining = Mathf.Max(0f, staticBurstRemaining - dt);

            if (runtimeMaterial != null)
            {
                runtimeMaterial.SetFloat(EffectTimeId, effectTime);
                float burst = switchStaticDuration > 0.001f ? Mathf.Clamp01(staticBurstRemaining / switchStaticDuration) : 0f;
                runtimeMaterial.SetFloat(StaticBurstId, burst);
            }

            recBlinkTimer += dt;
            if (recDotGraphic != null)
            {
                bool lit = Mathf.FloorToInt(recBlinkTimer * 2f) % 2 == 0;
                Color c = recDotGraphic.color;
                c.a = lit ? 1f : 0.22f;
                recDotGraphic.color = c;
            }

            UpdateTimestamp();

            if (feedCamera != null && cameras.Count > 0)
            {
                RefreshFeedTarget();
                float interval = 1f / Mathf.Max(5f, targetFps);
                if (Time.unscaledTime >= nextRenderTime)
                {
                    nextRenderTime = Time.unscaledTime + interval;
                    feedCamera.Render();
                }
            }
        }

        private void OnFocusChanged(bool focused)
        {
            if (!focused && activeTab != Tab.Orders)
            {
                SetTab(Tab.Orders, triggerStatic: false);
            }
            else
            {
                UpdateFeedCameraActiveState();
                if (focused && activeTab == Tab.Cameras) RenderFeedImmediateIfActive();
            }
        }

        private void RebuildCameraList()
        {
            cameras.Clear();
            if (registry != null && registry.Cameras != null)
            {
                for (int i = 0; i < registry.Cameras.Count; i++)
                {
                    if (registry.Cameras[i] is CameraController controller && controller != null)
                        cameras.Add(controller);
                }
            }

            if (cameras.Count == 0)
            {
                var found = FindObjectsByType<CameraController>(FindObjectsInactive.Exclude);
                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i] != null) cameras.Add(found[i]);
                }
            }

            cameras.Sort((a, b) =>
            {
                int cmp = a.SortOrder.CompareTo(b.SortOrder);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.name, b.name);
            });

            if (cameras.Count > 0)
                selectedCameraIndex = Mathf.Clamp(selectedCameraIndex, 0, cameras.Count - 1);
            else
                selectedCameraIndex = 0;
        }

        private void EnsureFeedResources()
        {
            if (feedTexture == null)
            {
                feedTexture = new RenderTexture(feedWidth, feedHeight, 16, RenderTextureFormat.ARGB32)
                {
                    name = "SurveillanceCCTV_RT",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false,
                    hideFlags = HideFlags.HideAndDontSave
                };
                feedTexture.Create();
            }

            if (feedCamera == null)
            {
                var camGo = new GameObject("SurveillanceCCTV_FeedCamera")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                feedCamera = camGo.AddComponent<Camera>();
                feedCamera.enabled = false; // Rendered on demand at targetFps to save GPU!
                feedCamera.targetTexture = feedTexture;
                feedCamera.nearClipPlane = 0.08f;
                feedCamera.farClipPlane = 95f;
                feedCamera.allowHDR = false;
                feedCamera.allowMSAA = false;
                feedCamera.depth = -20f;

                int mask = ~0;
                int holdLayer = LayerMask.NameToLayer("Hold");
                if (holdLayer >= 0) mask &= ~(1 << holdLayer);
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0) mask &= ~(1 << uiLayer);
                feedCamera.cullingMask = mask;

                var urpData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
                urpData.renderPostProcessing = false;
                urpData.renderShadows = true;
            }

            if (runtimeMaterial == null && cctvMaterialTemplate != null)
            {
                runtimeMaterial = new Material(cctvMaterialTemplate)
                {
                    name = "SurveillanceCCTV_RuntimeMat",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            if (feedImage != null)
            {
                feedImage.texture = feedTexture;
                if (runtimeMaterial != null) feedImage.material = runtimeMaterial;
            }
        }

        private void ReleaseFeedResources()
        {
            if (feedImage != null)
            {
                feedImage.texture = null;
                if (cctvMaterialTemplate != null) feedImage.material = cctvMaterialTemplate;
            }

            if (feedCamera != null)
            {
                feedCamera.targetTexture = null;
                DestroyObjectSafe(feedCamera.gameObject);
                feedCamera = null;
            }

            if (feedTexture != null)
            {
                feedTexture.Release();
                DestroyObjectSafe(feedTexture);
                feedTexture = null;
            }

            if (runtimeMaterial != null)
            {
                DestroyObjectSafe(runtimeMaterial);
                runtimeMaterial = null;
            }
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void UpdateFeedCameraActiveState()
        {
            // Keep feedCamera.enabled false so Unity never auto-renders it every frame;
            // we invoke feedCamera.Render() explicitly only while active & focused.
            if (feedCamera != null) feedCamera.enabled = false;
        }

        private void RenderFeedImmediateIfActive()
        {
            bool focused = focusView == null || focusView.IsFocused;
            if (activeTab != Tab.Cameras || !focused || feedCamera == null || cameras.Count == 0) return;
            RefreshFeedTarget();
            feedCamera.Render();
        }

        private void RefreshFeedTarget()
        {
            if (feedCamera == null || cameras.Count == 0) return;
            var current = cameras[Mathf.Clamp(selectedCameraIndex, 0, cameras.Count - 1)];
            if (current == null) return;
            current.GetFeedPose(out Vector3 pos, out Quaternion rot);
            feedCamera.transform.SetPositionAndRotation(pos, rot);
            feedCamera.fieldOfView = current.FeedFieldOfView;
        }

        private void RefreshCameraButtons()
        {
            for (int i = 0; i < cameraButtons.Length; i++)
            {
                bool hasCamera = i < cameras.Count;
                if (cameraButtons[i] != null)
                {
                    cameraButtons[i].gameObject.SetActive(hasCamera);
                    cameraButtons[i].interactable = hasCamera;
                }
                if (i < cameraButtonFills.Length && cameraButtonFills[i] != null)
                    cameraButtonFills[i].color = i == selectedCameraIndex ? activeCameraColor : inactiveCameraColor;
                if (i < cameraButtonLabels.Length && cameraButtonLabels[i] != null)
                    cameraButtonLabels[i].text = $"CAM {i + 1:D2}";
            }
        }

        private void RefreshLocalizedTexts()
        {
            if (cameras.Count == 0)
            {
                if (cameraCodeText != null) cameraCodeText.text = "NO SIGNAL";
                if (cameraZoneText != null) cameraZoneText.text = GameLocale.Text("НЕТ СИГНАЛА", "NO SIGNAL");
                return;
            }

            int idx = Mathf.Clamp(selectedCameraIndex, 0, cameras.Count - 1);
            if (cameraCodeText != null) cameraCodeText.text = $"CAM {idx + 1:D2}";
            if (cameraZoneText != null) cameraZoneText.text = cameras[idx].FeedLabel.ToUpperInvariant();
        }

        private void UpdateTimestamp()
        {
            if (timestampText == null) return;
            var now = DateTime.Now;
            if (now.Second == lastDisplayedSecond) return;
            lastDisplayedSecond = now.Second;
            timestampText.text = now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private void BindListeners()
        {
            if (listenersBound) return;
            if (ordersTabButton != null) ordersTabButton.onClick.AddListener(SelectOrdersTab);
            if (camerasTabButton != null) camerasTabButton.onClick.AddListener(SelectCamerasTab);
            for (int i = 0; i < cameraButtons.Length; i++)
            {
                int captured = i;
                if (cameraButtons[i] != null)
                    cameraButtons[i].onClick.AddListener(() => SelectCamera(captured));
            }
            listenersBound = true;
        }

        private void UnbindListeners()
        {
            if (!listenersBound) return;
            if (ordersTabButton != null) ordersTabButton.onClick.RemoveListener(SelectOrdersTab);
            if (camerasTabButton != null) camerasTabButton.onClick.RemoveListener(SelectCamerasTab);
            for (int i = 0; i < cameraButtons.Length; i++)
            {
                if (cameraButtons[i] != null) cameraButtons[i].onClick.RemoveAllListeners();
            }
            listenersBound = false;
        }
    }
}
