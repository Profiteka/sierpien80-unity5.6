using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Gotowe obrazki z napisami, przyciskami i planszami. Teksty są co do słowa takie jak w Wersji B.</summary>
    public static class Pictures
    {
        private static Dictionary<string, Vector2> sizes;

        public static Texture2D Load(string name)
        {
            Texture2D texture = Resources.Load<Texture2D>("Rysunki/" + name);
            if (texture == null)
            {
                Debug.LogWarning("Brakuje rysunku: " + name);
            }
            return texture;
        }

        /// <summary>Szerokość i wysokość obrazka w metrach.</summary>
        public static Vector2 SizeOf(string name) => Sizes[name];

        public static bool Exists(string name) => Sizes.ContainsKey(name);

        /// <summary>Stawia obrazek przodem do −Z. Środek w zerze.</summary>
        public static GameObject AddPanel(Transform parent, string name, int order = 0)
        {
            Vector2 size = SizeOf(name);
            return Scenery.AddRenderer(parent, name, Scenery.Quad(size.x, size.y), Materials.Panel(Load(name), false, order));
        }

        private static Dictionary<string, Vector2> Sizes
        {
            get
            {
                if (sizes == null)
                {
                    sizes = new Dictionary<string, Vector2>();
                    foreach (Json item in Json.Parse(Resources.Load<TextAsset>("Rysunki/spis").text))
                    {
                        sizes[item["name"].Text] = new Vector2(item["widthM"].Number, item["heightM"].Number);
                    }
                }
                return sizes;
            }
        }
    }

    /// <summary>Tabliczka zakotwiczona w scenie: napisy do mowy i polecenia dla gracza. Bez tekstu znika.</summary>
    public sealed class SubtitlePlate
    {
        public readonly Transform Root;
        private readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        private readonly Material material;
        private readonly string group;
        private string shown;

        /// <param name="group">Folder obrazków: „zuraw”, „brama” albo „krata”. Wszystkie w nim mają ten sam rozmiar.</param>
        public SubtitlePlate(Transform parent, string group, string sample)
        {
            this.group = group;
            GameObject panel = Pictures.AddPanel(parent, group + "/" + sample, 4);
            material = panel.GetComponent<MeshRenderer>().sharedMaterial;
            Root = panel.transform;
            panel.SetActive(false);
        }

        /// <summary>Napis ma pierwszeństwo. Polecenie widać, gdy nikt nie mówi, i ma inny kolor.</summary>
        public void Show(string subtitle, string task)
        {
            string name = subtitle ?? (task == null ? null : "polecenie_" + task);
            if (name == shown)
            {
                return;
            }
            shown = name;
            string path = group + "/" + name;
            bool isVisible = name != null && Pictures.Exists(path);
            Root.gameObject.SetActive(isVisible);
            if (isVisible)
            {
                if (!pictures.TryGetValue(path, out Texture2D picture))
                {
                    pictures[path] = picture = Pictures.Load(path);
                }
                material.SetTexture("_Map", picture);
            }
        }
    }

    /// <summary>
    /// Kierunek tabliczki, która podąża za wzrokiem. Stoi w miejscu, gdy gracz tylko się rozgląda, a rusza
    /// dopiero wtedy, gdy wzrok odejdzie daleko. Dzięki temu nie jest przyklejona do głowy.
    /// </summary>
    public sealed class GazeFollower
    {
        private const float StartDeg = 28;
        private const float StopDeg = 2;
        private const float CatchUpPerS = 4.5f;

        private bool isMoving;

        public float TurnDeg { get; private set; }

        public void JumpTo(float turnDeg)
        {
            TurnDeg = turnDeg;
            isMoving = false;
        }

        public void Update(float deltaS, float wantedDeg)
        {
            float missing = Mathf.DeltaAngle(TurnDeg, wantedDeg);
            isMoving = Mathf.Abs(missing) > (isMoving ? StopDeg : StartDeg);
            if (isMoving)
            {
                TurnDeg += missing * Mathf.Min(1, deltaS * CatchUpPerS);
            }
        }
    }
}
