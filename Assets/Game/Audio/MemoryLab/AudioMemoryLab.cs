using System.Collections;
using UnityEngine;
using UnityEngine.Profiling;

namespace MemoryPractice
{
    public sealed class AudioMemoryLab : MonoBehaviour
    {
        public const string Original = "MemoryLab/BoxesRGBA32";
        public const string Compressed = "MemoryLab/BoxesBC3";

        [SerializeField] private AudioService service;
        [SerializeField] private SoundEmitter emitterPrefab;

        private Texture2D texture;
        private bool busy;
        private string status = "Текстура выгружена";
        private GUIStyle heading, hint, value, button;

        public AudioService Service => service;
        public SoundEmitter EmitterPrefab => emitterPrefab;
        public Texture2D Texture => texture;
        public bool Busy => busy;

        public void LoadTexture(string key)
        {
            if (busy) return;
            StartCoroutine(SwitchTexture(key));
        }

        private IEnumerator SwitchTexture(string key)
        {
            busy = true;
            status = "Выгрузка предыдущей текстуры";
            texture = null;
            yield return Resources.UnloadUnusedAssets();
            if (!string.IsNullOrEmpty(key))
            {
                status = "Асинхронная загрузка";
                var request = Resources.LoadAsync<Texture2D>(key);
                yield return request;
                texture = request.asset as Texture2D;
                // Let the texture render for several frames before displaying the resident size.
                for (int frame = 0; frame < 8; frame++)
                    yield return null;
                status = texture == null ? "Ресурс не найден" :
                    $"{texture.format}  ·  {texture.width} × {texture.height}  ·  {Profiler.GetRuntimeMemorySizeLong(texture) / 1048576.0:F2} МиБ";
            }
            else
            {
                status = "Текстура выгружена";
            }
            busy = false;
        }

        private void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 720f);
            if (scale <= 0) return;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1120 * scale) * .5f,
                (Screen.height - 720 * scale) * .5f, 0), Quaternion.identity, Vector3.one * scale);
            if (heading == null)
            {
                heading = MakeLabel(38, new Color32(248, 242, 230, 255), FontStyle.Bold);
                hint = MakeLabel(18, new Color32(170, 194, 200, 255));
                value = MakeLabel(21, new Color32(114, 232, 193, 255), FontStyle.Bold);
                button = new GUIStyle(GUI.skin.button) { fontSize = 17 };
            }

            Panel(new Rect(0, 0, 1120, 720), new Color32(12, 24, 28, 255));
            GUI.Label(new Rect(30, 22, 1040, 53), "Память и ресурсы · Store", heading);
            GUI.Label(new Rect(31, 81, 1050, 29), "Загрузи один из вариантов текстуры и сравни их объём в памяти.", hint);
            var preview = new Rect(30, 129, 715, 555);
            Panel(preview, new Color32(23, 40, 45, 255));
            if (texture != null)
                GUI.DrawTexture(preview, texture, ScaleMode.ScaleToFit, true);
            else
                GUI.Label(new Rect(50, 150, 660, 40), "Загрузи текстуру, чтобы увидеть изображение.", hint);

            const int side = 776;
            GUI.Label(new Rect(side, 129, 310, 40), "Текстура коробок из игры", value);
            bool previous = GUI.enabled;
            GUI.enabled = !busy;
            if (GUI.Button(new Rect(side, 194, 302, 42), "Загрузить RGBA32", button)) LoadTexture(Original);
            if (GUI.Button(new Rect(side, 247, 302, 42), "Загрузить BC3", button)) LoadTexture(Compressed);
            if (GUI.Button(new Rect(side, 300, 302, 42), "Выгрузить текстуру", button)) LoadTexture(null);
            GUI.enabled = previous;
            GUI.Label(new Rect(side, 382, 320, 45), status, hint);
        }

        private static GUIStyle MakeLabel(int size, Color color, FontStyle weight = FontStyle.Normal)
        {
            var label = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight };
            label.normal.textColor = color;
            return label;
        }

        private static void Panel(Rect rect, Color fill)
        {
            Color previous = GUI.color;
            GUI.color = fill;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}


