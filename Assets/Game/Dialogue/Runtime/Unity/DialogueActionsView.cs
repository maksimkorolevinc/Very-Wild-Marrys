using System.Collections.Generic;
using System.Linq;
using DialogueSystem;
using GameFlow;
using Infrastructure.Unity.Input;
using Localization;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Infrastructure.Unity.Dialogue
{
    /// <summary>Displays dialogue actions and owns the controls while the player chooses.</summary>
    public sealed class DialogueActionsView : MonoBehaviour, IGameSessionFeature
    {
        [SerializeField] private DialoguePresenter presenter;
        [SerializeField] private CanvasGroup root;
        [SerializeField] private Transform choices;
        [SerializeField] private DialogueChoiceButton actionTemplate;
        [SerializeField] private DialogueChoiceButton continueButton;
        [SerializeField] private CanvasGroup plainFooter;
        [SerializeField] private Button plainContinueButton;
        [SerializeField] private Button skipIntroButton;

        private readonly List<(DialogueChoiceButton Button, IDialogueAction Action)> buttons = new();
        private DialogueChoiceButton dismissButton;
        private IDialogueAction continueAction;
        private PlayerInputRouter input;
        private IPlayerMovementControl movement;
        private CursorController cursor;
        private bool running, paused, ownsControls;
        private bool CanChoose => running && !paused && ownsControls && presenter != null && presenter.HasActions;
        private bool CanNavigateIntro => !running && !paused && isActiveAndEnabled &&
            presenter != null && presenter.IsBusy && !presenter.HasActions;

        [Inject]
        public void Construct(PlayerInputRouter input, IPlayerMovementControl movement, CursorController cursor)
        {
            this.input = input;
            this.movement = movement;
            this.cursor = cursor;
            Refresh();
        }

        private void OnEnable()
        {
            if (presenter != null)
                presenter.ActionsChanged += Refresh;

            continueButton?.onClick.AddListener(Advance);
            plainContinueButton?.onClick.AddListener(AdvanceIntro);
            skipIntroButton?.onClick.AddListener(SkipIntro);
            GameLocale.Changed += RefreshCaptions;
            Refresh();
        }

        private void OnDisable()
        {
            if (presenter != null)
                presenter.ActionsChanged -= Refresh;

            continueButton?.onClick.RemoveListener(Advance);
            plainContinueButton?.onClick.RemoveListener(AdvanceIntro);
            skipIntroButton?.onClick.RemoveListener(SkipIntro);
            GameLocale.Changed -= RefreshCaptions;
            try
            {
                if (ownsControls)
                    presenter?.CancelImmediately();
            }
            finally
            {
                ClearButtons();
                SetChoicesVisible(false);
                SetPlainFooterVisible(false);
            }
        }

        private void Refresh()
        {
            ClearButtons();
            continueAction = null;
            bool playingDialogue = isActiveAndEnabled && presenter != null && presenter.IsBusy;
            bool showChoices = playingDialogue && running && presenter.HasActions;
            if (showChoices && actionTemplate != null && choices != null)
            {
                foreach (var action in presenter.Actions)
                {
                    if (action == null)
                        continue;

                    if (action.Shortcut == DialogueActionShortcut.Continue && continueAction == null && continueButton != null)
                    {
                        continueAction = action;
                        continue;
                    }

                    var button = Instantiate(actionTemplate, choices);
                    bool canDismiss = action.Shortcut == DialogueActionShortcut.Dismiss && dismissButton == null;
                    button.name = canDismiss ? "Dismiss Customer" : "Dialogue Action";
                    button.onClick.AddListener(() => Execute(action));
                    button.gameObject.SetActive(true);
                    buttons.Add((button, action));
                    if (canDismiss)
                        dismissButton = button;
                }
            }

            RefreshCaptions();
            SetChoicesVisible(showChoices);
            SetPlainFooterVisible(playingDialogue && !presenter.HasActions);
        }

        private void RefreshCaptions()
        {
            foreach (var entry in buttons)
                entry.Button.Bind(entry.Action.Label, entry.Action.Detail, entry.Button == dismissButton ? "F" : string.Empty);

            continueButton?.Bind(continueAction?.Label ?? GameLocale.Text("Продолжить", "Continue"),
                continueAction?.Detail ?? string.Empty, "E");
        }

        private void SetChoicesVisible(bool visible)
        {
            if (root != null)
                root.alpha = visible ? 1f : 0f;

            if (visible != ownsControls)
            {
                ownsControls = visible;
                input?.SetGameplayBlocked(this, visible);
                movement?.SetMovementBlocked(this, visible);
                cursor?.SetUnlocked(this, visible);
            }

            UpdateChoiceInteractivity();
        }

        private void SetPlainFooterVisible(bool visible)
        {
            if (plainFooter == null)
                return;

            plainFooter.alpha = visible ? 1f : 0f;
            plainFooter.interactable = visible && CanNavigateIntro;
            plainFooter.blocksRaycasts = plainFooter.interactable;
            if (skipIntroButton != null)
                skipIntroButton.gameObject.SetActive(visible && !running);
        }

        private void UpdateChoiceInteractivity()
        {
            if (root != null)
            {
                root.interactable = CanChoose;
                root.blocksRaycasts = CanChoose;
            }

            input?.SetDialogueChoicesEnabled(CanChoose);
            UpdateButtons();
        }

        private void Update()
        {
            if (!CanChoose)
                return;

            UpdateButtons();
            if (input == null)
                return;

            // Poll after Input System has processed the frame, before a choice can restore gameplay input.
            if (input.DialogueContinuePressedThisFrame)
                continueButton?.PressFromShortcut();
            else if (input.DialogueDismissPressedThisFrame)
                dismissButton?.PressFromShortcut();
        }

        private void UpdateButtons()
        {
            bool available = CanChoose;
            foreach (var entry in buttons)
                entry.Button.interactable = available && entry.Action.IsAvailable;

            if (continueButton != null)
                continueButton.interactable = available && (continueAction == null || presenter.IsTyping || continueAction.IsAvailable);
        }

        private void Execute(IDialogueAction action)
        {
            if (CanChoose && presenter.Actions.Contains(action) && action.IsAvailable && action.TryExecute())
                presenter.Cancel();
        }

        private void Advance()
        {
            if (!CanChoose) return;
            if (continueAction != null && !presenter.IsTyping) Execute(continueAction);
            else presenter.Advance();
        }

        private void AdvanceIntro()
        {
            if (CanNavigateIntro)
                presenter.Advance();
        }

        private void SkipIntro()
        {
            if (CanNavigateIntro)
                presenter.Cancel();
        }

        private void ClearButtons()
        {
            foreach (var entry in buttons)
            {
                entry.Button.gameObject.SetActive(false);
                Destroy(entry.Button.gameObject);
            }

            buttons.Clear();
            dismissButton = null;
        }

        public void StartSession()
        {
            running = true;
            paused = false;
            presenter?.SetPaused(false);
            Refresh();
        }

        public void PauseSession() => SetPaused(true);
        public void ResumeSession() => SetPaused(false);

        public void StopSession()
        {
            running = false;
            paused = false;
            presenter?.SetPaused(false);
            presenter?.CancelImmediately();
            SetChoicesVisible(false);
            SetPlainFooterVisible(false);
        }

        private void SetPaused(bool value)
        {
            paused = value;
            presenter?.SetPaused(value);
            UpdateChoiceInteractivity();
        }
    }
}
