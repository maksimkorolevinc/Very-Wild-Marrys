using System;
using System.IO;
using System.Linq;
using Actors;
using Core;
using Infrastructure.Unity;
using Orders;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using VContainer;
using Object = UnityEngine.Object;

public static class SuspendWarehousePadlock
{
    private const string ScenePath = "Assets/Game/Scenes/Game/Store.unity";

    public static object Apply()
    {
        var scene = SavedStore();
        var padlock = Object.FindObjectsByType<WarehousePadlock>(FindObjectsInactive.Include).Single();
        var serialized = new SerializedObject(padlock);
        var door = (Door)serialized.FindProperty("door").objectReferenceValue;
        var obstacle = (NavMeshObstacle)serialized.FindProperty("doorwayObstacle").objectReferenceValue;
        var volume = (Transform)serialized.FindProperty("protectedVolume").objectReferenceValue;
        var group = padlock.transform.parent;
        var expectedChildren = new[] { "WarehousePadlock", "Warehouse Navigation Carve", "Warehouse Box Protection Volume" };
        if (group.name != "Warehouse Access" || group.childCount != expectedChildren.Length ||
            !expectedChildren.All(name => group.Find(name) != null) ||
            !obstacle.transform.IsChildOf(group) || !volume.IsChildOf(group) || door.transform.IsChildOf(group))
            throw new Exception("Warehouse Access hierarchy changed; preserve unrelated objects.");

        CheckProvider(null, volume.position);
        const string backup = "Backups/WarehousePadlock-2026-11-28/Store.Before.unity";
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        if (!File.Exists(backup)) File.Copy(ScenePath, backup);

        var doorData = new SerializedObject(door);
        doorData.FindProperty("locked").boolValue = false;
        doorData.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(door);
        obstacle.enabled = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(obstacle);
        group.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(group.gameObject);
        var scope = new SerializedObject(Object.FindAnyObjectByType<GameLifetimeScope>());
        scope.FindProperty("warehousePadlock").objectReferenceValue = null;
        scope.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Store save failed.");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        return Verify();
    }

    public static object Verify()
    {
        SavedStore();
        var padlock = Object.FindObjectsByType<WarehousePadlock>(FindObjectsInactive.Include).Single();
        var serialized = new SerializedObject(padlock);
        var door = (Door)serialized.FindProperty("door").objectReferenceValue;
        var obstacle = (NavMeshObstacle)serialized.FindProperty("doorwayObstacle").objectReferenceValue;
        var group = padlock.transform.parent;
        var binding = new SerializedObject(Object.FindAnyObjectByType<GameLifetimeScope>())
            .FindProperty("warehousePadlock").objectReferenceValue as WarehousePadlock;
        int activeColliders = group.GetComponentsInChildren<Collider>(true).Count(c => c.enabled && c.gameObject.activeInHierarchy);
        int activeRenderers = group.GetComponentsInChildren<Renderer>(true).Count(r => r.enabled && r.gameObject.activeInHierarchy);
        if (group.gameObject.activeSelf || padlock.CanInteract || obstacle.enabled || door.IsLocked || binding != null || activeColliders != 0 || activeRenderers != 0)
            throw new Exception("Warehouse padlock is still connected to gameplay.");
        CheckProvider(binding, ((Transform)serialized.FindProperty("protectedVolume").objectReferenceValue).position);
        return new { success = true, scene = ScenePath, reloadedFromDisk = true, lockActive = padlock.gameObject.activeInHierarchy,
            lockInteraction = padlock.CanInteract, doorLocked = door.IsLocked, doorAvailable = door.CanInteract,
            navigationBlocked = obstacle.isActiveAndEnabled, scopeConnected = binding != null, activeColliders, activeRenderers,
            thiefTargetAvailable = true, assetsRetained = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/World/Content/Doors/WarehousePadlock.prefab") != null,
            playModeChanged = false, sceneDirty = SceneManager.GetActiveScene().isDirty };
    }

    private static Scene SavedStore()
    {
        var scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.path != ScenePath || SceneManager.sceneCount != 1 || scene.isDirty)
            throw new Exception("Saved Store in Edit Mode required; preserve the user's session and unsaved edits.");
        return scene;
    }

    private static void CheckProvider(WarehousePadlock binding, Vector3 warehousePosition)
    {
        var state = UnityEngine.Random.state;
        var registry = new WorldBoxRegistry();
        var boxObject = new GameObject("Warehouse target verification") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            boxObject.transform.position = warehousePosition;
            var box = boxObject.AddComponent<WorldOrderBox>();
            box.Initialize(1);
            registry.Register(box);
            var builder = new ContainerBuilder();
            builder.RegisterInstance(registry);
            builder.RegisterInstance<IRandomSource>(new UnityRandomSource());
            builder.Register<WorldBoxTargetProvider>(Lifetime.Singleton).WithParameter<WarehousePadlock>(binding).As<IBoxTargetProvider>();
            using (var container = builder.Build())
            {
                var target = container.Resolve<IBoxTargetProvider>().AcquireRandom("warehouse-verification", true);
                if (target == null || !target.IsValid || target.Transform != boxObject.transform)
                    throw new Exception("Thief cannot acquire a warehouse box without the padlock binding.");
            }
        }
        finally
        {
            registry.Clear();
            Object.DestroyImmediate(boxObject);
            UnityEngine.Random.state = state;
        }
    }
}
