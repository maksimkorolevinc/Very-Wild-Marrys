using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Debugging;
using GameFlow;
using Unity.Cinemachine;
using Unity.Profiling;
using Unity.Profiling.Memory;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using VContainer;

namespace Debugging
{
    /// <summary>
    /// Deterministic release/development benchmark runner activated ONLY via command-line flag
    /// (-vwb-benchmark &lt;outputDir&gt;). Zero runtime overhead when flag is absent.
    /// </summary>
    public sealed class CourseworkBenchmarkRunner : MonoBehaviour
    {
        private struct WaypointSegment
        {
            public string Name;
            public Vector3 StartPos;
            public Vector3 StartEuler;
            public Vector3 EndPos;
            public Vector3 EndEuler;
            public float DurationSeconds;
            public string ScreenshotFile;
        }

        private static readonly WaypointSegment[] Route =
        {
            new WaypointSegment
            {
                Name = "exterior_facade",
                StartPos = new Vector3(6.5f, 4.2f, -16.5f),
                StartEuler = new Vector3(10f, 240f, 0f),
                EndPos = new Vector3(-6.0f, 3.8f, -19.5f),
                EndEuler = new Vector3(8f, 255f, 0f),
                DurationSeconds = 3.5f,
                ScreenshotFile = "view_01_exterior.png"
            },
            new WaypointSegment
            {
                Name = "sales_hall_desk",
                StartPos = new Vector3(-14.5f, 3.7f, -26.5f),
                StartEuler = new Vector3(10f, 310f, 0f),
                EndPos = new Vector3(-21.5f, 3.7f, -24.5f),
                EndEuler = new Vector3(12f, 335f, 0f),
                DurationSeconds = 3.5f,
                ScreenshotFile = "view_02_sales_hall.png"
            },
            new WaypointSegment
            {
                Name = "fitting_rooms_mirrors",
                StartPos = new Vector3(-23.0f, 3.5f, -23.0f),
                StartEuler = new Vector3(5f, 340f, 0f),
                EndPos = new Vector3(-29.0f, 3.5f, -21.2f),
                EndEuler = new Vector3(6f, 355f, 0f),
                DurationSeconds = 3.5f,
                ScreenshotFile = "view_03_fitting_mirrors.png"
            },
            new WaypointSegment
            {
                Name = "warehouse_corridor",
                StartPos = new Vector3(-16.5f, 3.7f, -28.0f),
                StartEuler = new Vector3(10f, 125f, 0f),
                EndPos = new Vector3(-8.5f, 3.7f, -30.5f),
                EndEuler = new Vector3(10f, 100f, 0f),
                DurationSeconds = 3.5f,
                ScreenshotFile = "view_04_warehouse.png"
            }
        };

        private static double _afterAssembliesMs;
        private static bool _active;
        private static string _outputDir;
        private static string _runLabel = "run_01";
        private static bool _captureProfile;
        private static bool _captureScreenshots;

        private double _firstFrameRealtimeMs = -1;
        private double _sceneReloadMs = -1;

        private ProfilerRecorder _gcAllocRecorder;
        private ProfilerRecorder _gcAllocCountRecorder;
        private ProfilerRecorder _setPassRecorder;
        private ProfilerRecorder _drawCallsRecorder;
        private ProfilerRecorder _batchesRecorder;
        private ProfilerRecorder _trianglesRecorder;
        private ProfilerRecorder _verticesRecorder;
        private ProfilerRecorder _totalUsedMemRecorder;
        private ProfilerRecorder _totalReservedMemRecorder;
        private ProfilerRecorder _textureMemRecorder;
        private ProfilerRecorder _meshMemRecorder;
        private ProfilerRecorder _gfxMemRecorder;
        private ProfilerRecorder _audioMemRecorder;
        private ProfilerRecorder _gcUsedMemRecorder;

