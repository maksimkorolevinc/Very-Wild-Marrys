using DG.Tweening;
using Infrastructure.Unity.Player;
using Rendering.HoverOutline;
using UnityEngine;
using System.Linq;

/// <summary>
/// Gameplay-side controller hover highlight.
///
/// ВАЖНО: этот класс больше НЕ меняет renderer.sharedMaterials.
/// Он только сообщает URP HoverOutlineFeature, какой объект сейчас является target.
/// Это убирает mesh-outline артефакты и не вмешивается в материалы low-poly props.
/// </summary>
public class HoverHighlightManager : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private PlayerLookDetector lookDetector;
    [SerializeField] private PlayerItemController playerHands;

    [Header("Visuals")]
    [Tooltip("Configuration material. Он задаёт цвет/толщину/softness, но больше не добавляется к объектам.")]
    [SerializeField] private Material highlightMaterial;

    [SerializeField, Min(0f)]
    private float fadeInDuration = 0.12f;

    private GameObject currentHighlightTarget;
    private Tween fadeTween;

    private float targetIntensity = 1f;
    private float currentIntensity;

    private Color outlineColor = new(0.12f, 1f, 0.30f, 1f);
    private float outlineWidth = 4.5f;
    private float outlineOpacity = 1f;
    private float outlineSoftness = 0.8f;
    private float fillOpacity = 0.06f;

    private void Awake()
    {
        ReadSettingsFromMaterial();
        HoverOutlineRegistry.Clear();
    }

    private void Update()
    {
        // Материал Hover.mat является единственным местом, где художник/дизайнер
        // настраивает внешний вид hover-эффекта. Поэтому читаем его параметры и
        // во время Play Mode тоже: можно менять Color/Thickness прямо в Inspector
        // и сразу видеть результат, не перезапуская сцену.
        ReadSettingsFromMaterial();

        GameObject target = ResolveCurrentTarget();

        if (target == currentHighlightTarget)
        {
            // Target не поменялся, но параметры материала могли поменяться в
            // Inspector. Обновляем registry без пересоздания mask и без restart fade.
            if (target != null && HoverOutlineRegistry.HasTarget)
                PushVisualSettingsToRegistry();

            return;
        }

        // При смене target старый registry очищается сразу. Это лучше, чем один
        // кадр одновременно рисовать outlines старого и нового объектов.
        RemoveHighlight();

        if (target != null)
            ApplyHighlight(target);
    }

    private GameObject ResolveCurrentTarget()
    {
        if (lookDetector == null || !lookDetector.IsLookingAtAnything)
            return null;

        if (lookDetector.CurrentEquipmentPickup is Component equipment) return equipment.gameObject;

        if (lookDetector.CurrentInteractionTarget is Component component &&
            lookDetector.CurrentInteractionTarget.CanInteract)
            return component.gameObject;

        if (lookDetector.CurrentPickup != null && (playerHands == null || !playerHands.IsHoldingObject))
            return lookDetector.CurrentPickup;

        return null;
    }

    private void ApplyHighlight(GameObject target)
    {
        if (target == null)
            return;

        currentHighlightTarget = target;

        var selection = target.GetComponent<HoverHighlightTarget>() ??
            lookDetector.CurrentHit?.collider?.GetComponentInParent<HoverHighlightTarget>();
        Renderer[] renderers = selection != null ? selection.Renderers : target.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            var hitModel = lookDetector.CurrentHit?.collider?.GetComponentInParent<Renderer>();
            if (hitModel != null) renderers = new[] { hitModel };
        }
        renderers = renderers?.Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy &&
            (r is MeshRenderer || r is SkinnedMeshRenderer)).ToArray();

        if (renderers == null || renderers.Length == 0)
        {
            currentHighlightTarget = null;
            return;
        }

        // Registry хранит renderer snapshot. URP pass затем сам рисует их в mask,
        // не меняя materials/queues самого gameplay-object.
        HoverOutlineRegistry.SetTarget(target, renderers);
        PushVisualSettingsToRegistry(0f);

        fadeTween?.Kill();

        currentIntensity = 0f;
        HoverOutlineRegistry.SetIntensity(0f);

        if (fadeInDuration <= 0f)
        {
            currentIntensity = targetIntensity;
            HoverOutlineRegistry.SetIntensity(targetIntensity);
            return;
        }

        // Tween изменяет только одно число в registry. Никаких Material instances
        // на каждый renderer больше не создаётся.
        fadeTween = DOTween.To(
                () => currentIntensity,
                value =>
                {
                    currentIntensity = value;
                    HoverOutlineRegistry.SetIntensity(value);
                },
                targetIntensity,
                fadeInDuration)
            .SetEase(Ease.OutQuad);
    }

    private void RemoveHighlight()
    {
        if (currentHighlightTarget == null && !HoverOutlineRegistry.HasTarget)
            return;

        fadeTween?.Kill();
        fadeTween = null;

        currentHighlightTarget = null;
        currentIntensity = 0f;
        HoverOutlineRegistry.Clear();
    }

    private void ReadSettingsFromMaterial()
    {
        if (highlightMaterial == null)
            return;

        if (highlightMaterial.HasProperty("_HighlightColor"))
            outlineColor = highlightMaterial.GetColor("_HighlightColor");

        if (highlightMaterial.HasProperty("_HighlightIntensity"))
            targetIntensity = highlightMaterial.GetFloat("_HighlightIntensity");

        if (highlightMaterial.HasProperty("_OutlineWidth"))
            outlineWidth = highlightMaterial.GetFloat("_OutlineWidth");

        if (highlightMaterial.HasProperty("_OutlineOpacity"))
            outlineOpacity = highlightMaterial.GetFloat("_OutlineOpacity");

        if (highlightMaterial.HasProperty("_OutlineSoftness"))
            outlineSoftness = highlightMaterial.GetFloat("_OutlineSoftness");

        if (highlightMaterial.HasProperty("_FillOpacity"))
            fillOpacity = highlightMaterial.GetFloat("_FillOpacity");

    }

    /// <summary>
    /// Передаёт только visual-параметры в Renderer Feature.
    /// Отдельный метод нужен, чтобы Inspector-изменения применялись live и при
    /// этом мы не трогали current target и не перезапускали DOTween fade.
    /// </summary>
    private void PushVisualSettingsToRegistry(float? intensityOverride = null)
    {
        HoverOutlineRegistry.SetVisuals(
            outlineColor,
            outlineWidth,
            outlineOpacity,
            outlineSoftness,
            intensityOverride ?? currentIntensity,
            fillOpacity);
    }
    
    private void OnDisable()
    {
        RemoveHighlight();
    }

    private void OnDestroy()
    {
        RemoveHighlight();
    }
}
