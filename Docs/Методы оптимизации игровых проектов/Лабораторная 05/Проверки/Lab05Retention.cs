using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MemoryPractice;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling.Memory;

public static class Lab05Retention
{
    private const string Key = "StoreAudio/CustomerAngry";

    public static async Task<object> Run(string directory, string version)
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required.");
        var lab = UnityEngine.Object.FindAnyObjectByType<AudioMemoryLab>();
        Check(lab != null && lab.Service != null, "The serialized lab must be active.");
        Application.runInBackground = true;
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();

        await Resources.UnloadUnusedAssets();
        var initial = Read(lab.Service, 0);
        Check(initial.clips == 0, "Cold test started with the target already loaded.");
        var cycles = new List<object>();
        bool clean = version == "After";
        for (int i = 1; i <= 3; i++)
        {
            await PlayAndRelease(lab.Service);
            await Awaitable.NextFrameAsync();
            await Resources.UnloadUnusedAssets();
            var row = Read(lab.Service, i);
            if (clean)
                Check(row.clips == 0 && row.sourceReferences == 0 && row.countEntries == 0, "Released state still retains the clip or SoundData.");
            else
                Check(row.clips == 1 && row.sourceReferences == 1 && row.countEntries == i, "Expected the original code to retain a clip and stale entries.");
            cycles.Add(row);
        }
        var result = new { version, initial, cycles, unity = Application.unityVersion };
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, version + ".json"), JsonConvert.SerializeObject(result, Formatting.Indented));

        string path = Path.Combine(directory, version + ".snap");
        var captured = new TaskCompletionSource<bool>();
        MemoryProfiler.TakeSnapshot(path, (_, success) => captured.TrySetResult(success),
            CaptureFlags.NativeObjects | CaptureFlags.ManagedObjects);
        var timeout = Task.Delay(20000);
        bool written = await Task.WhenAny(captured.Task, timeout) == captured.Task && await captured.Task;
        return new { result, snapshot = written && File.Exists(path) ? new FileInfo(path).Length : 0 };
    }

    private static async Task PlayAndRelease(AudioService service)
    {
        ResourceRequest request = Resources.LoadAsync<AudioClip>(Key);
        await request;
        AudioClip clip = request.asset as AudioClip;
        Check(clip != null, "Missing CustomerAngry resource.");
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        double limit = Time.realtimeSinceStartupAsDouble + 6;
        while (clip.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartupAsDouble < limit)
            await Awaitable.NextFrameAsync();
        Check(clip.loadState == AudioDataLoadState.Loaded, "Audio clip did not load.");
        var data = new SoundData { clip = clip, loop = true };
        var handle = service.CreateSound().WithSoundData(data).With2D().WithVolume(0).Play();
        Check(handle.IsPlaying, "The sound must acquire a live pooled emitter.");
        handle.Stop();
        Check(!handle.IsPlaying, "The released handle should be invalid.");
    }

    private static (int iteration, int clips, long clipBytes, int sourceReferences, int countEntries, long totalAllocated) ReadTuple(AudioService service, int iteration)
    {
        var clips = Resources.FindObjectsOfTypeAll<AudioClip>().Where(c => c.name == "CustomerAngry").ToArray();
        var sources = service.GetComponentsInChildren<AudioSource>(true);
        return (iteration, clips.Length, clips.Sum(c => Profiler.GetRuntimeMemorySizeLong(c)),
            sources.Count(s => s.clip != null && s.clip.name == "CustomerAngry"), service.Counts.Count,
            Profiler.GetTotalAllocatedMemoryLong());
    }

    private static Sample Read(AudioService service, int iteration)
    {
        var s = ReadTuple(service, iteration);
        return new Sample { iteration=s.iteration, clips=s.clips, clipBytes=s.clipBytes, sourceReferences=s.sourceReferences, countEntries=s.countEntries, totalAllocated=s.totalAllocated };
    }

    private sealed class Sample { public int iteration, clips, sourceReferences, countEntries; public long clipBytes, totalAllocated; }
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}