        private readonly FrameTiming[] _frameTimings = new FrameTiming[1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void OnAfterAssembliesLoaded()
        {
            _afterAssembliesMs = Time.realtimeSinceStartupAsDouble * 1000.0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnBeforeSceneLoad()
        {
            string[] args = Environment.GetCommandLineArgs();
            _active = false;
            _outputDir = null;
            _runLabel = "run_01";
            _captureProfile = false;
            _captureScreenshots = false;

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-vwb-benchmark", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    _active = true;
                    _outputDir = args[i + 1];
                    i++;
                }
                else if (string.Equals(args[i], "-vwb-run", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    _runLabel = args[i + 1];
                    i++;
                }
                else if (string.Equals(args[i], "-vwb-profile", StringComparison.OrdinalIgnoreCase))
                {
                    _captureProfile = true;
                }
                else if (string.Equals(args[i], "-vwb-screenshots", StringComparison.OrdinalIgnoreCase))
                {
                    _captureScreenshots = true;
                }
            }

            if (!_active || string.IsNullOrWhiteSpace(_outputDir))
                return;

            var go = new GameObject("__CourseworkBenchmarkRunner__");
            DontDestroyOnLoad(go);
            go.AddComponent<CourseworkBenchmarkRunner>();
        }

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        }

        private void Start()
        {
            _firstFrameRealtimeMs = Time.realtimeSinceStartupAsDouble * 1000.0;
            StartCoroutine(RunBenchmarkCoroutine());
        }

        private void StartRecorders()
        {
            _gcAllocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _gcAllocCountRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count");
            _setPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _drawCallsRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _batchesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _verticesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            _totalUsedMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _totalReservedMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");
            _textureMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            _meshMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Mesh Memory");
            _gfxMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            _audioMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Audio Used Memory");
            _gcUsedMemRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
        }

        private void DisposeRecorders()
        {
            _gcAllocRecorder.Dispose();
            _gcAllocCountRecorder.Dispose();
            _setPassRecorder.Dispose();
            _drawCallsRecorder.Dispose();
            _batchesRecorder.Dispose();
            _trianglesRecorder.Dispose();
            _verticesRecorder.Dispose();
            _totalUsedMemRecorder.Dispose();
            _totalReservedMemRecorder.Dispose();
            _textureMemRecorder.Dispose();
            _meshMemRecorder.Dispose();
            _gfxMemRecorder.Dispose();
            _audioMemRecorder.Dispose();
            _gcUsedMemRecorder.Dispose();
        }

