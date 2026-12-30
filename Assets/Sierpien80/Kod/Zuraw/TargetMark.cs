using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Oznaczenie celu: ramka wokół podpór i strzałki na ziemi, które prowadzą tam z placu.</summary>
    public sealed class TargetMark
    {
        private const float FrameGapM = 0.9f;
        /// <summary>Strzałki na ziemi: co ile stopni i jak daleko od końców drogi.</summary>
        private const float PathStepDeg = 5.5f;
        private const float PathMarginDeg = 15;

        private readonly GameObject root;
        private readonly Material frame = Materials.Unlit(Palette.Hint);
        private float clockS;

        public TargetMark(Transform yard, Json space)
        {
            root = new GameObject("Cel");
            root.transform.SetParent(yard, false);
            Json supports = space["podpory"];
            Json start = space["plac"];
            float turnDeg = supports["kat_deg"].Number;
            GameObject box = Scenery.AddRenderer(root.transform, "Ramka", CreateFrame(space["ladunek"]), frame);
            box.transform.localPosition = Curves.ToUnity(Curves.Around(supports["promien_m"].Number, turnDeg, supports["wysokosc_m"].Number));
            box.transform.localRotation = Quaternion.Euler(0, -turnDeg, 0);

            Mesh chevron = CreateChevron();
            Material paint = Materials.Unlit(Palette.Hint);
            float radius = (start["promien_m"].Number + supports["promien_m"].Number) / 2;
            for (float angle = start["kat_deg"].Number - PathMarginDeg; angle > turnDeg + PathMarginDeg; angle -= PathStepDeg)
            {
                GameObject mark = Scenery.AddRenderer(root.transform, "Strzalka", chevron, paint);
                mark.transform.localPosition = Curves.ToUnity(Curves.Around(radius, angle, 0.3f));
                mark.transform.localRotation = Quaternion.Euler(0, -angle, 0);
            }
        }

        /// <summary>Ramka łagodnie pulsuje. Zielenieje, gdy ładunek jest dokładnie nad podporami.</summary>
        public void Update(float deltaS, bool isVisible, bool isAligned)
        {
            clockS += deltaS;
            root.SetActive(isVisible);
            float glow = 0.85f + 0.15f * Mathf.Sin(clockS * Mathf.PI);
            Color color = (isAligned ? Palette.Aligned : Palette.Hint) * glow;
            color.a = 1;
            frame.SetColor("_Tint", color);
        }

        private static Mesh CreateFrame(Json load)
        {
            float x = load["dlugosc_m"].Number / 2 + FrameGapM;
            float z = load["szerokosc_m"].Number / 2 + FrameGapM;
            var parts = new List<CombineInstance>();
            foreach (int side in new[] { -1, 1 })
            {
                parts.Add(Box(new Vector3(2 * x + 0.4f, 0.4f, 0.4f), new Vector3(0, 0, side * z), 0));
                parts.Add(Box(new Vector3(0.4f, 0.4f, 2 * z), new Vector3(side * x, 0, 0), 0));
            }
            return Combined("Ramka", parts);
        }

        /// <summary>Dwie belki złożone w grot, który wskazuje w prawo, czyli drogę ładunku.</summary>
        private static Mesh CreateChevron()
        {
            var parts = new List<CombineInstance>();
            var tip = new Vector3(0.5f, 0, 0);
            foreach (int side in new[] { -1, 1 })
            {
                var end = new Vector3(-0.7f, 0, side * 1.1f);
                Vector3 way = tip - end;
                parts.Add(Box(new Vector3(0.42f, 0.42f, way.magnitude + 0.3f), (tip + end) / 2, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg));
            }
            return Combined("Grot", parts);
        }

        private static CombineInstance Box(Vector3 size, Vector3 middle, float turnDeg) => new CombineInstance
        {
            mesh = Shapes.Box(),
            transform = Matrix4x4.TRS(middle, Quaternion.Euler(0, turnDeg, 0), size),
        };

        private static Mesh Combined(string name, List<CombineInstance> parts)
        {
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            parts.ForEach(part => Object.Destroy(part.mesh));
            return mesh;
        }
    }

    /// <summary>Żółte pierścienie rozchodzące się od źródła dźwięku. Pokazują, skąd dobiega, także temu, kto go nie słyszy.</summary>
    public sealed class SoundSign
    {
        private const int Rings = 3;
        /// <summary>Czas wzrostu jednego pierścienia. Następny rusza po jednej trzeciej tego czasu.</summary>
        private const float GrowthS = 2.7f;
        private const float FadeS = 1;
        private const int Sides = 56;

        private readonly GameObject root;
        private readonly Transform[] rings = new Transform[Rings];
        private readonly Material[] bands = new Material[Rings];
        private readonly Material[] edges = new Material[Rings];
        private readonly float fromM;
        private readonly float toM;
        private readonly float lastsS;
        private float shownS = float.PositiveInfinity;

        /// <param name="place">Miejsce dźwięku w układzie źródłowym rodzica.</param>
        /// <param name="turnDeg">Zwrot pierścieni w stopniach: zero to strona +Z układu źródłowego, plus to lewo.</param>
        public SoundSign(Transform parent, Vector3 place, float turnDeg, float fromM, float toM, float lastsS)
        {
            this.fromM = fromM;
            this.toM = toM;
            this.lastsS = lastsS;
            root = new GameObject("Znak_dzwieku");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Curves.ToUnity(place);
            root.transform.localRotation = Quaternion.Euler(0, -turnDeg, 0) * Quaternion.Euler(90, 0, 0);
            Mesh band = Shapes.Ring(0.868f, 0.972f, Sides);
            Mesh back = Shapes.Ring(0.84f, 1, Sides);
            for (int i = 0; i < Rings; i++)
            {
                rings[i] = new GameObject("Pierscien " + i).transform;
                rings[i].SetParent(root.transform, false);
                // Żółty pierścień ma ciemne brzegi, bo sam ginąłby na tle jasnego nieba.
                edges[i] = Materials.Veil(Palette.Parse("#1d2836"), 3042);
                bands[i] = Materials.Veil(Palette.Hint, 3043);
                Scenery.AddRenderer(rings[i], "Brzeg", back, edges[i]);
                Scenery.AddRenderer(rings[i], "Pasmo", band, bands[i]);
            }
            root.SetActive(false);
        }

        public void Show() => shownS = 0;

        public void Update(float deltaS)
        {
            shownS += deltaS;
            bool isVisible = shownS < lastsS;
            if (root.activeSelf != isVisible)
            {
                root.SetActive(isVisible);
            }
            if (!isVisible)
            {
                return;
            }
            float strength = Curves.Smooth(0, FadeS, shownS) * (1 - Curves.Smooth(lastsS - FadeS, lastsS, shownS));
            for (int i = 0; i < Rings; i++)
            {
                float growth = Curves.Fraction(shownS / GrowthS + (float)i / Rings);
                rings[i].localScale = Vector3.one * Curves.Mix(fromM, toM, growth);
                float opacity = strength * Curves.Smooth(0, 0.15f, growth) * (1 - growth * growth * growth);
                Fade(edges[i], opacity * 0.8f);
                Fade(bands[i], opacity);
            }
        }

        private static void Fade(Material material, float opacity)
        {
            Color color = material.GetColor("_Tint");
            color.a = opacity;
            material.SetColor("_Tint", color);
        }
    }
}
