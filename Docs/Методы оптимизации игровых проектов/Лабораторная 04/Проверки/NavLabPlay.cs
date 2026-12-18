using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NavigationPractice;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class NavLabPlay
{
    private const string Folder = "Assets/Game/Actors/NavigationLab";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task Until(Func<bool> condition, double seconds)
    {
        double end = Time.realtimeSinceStartupAsDouble + seconds;
        while (!condition() && Time.realtimeSinceStartupAsDouble < end)
            await Awaitable.NextFrameAsync();
        Check(condition(), "The buyer did not reach the expected state in time.");
    }

    public static async Task<object> Run(string output)
    {
        Check(Application.isPlaying && SceneManager.GetActiveScene().path == Folder + "/NavigationLab.unity",
            "Run against the saved navigation lab scene in Play Mode.");
        Application.runInBackground = true;
        var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        EditorWindow.GetWindow(gameView).Focus();

        var demo = UnityEngine.Object.FindAnyObjectByType<StoreNavigationDemo>();
        Check(demo != null, "Navigation demonstration is missing.");
        var map = new GridMap(AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Store48.txt").text);
        int blocked = Enumerable.Range(0, map.CellCount).First(c => !map.IsWalkable(c));
        demo.ResetDemo();
        int routeSteps = demo.RouteSteps;
        Check(demo.CurrentCell == map.Entrance && routeSteps > 0 && !demo.Arrived, "Expected an initial route to the checkout.");
        Check(!demo.SetGoal(blocked) && demo.RouteSteps == routeSteps, "A blocked tile changed the route.");

        Directory.CreateDirectory(output);
        await Until(() => demo.CurrentCell != map.Entrance, 6);
        await Capture("Маршрут.png");
        await Until(() => demo.Arrived && demo.CurrentCell == map.Checkout, 23);
        int checkout = demo.CurrentCell;
        await Capture("У_цели.png");
        Check(demo.SetGoal(map.Entrance) && demo.RouteSteps == routeSteps, "Could not replan to the start.");
        await Until(() => demo.Arrived && demo.CurrentCell == map.Entrance, 23);

        var result = new { scene = SceneManager.GetActiveScene().path, start = map.Entrance,
            checkout, routeSteps, moved = true, ignoredBlockedTile = true, reachedCheckout = true,
            reachedStartAfterReplan = true, stepsAfterReplan = demo.RouteSteps };
        File.WriteAllText(Path.Combine(output, "PlayMode.json"), JsonConvert.SerializeObject(result, Formatting.Indented));
        return result;

        async Task Capture(string name)
        {
            string image = Path.Combine(output, name);
            if (File.Exists(image)) File.Delete(image);
            ScreenCapture.CaptureScreenshot(image);
            await Until(() => File.Exists(image) && new FileInfo(image).Length > 4000, 8);
        }
    }
}