        private IEnumerator RunBenchmarkCoroutine()
        {
            Directory.CreateDirectory(_outputDir);
            StartRecorders();

            // Wait for Store scene and DI container initialization.
            for (int i = 0; i < 15; i++)
                yield return null;

            UnityEngine.Random.InitState(2026);

            var scope = FindAnyObjectByType<GameLifetimeScope>();
            if (scope != null)
            {
                var session = scope.Container.Resolve<GameSessionController>();
                var debug = scope.Container.Resolve<RuntimeDebugActions>();
                session?.StartGame();
                if (debug != null)
                {
                    debug.SetEncounterAutomatic(false);
                    debug.SetEventAutomatic(false);
                    debug.SetTruckAutomatic(false);
                    debug.FreezeReputation(true);
                    debug.FreezeStress(true);
                }
            }

            var overlay = FindAnyObjectByType<RuntimeDebugOverlay>();
            if (overlay != null)
                overlay.SetVisible(false);

            var lookController = FindAnyObjectByType<PlayerLookController>();
            if (lookController != null)
                lookController.enabled = false;

            var feel = FindAnyObjectByType<FPCameraFeel>();
            if (feel != null)
                feel.allEffectsEnabled = false;

            // Let session transition settle.
            for (int i = 0; i < 45; i++)
                yield return null;

            var mainCam = Camera.main;
            if (mainCam == null)
            {
                var look = FindAnyObjectByType<PlayerLookDetector>();
                if (look != null)
                    mainCam = look.GetComponent<Camera>();
            }

            if (mainCam != null)
            {
                var brain = mainCam.GetComponent<CinemachineBrain>();
                if (brain != null)
                    brain.enabled = false;
            }

            foreach (var moveCam in FindObjectsByType<MoveCamera>())
                moveCam.enabled = false;

            // Warmup on first point.
            if (mainCam != null)
                mainCam.transform.SetPositionAndRotation(Route[0].StartPos, Quaternion.Euler(Route[0].StartEuler));

            for (int i = 0; i < 30; i++)
                yield return null;

            string profilerRawPath = null;
            if (_captureProfile && UnityEngine.Debug.isDebugBuild)
            {
                profilerRawPath = Path.Combine(_outputDir, $"profiler_{_runLabel}.raw");
                Profiler.logFile = profilerRawPath;
                Profiler.enableBinaryLog = true;
                Profiler.enabled = true;
            }

            int gc0Start = GC.CollectionCount(0);
            int gc1Start = GC.CollectionCount(1);
            int gc2Start = GC.CollectionCount(2);

            var allFrameMs = new List<double>(4096);
            var allCpuMs = new List<double>(4096);
            var allGpuMs = new List<double>(4096);
            var allGcAllocBytes = new List<long>(4096);
            var allGcAllocCount = new List<long>(4096);
            var allDrawCalls = new List<long>(4096);
            var allBatches = new List<long>(4096);
            var allSetPass = new List<long>(4096);
            var allTriangles = new List<long>(4096);
            var allVertices = new List<long>(4096);

            long peakTotalAllocated = 0;
            long peakTotalReserved = 0;
            long peakMonoUsed = 0;
            long peakTotalUsedRec = 0;
            long peakTextureMem = 0;
            long peakMeshMem = 0;
            long peakGfxMem = 0;
            long peakAudioMem = 0;
            long peakGcUsedMem = 0;

            var segmentSummaries = new List<string>();

            for (int s = 0; s < Route.Length; s++)
            {
                var seg = Route[s];
                float elapsed = 0f;
                bool shotTaken = false;

                var segFrameMs = new List<double>(1024);
                var segCpuMs = new List<double>(1024);
                var segGpuMs = new List<double>(1024);
                var segDrawCalls = new List<long>(1024);
                var segBatches = new List<long>(1024);
                var segSetPass = new List<long>(1024);
                var segTris = new List<long>(1024);
                var segGcAlloc = new List<long>(1024);

                while (elapsed < seg.DurationSeconds)
                {
                    float t = Mathf.Clamp01(elapsed / seg.DurationSeconds);
                    if (mainCam != null)
                    {
                        Vector3 pos = Vector3.Lerp(seg.StartPos, seg.EndPos, t);
                        Quaternion rot = Quaternion.Slerp(Quaternion.Euler(seg.StartEuler), Quaternion.Euler(seg.EndEuler), t);
                        mainCam.transform.SetPositionAndRotation(pos, rot);
                    }

                    yield return null;

                    if (_captureScreenshots && !shotTaken && t >= 0.45f)
                    {
                        shotTaken = true;
                        string shotPath = Path.Combine(_outputDir, seg.ScreenshotFile);
                        ScreenCapture.CaptureScreenshot(shotPath);
                        yield return null;
                        // Skip the screenshot frame from timing stats to keep measurements clean.
                        elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        continue;
                    }

                    double dtMs = Time.unscaledDeltaTime * 1000.0;
                    allFrameMs.Add(dtMs);
                    segFrameMs.Add(dtMs);

                    FrameTimingManager.CaptureFrameTimings();
                    uint count = FrameTimingManager.GetLatestTimings(1, _frameTimings);
                    if (count > 0)
                    {
                        if (_frameTimings[0].cpuFrameTime > 0.0)
                        {
                            allCpuMs.Add(_frameTimings[0].cpuFrameTime);
                            segCpuMs.Add(_frameTimings[0].cpuFrameTime);
                        }
                        if (_frameTimings[0].gpuFrameTime > 0.0)
                        {
                            allGpuMs.Add(_frameTimings[0].gpuFrameTime);
                            segGpuMs.Add(_frameTimings[0].gpuFrameTime);
                        }
                    }

                    if (_gcAllocRecorder.Valid)
                    {
                        long v = _gcAllocRecorder.LastValue;
                        allGcAllocBytes.Add(v);
                        segGcAlloc.Add(v);
                    }
                    if (_gcAllocCountRecorder.Valid)
                        allGcAllocCount.Add(_gcAllocCountRecorder.LastValue);
                    if (_drawCallsRecorder.Valid)
                    {
                        long v = _drawCallsRecorder.LastValue;
                        allDrawCalls.Add(v);
                        segDrawCalls.Add(v);
                    }
                    if (_batchesRecorder.Valid)
                    {
                        long v = _batchesRecorder.LastValue;
                        allBatches.Add(v);
                        segBatches.Add(v);
                    }
                    if (_setPassRecorder.Valid)
                    {
                        long v = _setPassRecorder.LastValue;
                        allSetPass.Add(v);
                        segSetPass.Add(v);
                    }
                    if (_trianglesRecorder.Valid)
                    {
                        long v = _trianglesRecorder.LastValue;
                        allTriangles.Add(v);
                        segTris.Add(v);
                    }
                    if (_verticesRecorder.Valid)
                        allVertices.Add(_verticesRecorder.LastValue);

                    peakTotalAllocated = Math.Max(peakTotalAllocated, Profiler.GetTotalAllocatedMemoryLong());
                    peakTotalReserved = Math.Max(peakTotalReserved, Profiler.GetTotalReservedMemoryLong());
                    peakMonoUsed = Math.Max(peakMonoUsed, Profiler.GetMonoUsedSizeLong());
                    if (_totalUsedMemRecorder.Valid) peakTotalUsedRec = Math.Max(peakTotalUsedRec, _totalUsedMemRecorder.LastValue);
                    if (_textureMemRecorder.Valid) peakTextureMem = Math.Max(peakTextureMem, _textureMemRecorder.LastValue);
                    if (_meshMemRecorder.Valid) peakMeshMem = Math.Max(peakMeshMem, _meshMemRecorder.LastValue);
                    if (_gfxMemRecorder.Valid) peakGfxMem = Math.Max(peakGfxMem, _gfxMemRecorder.LastValue);
                    if (_audioMemRecorder.Valid) peakAudioMem = Math.Max(peakAudioMem, _audioMemRecorder.LastValue);
                    if (_gcUsedMemRecorder.Valid) peakGcUsedMem = Math.Max(peakGcUsedMem, _gcUsedMemRecorder.LastValue);

                    elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                }

                segmentSummaries.Add(BuildSegmentJson(seg.Name, segFrameMs, segCpuMs, segGpuMs, segDrawCalls, segBatches, segSetPass, segTris, segGcAlloc));
            }

            if (profilerRawPath != null)
            {
                Profiler.enabled = false;
                Profiler.enableBinaryLog = false;
                Profiler.logFile = string.Empty;
            }

            if (_captureProfile)
            {
                bool snapDone = false;
                string snapPath = Path.Combine(_outputDir, $"memory_{_runLabel}.snap");
                MemoryProfiler.TakeSnapshot(snapPath, (path, success) => { snapDone = true; },
                    CaptureFlags.ManagedObjects | CaptureFlags.NativeObjects | CaptureFlags.NativeAllocations);
                float snapWait = 0f;
                while (!snapDone && snapWait < 15f)
                {
                    snapWait += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            int gc0Delta = GC.CollectionCount(0) - gc0Start;
            int gc1Delta = GC.CollectionCount(1) - gc1Start;
            int gc2Delta = GC.CollectionCount(2) - gc2Start;

            // Measure clean async scene load time for Store.
            string activeSceneName = SceneManager.GetActiveScene().name;
            var sw = Stopwatch.StartNew();
            var op = SceneManager.LoadSceneAsync(activeSceneName, LoadSceneMode.Single);
            while (op != null && !op.isDone)
                yield return null;
            yield return null;
            sw.Stop();
            _sceneReloadMs = sw.Elapsed.TotalMilliseconds;

            string json = BuildReportJson(
                allFrameMs, allCpuMs, allGpuMs,
                allGcAllocBytes, allGcAllocCount,
                allDrawCalls, allBatches, allSetPass, allTriangles, allVertices,
                gc0Delta, gc1Delta, gc2Delta,
                peakTotalAllocated, peakTotalReserved, peakMonoUsed,
                peakTotalUsedRec, peakTextureMem, peakMeshMem, peakGfxMem, peakAudioMem, peakGcUsedMem,
                segmentSummaries);

            File.WriteAllText(Path.Combine(_outputDir, $"{_runLabel}.json"), json, Encoding.UTF8);

            DisposeRecorders();
            Application.Quit(0);
        }

        private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static (double avg, double med, double p95, double p99, double min, double max) Stats(List<double> values)
        {
            if (values == null || values.Count == 0)
                return (0, 0, 0, 0, 0, 0);
            var sorted = new List<double>(values);
            sorted.Sort();
            double sum = 0;
            for (int i = 0; i < sorted.Count; i++) sum += sorted[i];
            int n = sorted.Count;
            return (
                sum / n,
                sorted[n / 2],
                sorted[Math.Min(n - 1, (int)(n * 0.95))],
                sorted[Math.Min(n - 1, (int)(n * 0.99))],
                sorted[0],
                sorted[n - 1]
            );
        }

        private static (double avg, long max) LongStats(List<long> values)
        {
            if (values == null || values.Count == 0)
                return (0, 0);
            double sum = 0;
            long max = long.MinValue;
            for (int i = 0; i < values.Count; i++)
            {
                sum += values[i];
                if (values[i] > max) max = values[i];
            }
            return (sum / values.Count, max);
        }

        private static string BuildSegmentJson(
            string name,
            List<double> frameMs, List<double> cpuMs, List<double> gpuMs,
            List<long> drawCalls, List<long> batches, List<long> setPass, List<long> tris, List<long> gcAlloc)
        {
            var fs = Stats(frameMs);
            var cs = Stats(cpuMs);
            var gs = Stats(gpuMs);
            var dc = LongStats(drawCalls);
            var ba = LongStats(batches);
            var sp = LongStats(setPass);
            var tr = LongStats(tris);
            var gc = LongStats(gcAlloc);
            double fps = fs.avg > 0 ? 1000.0 / fs.avg : 0;

            return $"    {{ \"name\": \"{name}\", \"frames\": {frameMs.Count}, \"avgFps\": {F(fps)}, \"frameMsAvg\": {F(fs.avg)}, \"frameMsP95\": {F(fs.p95)}, \"cpuMsAvg\": {F(cs.avg)}, \"gpuMsAvg\": {F(gs.avg)}, \"drawCallsAvg\": {F(dc.avg)}, \"batchesAvg\": {F(ba.avg)}, \"setPassAvg\": {F(sp.avg)}, \"trianglesAvg\": {F(tr.avg)}, \"gcAllocBytesAvg\": {F(gc.avg)} }}";
        }

        private string BuildReportJson(
            List<double> frameMs, List<double> cpuMs, List<double> gpuMs,
            List<long> gcAllocBytes, List<long> gcAllocCount,
            List<long> drawCalls, List<long> batches, List<long> setPass, List<long> tris, List<long> verts,
            int gc0, int gc1, int gc2,
            long peakAlloc, long peakRes, long peakMono,
            long peakUsedRec, long peakTex, long peakMesh, long peakGfx, long peakAudio, long peakGcUsed,
            List<string> segments)
        {
            var fs = Stats(frameMs);
            var cs = Stats(cpuMs);
            var gs = Stats(gpuMs);
            var gcB = LongStats(gcAllocBytes);
            var gcC = LongStats(gcAllocCount);
            var dc = LongStats(drawCalls);
            var ba = LongStats(batches);
            var sp = LongStats(setPass);
            var tr = LongStats(tris);
            var ve = LongStats(verts);
            double avgFps = fs.avg > 0 ? 1000.0 / fs.avg : 0;
            double medFps = fs.med > 0 ? 1000.0 / fs.med : 0;

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"runLabel\": \"{_runLabel}\",");
            sb.AppendLine($"  \"isDevelopmentBuild\": {(UnityEngine.Debug.isDebugBuild ? "true" : "false")},");
            sb.AppendLine($"  \"unityVersion\": \"{Application.unityVersion}\",");
            sb.AppendLine($"  \"gpu\": \"{SystemInfo.graphicsDeviceName.Replace("\"", "'")}\",");
            sb.AppendLine($"  \"cpu\": \"{SystemInfo.processorType.Replace("\"", "'")}\",");
            sb.AppendLine($"  \"ramMb\": {SystemInfo.systemMemorySize},");
            sb.AppendLine($"  \"resolution\": \"{Screen.width}x{Screen.height}\",");
            sb.AppendLine($"  \"framesMeasured\": {frameMs.Count},");
            sb.AppendLine($"  \"afterAssembliesMs\": {F(_afterAssembliesMs)},");
            sb.AppendLine($"  \"startupToFirstFrameMs\": {F(_firstFrameRealtimeMs)},");
            sb.AppendLine($"  \"sceneLoadMs\": {F(_sceneReloadMs)},");
            sb.AppendLine($"  \"avgFps\": {F(avgFps)},");
            sb.AppendLine($"  \"medianFps\": {F(medFps)},");
            sb.AppendLine($"  \"frameMs\": {{ \"avg\": {F(fs.avg)}, \"median\": {F(fs.med)}, \"p95\": {F(fs.p95)}, \"p99\": {F(fs.p99)}, \"min\": {F(fs.min)}, \"max\": {F(fs.max)} }},");
            sb.AppendLine($"  \"cpuFrameMs\": {{ \"samples\": {cpuMs.Count}, \"avg\": {F(cs.avg)}, \"median\": {F(cs.med)}, \"p95\": {F(cs.p95)}, \"max\": {F(cs.max)} }},");
            sb.AppendLine($"  \"gpuFrameMs\": {{ \"samples\": {gpuMs.Count}, \"avg\": {F(gs.avg)}, \"median\": {F(gs.med)}, \"p95\": {F(gs.p95)}, \"max\": {F(gs.max)} }},");
            sb.AppendLine($"  \"gc\": {{ \"allocBytesAvg\": {F(gcB.avg)}, \"allocBytesMax\": {gcB.max}, \"allocCountAvg\": {F(gcC.avg)}, \"gen0Collections\": {gc0}, \"gen1Collections\": {gc1}, \"gen2Collections\": {gc2} }},");
            sb.AppendLine($"  \"rendering\": {{ \"drawCallsAvg\": {F(dc.avg)}, \"drawCallsMax\": {dc.max}, \"batchesAvg\": {F(ba.avg)}, \"batchesMax\": {ba.max}, \"setPassAvg\": {F(sp.avg)}, \"setPassMax\": {sp.max}, \"trianglesAvg\": {F(tr.avg)}, \"trianglesMax\": {tr.max}, \"verticesAvg\": {F(ve.avg)} }},");
            sb.AppendLine($"  \"memoryBytes\": {{ \"peakTotalAllocated\": {peakAlloc}, \"peakTotalReserved\": {peakRes}, \"peakMonoUsed\": {peakMono}, \"peakTotalUsedRecorder\": {peakUsedRec}, \"peakTexture\": {peakTex}, \"peakMesh\": {peakMesh}, \"peakGfx\": {peakGfx}, \"peakAudio\": {peakAudio}, \"peakGcUsed\": {peakGcUsed} }},");
            sb.AppendLine("  \"segments\": [");
            for (int i = 0; i < segments.Count; i++)
                sb.AppendLine(segments[i] + (i + 1 < segments.Count ? "," : ""));
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }
    }
}
