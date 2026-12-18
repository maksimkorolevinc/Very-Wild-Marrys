using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NavigationPractice;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static partial class NavLabBenchmark
{
    private const string Folder = "Assets/Game/Actors/NavigationLab";
    private const int Repeats = 7;
    private const int Seed = 40271;
    private static readonly SearchAlgorithm[] Algorithms =
        { SearchAlgorithm.AStar, SearchAlgorithm.AStar, SearchAlgorithm.Dijkstra, SearchAlgorithm.Dijkstra };
    private static readonly SearchQueue[] Queues =
        { SearchQueue.Linear, SearchQueue.Heap, SearchQueue.Linear, SearchQueue.Heap };

    public static object Run(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        CheckEdgeCases();
        var rows = new List<object>();
        foreach (int width in new[] { 24, 48, 96 })
        {
            var map = new GridMap(AssetDatabase.LoadAssetAtPath<TextAsset>($"{Folder}/Store{width}.txt").text);
            int walkable = Enumerable.Range(0, map.CellCount).Count(map.IsWalkable);
            CheckTopology(map);
            int[] connected = Distances(map, map.Entrance);
            var component = Enumerable.Range(0, map.CellCount).Where(cell => connected[cell] >= 0).ToArray();
            var random = new System.Random(Seed);
            var queries = new (int start, int goal)[64];
            for (int i = 0; i < queries.Length; i++)
            {
                int start = component[random.Next(component.Length)];
                int goal;
                do { goal = component[random.Next(component.Length)]; } while (goal == start);
                queries[i] = (start, goal);
            }
            queries[0] = (map.Entrance, map.Checkout);

            var finder = new GridPathfinder(map);
            var route = new List<int>(map.CellCount);
            foreach (int count in new[] { 1, 16, 64 })
            {
                int batches = Math.Max(1, 128 / count);
                var expected = queries.Take(count).Select(q => Distances(map, q.start)[q.goal]).ToArray();
                var times = Enumerable.Range(0, 4).Select(_ => new double[Repeats]).ToArray();
                var expanded = new long[4];
                var comparisons = new long[4];
                for (int variant = 0; variant < 4; variant++)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var query = queries[i];
                        var result = finder.Find(query.start, query.goal, Algorithms[variant], Queues[variant], route);
                        CheckRoute(map, route, query.start, query.goal, expected[i], result);
                        expanded[variant] += result.Expanded;
                        comparisons[variant] += result.Comparisons;
                    }
                }

                for (int repeat = 0; repeat < Repeats; repeat++)
                {
                    for (int slot = 0; slot < 4; slot++)
                    {
                        int variant = (repeat + slot) % 4;
                        long begin = Stopwatch.GetTimestamp();
                        int lengthSum = 0;
                        for (int batch = 0; batch < batches; batch++)
                        {
                            for (int i = 0; i < count; i++)
                            {
                                var query = queries[i];
                                lengthSum += finder.Find(query.start, query.goal, Algorithms[variant], Queues[variant], route).Steps;
                            }
                        }
                        long end = Stopwatch.GetTimestamp();
                        if (lengthSum != batches * expected.Sum()) throw new InvalidOperationException("Measured path length changed.");
                        times[variant][repeat] = (end - begin) * 1000.0 / Stopwatch.Frequency / batches;
                    }
                }

                for (int v = 0; v < 4; v++)
                {
                    var orderedTimes = times[v].OrderBy(x => x).ToArray();
                    rows.Add(new
                    {
                        width, height = map.Height, totalCells = map.CellCount, walkable,
                        reachableFromEntrance = component.Length, blocked = map.CellCount - walkable, agents = count,
                        algorithm = Algorithms[v].ToString(), queue = Queues[v].ToString(),
                        queriesPerRepeat = batches * count, samplesMs = times[v], medianMs = orderedTimes[Repeats / 2],
                        minMs = orderedTimes[0], maxMs = orderedTimes[Repeats - 1], expanded = expanded[v],
                        comparisons = comparisons[v], lengthSum = expected.Sum(), lengths = expected
                    });
                }
            }
        }
        var output = new
        {
            unity = Application.unityVersion, cpu = SystemInfo.processorType, os = SystemInfo.operatingSystem,
            seed = Seed, repeats = Repeats, invariant = "Identical optimal lengths and valid routes against BFS",
            execution = "редакторе с сохранённой сценой Store", checks = "reciprocal adjacent edges, BFS comparison, trivial route, blocked/unreachable goals", rows
        };
        File.WriteAllText(Path.Combine(outputDirectory, "Замеры.json"), JsonConvert.SerializeObject(output, Formatting.Indented));
        return new { count = rows.Count, output.invariant, output.cpu, output.unity };
    }

    private static int[] Distances(GridMap map, int start)
    {
        var distance = new int[map.CellCount];
        Array.Fill(distance, -1);
        var agenda = new Queue<int>();
        distance[start] = 0;
        agenda.Enqueue(start);
        while (agenda.Count > 0)
        {
            int current = agenda.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                if (!map.TryNeighbor(current, d, out int next) || distance[next] >= 0)
                    continue;
                distance[next] = distance[current] + 1;
                agenda.Enqueue(next);
            }
        }
        return distance;
    }

    private static void CheckTopology(GridMap map)
    {
        for (int cell = 0; cell < map.CellCount; cell++)
        {
            for (int d = 0; d < 4; d++)
            {
                if (!map.TryNeighbor(cell, d, out int next)) continue;
                if (!map.IsWalkable(cell) || !map.IsWalkable(next) || map.Manhattan(next, cell) != 1 ||
                    !map.TryNeighbor(next, d ^ 1, out int previous) || previous != cell)
                    throw new InvalidOperationException($"Broken grid edge {cell} -> {next}.");
            }
        }
    }

    private static void CheckRoute(GridMap map, List<int> route, int start, int goal, int expected, SearchResult result)
    {
        if (result.Steps != expected || route.Count != expected + 1 || route[0] != start || route[^1] != goal)
            throw new InvalidOperationException($"Invalid path {start} -> {goal}. Expected {expected}, got {result.Steps}.");
        for (int i = 1; i < route.Count; i++)
        {
            bool adjacent = false;
            for (int d = 0; d < 4; d++)
                adjacent |= map.TryNeighbor(route[i - 1], d, out int next) && next == route[i];
            if (!adjacent) throw new InvalidOperationException("Route contains an edge outside the grid graph.");
        }
    }

    private static void CheckEdgeCases()
    {
        var map = new GridMap("3,1,0,2\nG0G");
        var finder = new GridPathfinder(map);
        var route = new List<int>();

        for (int v = 0; v < 4; v++)
        {
            var algorithm = Algorithms[v];
            var queue = Queues[v];
            if (finder.Find(0, 0, algorithm, queue, route).Steps != 0 || route.Count != 1 ||
                finder.Find(0, 2, algorithm, queue, route).Steps != -1 || route.Count != 0 ||
                finder.Find(0, 1, algorithm, queue, route).Steps != -1 || route.Count != 0)
                throw new InvalidOperationException("Invalid output for trivial, unreachable or blocked goal.");
        }
    }
}


