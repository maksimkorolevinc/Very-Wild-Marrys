using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MemoryPractice;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using Stopwatch = System.Diagnostics.Stopwatch;

public static class Lab05Benchmark
{
    private const int Repeats = 7;
    private const int Waves = 4;
    private static readonly ProfilerMarker NewMarker = new("MemoryLab/Instantiate + Destroy");
    private static readonly ProfilerMarker PoolMarker = new("MemoryLab/Get + Release");

    public static async Task<object> Run(string directory)
    {
        var lab = UnityEngine.Object.FindAnyObjectByType<AudioMemoryLab>();
        Check(Application.isPlaying && lab != null, "Play Mode in MemoryLab required.");
        Application.runInBackground = true;
        var audio = lab.Service;
        var directRoot = new GameObject("Direct emitter instances").transform;
        var data = new SoundData();
        var rows = new List<object>();
        try
        {
            foreach (int count in new[] {128, 512})
            {
                var buffer = new SoundEmitter[count];
                var direct = new List<Batch>();
                var pooled = new List<Batch>();
                await BatchRun(false, false);
                await BatchRun(true, false);

                for (int t = 0; t < Repeats; t++)
                {
                    var first = await BatchRun(t % 2 == 0, true);
                    var second = await BatchRun(t % 2 != 0, true);
                    if (first.pool)
                    {
                        pooled.Add(first);
                        direct.Add(second);
                    }
                    else
                    {
                        direct.Add(first);
                        pooled.Add(second);
                    }
                }

                rows.Add(new { count, direct, pooled });

                async Task<Batch> BatchRun(bool usePool, bool measure)
                {
                    double milliseconds = 0;
                    long alloc = 0;
                    long peak = 0;
                    int iterations = measure ? Waves : 1;
                    for (int wave = 0; wave < iterations; wave++)
                    {
                        long started = Stopwatch.GetTimestamp();
                        long bytesBefore = GC.GetAllocatedBytesForCurrentThread();
                        using ((usePool ? PoolMarker : NewMarker).Auto())
                        {
                            for (int i = 0; i < count; i++)
                            {
                                SoundEmitter emitter = usePool ? audio.Get() :
                                    UnityEngine.Object.Instantiate(lab.EmitterPrefab, directRoot);
                                if (usePool && emitter.transform.parent != audio.transform)
                                    emitter.transform.SetParent(audio.transform);
                                emitter.Init(data);
                                buffer[i] = emitter;
                            }
                        }
                        alloc += GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
                        milliseconds += Elapsed(started);
                        if (wave == 0)
                            peak = buffer.Sum(EmitterMemory);
                        started = Stopwatch.GetTimestamp();
                        bytesBefore = GC.GetAllocatedBytesForCurrentThread();
                        using ((usePool ? PoolMarker : NewMarker).Auto())
                        {
                            for (int i = 0; i < count; i++)
                            {
                                if (usePool) audio.ReturnToPool(buffer[i]);
                                else UnityEngine.Object.Destroy(buffer[i].gameObject);
                                buffer[i] = null;
                            }
                        }
                        alloc += GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
                        milliseconds += Elapsed(started);
                        await Awaitable.NextFrameAsync();
                    }
                    var survivors = (usePool ? audio.transform : directRoot).GetComponentsInChildren<SoundEmitter>(true);
                    Check(survivors.Length == (usePool ? count : 0), "Unexpected emitter count after a frame.");
                    Check(survivors.All(s => !s.gameObject.activeInHierarchy && s.Data == null), "Idle emitters retained state.");
                    return new Batch(usePool, milliseconds / iterations, alloc / iterations, peak, survivors.Length, survivors.Sum(EmitterMemory));
                }
            }

            CheckPlayback(audio);
            var textures = new List<object>();
            foreach (string key in new[] { AudioMemoryLab.Original, AudioMemoryLab.Compressed })
            {
                lab.LoadTexture(key);
                await Wait(() => !lab.Busy);
                var texture = lab.Texture;
                Check(texture != null && ResourceTextureCount() == 1, "Expected one loaded experiment texture.");
                for (int frame = 0; frame < 3; frame++) await Awaitable.NextFrameAsync();
                string id = key == AudioMemoryLab.Original ? "RGBA32" : "BC3";
                Check(texture.format == (id == "RGBA32" ? TextureFormat.RGBA32 : TextureFormat.DXT5), "Actual texture format differs from the import setting.");
                textures.Add(new { id, format = texture.format.ToString(), texture.width, texture.height,
                    bytes = Profiler.GetRuntimeMemorySizeLong(texture), readable = texture.isReadable,
                    texture.mipmapCount, loaded = ResourceTextureCount() });
                texture = null;
                string image = Path.Combine(directory, id + ".png");
                if (File.Exists(image)) File.Delete(image);
                ScreenCapture.CaptureScreenshot(image);
                await Wait(() => File.Exists(image) && new FileInfo(image).Length > 4096);
            }

            lab.LoadTexture(null);
            await Wait(() => !lab.Busy);
            int after = ResourceTextureCount();
            Check(after == 0 && lab.Texture == null, "Explicit unload must release both texture variants.");
            var result = new { repeats = Repeats, waves = Waves, rows, textures, after, handleChecks = true,
                unity = Application.unityVersion, cpu = SystemInfo.processorType, gpu = SystemInfo.graphicsDeviceName };
            File.WriteAllText(Path.Combine(directory, "Benchmark.json"), JsonConvert.SerializeObject(result, Formatting.Indented));
            return new { variants = rows.Count * 2, textures, after };
        }
        finally
        {
            UnityEngine.Object.Destroy(directRoot.gameObject);
        }
    }


