using System;
using System.Linq;
using Infrastructure.Unity.Player;
using Infrastructure.Unity.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FixPlayerAndDoorAuthoring
{
    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before authoring.");
        var motor = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
        var feel = UnityEngine.Object.FindAnyObjectByType<FPCameraFeel>();
        var items = UnityEngine.Object.FindAnyObjectByType<PlayerItemController>();
        var settings = new SerializedObject(items);
        settings.FindProperty("playerView").objectReferenceValue = feel.transform;
        settings.FindProperty("equipmentMount").objectReferenceValue = feel.transform;
        settings.FindProperty("holderCollider").objectReferenceValue = motor.GetComponent<Collider>();
        settings.ApplyModifiedPropertiesWithoutUndo();
        var sensors = UnityEngine.Object.FindObjectsByType<CustomerDoor>(FindObjectsInactive.Include);
        foreach (var sensor in sensors)
        {
            var data = new SerializedObject(sensor);
            var door = data.FindProperty("door").objectReferenceValue as Door ?? sensor.GetComponentInParent<Door>();
            if (door == null) throw new InvalidOperationException(sensor.name + " has no Door.");
            data.FindProperty("door").objectReferenceValue = door;
            data.ApplyModifiedPropertiesWithoutUndo();
            var motion = door.GetComponent<DoorMotion>();
            var hinge = motion == null ? door.transform : new SerializedObject(motion).FindProperty("hinge").objectReferenceValue as Transform ?? motion.transform;
            if (sensor.transform.IsChildOf(hinge)) sensor.transform.SetParent(hinge.parent, true);
            var body = sensor.GetComponent<Rigidbody>() ?? sensor.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true; body.useGravity = false;
            sensor.name = door.name + " Presence";
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return new {sensors = sensors.Length, playerView = feel.name, scene = scene.path};
    }
}
