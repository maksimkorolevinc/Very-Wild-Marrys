using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace DialogueSystem
{
    /// <summary>
    /// Capability будущего Actor'а: "я умею участвовать в диалогах".
    ///
    /// Этот компонент специально НЕ содержит Customer-логику. В фазе 7 его можно
    /// добавить к любому Actor prefab: покупателю, вору, инспектору, охраннику.
    /// </summary>
    public sealed class DialogueParticipant : MonoBehaviour
    {
        [SerializeField] private DialogueTriggerDefinition[] triggers =
            Array.Empty<DialogueTriggerDefinition>();
        [SerializeField] private DialogueActionSource[] actionSources = Array.Empty<DialogueActionSource>();

        private DialogueDirector _director;
        private GameplayCue pendingCue;

        [Inject]
        public void Construct(DialogueDirector director)
        {
            _director = director;
        }

        public bool Trigger(GameplayCue cue)
        {
            if (_director == null || cue == null)
            {
                return false;
            }

            var actions = new List<IDialogueAction>();
            foreach (var source in actionSources)
                if (source != null && source.isActiveAndEnabled)
                    actions.AddRange(source.CreateActions(cue));
            foreach (DialogueTriggerDefinition trigger in triggers)
            {
                if (trigger == null || trigger.Cue != cue)
                    continue;

                if (_director.TryTrigger(trigger, actions))
                    return true;
            }

            return false;
        }

        public bool TriggerWhenAvailable(GameplayCue cue)
        { pendingCue = cue; return TryPlayPending(); }
        public bool TryPlayPending()
        {
            if (pendingCue == null || _director == null || _director.IsBusy) return false;
            var cue = pendingCue; pendingCue = null;
            return Trigger(cue);
        }
        public void CancelPending() => pendingCue = null;
        private void OnDisable() => CancelPending();

    }
}