    private sealed class Batch
    {
        public readonly bool pool;
        public readonly double ms;
        public readonly long gcBytes, peakBytes, idleBytes;
        public readonly int idleObjects;
        public Batch(bool pool, double ms, long gcBytes, long peakBytes, int idleObjects, long idleBytes)
        {
            this.pool = pool;
            this.ms = ms;
            this.gcBytes = gcBytes;
            this.peakBytes = peakBytes;
            this.idleObjects = idleObjects;
            this.idleBytes = idleBytes;
        }
    }

    private static double Elapsed(long start) => (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
    private static long EmitterMemory(SoundEmitter emitter) =>
        Profiler.GetRuntimeMemorySizeLong(emitter.gameObject) + Profiler.GetRuntimeMemorySizeLong(emitter.transform) +
        Profiler.GetRuntimeMemorySizeLong(emitter) + Profiler.GetRuntimeMemorySizeLong(emitter.GetComponent<AudioSource>());

    private static int ResourceTextureCount() => Resources.FindObjectsOfTypeAll<Texture2D>()
        .Count(t => t.name == "BoxesRGBA32" || t.name == "BoxesBC3");

    private static void CheckPlayback(AudioService service)
    {
        var clip = AudioClip.Create("Memory Lab handle test", 22050, 1, 22050, false);
        var sound = new SoundData { clip = clip, loop = true };
        var first = service.CreateSound().WithSoundData(sound).WithVolume(0).Play();
        var second = service.CreateSound().WithSoundData(sound).WithVolume(0).Play();
        Check(first.IsPlaying && second.IsPlaying && service.Counts[sound] == 2, "Two acquired sounds expected.");
        first.Stop();
        Check(!first.IsPlaying && second.IsPlaying && service.Counts[sound] == 1, "Only one instance should be returned.");
        var replacement = service.CreateSound().WithSoundData(sound).WithVolume(0).Play();
        first.Stop();
        first.SetPaused(true);
        Check(replacement.IsPlaying, "A stale handle affected a reused emitter.");
        second.Stop();
        replacement.Stop();
        Check(!service.Counts.ContainsKey(sound), "The last return must remove the entry.");
        UnityEngine.Object.Destroy(clip);
    }

    private static async Task Wait(Func<bool> predicate)
    {
        double limit = Time.realtimeSinceStartupAsDouble + 8;
        while (!predicate() && Time.realtimeSinceStartupAsDouble < limit)
            await Awaitable.NextFrameAsync();
        Check(predicate(), "Timed out in texture or capture scenario.");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}



