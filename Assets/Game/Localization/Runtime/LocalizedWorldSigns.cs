using System;
using UnityEngine;

namespace Localization
{
    /// <summary>Applies language variants to authored wayfinding materials.</summary>
    [DisallowMultipleComponent]
    public sealed class LocalizedWorldSigns : MonoBehaviour
    {
        [Serializable]
        private struct Print
        {
            public Renderer surface;
            public int materialSlot;
            public Material russian;
            public Material english;
        }

        [SerializeField] private Print[] prints = Array.Empty<Print>();

        private void OnEnable()
        {
            GameLocale.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameLocale.Changed -= Refresh;

        private void Refresh()
        {
            bool english = GameLocale.Language == GameLanguage.English;
            foreach (var print in prints)
            {
                if (print.surface == null) continue;
                var materials = print.surface.sharedMaterials;
                if (print.materialSlot < 0 || print.materialSlot >= materials.Length) continue;
                materials[print.materialSlot] = english ? print.english : print.russian;
                print.surface.sharedMaterials = materials;
            }
        }
    }
}
