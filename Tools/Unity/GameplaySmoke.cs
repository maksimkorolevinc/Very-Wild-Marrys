using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Actors;
using Debugging;
using Delivery;
using GameFlow;
using Orders;
using Infrastructure.Unity.Input;
using UnityEditor;
using UnityEngine;
using VContainer;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Manual, reproducible Play Mode checks against the saved Store scene.
// Invoke phases via official Unity CLI run_script, with game frames between them.
public static class GameplaySmoke
{
    const string Report = "Docs/Verification/GameplaySmoke.json";
    static GameLifetimeScope Scope()
    {
        if (!EditorApplication.isPlaying) throw new Exception("Play mode required");
        return UnityEngine.Object.FindAnyObjectByType<GameLifetimeScope>();
    }
    public static object Start()
    {
        var container = Scope().Container;
        var session = container.Resolve<GameSessionController>();
        session.StartGame();
        var debug = container.Resolve<RuntimeDebugActions>();
        debug.SetEncounterAutomatic(false); debug.SetEventAutomatic(false); debug.SetTruckAutomatic(false);
        debug.FreezeReputation(true); debug.FreezeStress(true);
        var spawned = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:ActorDefinition", new[] { "Assets/Game/Actors/Content" }))
        {
            var definition = AssetDatabase.LoadAssetAtPath<ActorDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (debug.SpawnActorNearPlayer(definition, true) == null) throw new Exception("Actor spawn failed: " + definition.name);
            spawned.Add(definition.name);
        }
        debug.SendTruckNow(3);
        File.WriteAllText(Report, "[]");
        return Save("start", new { state = session.State.ToString(), spawned, truckPayloadRequested = 3 });
    }
    public static object Inspect()
    {
        var container = Scope().Container;
        var boxes = container.Resolve<WorldBoxRegistry>(); boxes.Cleanup();
        var desk = container.Resolve<DeskService>();
        return Save("inspect", new { state = container.Resolve<GameSessionController>().State.ToString(),
            timer = container.Resolve<GameTimerService>().CurrentTime, worldBoxes = boxes.Count, deskCount = desk.Count,
            truck = UnityEngine.Object.FindAnyObjectByType<TruckController>()?.State.ToString(),
            actors = UnityEngine.Object.FindObjectsByType<ActorBrain>().Select(actor => new { actor = actor.name, state = actor.CurrentStateName, position = actor.transform.position.ToString() }).ToArray() });
    }
    public static object Serve()
    {
        var container = Scope().Container;
        var customer = UnityEngine.Object.FindObjectsByType<OrderCustomerBrain>().FirstOrDefault(actor => actor.IsCurrentDeskCustomer);
        if (customer == null || !customer.HasReachedQueueTarget) throw new Exception("Customer has not reached desk");
        var phone = customer.GetComponentInChildren<ActorPhoneScannable>(true);
        bool scanned = customer.HasPhoneBeenScanned || phone != null && phone.TryScan();
        bool served = container.Resolve<RuntimeDebugActions>().ServeCurrentCorrectly();
        if (!scanned || !served) throw new Exception("Scan/service failed");
        return Save("scan-and-service", new { scanned, served });
    }
    public static object Pause()
    {
        var container = Scope().Container;
        // Isolate the timed check from physical Escape presses in the shared Editor.
        UnityEngine.Object.FindAnyObjectByType<PlayerInputRouter>().UI.Cancel.Disable();
        container.Resolve<GameSessionController>().PauseGame();
        return Save("pause", new { time = container.Resolve<GameTimerService>().CurrentTime, nativeCancelIsolated = true });
    }
    public static object Resume()
    {
        var container = Scope().Container;
        float pausedAt = JArray.Parse(File.ReadAllText(Report)).Last(entry => (string)entry["stage"] == "pause")["data"]["time"].Value<float>();
        float current = container.Resolve<GameTimerService>().CurrentTime;
        if (container.Resolve<GameSessionController>().State != GameSessionState.Paused || Mathf.Abs(current - pausedAt) > 0.001f) throw new Exception("Pause was interrupted or timer advanced: " + pausedAt + " -> " + current);
        container.Resolve<GameSessionController>().ResumeGame();
        UnityEngine.Object.FindAnyObjectByType<PlayerInputRouter>().UI.Cancel.Enable();
        return Save("resume", new { timerPreserved = true, pausedAt, resumedAt = current });
    }
    public static object Stop()
    {
        var container = Scope().Container;
        container.Resolve<GameSessionController>().ReturnToMainMenu();
        return Save("main-menu", new { state = container.Resolve<GameSessionController>().State.ToString() });
    }
    public static async System.Threading.Tasks.Task<object> VerifyPause()
    {
        var session = Scope().Container.Resolve<GameSessionController>();
        if (session.State != GameSessionState.Playing) session.StartGame();
        Pause();
        await System.Threading.Tasks.Task.Delay(1000);
        return Resume();
    }
    public static object OpenAutomaticDoors()
    {
        Scope();
        var opened = new List<string>();
        foreach (var trigger in UnityEngine.Object.FindObjectsByType<CustomerDoor>())
        {
            var door = new SerializedObject(trigger).FindProperty("door").objectReferenceValue as Door;
            if (door == null) throw new Exception("Automatic door is not configured: " + trigger.name);
            door.SetOpen(true);
            if (!door.IsOpen) throw new Exception("Automatic door could not open: " + door.name);
            opened.Add(door.name);
        }
        if (opened.Count == 0) throw new Exception("No automatic doors found");
        return Save("automatic-doors-open-before-exit", new { opened });
    }
    static object Save(string stage, object data)
    {
        Directory.CreateDirectory("Docs/Verification");
        var entries = File.Exists(Report) ? JArray.Parse(File.ReadAllText(Report)) : new JArray();
        entries.Add(JObject.FromObject(new { stage, utc = DateTime.UtcNow, data }));
        File.WriteAllText(Report, entries.ToString(Formatting.Indented));
        return data;
    }
}
