using GamePresentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Infrastructure.Unity.Dialogue
{
    public sealed class DialogueChoiceButton : Button
    {
        [SerializeField] private RectTransform face;
        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text detail;
        [SerializeField] private TMP_Text keyLabel;
        [SerializeField] private GameObject keycap;

        private SelectionState state;
        private float shortcutPressUntil;

        public void Bind(string title, string description, string shortcut)
        {
            label.text = title;
            detail.text = description;
            detail.gameObject.SetActive(!string.IsNullOrEmpty(description));
            keyLabel.text = shortcut;
            keycap.SetActive(!string.IsNullOrEmpty(shortcut));
        }

        public void PressFromShortcut()
        {
            if (!IsActive() || !IsInteractable())
                return;

            shortcutPressUntil = Time.unscaledTime + 0.10f;
            UpdateFace(1f);
            onClick.Invoke();
        }

        protected override void DoStateTransition(SelectionState nextState, bool instant)
        {
            base.DoStateTransition(nextState, instant);
            state = nextState;
            if (instant)
                UpdateFace(1f);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            shortcutPressUntil = 0f;
            state = SelectionState.Normal;
            UpdateFace(1f);
        }

        private void Update() => UpdateFace(1f - Mathf.Exp(-28f * Time.unscaledDeltaTime));

        private void UpdateFace(float blend)
        {
            bool pressed = state != SelectionState.Disabled &&
                (state == SelectionState.Pressed || Time.unscaledTime < shortcutPressUntil);
            bool raised = state == SelectionState.Highlighted || state == SelectionState.Selected;
            ToonButtonMotion.ApplyPose(face, pressed, raised, blend);
        }
    }
}
