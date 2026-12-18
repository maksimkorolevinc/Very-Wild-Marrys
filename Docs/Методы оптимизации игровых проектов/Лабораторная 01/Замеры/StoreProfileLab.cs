using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using VContainer;
using GameFlow;
using Debugging;

public static class StoreProfileLab
{
    static async Task WaitFrames(int count)
    {
        int start = Time.frameCount, end = start + count;
        double deadline = EditorApplication.timeSinceStartup + 24;
        while (Time.frameCount < end && EditorApplication.timeSinceStartup < deadline)
            await Task.Delay(25);
        if (Time.frameCount < end) throw new Exception($"Game View advanced {Time.frameCount-start}/{count} frames.");
    }

    public static async Task<object> Capture(string label, string directory)
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Store")
            throw new InvalidOperationException("Open Store in Play Mode first.");
        var scope = UnityEngine.Object.FindAnyObjectByType<GameLifetimeScope>();
        var session = scope.Container.Resolve<GameSessionController>();
        var debug = scope.Container.Resolve<RuntimeDebugActions>();
        var look = UnityEngine.Object.FindAnyObjectByType<PlayerLookDetector>();
        var feel = UnityEngine.Object.FindAnyObjectByType<FPCameraFeel>();
        var input = UnityEngine.Object.FindAnyObjectByType<PlayerLookController>();
        bool background = Application.runInBackground;
        int vsync = QualitySettings.vSyncCount, targetRate = Application.targetFrameRate;
        var gameView = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        gameView.Focus();
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        try
        {
            UnityEngine.Random.InitState(1601);
            session.StartGame();
            debug.SetEncounterAutomatic(false);
            debug.SetEventAutomatic(false);
            debug.SetTruckAutomatic(false);
            UnityEngine.Object.FindAnyObjectByType<RuntimeDebugOverlay>()?.SetVisible(false);
            input.enabled = false;
            feel.allEffectsEnabled = false;
            await WaitFrames(65);
            var brain = look.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            if (brain != null) brain.enabled = false;
            foreach (var follow in UnityEngine.Object.FindObjectsByType<MoveCamera>()) follow.enabled = false;
            look.transform.SetPositionAndRotation(new Vector3(8.313f, 3.45f, -17.668f), Quaternion.Euler(47, -121.27f, 0));
            await WaitFrames(90);
            var settings = new SerializedObject(look);
            float distance = settings.FindProperty("detectRange").floatValue;
            int mask = settings.FindProperty("detectionMask").intValue;
            int hits = Physics.RaycastAll(look.transform.position, look.transform.forward, distance, mask, QueryTriggerInteraction.Collide).Length;
            string target = look.CurrentHit?.collider.name;
            if (hits == 0) throw new Exception($"The measurement must point at real scene geometry: {look.transform.position}, {look.transform.forward}, {distance}, {mask}.");
            Directory.CreateDirectory(directory);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory, label + ".png"));
            await WaitFrames(35);
            ProfilerDriver.profileEditor = false;
            foreach (var area in new[]{ProfilerArea.CPU,ProfilerArea.GPU,ProfilerArea.Memory,ProfilerArea.Rendering,ProfilerArea.Physics})
                ProfilerDriver.SetAreaEnabled(area, true);
            ProfilerDriver.enabled = false;
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.enabled = true;
            await WaitFrames(190);
            ProfilerDriver.enabled = false;
            int first = ProfilerDriver.firstFrameIndex;
            int last = ProfilerDriver.lastFrameIndex;
            ProfilerDriver.SaveProfile(Path.Combine(directory, label + ".data"));
            var rows = new List<Dictionary<string,object>>();
            var markerNames = new HashSet<string>();
            string[] counters = { "GC Allocated In Frame", "GC Used Memory", "Total Used Memory",
                "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count",
                "Active Dynamic Bodies", "Physics Queries", "Main Thread", "Render Thread" };
            for (int i = first + 5; i <= last - 3; i++)
            {
                using var view = ProfilerDriver.GetRawFrameDataView(i, 0);
                if (!view.valid) continue;
                var row = new Dictionary<string,object> {
                    ["frame"] = i, ["frameMs"] = view.frameTimeMs, ["gpuMs"] = view.frameGpuTimeMs
                };
                foreach (string counter in counters)
                {
                    int id = view.GetMarkerId(counter);
                    if (id >= 0 && view.HasCounterValue(id)) row[counter] = view.GetCounterValueAsLong(id);
                }
                int lookEnd = -1;
                long lookBytes = 0;
                int lookCalls = 0;
                for (int j = 0; j < view.sampleCount; j++)
                {
                    string name = view.GetSampleName(j);
                    if (name == null) continue;
                    if (name.Contains("PlayerLookDetector") || name.Contains("Physics.Simulate") || name.Contains("RenderLoop") ||
                        name == "BehaviourUpdate" || name.Contains("Gfx.WaitFor") || name == "GC.Collect")
                    {
                        markerNames.Add(name);
                        double ns = view.GetSampleTimeNs(j);
                        if (row.TryGetValue(name, out var previous)) ns += (double)previous;
                        row[name] = ns;
                    }
                    if (name.Contains("PlayerLookDetector") && name.Contains("Update"))
                    {
                        lookEnd = j + view.GetSampleChildrenCountRecursive(j);
                        lookCalls++;
                    }
                    if (name == "GC.Alloc" && j <= lookEnd) lookBytes += view.GetSampleMetadataAsLong(j, 0);
                }
                row["lookCalls"] = lookCalls;
                row["lookBytes"] = lookBytes;
                rows.Add(row);
            }
            if (rows.Count < 60) throw new Exception($"Profiler returned {rows.Count} usable frames.");
            var result = new {
                label, engine=Application.unityVersion, cpu=SystemInfo.processorType, ramMiB=SystemInfo.systemMemorySize,
                gpu=SystemInfo.graphicsDeviceName, graphics=SystemInfo.graphicsDeviceType.ToString(),
                width=Screen.width, height=Screen.height, quality=QualitySettings.names[QualitySettings.GetQualityLevel()],
                previousVSync=vsync, scene=SceneManager.GetActiveScene().path, state=session.State.ToString(),
                hits, target, position=look.transform.position.ToString("F3"), forward=look.transform.forward.ToString("F3"),
                first,last,markers=markerNames.OrderBy(x=>x).ToArray(), rows
            };
            File.WriteAllText(Path.Combine(directory, label + ".json"), JsonConvert.SerializeObject(result, Formatting.Indented));
            return new {label, first,last, frames=rows.Count,hits,target, markers=result.markers, firstFrame=rows.First()};
        }
        finally
        {
            ProfilerDriver.enabled = false;
            session.ReturnToMainMenu();
            Application.runInBackground = background;
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = targetRate;
        }
    }

    public static async Task<object> Smoke()
    {
        Application.runInBackground = true;
        var session = UnityEngine.Object.FindAnyObjectByType<GameLifetimeScope>().Container.Resolve<GameSessionController>();
        session.StartGame();
        await WaitFrames(4);
        if (session.State != GameSessionState.Playing) throw new Exception("Start");
        session.PauseGame();
        if (session.State != GameSessionState.Paused) throw new Exception("Pause");
        await WaitFrames(4);
        session.ResumeGame();
        if (session.State != GameSessionState.Playing) throw new Exception("Resume");
        session.ReturnToMainMenu();
        if (session.State != GameSessionState.MainMenu) throw new Exception("Return to menu");
        return new {start=true,pause=true,resume=true,stop=true};
    }
}
