using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace Infrastructure.Unity.Interaction
{
    /// <summary>Authored camera and UI presentation for a focused world interface.</summary>
    public sealed class WorldFocusView : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera focusCamera;
        [SerializeField] private int focusPriority = 200;
        [SerializeField] private CanvasGroup interfaceGroup;
        [SerializeField] private Button backButton;
        [SerializeField] private GameObject focusedControls;
        [SerializeField] private GameObject[] hiddenWhileFocused = Array.Empty<GameObject>();
        [SerializeField] private Camera[] renderCameras = Array.Empty<Camera>();
        private PrioritySettings previousPriority;
        private bool previousCameraEnabled;
        private bool[] previousObjectStates;
        private int[] previousMasks;
        public bool IsFocused { get; private set; }
        public bool IsConfigured => focusCamera != null && interfaceGroup != null;
        public event Action CloseRequested;
        public event Action<bool> FocusChanged;

        private void OnEnable()
        {
            if (backButton != null) backButton.onClick.AddListener(RequestClose);
            SetInterfaceInput(false);
        }

        public void SetFocused(bool focused)
        {
            if (IsFocused == focused || focused && !IsConfigured) return;
            IsFocused = focused;
            if (focused)
            {
                previousPriority = focusCamera.Priority;
                previousCameraEnabled = focusCamera.enabled;
                focusCamera.Priority = focusPriority;
                focusCamera.enabled = true;
                previousObjectStates = new bool[hiddenWhileFocused.Length];
                for (int i = 0; i < hiddenWhileFocused.Length; i++)
                {
                    var target = hiddenWhileFocused[i];
                    if (target == null) continue;
                    previousObjectStates[i] = target.activeSelf;
                    target.SetActive(false);
                }
                previousMasks = new int[renderCameras.Length];
                int heldLayer = LayerMask.NameToLayer("Hold");
                for (int i = 0; i < renderCameras.Length; i++)
                {
                    var camera = renderCameras[i];
                    if (camera == null) continue;
                    previousMasks[i] = camera.cullingMask;
                    if (heldLayer >= 0) camera.cullingMask &= ~(1 << heldLayer);
                }
            }
            else
            {
                if (focusCamera != null)
                {
                    focusCamera.Priority = previousPriority;
                    focusCamera.enabled = previousCameraEnabled;
                }
                for (int i = 0; i < hiddenWhileFocused.Length; i++)
                    if (hiddenWhileFocused[i] != null) hiddenWhileFocused[i].SetActive(previousObjectStates[i]);
                for (int i = 0; i < renderCameras.Length; i++)
                    if (renderCameras[i] != null) renderCameras[i].cullingMask = previousMasks[i];
            }
            SetInterfaceInput(focused);
            FocusChanged?.Invoke(focused);
        }

        private void SetInterfaceInput(bool focused)
        {
            if (interfaceGroup != null)
            {
                interfaceGroup.interactable = focused;
                interfaceGroup.blocksRaycasts = focused;
            }
            if (focusedControls != null) focusedControls.SetActive(focused);
        }

        public void RequestClose() => CloseRequested?.Invoke();
        private void OnDisable()
        {
            if (backButton != null) backButton.onClick.RemoveListener(RequestClose);
            RequestClose();
            SetFocused(false);
            SetInterfaceInput(false);
        }
    }
}
