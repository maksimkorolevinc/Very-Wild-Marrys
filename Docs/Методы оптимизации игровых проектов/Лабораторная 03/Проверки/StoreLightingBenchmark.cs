#if STORE_LIGHTING_LAB
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using Debugging;
using GameFlow;
using VContainer;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GraphicsPractice
{
    public sealed class StoreLightingBenchmark : MonoBehaviour
    {
        private const int WarmupFrames = 96;
        private const int Frames = 160;
        private const int Repeats = 3;
        private static readonly Vector3 CameraPosition = new(-16.28f, 2.82f, -26.72f);
        private static readonly Vector3 CameraTarget = new(-12.45f, 2.75f, -20f);

        [Serializable] private sealed class Sample
        {
            public string mode;
            public int repeat, maps, mapped, realtimeShadows;
            public double[] frameMs, gpuMs;
            public long triangles;
        }

        [Serializable] private sealed class Result
        {
            public string scene, unity, cpu, gpu, api, renderPipeline, lightmapsMode;
            public int width, height, maps, mappedRenderers, bakedLights, mixedLights, realtimeLights, substitutedAreaLights;
            public Vector3 cameraPosition, cameraTarget;
            public float fov;
            public string[] textureNames, textures;
            public List<Sample> samples = new();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Attach()
        {
            if (SceneManager.GetActiveScene().name != "Store") return;
            new GameObject("Store lighting benchmark").AddComponent<StoreLightingBenchmark>();
        }

        private IEnumerator Start()
        {
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "StoreLightingEvidence"));
            Directory.CreateDirectory(directory);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            AudioListener.pause = true;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            Scene store = SceneManager.GetActiveScene();
            yield return null;

            T[] Found<T>() where T : Component => store.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

            var scope = FindAnyObjectByType<GameLifetimeScope>();
            if (scope == null || scope.Container == null) throw new InvalidOperationException("Store scope unavailable.");
            var session = scope.Container.Resolve<GameSessionController>();
            var debug = scope.Container.Resolve<RuntimeDebugActions>();
            debug.SetEncounterAutomatic(false);
            debug.SetEventAutomatic(false);
            debug.SetTruckAutomatic(false);
            double ready = Time.realtimeSinceStartupAsDouble + 10;
            while (session.State != GameSessionState.Playing && Time.realtimeSinceStartupAsDouble < ready) yield return null;
            if (session.State == GameSessionState.MainMenu) session.StartGame();
            if (session.State != GameSessionState.Playing) throw new InvalidOperationException("The Store session did not start.");
            session.PauseGame();
            if (session.State != GameSessionState.Paused) throw new InvalidOperationException("Store pause failed.");
            Time.timeScale = 0;
            foreach (var overlay in Found<RuntimeDebugOverlay>())
            {
                overlay.SetVisible(false);
                overlay.enabled = false;
            }
            foreach (var camera in Found<Camera>()) camera.enabled = false;
            foreach (var canvas in Found<Canvas>()) canvas.enabled = false;
            foreach (var animator in Found<Animator>()) animator.enabled = false;
            var view = new GameObject("Fixed store camera").AddComponent<Camera>();
            view.transform.SetPositionAndRotation(CameraPosition, Quaternion.LookRotation(CameraTarget - CameraPosition));
            view.fieldOfView = 62f;
            view.nearClipPlane = .04f;
            view.farClipPlane = 110f;
            view.allowHDR = true;
            view.clearFlags = CameraClearFlags.Skybox;

            // The saved scene loads its original LightingData.asset through the normal Player path.
            var maps = LightmapSettings.lightmaps;
            var probes = LightmapSettings.lightProbes;
            var mapMode = LightmapSettings.lightmapsMode;
            var renderers = Found<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            int[] indices = renderers.Select(r => r.lightmapIndex).ToArray();
            Vector4[] offsets = renderers.Select(r => r.lightmapScaleOffset).ToArray();
            var probeModes = renderers.Select(r => r.lightProbeUsage).ToArray();
            var lights = Found<Light>().Where(l => l.enabled && l.gameObject.activeInHierarchy).ToArray();
            var bakeModes = lights.Select(l => l.bakingOutput.lightmapBakeType).ToArray();
            var shadows = lights.Select(l => l.shadows).ToArray();
            int mapped = indices.Count(i => i >= 0 && i < maps.Length);
            if (maps.Length == 0 || mapped == 0 || !maps.Any(m => m.lightmapColor != null))
                throw new InvalidOperationException("The original Store lighting failed to load.");

            var substitutions = new List<Light>();
            foreach (var light in lights)
                if (light.type == LightType.Rectangle || light.type == LightType.Disc)
                    substitutions.Add(SpotFor(light, view.transform));
            var result = new Result {
                scene = store.path, unity = Application.unityVersion, cpu = SystemInfo.processorType,
                gpu = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(),
                renderPipeline = GraphicsSettings.currentRenderPipeline?.name, lightmapsMode = mapMode.ToString(),
                cameraPosition = CameraPosition, cameraTarget = CameraTarget, fov = view.fieldOfView,
                maps = maps.Length, mappedRenderers = mapped, bakedLights = bakeModes.Count(t=>t==LightmapBakeType.Baked),
                mixedLights = bakeModes.Count(t=>t==LightmapBakeType.Mixed),
                realtimeLights = bakeModes.Count(t=>t==LightmapBakeType.Realtime), substitutedAreaLights = substitutions.Count,
                textureNames = maps.Select(m => m.lightmapColor ? m.lightmapColor.name : "").ToArray(),
                textures = maps.Select(m => m.lightmapColor ? $"{m.lightmapColor.width}x{m.lightmapColor.height}" : "").ToArray()
            };

            using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            if (!triangles.Valid) throw new InvalidOperationException("Triangle counter unavailable.");
            for (int i = 0; i < 160; i++) { FrameTimingManager.CaptureFrameTimings(); yield return null; }
            result.width = Screen.width;
            result.height = Screen.height;
            if (result.width != 1280 || result.height != 720)
                throw new InvalidOperationException($"Wrong resolution {result.width}x{result.height}.");

            string[] names = { "StoreBaked", "StoreRealtime", "StoreRealtimeShadows" };
            for (int repeat = 0; repeat < Repeats; repeat++)
            for (int slot = 0; slot < 3; slot++)
            {
                int mode = (repeat + slot) % 3;
                if (session.State != GameSessionState.Paused || Time.timeScale != 0) throw new InvalidOperationException("Store resumed during the benchmark.");
                ApplyMode(mode);
                for (int i = 0; i < WarmupFrames; i++) { FrameTimingManager.CaptureFrameTimings(); yield return null; }
                var frames = new double[Frames];
                var gpu = new List<double>(Frames);
                var counts = new long[Frames];
                var sample = new FrameTiming[1];
                ulong previous = 0;
                for (int i = 0; i < Frames; i++)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    frames[i] = Time.unscaledDeltaTime * 1000.0;
                    counts[i] = triangles.LastValue;
                    if (FrameTimingManager.GetLatestTimings(1, sample) != 0 &&
                        sample[0].gpuFrameTime > 0 && (sample[0].frameStartTimestamp == 0 || sample[0].frameStartTimestamp != previous))
                    {
                        previous = sample[0].frameStartTimestamp;
                        gpu.Add(sample[0].gpuFrameTime);
                    }
                }
                if (gpu.Count < Frames / 2) throw new InvalidOperationException("Insufficient GPU timings.");
                Array.Sort(counts);
                result.samples.Add(new Sample { mode = names[mode], repeat = repeat, frameMs = frames, gpuMs = gpu.ToArray(),
                    triangles = counts[Frames/2], maps = LightmapSettings.lightmaps.Length,
                    mapped = renderers.Count(r => r.lightmapIndex >= 0 && r.lightmapIndex < LightmapSettings.lightmaps.Length),
                    realtimeShadows = lights.Concat(substitutions).Count(l => l.enabled && l.shadows != LightShadows.None &&
                        l.bakingOutput.lightmapBakeType != LightmapBakeType.Baked)
                });
                if (repeat == 0)
                {
                    string image = Path.Combine(directory, names[mode] + ".png");
                    if (File.Exists(image)) File.Delete(image);
                    ScreenCapture.CaptureScreenshot(image);
                    for (int i = 0; i < 48 && !File.Exists(image); i++) yield return null;
                    if (!File.Exists(image)) throw new IOException("Screenshot was not written.");
                }
            }

            File.WriteAllText(Path.Combine(directory, "StoreLighting.json"), JsonUtility.ToJson(result, true));
            File.WriteAllText(Path.Combine(directory, "Complete.txt"), "Store lighting benchmark completed.");
            Application.Quit();

            void ApplyMode(int mode)
            {
                bool baked = mode == 0;
                LightmapSettings.lightmapsMode = mapMode;
                LightmapSettings.lightmaps = baked ? maps : Array.Empty<LightmapData>();
                LightmapSettings.lightProbes = baked ? probes : null;
                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].lightmapIndex = baked ? indices[i] : -1;
                    renderers[i].lightmapScaleOffset = offsets[i];
                    renderers[i].lightProbeUsage = baked ? probeModes[i] : LightProbeUsage.Off;
                }
                for (int i = 0; i < lights.Length; i++)
                {
                    lights[i].enabled = baked || bakeModes[i] != LightmapBakeType.Baked;
                    lights[i].shadows = baked ? shadows[i] : mode == 2 ? LightShadows.Hard : LightShadows.None;
                }
                foreach (var spot in substitutions)
                {
                    spot.enabled = !baked;
                    spot.shadows = mode == 2 ? LightShadows.Hard : LightShadows.None;
                }
            }
        }

        private static Light SpotFor(Light source, Transform owner)
        {
            var emitter = new GameObject("Realtime equivalent of " + source.name).AddComponent<Light>();
            emitter.transform.SetParent(owner, true);
            emitter.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            emitter.type = LightType.Spot;
            emitter.color = source.color;
            emitter.useColorTemperature = source.useColorTemperature;
            emitter.colorTemperature = source.colorTemperature;
            emitter.range = source.range;
            // Store contains a paired Spot (25.38) for one of its Rectangle fixtures (10).
            emitter.intensity = source.intensity * 2.538f;
            emitter.spotAngle = 115f;
            emitter.innerSpotAngle = 85f;
            emitter.shadowBias = source.shadowBias;
            emitter.shadowNormalBias = source.shadowNormalBias;
            emitter.enabled = false;
            return emitter;
        }
    }
}
#endif


