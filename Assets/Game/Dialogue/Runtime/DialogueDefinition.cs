using System;
using System.Collections.Generic;
using Localization;
using UnityEngine;

namespace DialogueSystem
{
    /// <summary>
    /// Одна строка диалога.
    ///
    /// ВАЖНО: здесь только данные для показа. Никаких UnityEvent с gameplay-логикой
    /// внутри строки больше нет. Это делает контент предсказуемым и позволяет
    /// DialogueDirector решать "когда говорить", а Presenter — только "как показать".
    /// </summary>
    [Serializable]
    public sealed class DialogueLine
    {
        [SerializeField] private LocalizedText speaker;
        [SerializeField] private LocalizedText text;

        [Tooltip("Сколько символов в секунду печатает typewriter.")]
        [SerializeField, Min(1f)] private float charactersPerSecond = 30f;

        public string Speaker => speaker.Value;
        public string Text => text.Value;
        public LocalizedText SpeakerText => speaker;
        public LocalizedText BodyText => text;
        public float CharactersPerSecond => charactersPerSecond;

        public DialogueLine(
            string speaker,
            string text,
            float charactersPerSecond = 30f)
            : this(new LocalizedText(speaker, speaker), new LocalizedText(text, text), charactersPerSecond)
        {
        }

        public DialogueLine(LocalizedText speaker, LocalizedText text, float charactersPerSecond = 30f)
        {
            this.speaker = speaker;
            this.text = text;
            this.charactersPerSecond = Mathf.Max(1f, charactersPerSecond);
        }
    }

    /// <summary>
    /// ScriptableObject-контент диалога.
    ///
    /// Definition хранит только неизменяемое описание контента.
    /// Текущую строку, таймер typewriter и другие runtime-данные сюда НЕ кладём.
    /// </summary>
    [CreateAssetMenu(
        fileName = "DialogueDefinition",
        menuName = "Very Wild Marry's/Dialogue/Dialogue Definition")]
    public sealed class DialogueDefinition : ScriptableObject
    {
        [SerializeField] private string stableId;
        [SerializeField] private DialogueLine[] lines =
            Array.Empty<DialogueLine>();

        public string StableId => stableId;
        public IReadOnlyList<DialogueLine> Lines => lines;

#if UNITY_EDITOR
        /// <summary>
        /// Нужен только одноразовому Editor setup-helper'у.
        /// Runtime-код не должен менять Definition во время игры.
        /// </summary>
        public void EditorConfigure(
            string id,
            DialogueLine[] configuredLines)
        {
            stableId = id;
            lines = configuredLines ?? Array.Empty<DialogueLine>();
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(stableId))
                stableId = Guid.NewGuid().ToString("N");
        }
#endif
    }
}
