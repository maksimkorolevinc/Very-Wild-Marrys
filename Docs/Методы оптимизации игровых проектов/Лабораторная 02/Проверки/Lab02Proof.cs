using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Core;
using Debugging;
using GameFlow;
using Infrastructure.Unity.Actors;
using Newtonsoft.Json;
using Orders;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public static class Lab02Proof
{
    private const string Key = "StoreAudio/CustomerAngry";
    private const string Prefab = "Assets/Game/Actors/Content/Customer/Customer.prefab";

    private static T Field<T>(object value, string name) =>
        (T)value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task Until(Func<bool> ready, double duration = 8)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + duration;
        while (!ready() && Time.realtimeSinceStartupAsDouble < deadline)
            await Awaitable.NextFrameAsync();
        Check(ready(), "Timed out waiting for expected state.");
    }

    private static ActorAudioFeedback CopyFeedback(ActorAudioFeedback template, AudioService audio, string name)
    {
        var instance = new GameObject(name).AddComponent<ActorAudioFeedback>();
        EditorUtility.CopySerializedManagedFieldsOnly(template, instance);
        instance.transform.position = Camera.main.transform.position + Camera.main.transform.forward;
        instance.Construct(audio);
        return instance;
    }

    public static async Task<object> Run(string outputDirectory)
    {
        Check(Application.isPlaying && SceneManager.GetActiveScene().name == "Store", "Play Mode in saved Store required.");
        var scope = UnityEngine.Object.FindAnyObjectByType<GameLifetimeScope>();
        var session = scope.Container.Resolve<GameSessionController>();
        var audio = scope.Container.Resolve<AudioService>();
        var events = scope.Container.Resolve<IDomainEventBus>();
        var debug = scope.Container.Resolve<RuntimeDebugActions>();
        var view = UnityEngine.Object.FindAnyObjectByType<ActionFeedbackView>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        var feedback = prefab.GetComponentInChildren<ActorAudioFeedback>(true);
        var loaded = Field<Dictionary<string, AudioClip>>(audio, "deferredClips");
        var pending = Field<Dictionary<string, ResourceRequest>>(audio, "pendingClips");
        var previousBackground = Application.runInBackground;
        var sample = new SerializedObject(feedback);
        Check(sample.FindProperty("angrySound.clip").objectReferenceValue == null &&
            sample.FindProperty("angrySound.deferredClipPath").stringValue == Key, "Unexpected prefab audio key.");

        ActorAudioFeedback first = null, second = null;
        SoundEmitter active = null;
        IDisposable probe = null;
        Application.runInBackground = true;
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        try
        {
            if (session.State != GameSessionState.MainMenu) session.ReturnToMainMenu();
            session.StartGame();
            debug.SetEncounterAutomatic(false);
            debug.SetTruckAutomatic(false);
            debug.SetEventAutomatic(false);
            debug.FreezeStress(true);
            UnityEngine.Object.FindAnyObjectByType<RuntimeDebugOverlay>()?.SetVisible(false);
            await Awaitable.NextFrameAsync();

            int coldCache = loaded.Count, coldPending = pending.Count;
            Check(!loaded.ContainsKey(Key) && !pending.ContainsKey(Key), "The service started with a warm angry clip.");
            int poolCountBefore = audio.GetComponentsInChildren<SoundEmitter>(true).Length;
            first = CopyFeedback(feedback, audio, "Lab first sound caller");
            second = CopyFeedback(feedback, audio, "Lab second sound caller");
            var dataFirst = Field<SoundData>(first, "angrySound");
            var dataSecond = Field<SoundData>(second, "angrySound");
            var begin = Time.realtimeSinceStartupAsDouble;
            first.PlayAngry();
            var original = pending[Key];
            second.PlayAngry();
            int sharedRequestCount = pending.Count;
            Check(sharedRequestCount == 1 && ReferenceEquals(original, pending[Key]), "A duplicate native resource request was started.");
            first.enabled = false;

            SoundEmitter Playing() => audio.GetComponentsInChildren<SoundEmitter>(true)
                .FirstOrDefault(e => e.gameObject.activeInHierarchy && ReferenceEquals(e.Data, dataSecond));
            await Until(() => loaded.ContainsKey(Key) && !pending.ContainsKey(Key) && Playing()?.GetComponent<AudioSource>().isPlaying == true);
            active = Playing();
            double coldMs = (Time.realtimeSinceStartupAsDouble - begin) * 1000;
            var clip = loaded[Key];
            Check(clip.loadState == AudioDataLoadState.Loaded &&
                active.GetComponent<AudioSource>().isPlaying &&
                !audio.Counts.TryGetValue(dataFirst, out int cancelledCount), "Playback or disabled request did not behave as expected.");
            var rentedEmitter = active;
            int poolAfterFirst = audio.GetComponentsInChildren<SoundEmitter>(true).Length;
            active.Stop();
            Check(!active.gameObject.activeSelf, "The first emitter was not returned to the pool.");

            second.PlayAngry();
            active = Playing();
            Check(active != null && ReferenceEquals(active, rentedEmitter) &&
                ReferenceEquals(clip, active.GetComponent<AudioSource>().clip) && !pending.ContainsKey(Key) &&
                audio.GetComponentsInChildren<SoundEmitter>(true).Length == poolAfterFirst,
                "Warm playback did not reuse the existing clip and emitter.");
            int warmPending = pending.Count;
            int warmCache = loaded.Count;
            bool reused = ReferenceEquals(active, rentedEmitter);
            active.Stop();

            int notifications = 0, shownBefore = view.ShowCount;
            probe = events.Subscribe<DeskRequestCompletedEvent>(evt => { if (evt.Success) notifications++; });
            events.Publish(new DeskRequestCompletedEvent(default, true));
            Check(view.ShowCount == shownBefore + 1 && view.IsVisible && view.LastResult == ActionFeedbackResult.Success && notifications == 1,
                "The Store view did not receive the completed order event.");

            Directory.CreateDirectory(outputDirectory);
            string shot = Path.Combine(outputDirectory, "Observer.png");
            if (File.Exists(shot)) File.Delete(shot);
            double screenshotAt = Time.realtimeSinceStartupAsDouble + .32;
            await Until(() => Time.realtimeSinceStartupAsDouble >= screenshotAt);
            ScreenCapture.CaptureScreenshot(shot);
            await Until(() => File.Exists(shot) && new FileInfo(shot).Length > 20000);
            probe.Dispose();
            events.Publish(new DeskRequestCompletedEvent(default, true));
            Check(notifications == 1 && view.ShowCount == shownBefore + 2,
                "Disposal or Store event subscription did not behave as expected.");
            var proof = new { scene = SceneManager.GetActiveScene().path, editor = Application.unityVersion,
                resource = Key, clip = clip.name, coldCache, coldPending, sharedRequestCount, warmedCache = warmCache,
                warmPending, firstRequestToPlaybackMs = coldMs, cancelledPlayback = true,
                poolCountBefore, poolCountAfterFirst = poolAfterFirst,
                reusedEmitter = reused, observerBefore = shownBefore, observerAfter = view.ShowCount,
                probeNotifications = notifications, capture = "Observer.png" };
            File.WriteAllText(Path.Combine(outputDirectory, "Проверка.json"), JsonConvert.SerializeObject(proof, Formatting.Indented));
            return proof;
        }
        finally
        {
            active?.Stop();
            probe?.Dispose();
            if (first != null) UnityEngine.Object.Destroy(first.gameObject);
            if (second != null) UnityEngine.Object.Destroy(second.gameObject);
            session.ReturnToMainMenu();
            Application.runInBackground = previousBackground;
        }
    }
}

