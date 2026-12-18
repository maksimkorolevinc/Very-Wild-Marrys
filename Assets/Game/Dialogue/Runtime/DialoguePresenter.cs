using System;
using System.Collections.Generic;
using Localization;
using TMPro;
using UnityEngine;

namespace DialogueSystem
{
    /// <summary>Displays dialogue lines and reveals their characters on the authored card.</summary>
    public sealed class DialoguePresenter : MonoBehaviour, IDialoguePlayback
    {
        [SerializeField] private CanvasGroup root;
        [SerializeField] private TextMeshProUGUI speakerText;
        [SerializeField] private TextMeshProUGUI bodyText;
        [SerializeField] private DialoguePanelMotion motion;

        private DialogueDefinition dialogue;
        private int lineIndex;
        private int characterCount;
        private float typeTimer;
        private bool paused;

        public bool IsBusy => dialogue != null;
        public bool IsTyping => bodyText != null && bodyText.maxVisibleCharacters < characterCount;
        public IReadOnlyList<IDialogueAction> Actions { get; private set; } = Array.Empty<IDialogueAction>();
        public bool HasActions => Actions.Count > 0;
        public event Action ActionsChanged;
        public event Action Ended;

        private void Awake() => SetVisible(false, immediate: true);

        private void OnEnable() => GameLocale.Changed += RefreshLanguage;
        private void OnDisable() => GameLocale.Changed -= RefreshLanguage;

        public void Play(DialogueDefinition definition, IReadOnlyList<IDialogueAction> actions = null)
        {
            if (definition == null || definition.Lines.Count == 0)
                return;

            dialogue = definition;
            lineIndex = 0;
            Actions = actions ?? Array.Empty<IDialogueAction>();

            SetVisible(true);
            ShowCurrentLine();
            ActionsChanged?.Invoke();
        }

        public void Advance()
        {
            if (!IsBusy || paused)
                return;

            if (IsTyping)
            {
                bodyText.maxVisibleCharacters = characterCount;
                return;
            }

            lineIndex++;
            if (lineIndex < dialogue.Lines.Count)
                ShowCurrentLine();
            else
                EndDialogue(immediate: false);
        }

        public void Cancel() => EndDialogue(immediate: false);
        public void CancelImmediately() => EndDialogue(immediate: true);

        public void SetPaused(bool value)
        {
            paused = value;
            if (motion != null)
                motion.Paused = value;
        }

        private void Update()
        {
            if (!IsBusy || paused || !IsTyping)
                return;

            typeTimer += Time.unscaledDeltaTime;
            float speed = Mathf.Max(1f, dialogue.Lines[lineIndex].CharactersPerSecond);
            int visibleCharacters = Mathf.Min(characterCount, Mathf.FloorToInt(typeTimer * speed));
            if (bodyText.maxVisibleCharacters != visibleCharacters)
                bodyText.maxVisibleCharacters = visibleCharacters;
        }

        private void ShowCurrentLine() => SetLineText(0f);

        private void RefreshLanguage()
        {
            if (!IsBusy) return;
            float revealed = IsTyping ? (float)bodyText.maxVisibleCharacters / characterCount : 1f;
            SetLineText(revealed);
        }

        private void SetLineText(float revealed)
        {
            DialogueLine line = dialogue.Lines[lineIndex];
            if (speakerText != null)
                speakerText.text = line.Speaker;

            if (bodyText == null)
                return;

            // Lay out the whole translation before masking unrevealed characters.
            bodyText.text = line.Text;
            bodyText.maxVisibleCharacters = int.MaxValue;
            bodyText.ForceMeshUpdate(ignoreActiveState: true);
            characterCount = bodyText.textInfo.characterCount;
            int visible = Mathf.RoundToInt(revealed * characterCount);
            bodyText.maxVisibleCharacters = visible;
            typeTimer = visible / Mathf.Max(1f, line.CharactersPerSecond);
        }

        private void EndDialogue(bool immediate)
        {
            bool wasPlaying = IsBusy;
            dialogue = null;
            characterCount = 0;
            Actions = Array.Empty<IDialogueAction>();
            SetVisible(false, immediate);

            if (!wasPlaying)
                return;

            ActionsChanged?.Invoke();
            Ended?.Invoke();
        }

        private void SetVisible(bool visible, bool immediate = false)
        {
            if (root == null)
                return;

            root.interactable = visible;
            root.blocksRaycasts = visible;
            if (motion != null)
                motion.SetVisible(visible, immediate);
            else
                root.alpha = visible ? 1f : 0f;
        }
    }
}
