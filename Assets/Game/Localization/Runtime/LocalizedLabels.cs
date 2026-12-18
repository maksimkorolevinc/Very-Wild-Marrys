using System;
using TMPro;
using UnityEngine;

namespace Localization
{
    /// <summary>Updates the static labels belonging to one authored screen or prefab.</summary>
    [DisallowMultipleComponent]
    public sealed class LocalizedLabels : MonoBehaviour
    {
        [Serializable]
        private struct Label
        {
            public TMP_Text target;
            public LocalizedText caption;
        }

        [SerializeField] private Label[] labels = Array.Empty<Label>();

        private void OnEnable()
        {
            GameLocale.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameLocale.Changed -= Refresh;

        private void Refresh()
        {
            foreach (var label in labels)
                if (label.target != null)
                    label.target.text = label.caption.Value;
        }
    }
}
