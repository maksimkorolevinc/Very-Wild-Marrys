using Infrastructure.Unity.Input;
using Unity.Cinemachine;
using UnityEngine;
namespace Infrastructure.Unity.Interaction
{
    /// <summary>Owns framing and subtle cursor motion of one world-interface camera.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WorldInterfaceCameraView : MonoBehaviour
    {
        [SerializeField] private RectTransform screen;
        [SerializeField] private CinemachineCamera cameraView;
        [SerializeField] private Camera renderCamera;
        [SerializeField] private WorldFocusView focus;
        [SerializeField] private PlayerInputRouter input;
        [SerializeField, Min(1f)] private float framingMargin = 1.16f;
        [SerializeField] private Vector2 cursorDegrees = new(1.4f, 1f);
        [SerializeField, Min(0.1f)] private float response = 6f;
        private readonly Vector3[] corners = new Vector3[4];
        private Vector2 cursorOffset;

        private void LateUpdate()
        {
            if (screen == null || cameraView == null) return;
            screen.GetWorldCorners(corners);
            float width = Vector3.Distance(corners[1], corners[2]), height = Vector3.Distance(corners[0], corners[1]);
            float aspect = renderCamera != null ? renderCamera.aspect : 16f / 9f;
            float distance = Mathf.Max(height, width / Mathf.Max(0.1f, aspect)) * framingMargin /
                (2f * Mathf.Tan(cameraView.Lens.FieldOfView * Mathf.Deg2Rad * 0.5f));
            var target = Vector2.zero;
            if (Application.isPlaying && focus != null && focus.IsFocused && input != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 point = input.PointerPosition;
                target = new(Mathf.Clamp(point.x / Screen.width * 2f - 1f, -1f, 1f) * cursorDegrees.x,
                    -Mathf.Clamp(point.y / Screen.height * 2f - 1f, -1f, 1f) * cursorDegrees.y);
            }
            cursorOffset = Application.isPlaying ? Vector2.Lerp(cursorOffset, target, 1f - Mathf.Exp(-response * Time.unscaledDeltaTime)) : Vector2.zero;
            cameraView.transform.SetPositionAndRotation((corners[0] + corners[2]) * 0.5f - screen.forward * distance,
                Quaternion.LookRotation(screen.forward, screen.up) * Quaternion.Euler(cursorOffset.y, cursorOffset.x, 0f));
        }
    }
}
