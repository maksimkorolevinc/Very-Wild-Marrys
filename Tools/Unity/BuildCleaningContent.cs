using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using WorldCleaning;
using Object = UnityEngine.Object;

public static class BuildCleaningContent
{
    private const string Content = "Assets/Game/World/Content/Cleaning";
    private const string PatchPath = Content + "/DirtDecal.prefab";
    private const string FeedbackPath = "Assets/Game/UI/Content/Feedback/ActionFeedback.prefab";
    private const string BroomPath = "Assets/Game/Items/Content/Broom/BroomEquipped.prefab";
    private static readonly Color Green = new(0.31f, 1f, 0.59f, 1f);
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent); AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
    private static void Move(string oldPath, string newPath)
    {
        if (AssetDatabase.LoadMainAssetAtPath(newPath) != null) return;
        Folder(System.IO.Path.GetDirectoryName(newPath).Replace('\\', '/'));
        string error = AssetDatabase.MoveAsset(oldPath, newPath);
        if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
    }
    private static void Ref(Object owner, string field, Object value)
    {
        var data = new SerializedObject(owner); data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    private static T Component<T>(GameObject owner) where T : Component
    {
        var component = owner.GetComponent<T>();
        return component != null ? component : owner.AddComponent<T>();
    }
    private static DirtPatch Patch(DecalProjector projector)
    {
        var patch = Component<DirtPatch>(projector.gameObject);
        var trigger = Component<BoxCollider>(projector.gameObject);
        // A thin trigger covering the projected floor; no physical obstacle for people or parcels.
        trigger.isTrigger = true; trigger.center = new Vector3(projector.pivot.x, projector.pivot.y, 0.25f);
        trigger.size = new Vector3(projector.size.x, projector.size.y, 0.16f);
        return patch;
    }
    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring.");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Game/Scenes/Game/Store.unity" || scene.isDirty)
            throw new InvalidOperationException("Expected the saved Store scene; preserve any unsaved user work first.");
        Move("Assets/MudSplatter.png", Content + "/Art/DirtTexture.png");
        Move("Assets/New Material.mat", Content + "/Art/DirtDecal.mat");
        Move("Assets/MudSplatter_decal.prefab", PatchPath);
        var decalRoot = PrefabUtility.LoadPrefabContents(PatchPath);
        try
        {
            decalRoot.name = "DirtDecal"; decalRoot.transform.localPosition = Vector3.zero;
            Patch(decalRoot.GetComponentInChildren<DecalProjector>(true));
            PrefabUtility.SaveAsPrefabAsset(decalRoot, PatchPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(decalRoot); }
        Folder(Content);
        var settings = AssetDatabase.LoadAssetAtPath<DirtSpawnSettings>(Content + "/CustomerDirt.asset");
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<DirtSpawnSettings>();
            AssetDatabase.CreateAsset(settings, Content + "/CustomerDirt.asset");
        }
        Ref(settings, "prefab", AssetDatabase.LoadAssetAtPath<GameObject>(PatchPath).GetComponentInChildren<DirtPatch>(true));
        var customer = PrefabUtility.LoadPrefabContents("Assets/Game/Actors/Content/Customer/Customer.prefab");
        try
        {
            Ref(Component<ActorDirtTrail>(customer), "settings", settings);
            PrefabUtility.SaveAsPrefabAsset(customer, "Assets/Game/Actors/Content/Customer/Customer.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(customer); }
        var broom = PrefabUtility.LoadPrefabContents(BroomPath);
        try
        {
            var view = broom.GetComponent<BroomItemView>();
            var stick = new SerializedObject(view).FindProperty("broomStick").objectReferenceValue as GameObject;
            var pivot = broom.transform.Find("SweepPivot");
            if (pivot == null)
            {
                pivot = new GameObject("SweepPivot").transform; pivot.SetParent(broom.transform, false);
                stick.transform.SetParent(pivot, false);
            }
            Ref(view, "sweepPivot", pivot);
            var use = Component<CleaningUseStrategy>(broom);
            Ref(use, "fallbackUse", broom.GetComponent<MeleeUseStrategy>());
            Ref(broom.GetComponent<EquippedItem>(), "useStrategySource", use);
            PrefabUtility.SaveAsPrefabAsset(broom, BroomPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(broom); }
        BuildFeedback();
        var initial = Object.FindObjectsByType<DecalProjector>(FindObjectsInactive.Include)
            .Where(p => p.material != null && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(p.material)) == "60c5bd39887f37442b918963687e2a3d")
            .Select(Patch).ToArray();
        foreach (var patch in initial) patch.name = "DirtDecal";
        var scope = Object.FindAnyObjectByType<GameLifetimeScope>();
        var dirtObject = scene.GetRootGameObjects().FirstOrDefault(x => x.name == "CustomerDirt");
        if (dirtObject == null) dirtObject = new GameObject("CustomerDirt");
        var spawner = Component<DirtSpawner>(dirtObject); Ref(spawner, "settings", settings);
        var floor = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Collider>(true))
            .Single(x => x.name == "Floor" && x.transform.parent.name == "Building");
        var data = new SerializedObject(spawner);
        var floors = data.FindProperty("floorSurfaces"); floors.arraySize = 1; floors.GetArrayElementAtIndex(0).objectReferenceValue = floor;
        var patches = data.FindProperty("initialPatches"); patches.arraySize = initial.Length;
        for (int i = 0; i < initial.Length; i++) patches.GetArrayElementAtIndex(i).objectReferenceValue = initial[i];
        data.ApplyModifiedPropertiesWithoutUndo();
        var hud = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include).Single(x => x.renderMode == RenderMode.ScreenSpaceOverlay);
        var existing = hud.transform.Find("ActionFeedback"); if (existing != null) Object.DestroyImmediate(existing.gameObject);
        var feedback = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FeedbackPath), hud.transform);
        feedback.name = "ActionFeedback";
        Ref(scope, "dirtSpawner", spawner); Ref(scope, "cleaningProgress", feedback.GetComponentInChildren<CleaningProgressView>(true));
        Ref(scope, "actionFeedback", feedback.GetComponentInChildren<ActionFeedbackView>(true));
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        return new {
            scene = scene.path, initialPatches = initial.Length, floor = floor.name,
            textureGuid = AssetDatabase.AssetPathToGUID(Content + "/Art/DirtTexture.png"),
            materialGuid = AssetDatabase.AssetPathToGUID(Content + "/Art/DirtDecal.mat"),
            prefabGuid = AssetDatabase.AssetPathToGUID(PatchPath),
            decalValid = initial.All(x => x.GetComponent<DecalProjector>().IsValid()),
            settings = AssetDatabase.GetAssetPath(settings), feedback = FeedbackPath
        };
    }
    private static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size; rect.anchoredPosition = position; return rect;
    }
    private static CanvasGroup Group(RectTransform rect)
    {
        var group = rect.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0;
        group.interactable = false; group.blocksRaycasts = false; return group;
    }
    private static T Graphic<T>(Transform parent, string name, float size, Color color) where T : Graphic
    {
        var rect = Rect(parent, name, Vector2.one * size, Vector2.zero);
        var graphic = rect.gameObject.AddComponent<T>(); graphic.raycastTarget = false; graphic.color = color; return graphic;
    }
    private static TextMeshProUGUI Text(Transform parent, string name, string text, Vector2 size, Vector2 position, float fontSize)
    {
        var label = Rect(parent, name, size, position).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ThirdParty/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset");
        label.text = text; label.fontSize = fontSize; label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.92f, 1f, 0.95f); label.raycastTarget = false;
        return label;
    }
    private static void BuildFeedback()
    {
        Folder("Assets/Game/UI/Content/Feedback");
        var root = Rect(null, "ActionFeedback", Vector2.zero, Vector2.zero);
        try
        {
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            var clean = Rect(root, "Cleaning", Vector2.zero, Vector2.zero);
            clean.anchorMin = Vector2.zero; clean.anchorMax = Vector2.one;
            var cleanView = clean.gameObject.AddComponent<CleaningProgressView>();
            var prompt = Rect(clean, "HoldPrompt", new Vector2(540, 38), new Vector2(0, -74));
            Ref(cleanView, "prompt", Group(prompt));
            Ref(cleanView, "promptText", Text(prompt, "Text", "Удерживайте ЛКМ, чтобы убрать", new Vector2(540, 38), Vector2.zero, 22));
            var ring = Rect(clean, "CleaningProgress", Vector2.one * 84, Vector2.zero);
            Ref(cleanView, "ring", Group(ring));
            Graphic<ProgressRingGraphic>(ring, "Track", 84, new Color(0.03f, 0.07f, 0.05f, 0.8f));
            Ref(cleanView, "progress", Graphic<ProgressRingGraphic>(ring, "Fill", 84, Green));
            var success = Rect(root, "SuccessPopup", Vector2.one * 96, Vector2.zero);
            var successView = success.gameObject.AddComponent<ActionFeedbackView>();
            Ref(successView, "popup", success); Ref(successView, "group", Group(success));
            var disk = Graphic<Image>(success, "Backdrop", 90, new Color(0.02f, 0.11f, 0.06f, 0.92f));
            disk.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            Ref(successView, "border", Graphic<ProgressRingGraphic>(success, "Border", 94, Green));
            Ref(successView, "backdrop", disk);
            Ref(successView, "symbol", Graphic<ActionResultGraphic>(success, "ResultSymbol", 66, Green));
            Ref(successView, "label", Text(success, "ResultLabel", "ГОТОВО", new Vector2(160, 30), new Vector2(0, -65), 17));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, FeedbackPath);
        }
        finally { Object.DestroyImmediate(root.gameObject); }
    }
}
