using System;
using System.Collections.Generic;
using System.Linq;
using Infrastructure.Unity;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using WorldCleaning;
using Object = UnityEngine.Object;

public static class VerifyCleaningContent
{
    private static Object Ref(Object owner, string field) => new SerializedObject(owner).FindProperty(field).objectReferenceValue;
    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Run authoring validation outside Play Mode.");
        var scene = EditorSceneManager.GetActiveScene(); var errors = new List<string>();
        if (scene.path != "Assets/Game/Scenes/Game/Store.unity") throw new InvalidOperationException("Expected Store.");
        var scope = Object.FindAnyObjectByType<GameLifetimeScope>();
        var spawner = Object.FindAnyObjectByType<DirtSpawner>();
        var progress = Object.FindAnyObjectByType<CleaningProgressView>();
        var success = Object.FindAnyObjectByType<ActionFeedbackView>();
        if (Ref(scope, "dirtSpawner") != spawner || Ref(scope, "cleaningProgress") != progress || Ref(scope, "actionFeedback") != success)
            errors.Add("Scope references do not match the scene's cleaning components.");
        var settings = spawner.Settings;
        if (settings == null || settings.Prefab == null || settings.CustomerChance != 0.1f || settings.CleaningSeconds != 3f)
            errors.Add("Missing or unexpected customer dirt settings.");
        var floors = new SerializedObject(spawner).FindProperty("floorSurfaces");
        if (floors.arraySize == 0) errors.Add("No allowed floor surfaces.");
        var patches = new SerializedObject(spawner).FindProperty("initialPatches");
        if (patches.arraySize != 1) errors.Add("Expected the user's original floor decal.");
        var initial = patches.GetArrayElementAtIndex(0).objectReferenceValue as DirtPatch;
        CheckPatch(initial, errors); CheckPatch(settings.Prefab, errors);
        var projector = initial.GetComponent<DecalProjector>();
        if (projector.size != new Vector3(3, 3, 1) || Vector3.Distance(initial.transform.position, new Vector3(-16.77f, 1.26f, -20.499f)) > 0.01f)
            errors.Add("User-authored decal size or position changed.");
        var ray = new Ray(initial.transform.position + Vector3.up * 1.5f, Vector3.down);
        var hits = Physics.RaycastAll(ray, 5f, ~0, QueryTriggerInteraction.Collide).OrderBy(x => x.distance).ToArray();
        var floor = floors.GetArrayElementAtIndex(0).objectReferenceValue as Collider;
        if (!hits.Any(x => x.collider == initial.GetComponent<Collider>()) ||
            hits.First(x => x.collider == initial.GetComponent<Collider>()).distance >= hits.First(x => x.collider == floor).distance)
            errors.Add("Floor occludes the cleaning trigger.");
        var broom = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Items/Content/Broom/BroomEquipped.prefab");
        var view = broom.GetComponent<BroomItemView>(); var strategy = broom.GetComponent<CleaningUseStrategy>();
        if (Ref(broom.GetComponent<EquippedItem>(), "useStrategySource") != strategy ||
            Ref(strategy, "fallbackUse") != broom.GetComponent<MeleeUseStrategy>()) errors.Add("Broom strategy or fallback not authored.");
        var pivot = Ref(view, "sweepPivot") as Transform;
        var stick = Ref(view, "broomStick") as GameObject;
        if (pivot == null || stick.transform.parent != pivot || pivot.localPosition != Vector3.zero || stick.GetComponent<Animator>() == null)
            errors.Add("Sweep pivot and Animator ownership are invalid.");
        var customer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Actors/Content/Customer/Customer.prefab");
        if (customer.GetComponent<ActorDirtTrail>() == null || Ref(customer.GetComponent<ActorDirtTrail>(), "settings") != settings)
            errors.Add("Customer trail settings not authored.");
        var feedback = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/UI/Content/Feedback/ActionFeedback.prefab");
        foreach (var graphic in feedback.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic.GetComponent<CanvasRenderer>() == null) errors.Add(graphic.name + " lacks CanvasRenderer.");
            if (graphic.raycastTarget) errors.Add(graphic.name + " intercepts UI raycasts.");
            if (graphic is TMP_Text text && text.font == null) errors.Add(graphic.name + " lacks its font.");
        }
        foreach (var group in feedback.GetComponentsInChildren<CanvasGroup>(true))
            if (group.blocksRaycasts || group.interactable) errors.Add(group.name + " blocks gameplay UI.");
        var root = feedback.GetComponent<RectTransform>();
        if (root.anchorMin != Vector2.zero || root.anchorMax != Vector2.one || root.sizeDelta != Vector2.zero)
            errors.Add("Feedback must stretch with the existing HUD.");
        if (Ref(progress, "prompt") == null || Ref(progress, "promptText") == null || Ref(progress, "ring") == null || Ref(progress, "progress") == null ||
            Ref(success, "group") == null || Ref(success, "popup") == null || Ref(success, "symbol") == null)
            errors.Add("Incomplete UI feedback references.");
        var computer = Object.FindAnyObjectByType<OrderComputerView>();
        if (Vector2.Distance(((RectTransform)computer.transform).sizeDelta, new Vector2(834.36f, 815.08f)) > 0.02f)
            errors.Add("Unrelated user's computer size changed.");
        var assetPaths = new[] { "Assets/Game/World/Content/Cleaning/Art/DirtTexture.png", "Assets/Game/World/Content/Cleaning/Art/DirtDecal.mat", "Assets/Game/World/Content/Cleaning/DirtDecal.prefab" };
        var expectedGuids = new[] { "560011d0d6753014d97f5fd86d785c9c", "60c5bd39887f37442b918963687e2a3d", "3c96aec171793ca46a30e5431645d36c" };
        for (int i = 0; i < assetPaths.Length; i++) if (AssetDatabase.AssetPathToGUID(assetPaths[i]) != expectedGuids[i]) errors.Add("Imported GUID changed: " + assetPaths[i]);
        return new { success = errors.Count == 0, errors = errors.ToArray(), scene = scene.path, sceneDirty = scene.isDirty,
            floor = floor.name, decalPosition = initial.transform.position.ToString("R"), decalSize = projector.size.ToString("R"),
            customerChance = settings.CustomerChance, cleaningSeconds = settings.CleaningSeconds,
            broomStickPosition = stick.transform.localPosition.ToString("R"), importedAssets = assetPaths,
            uiGraphics = feedback.GetComponentsInChildren<Graphic>(true).Length };
    }
    private static void CheckPatch(DirtPatch patch, List<string> errors)
    {
        if (patch == null || patch.GetComponent<DirtDecalView>() == null) { errors.Add("Missing dirt patch/view."); return; }
        var projector = patch.GetComponent<DecalProjector>(); var trigger = patch.GetComponent<Collider>();
        if (projector == null || !projector.IsValid()) errors.Add(patch.name + " has invalid projector/material.");
        if (trigger == null || !trigger.isTrigger) errors.Add(patch.name + " needs a non-obstructing cleaning trigger.");
    }
}
