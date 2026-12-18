using System;
using Core;
using DG.Tweening;
using Infrastructure.Unity.Actors;
using Infrastructure.Unity.Player;
using Interaction;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

/// <summary>
/// Shows center gaze reticle, live physical weapon barrel cursor + dynamic spread ring when a weapon
/// is equipped, confirmed hit markers, throw charge bar, and action prompts.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class CrosshairUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerLookDetector lookDetector;
    [SerializeField] private RectTransform reticle;

    [Header("Action prompts")]
    [SerializeField] private CanvasGroup interactionHint, pickupHint;
    [SerializeField] private RectTransform throwMeter;
    [SerializeField] private Image strength;

    [Header("Size")]
    [SerializeField] private float defaultSize = 6f;
    [SerializeField] private float expandedSize = 18f;

    [Header("Animation")]
    [SerializeField] private float animationDuration = 0.15f;
    [SerializeField] private Ease expandEase = Ease.OutBack;
    [SerializeField] private Ease contractEase = Ease.InBack;

    private const float PromptGap = 16f;
    private const float HitDuration = .18f;
    private const float BarrelProjectionDistance = 25f;

    private static readonly Color LowStrength = new Color32(239, 174, 106, 255);
    private static readonly Color FullStrength = new Color32(185, 239, 195, 255);
    private static readonly Color CreamInk = new Color32(255, 247, 232, 245);
    private static readonly Color PlumOutline = new Color32(54, 36, 71, 220);
    private static readonly Color WallWarning = new Color32(239, 174, 106, 245);

    private RectTransform rectTransform;
    private RectTransform canvasRect;
    private bool isExpanded;
    private Tweener currentTween;
    private PlayerItemController items;
    private IHandsUseAvailability hands;
    private Camera playerCamera;
    private IDisposable hitSubscription;
    private CanvasGroup hitMarker;
    private Image[] hitStrokes;
    private Graphic[] reticleGraphics;
    private float[] reticleBaseAlphas;
    private float reticleAlpha = 1f;
    private float hitUntil;

    // Live weapon barrel cursor + spread ring UI (created cleanly at runtime, owned by this view)
    private CanvasGroup weaponReticleGroup;
    private RectTransform barrelCursorRoot;
    private RectTransform spreadRingRect;
    private Image spreadRingImage;
    private Image barrelDotFill;
    private Image[] spreadTickFills;
    private RectTransform[] spreadTickContainers;
    private Sprite proceduralDotSprite;
    private Sprite proceduralRingSprite;
    private Texture2D proceduralDotTex;
    private Texture2D proceduralRingTex;
    private float weaponReticleAlpha;
    private float currentSpreadRadiusPx = 36f;
    private Vector2 currentBarrelPos;

    public bool IsWeaponReticleVisible => weaponReticleGroup != null && weaponReticleGroup.alpha > 0.05f;
    public Vector2 BarrelCursorAnchoredPosition => currentBarrelPos;
    public float CurrentSpreadRadiusPixels => currentSpreadRadiusPx;

    [Inject]
    public void Construct(
        PlayerItemController items,
        IHandsUseAvailability hands,
        IDomainEventBus events,
        Camera configuredCamera = null)
    {
        this.items = items;
        this.hands = hands;
        playerCamera = configuredCamera;
        hitSubscription?.Dispose();
        hitSubscription = events.Subscribe<EnemyHitConfirmed>(ShowHit);
    }

    private void Awake()
    {
        rectTransform = reticle != null ? reticle : GetComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(defaultSize, defaultSize);
        var canvas = GetComponentInParent<Canvas>();
        canvasRect = canvas != null ? canvas.GetComponent<RectTransform>() : (RectTransform)transform;

        reticleGraphics = rectTransform.GetComponentsInChildren<Graphic>(true);
        reticleBaseAlphas = new float[reticleGraphics.Length];
        for (int i = 0; i < reticleGraphics.Length; i++)
            reticleBaseAlphas[i] = reticleGraphics[i].color.a;

        BuildHitMarker();
        BuildWeaponBarrelReticle();
    }

    private void Update()
    {
        bool hovering = lookDetector != null && lookDetector.IsLookingAtAnything;
        if (hovering != isExpanded) AnimateSize(hovering);

        UpdateReticleVisibility(hovering);

        float remaining = hitUntil - Time.unscaledTime;
        hitMarker.alpha = Mathf.Clamp01(remaining / .08f);
        hitMarker.transform.localScale = Vector3.one * (1f + .18f * Mathf.Clamp01(remaining / HitDuration));
    }

    private void UpdateReticleVisibility(bool hovering)
    {
        if (reticleGraphics == null || reticleGraphics.Length == 0) return;
        IWeaponAimState aimState = items != null ? items.CurrentAimState : null;
        IWeaponReticleProvider weaponReticle = items != null ? items.CurrentWeaponReticle : null;

        float targetAlpha = 1f;
        if (weaponReticle != null)
        {
            // Keep a crisp center gaze cursor at all times; gently soften it during ADS so iron sights stay clear.
            float aimProg = aimState != null ? aimState.AimProgress : 0f;
            targetAlpha = hovering ? 1f : Mathf.Lerp(0.88f, 0.42f, aimProg);
        }
        else if (aimState != null)
        {
            if (aimState.IsAiming || aimState.AimProgress > 0.15f)
                targetAlpha = 0f;
            else if (aimState.SuppressesCrosshair && !hovering)
                targetAlpha = 0f;
            else if (aimState.SuppressesCrosshair && hovering)
                targetAlpha = 0.65f;
        }

        reticleAlpha = Mathf.Lerp(reticleAlpha, targetAlpha, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        for (int i = 0; i < reticleGraphics.Length; i++)
        {
            if (reticleGraphics[i] == null) continue;
            Color c = reticleGraphics[i].color;
            c.a = reticleBaseAlphas[i] * reticleAlpha;
            reticleGraphics[i].color = c;
        }
    }

    private void UpdateWeaponBarrelReticle()
    {
        if (weaponReticleGroup == null || barrelCursorRoot == null)
            return;

        IWeaponReticleProvider provider = items != null ? items.CurrentWeaponReticle : null;
        Camera cam = playerCamera != null ? playerCamera : Camera.main;
        WeaponReticleState state = default;
        bool active = provider != null && cam != null && (hands == null || hands.CanUseHands) &&
                      provider.TryGetReticleState(cam, out state) && state.Active;

        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.05f);
        float targetGroupAlpha = active ? Mathf.Lerp(0.95f, 0.72f, state.AimProgress) : 0f;
        weaponReticleAlpha = Mathf.Lerp(weaponReticleAlpha, targetGroupAlpha, 1f - Mathf.Exp(-20f * dt));
        weaponReticleGroup.alpha = weaponReticleAlpha;

        if (!active)
        {
            if (weaponReticleAlpha < 0.005f)
            {
                weaponReticleAlpha = 0f;
                weaponReticleGroup.alpha = 0f;
            }
            return;
        }

        // 1. Project the real physical barrel direction onto screen/canvas space
        Vector2 referenceSize = canvasRect != null && canvasRect.rect.width > 1f
            ? canvasRect.rect.size
            : new Vector2(1280f, 720f);

        Vector3 aimPointWorld = cam.transform.position + state.BarrelDirection.normalized * BarrelProjectionDistance;
        Vector3 vp = cam.WorldToViewportPoint(aimPointWorld);

        Vector2 targetAnchored;
        if (vp.z > 0.01f)
        {
            targetAnchored = new Vector2(
                (vp.x - 0.5f) * referenceSize.x,
                (vp.y - 0.5f) * referenceSize.y);
        }
        else
        {
            targetAnchored = currentBarrelPos;
        }

        // Clamp safely inside screen margins so extreme wall pullbacks remain readable
        float maxX = referenceSize.x * 0.44f;
        float maxY = referenceSize.y * 0.44f;
        targetAnchored.x = Mathf.Clamp(targetAnchored.x, -maxX, maxX);
        targetAnchored.y = Mathf.Clamp(targetAnchored.y, -maxY, maxY);

        currentBarrelPos = Vector2.Lerp(currentBarrelPos, targetAnchored, 1f - Mathf.Exp(-42f * dt));
        barrelCursorRoot.anchoredPosition = currentBarrelPos;

        // 2. Compute true screen-space angular spread radius matching the actual pellet cone
        float halfFovRad = Mathf.Clamp(cam.fieldOfView, 25f, 120f) * 0.5f * Mathf.Deg2Rad;
        float spreadRad = Mathf.Max(0.45f, state.SpreadDegrees) * Mathf.Deg2Rad;
        float normalizedRadius = Mathf.Tan(spreadRad) / Mathf.Max(0.05f, Mathf.Tan(halfFovRad));
        float targetRadiusPx = Mathf.Clamp(normalizedRadius * (referenceSize.y * 0.5f), 14f, referenceSize.y * 0.36f);

        currentSpreadRadiusPx = Mathf.Lerp(currentSpreadRadiusPx, targetRadiusPx, 1f - Mathf.Exp(-18f * dt));

        // 3. Apply spread radius to ring + 4 cardinal ticks
        float diameter = currentSpreadRadiusPx * 2f;
        if (spreadRingRect != null)
            spreadRingRect.sizeDelta = new Vector2(diameter, diameter);

        if (spreadTickContainers != null && spreadTickContainers.Length == 4)
        {
            float tickOffset = currentSpreadRadiusPx + 2f;
            spreadTickContainers[0].anchoredPosition = new Vector2(0f, tickOffset);
            spreadTickContainers[1].anchoredPosition = new Vector2(0f, -tickOffset);
            spreadTickContainers[2].anchoredPosition = new Vector2(-tickOffset, 0f);
            spreadTickContainers[3].anchoredPosition = new Vector2(tickOffset, 0f);
        }

        // 4. Visual feedback tint (cream normally; warm amber when barrel is obstructed by a wall)
        float warnT = Mathf.Clamp01((state.WallObstruction - 0.25f) / 0.5f);
        Color accent = Color.Lerp(CreamInk, WallWarning, warnT);
        if (barrelDotFill != null) barrelDotFill.color = accent;
        if (spreadRingImage != null)
            spreadRingImage.color = new Color(accent.r, accent.g, accent.b, Mathf.Lerp(0.82f, 0.55f, state.AimProgress));
        if (spreadTickFills != null)
        {
            for (int i = 0; i < spreadTickFills.Length; i++)
                if (spreadTickFills[i] != null) spreadTickFills[i].color = accent;
        }
    }

    private void UpdateThrowMeter()
    {
        if (throwMeter == null)
            return;

        bool show = items != null && items.IsChargingThrow && hands != null && hands.CanUseHands;
        if (show)
        {
            float charge = items.ThrowCharge;
            strength.fillAmount = charge;
            strength.color = Color.Lerp(LowStrength, FullStrength, charge);
        }
        if (throwMeter.gameObject.activeSelf != show)
            throwMeter.gameObject.SetActive(show);
    }

    private void LateUpdate()
    {
        RectTransform interact = VisibleHint(interactionHint);
        RectTransform pickup = VisibleHint(pickupHint);
        bool paired = interact != null && pickup != null;
        if (interact != null)
            PlaceHint(interact, paired ? -(pickup.rect.width + PromptGap) * .5f : 0f);
        if (pickup != null)
            PlaceHint(pickup, paired ? (interact.rect.width + PromptGap) * .5f : 0f);

        UpdateThrowMeter();
        UpdateWeaponBarrelReticle();
    }

    private static RectTransform VisibleHint(CanvasGroup hint) =>
        hint != null && hint.gameObject.activeInHierarchy && hint.alpha > .01f ? (RectTransform)hint.transform : null;

    private static void PlaceHint(RectTransform hint, float x) =>
        hint.anchoredPosition = new Vector2(x, hint.anchoredPosition.y);

    private void ShowHit(EnemyHitConfirmed hit)
    {
        if (!isActiveAndEnabled || hitMarker == null) return;
        Color color = hit.Fatal ? new Color32(255, 128, 90, 255) : new Color32(255, 237, 192, 255);
        foreach (var stroke in hitStrokes) stroke.color = color;
        hitUntil = Time.unscaledTime + HitDuration;
    }

    private void BuildHitMarker()
    {
        var marker = new GameObject("Confirmed hit", typeof(RectTransform), typeof(CanvasGroup));
        Place(marker, rectTransform, Vector2.zero, Vector2.zero);
        hitMarker = marker.GetComponent<CanvasGroup>();
        hitMarker.interactable = false;
        hitMarker.blocksRaycasts = false;
        hitMarker.alpha = 0f;
        hitStrokes = new Image[4];
        for (int i = 0; i < hitStrokes.Length; i++)
        {
            float angle = 45f + i * 90f;
            Vector2 direction = new(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            var stroke = CreateImage("Stroke", (RectTransform)hitMarker.transform, direction * 10f, new Vector2(7f, 2f), Color.white);
            stroke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            hitStrokes[i] = stroke;
        }
    }

    private void BuildWeaponBarrelReticle()
    {
        CreateProceduralSprites();

        var rootParent = (RectTransform)transform;
        var container = new GameObject("Weapon Barrel Reticle", typeof(RectTransform), typeof(CanvasGroup));
        Place(container, rootParent, Vector2.zero, Vector2.zero);
        weaponReticleGroup = container.GetComponent<CanvasGroup>();
        weaponReticleGroup.interactable = false;
        weaponReticleGroup.blocksRaycasts = false;
        weaponReticleGroup.alpha = 0f;

        var barrelGo = new GameObject("Barrel Cursor", typeof(RectTransform));
        barrelCursorRoot = Place(barrelGo, (RectTransform)container.transform, Vector2.zero, Vector2.zero);

        // Spread circle ring
        var ringImg = CreateImage("Spread Ring", barrelCursorRoot, Vector2.zero, new Vector2(72f, 72f), CreamInk);
        ringImg.sprite = proceduralRingSprite;
        spreadRingRect = ringImg.rectTransform;
        spreadRingImage = ringImg;

        // 4 dynamic spread ticks (Top, Bottom, Left, Right) with plum ink outline under cream fill
        spreadTickContainers = new RectTransform[4];
        spreadTickFills = new Image[4];
        Vector2[] tickSizes =
        {
            new(2.5f, 9f), // Top
            new(2.5f, 9f), // Bottom
            new(9f, 2.5f), // Left
            new(9f, 2.5f), // Right
        };

        for (int i = 0; i < 4; i++)
        {
            var tickGo = new GameObject($"SpreadTick_{i}", typeof(RectTransform));
            var tickRect = Place(tickGo, barrelCursorRoot, Vector2.zero, Vector2.zero);
            Vector2 sz = tickSizes[i];
            CreateImage("Outline", tickRect, Vector2.zero, sz + new Vector2(2.5f, 2.5f), PlumOutline);
            var fill = CreateImage("Fill", tickRect, Vector2.zero, sz, CreamInk);
            spreadTickContainers[i] = tickRect;
            spreadTickFills[i] = fill;
        }

        // Crisp barrel point dot (plum outline + cream core)
        var dotOutline = CreateImage("BarrelDotOutline", barrelCursorRoot, Vector2.zero, new Vector2(9f, 9f), PlumOutline);
        dotOutline.sprite = proceduralDotSprite;
        barrelDotFill = CreateImage("BarrelDotFill", barrelCursorRoot, Vector2.zero, new Vector2(5.5f, 5.5f), CreamInk);
        barrelDotFill.sprite = proceduralDotSprite;
    }

    private void CreateProceduralSprites()
    {
        // Smooth circular dot (32x32)
        const int dotRes = 32;
        proceduralDotTex = new Texture2D(dotRes, dotRes, TextureFormat.RGBA32, false)
        {
            name = "CrosshairBarrelDotTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        float dotHalf = (dotRes - 1) * 0.5f;
        var dotPixels = new Color[dotRes * dotRes];
        for (int y = 0; y < dotRes; y++)
        {
            for (int x = 0; x < dotRes; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(dotHalf, dotHalf)) / dotHalf;
                float a = Mathf.Clamp01((1f - d) * 6f);
                dotPixels[y * dotRes + x] = new Color(1f, 1f, 1f, a);
            }
        }
        proceduralDotTex.SetPixels(dotPixels);
        proceduralDotTex.Apply();
        proceduralDotSprite = Sprite.Create(proceduralDotTex, new Rect(0, 0, dotRes, dotRes), new Vector2(0.5f, 0.5f));

        // Crisp stylized spread ring with subtle dark plum border + bright inner ring (128x128)
        const int ringRes = 128;
        proceduralRingTex = new Texture2D(ringRes, ringRes, TextureFormat.RGBA32, false)
        {
            name = "CrosshairSpreadRingTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        float ringHalf = (ringRes - 1) * 0.5f;
        var ringPixels = new Color[ringRes * ringRes];
        const float targetR = 0.90f;
        const float coreHalfWidth = 0.022f;
        const float outlineHalfWidth = 0.048f;
        for (int y = 0; y < ringRes; y++)
        {
            for (int x = 0; x < ringRes; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(ringHalf, ringHalf)) / ringHalf;
                float dist = Mathf.Abs(d - targetR);
                float core = Mathf.Clamp01(1f - Mathf.Max(0f, dist - coreHalfWidth * 0.55f) / (coreHalfWidth * 0.65f));
                float outline = Mathf.Clamp01(1f - Mathf.Max(0f, dist - outlineHalfWidth * 0.65f) / (outlineHalfWidth * 0.5f));
                if (outline <= 0.001f)
                {
                    ringPixels[y * ringRes + x] = Color.clear;
                }
                else
                {
                    // Mix plum outline with white core (multiplied by Image.color in UI)
                    Color c = Color.Lerp(new Color(0.21f, 0.14f, 0.28f, 0.78f * outline), new Color(1f, 1f, 1f, 0.95f), core);
                    c.a = Mathf.Max(c.a * outline, core * 0.95f);
                    ringPixels[y * ringRes + x] = c;
                }
            }
        }
        proceduralRingTex.SetPixels(ringPixels);
        proceduralRingTex.Apply();
        proceduralRingSprite = Sprite.Create(proceduralRingTex, new Rect(0, 0, ringRes, ringRes), new Vector2(0.5f, 0.5f));
    }

    private static Image CreateImage(string name, RectTransform parent, Vector2 position, Vector2 size, Color color)
    {
        var element = new GameObject(name, typeof(RectTransform), typeof(Image));
        Place(element, parent, position, size);
        var graphic = element.GetComponent<Image>();
        graphic.color = color;
        graphic.raycastTarget = false;
        return graphic;
    }

    private static RectTransform Place(GameObject element, RectTransform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)element.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private void AnimateSize(bool expanded)
    {
        isExpanded = expanded;
        StopAnimation();
        float size = expanded ? expandedSize : defaultSize;
        currentTween = rectTransform.DOSizeDelta(new Vector2(size, size), animationDuration)
            .SetEase(expanded ? expandEase : contractEase).SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
    }

    private void StopAnimation()
    {
        currentTween?.Kill();
        currentTween = null;
    }

    private void OnDisable()
    {
        StopAnimation();
        isExpanded = false;
        hitUntil = 0f;
        weaponReticleAlpha = 0f;
        currentBarrelPos = Vector2.zero;
        if (rectTransform != null) rectTransform.sizeDelta = new Vector2(defaultSize, defaultSize);
        if (reticleGraphics != null)
        {
            reticleAlpha = 1f;
            for (int i = 0; i < reticleGraphics.Length; i++)
            {
                if (reticleGraphics[i] == null) continue;
                Color c = reticleGraphics[i].color;
                c.a = reticleBaseAlphas[i];
                reticleGraphics[i].color = c;
            }
        }
        if (weaponReticleGroup != null) weaponReticleGroup.alpha = 0f;
        if (barrelCursorRoot != null) barrelCursorRoot.anchoredPosition = Vector2.zero;
        if (throwMeter != null) throwMeter.gameObject.SetActive(false);
        if (hitMarker != null) hitMarker.alpha = 0f;
    }

    private void OnDestroy()
    {
        StopAnimation();
        hitSubscription?.Dispose();
        if (proceduralDotSprite != null) Destroy(proceduralDotSprite);
        if (proceduralRingSprite != null) Destroy(proceduralRingSprite);
        if (proceduralDotTex != null) Destroy(proceduralDotTex);
        if (proceduralRingTex != null) Destroy(proceduralRingTex);
    }
}
