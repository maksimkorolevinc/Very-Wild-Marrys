using System;
using System.Collections.Generic;

namespace NavigationPractice
{
    public enum SearchAlgorithm { AStar, Dijkstra }
    public enum SearchQueue { Linear, Heap }

    public readonly struct SearchResult
    {
        // -1 means the goal was unreachable.
        public readonly int Steps;
        public readonly int Expanded;
        public readonly long Comparisons;

        public SearchResult(int steps, int expanded, long comparisons)
        {
            Steps = steps;
            Expanded = expanded;
            Comparisons = comparisons;
        }
    }

    public sealed class GridPathfinder
    {
        private readonly GridMap map;
        private readonly int[] cost;
        private readonly int[] previous;
        private readonly List<Entry> open;
        private long comparisons;

        private readonly struct Entry
        {
            public readonly int Cell;
            public readonly int Cost;
            public readonly int Heuristic;
            public int Priority => Cost + Heuristic;

            public Entry(int cell, int cost, int heuristic)
            {
                Cell = cell;
                Cost = cost;
                Heuristic = heuristic;
            }
        }

        public GridPathfinder(GridMap map)
        {
            this.map = map;
            cost = new int[map.CellCount];
            previous = new int[map.CellCount];
            open = new List<Entry>(map.CellCount);
        }

        public SearchResult Find(int start, int goal, SearchAlgorithm algorithm, SearchQueue queue, List<int> route)
        {
            route.Clear();
            if (!map.IsWalkable(start) || !map.IsWalkable(goal))
                return new SearchResult(-1, 0, 0);

            Array.Fill(cost, int.MaxValue);
            comparisons = 0;
            open.Clear();
            int expanded = 0;
            cost[start] = 0;
            Push(new Entry(start, 0, Estimate(start, goal, algorithm)), queue);

            while (open.Count > 0)
            {
                Entry current = Pop(queue);
                if (current.Cost != cost[current.Cell])
                    continue; // Discard a superseded entry after a cheaper route was found.

                expanded++;
                if (current.Cell == goal)
                {
                    for (int cell = goal; cell != start; cell = previous[cell])
                        route.Add(cell);
                    route.Add(start);
                    route.Reverse();
                    return new SearchResult(current.Cost, expanded, comparisons);
                }

                int nextCost = current.Cost + 1;
                for (int direction = 0; direction < 4; direction++)
                {
                    if (!map.TryNeighbor(current.Cell, direction, out int next) || nextCost >= cost[next])
                        continue;

                    cost[next] = nextCost;
                    previous[next] = current.Cell;
                    Push(new Entry(next, nextCost, Estimate(next, goal, algorithm)), queue);
                }
            }
            return new SearchResult(-1, expanded, comparisons);
        }

        private int Estimate(int cell, int goal, SearchAlgorithm algorithm) =>
            algorithm == SearchAlgorithm.AStar ? map.Manhattan(cell, goal) : 0;

        private bool ComesBefore(Entry a, Entry b)
        {
            comparisons++;
            if (a.Priority != b.Priority)
                return a.Priority < b.Priority;
            if (a.Heuristic != b.Heuristic)
                return a.Heuristic < b.Heuristic;
            return a.Cell < b.Cell;
        }

        private void Push(Entry entry, SearchQueue queue)
        {
            int index = open.Count;
            open.Add(entry);
            if (queue == SearchQueue.Linear)
                return;

            while (index > 0)
            {
                int parent = (index - 1) / 2;
                if (!ComesBefore(entry, open[parent]))
                    break;

                open[index] = open[parent];
                index = parent;
            }
            open[index] = entry;
        }

        private Entry Pop(SearchQueue queue)
        {
            if (queue == SearchQueue.Heap)
                return PopHeap();

            int best = 0;
            for (int i = 1; i < open.Count; i++)
                if (ComesBefore(open[i], open[best]))
                    best = i;

            Entry result = open[best];
            int last = open.Count - 1;
            open[best] = open[last];
            open.RemoveAt(last);
            return result;
        }

        private Entry PopHeap()
        {
            Entry result = open[0];
            int last = open.Count - 1;
            Entry replacement = open[last];
            open.RemoveAt(last);
            if (open.Count == 0)
                return result;

            int parent = 0;
            while (parent * 2 + 1 < open.Count)
            {
                int child = parent * 2 + 1;
                int right = child + 1;
                if (right < open.Count && ComesBefore(open[right], open[child]))
                    child = right;
                if (!ComesBefore(open[child], replacement))
                    break;

                open[parent] = open[child];
                parent = child;
            }
            open[parent] = replacement;
            return result;
        }
    }
}

