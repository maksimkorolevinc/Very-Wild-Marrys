using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GamePresentation
{
    [RequireComponent(typeof(Button))]
    public sealed class ToonButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        [SerializeField] private RectTransform face;
        [SerializeField, Min(0f)] private float travel = 1f;

        private Button button;
        private bool hovered, pointerDown, selected;
        private float submitUntil;

        private void Awake() => button = GetComponent<Button>();

        private void Update()
        {
            bool enabled = button.IsInteractable();
            ApplyPose(face, enabled && (pointerDown || Time.unscaledTime < submitUntil),
                enabled && (hovered || selected), 1f - Mathf.Exp(-28f * Time.unscaledDeltaTime), travel);
        }

        public void OnPointerEnter(PointerEventData _) => hovered = true;
        public void OnPointerExit(PointerEventData _) => hovered = false;
        public void OnPointerDown(PointerEventData data) => pointerDown = data.button == PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
                pointerDown = false;
        }
        public void OnSelect(BaseEventData _) => selected = true;
        public void OnDeselect(BaseEventData _) => selected = false;
        public void OnSubmit(BaseEventData _) => submitUntil = Time.unscaledTime + 0.10f;

        private void OnDisable()
        {
            hovered = pointerDown = selected = false;
            submitUntil = 0f;
            ApplyPose(face, false, false, 1f, travel);
        }

        internal static void ApplyPose(RectTransform face, bool pressed, bool raised, float blend, float travel = 1f)
        {
            if (face == null)
                return;

            float offset = pressed ? -3.5f : raised ? 2f : 0f;
            Vector3 scale = pressed ? new Vector3(0.985f, 0.94f, 1f)
                : raised ? new Vector3(1.01f, 1.025f, 1f) : Vector3.one;
            face.anchoredPosition = Vector2.Lerp(face.anchoredPosition, new Vector2(0f, offset * travel), blend);
            face.localScale = Vector3.Lerp(face.localScale, scale, blend);
        }
    }
}
