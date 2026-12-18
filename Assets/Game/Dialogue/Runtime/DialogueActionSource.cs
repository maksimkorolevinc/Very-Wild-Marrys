using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem
{
    public enum DialogueActionShortcut
    {
        None,
        Dismiss,
        Continue
    }

    public interface IDialogueAction
    {
        string Label { get; }
        string Detail { get; }
        DialogueActionShortcut Shortcut { get; }
        bool IsAvailable { get; }
        bool TryExecute();
    }

    /// <summary>Creates actions bound to this participant and this occurrence of a cue.</summary>
    public abstract class DialogueActionSource : MonoBehaviour
    {
        public abstract IEnumerable<IDialogueAction> CreateActions(GameplayCue cue);
    }
}
