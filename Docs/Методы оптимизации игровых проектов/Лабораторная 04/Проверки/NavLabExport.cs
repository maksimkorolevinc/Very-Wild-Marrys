using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class NavLabExport
{
    private const string Folder = "Assets/Game/Actors/NavigationLab";
    private const string Store = "Assets/Game/Scenes/Game/Store.unity";
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUV";

    public static object Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != Store || scene.isDirty || EditorApplication.isPlaying)
            throw new InvalidOperationException("Open saved Store in the validation project before export.");
        var transforms = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var surface = transforms.Select(t => t.GetComponent<NavMeshSurface>()).First(s => s != null && s.navMeshData != null);
        var filter = new NavMeshQueryFilter { agentTypeID = surface.agentTypeID, areaMask = NavMesh.AllAreas };
        var desk = transforms.Single(t => t.name == "Customer Destination Desk").position;
        var spawn = transforms.Single(t => t.name == "CustomerSpawnPoint (4)").position;
        if (!NavMesh.SamplePosition(desk, out var deskFloor, 2f, filter))
            throw new InvalidOperationException("No baked navigation surface at the checkout.");

        // A rectangular section of the saved Store centered between the checkout and customer spawn.
        var center = (desk + spawn) * 0.5f;
        var origin = new Vector3(center.x - 24, deskFloor.position.y, center.z - 18);
        Directory.CreateDirectory(Folder);
        var results = new List<object>();
        foreach (int width in new[] { 24, 48, 96 })
            results.Add(Export(width, width * 3 / 4, origin, 48f / width, spawn, deskFloor.position, filter));
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return new { source = Store, navmesh = AssetDatabase.GetAssetPath(surface.navMeshData),
            evaluatedArea = "48 x 36", origin = new[] { origin.x, origin.y, origin.z },
            checkout = new[] { deskFloor.position.x, deskFloor.position.y, deskFloor.position.z },
            spawn = new[] { spawn.x, spawn.y, spawn.z }, grids = results };
    }

    private static object Export(int width, int height, Vector3 origin, float step, Vector3 spawn, Vector3 desk, NavMeshQueryFilter filter)
    {
        int size = width * height;
        var flags = new int[size];
        var centers = new Vector3[size];
        var samples = new Vector3[size];
        for (int i = 0; i < size; i++)
        {
            Vector3 center = origin + new Vector3((i % width + .5f) * step, 0, (i / width + .5f) * step);
            centers[i] = center;
            if (!NavMesh.SamplePosition(center, out var hit, 1.3f, filter))
                continue;
            Vector3 offset = hit.position - center;
            if (Mathf.Abs(offset.y) > 1.0f || offset.x * offset.x + offset.z * offset.z > step * step * .04f)
                continue;

            flags[i] = 16;
            samples[i] = hit.position;
        }

        void Link(int a, int b, int direction)
        {
            if (flags[a] == 0 || flags[b] == 0 || Mathf.Abs(samples[a].y - samples[b].y) > .35f ||
                NavMesh.Raycast(samples[a], samples[b], out _, filter) || NavMesh.Raycast(samples[b], samples[a], out _, filter))
                return;

            flags[a] |= 1 << direction;
            flags[b] |= 1 << (direction ^ 1);
        }

        for (int i = 0; i < size; i++)
        {
            if (i % width < width - 1) Link(i, i + 1, 0);
            if (i / width < height - 1) Link(i, i + width, 2);
        }

        int[] offsets = { 1, -1, width, -width };
        var visited = new bool[size];
        int checkout = Enumerable.Range(0, size).Where(i => flags[i] != 0)
            .OrderBy(i => (samples[i] - desk).sqrMagnitude).First();
        var pending = new Queue<int>();
        visited[checkout] = true;
        pending.Enqueue(checkout);
        while (pending.Count > 0)
        {
            int cell = pending.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                if ((flags[cell] & (1 << d)) == 0 || visited[cell + offsets[d]])
                    continue;
                visited[cell + offsets[d]] = true;
                pending.Enqueue(cell + offsets[d]);
            }
        }

        int entrance = Enumerable.Range(0, size).Where(i => visited[i] && i != checkout)
            .OrderBy(i => (samples[i] - spawn).sqrMagnitude).First();
        var text = new StringBuilder().AppendLine($"{width},{height},{entrance},{checkout}");
        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
                text.Append(Alphabet[flags[z * width + x]]);
            text.AppendLine();
        }
        File.WriteAllText($"{Folder}/Store{width}.txt", text.ToString());
        return new { width, height, step, entrance, checkout,
            startXZ = new[] { centers[entrance].x, centers[entrance].z },
            finishXZ = new[] { centers[checkout].x, centers[checkout].z },
            startOffset = Vector3.Distance(samples[entrance], spawn), finishOffset = Vector3.Distance(samples[checkout], desk),
            walkable = flags.Count(f => f != 0), linked = visited.Count(v => v) };
    }
}

