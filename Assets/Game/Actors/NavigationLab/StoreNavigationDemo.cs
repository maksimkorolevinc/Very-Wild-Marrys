using System.Collections.Generic;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace NavigationPractice
{
    public sealed class StoreNavigationDemo : MonoBehaviour
    {
        [SerializeField] private TextAsset mapData;
        private GridMap map;
        private GridPathfinder finder;
        private readonly List<int> route = new();
        private Texture2D board;
        private SearchAlgorithm algorithm = SearchAlgorithm.AStar;
        private SearchQueue queue = SearchQueue.Heap;
        private SearchResult result;
        private Vector2 buyer;
        private int currentCell;
        private int goal;
        private int nextStep;
        private double milliseconds;
        private GUIStyle heading, label, button, badge, stat;

        public int CurrentCell => currentCell;
        public bool Arrived => result.Steps >= 0 && currentCell == goal && nextStep >= route.Count;
        public int RouteSteps => result.Steps;

        private void Awake()
        {
            map = new GridMap(mapData.text);
            finder = new GridPathfinder(map);
            board = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[map.CellCount];
            for (int i = 0; i < pixels.Length; i++)
            {
                bool alternate = ((i % map.Width + i / map.Width) & 1) != 0;
                pixels[i] = map.IsWalkable(i)
                    ? alternate ? new Color32(65, 91, 107, 255) : new Color32(76, 104, 120, 255)
                    : alternate ? new Color32(24, 37, 52, 255) : new Color32(27, 42, 58, 255);
            }
            board.SetPixels32(pixels);
            board.Apply(false, true);
            ResetDemo();
        }

        private void OnDestroy() => Destroy(board);

        public bool SetGoal(int cell)
        {
            if (!map.IsWalkable(cell))
                return false;

            goal = cell;
            buyer = Point(currentCell);
            long start = Stopwatch.GetTimestamp();
            result = finder.Find(currentCell, goal, algorithm, queue, route);
            milliseconds = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            nextStep = 1;
            return result.Steps >= 0;
        }

        public void ResetDemo()
        {
            currentCell = map.Entrance;
            SetGoal(map.Checkout);
        }

        private void Update()
        {
            if (nextStep >= route.Count)
                return;

            int next = route[nextStep];
            Vector2 target = Point(next);
            buyer = Vector2.MoveTowards(buyer, target, Time.unscaledDeltaTime * 11f);
            if (buyer == target)
            {
                currentCell = next;
                nextStep++;
            }
        }

        private Vector2 Point(int i) => new(i % map.Width, i / map.Width);

        private void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 720f);
            if (scale <= 0)
                return;

            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1100 * scale) * .5f,
                (Screen.height - 720 * scale) * .5f, 0), Quaternion.identity, Vector3.one * scale);
            if (heading == null) MakeStyles();

            Fill(new Rect(0, 0, 1100, 720), new Color32(13, 21, 32, 255));
            GUI.Label(new Rect(30, 18, 1050, 46), "Навигация покупателей · Store", heading);
            GUI.Label(new Rect(30, 74, 1080, 27), "Выбери клетку прохода, чтобы указать покупателю новую цель.", label);
            float tile = Mathf.Min(775f / map.Width, 564f / map.Height);
            var rect = new Rect(30 + (775f - tile * map.Width) * .5f, 111 + (564f - tile * map.Height) * .5f,
                tile * map.Width, tile * map.Height);
            GUI.DrawTexture(rect, board, ScaleMode.StretchToFill);

            var input = Event.current;
            if (input.type == EventType.MouseDown && input.button == 0 && rect.Contains(input.mousePosition))
            {
                int x = (int)((input.mousePosition.x - rect.x) / tile);
                int y = map.Height - 1 - (int)((input.mousePosition.y - rect.y) / tile);
                SetGoal(y * map.Width + x);
                input.Use();
            }

            foreach (int cell in route)
                Marker(rect, tile, Point(cell), .32f, new Color32(69, 207, 185, 255));
            Marker(rect, tile, Point(goal), .83f, new Color32(255, 189, 94, 255));
            Marker(rect, tile, buyer, .9f, new Color32(248, 243, 226, 255));

            const int side = 831;
            GUI.Label(new Rect(side, 111, 235, 30), "Параметры поиска", badge);
            if (GUI.Button(new Rect(side, 151, 102, 34), "A*", button))
            {
                algorithm = SearchAlgorithm.AStar;
                ResetDemo();
            }
            if (GUI.Button(new Rect(side + 108, 151, 131, 34), "Дейкстра", button))
            {
                algorithm = SearchAlgorithm.Dijkstra;
                ResetDemo();
            }
            if (GUI.Button(new Rect(side, 194, 239, 34),
                queue == SearchQueue.Heap ? "Очередь: двоичная куча" : "Очередь: линейный список", button))
            {
                queue = queue == SearchQueue.Heap ? SearchQueue.Linear : SearchQueue.Heap;
                ResetDemo();
            }
            if (GUI.Button(new Rect(side, 237, 239, 34), "Снова от входа к стойке", button)) ResetDemo();

            GUI.Label(new Rect(side, 294, 235, 27), algorithm == SearchAlgorithm.AStar ? "Алгоритм A*" : "Алгоритм Дейкстры", badge);
            GUI.Label(new Rect(side, 333, 235, 31), $"Сетка {map.Width} × {map.Height}", stat);
            GUI.Label(new Rect(side, 364, 235, 31), $"Длина маршрута  {result.Steps}", stat);
            GUI.Label(new Rect(side, 395, 235, 31), $"Раскрыто клеток  {result.Expanded}", stat);
            GUI.Label(new Rect(side, 426, 235, 31), $"Сравнений  {result.Comparisons}", stat);
            GUI.Label(new Rect(side, 457, 235, 31), $"Поиск  {milliseconds:F3} мс", stat);
            GUI.Label(new Rect(side, 501, 235, 31), result.Steps < 0 ? "Цель недоступна" : Arrived ? "Покупатель у цели" : "Покупатель идёт", badge);
            Legend(side, 566, new Color32(248, 243, 226, 255), "Покупатель");
            Legend(side, 596, new Color32(255, 189, 94, 255), "Цель");
            Legend(side, 626, new Color32(69, 207, 185, 255), "Маршрут");
        }

        private void MakeStyles()
        {
            heading = Style(37, new Color32(248, 243, 226, 255), FontStyle.Bold);
            badge = Style(20, new Color32(117, 227, 209, 255), FontStyle.Bold);
            label = Style(17, new Color32(185, 205, 220, 255));
            stat = Style(18, new Color32(233, 239, 242, 255));
            button = new GUIStyle(GUI.skin.button) { fontSize = 16 };
        }

        private static GUIStyle Style(int size, Color color, FontStyle font = FontStyle.Normal)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = font };
            style.normal.textColor = color;
            return style;
        }

        private void Legend(float x, float y, Color color, string text)
        {
            Fill(new Rect(x + 4, y + 6, 13, 13), color);
            GUI.Label(new Rect(x + 26, y, 190, 27), text, label);
        }

        private void Marker(Rect area, float tile, Vector2 point, float fraction, Color color)
        {
            float side = Mathf.Max(2, tile * fraction);
            Fill(new Rect(area.x + (point.x + .5f) * tile - side * .5f,
                area.y + (map.Height - point.y - .5f) * tile - side * .5f, side, side), color);
        }

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}

