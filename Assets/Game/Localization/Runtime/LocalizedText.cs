using System;
using UnityEngine;

namespace Localization
{
    [Serializable]
    public struct LocalizedText
    {
        [SerializeField, TextArea] private string russian;
        [SerializeField, TextArea] private string english;

        public LocalizedText(string russian, string english)
        {
            this.russian = russian;
            this.english = english;
        }

        public string Russian => russian ?? string.Empty;
        public string English => english ?? string.Empty;
        public string Value => GameLocale.Text(russian, english);
    }
}
