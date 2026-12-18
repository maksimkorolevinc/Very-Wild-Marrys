using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Localization
{
    [DisallowMultipleComponent, RequireComponent(typeof(DecalProjector))]
    public sealed class LocalizedDecal : MonoBehaviour
    {
        [SerializeField] private Material russian;
        [SerializeField] private Material english;

        private DecalProjector projector;

        private void Awake() => projector = GetComponent<DecalProjector>();

        private void OnEnable()
        {
            GameLocale.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameLocale.Changed -= Refresh;

        private void Refresh() =>
            projector.material = GameLocale.Language == GameLanguage.English ? english : russian;
    }
}

