using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Plac przed bramą, brama, budynki dookoła, lampy i niebo o zmierzchu.</summary>
    public sealed class GateScenery
    {
        private const float BoardLeanDeg = 11;

        public GateScenery(Transform parent, DataFile data, Json scene)
        {
            Material near = Materials.Near(Materials.Solid(Materials.SunShadow.None), 1.7f, 0.5f);
            Material distant = Materials.Solid(Materials.SunShadow.None);
            foreach ((string start, Material material) in new[] { ("brama_", near), ("tlo_", distant), ("ziemia_dookola", distant) })
            {
                foreach (string name in Scenery.Names(data, start))
                {
                    MirrorView.Show(Scenery.AddRenderer(parent, name, Scenery.LoadMesh(data, name), material));
                }
            }
            MirrorView.Show(Scenery.AddRenderer(parent, "swieci", Scenery.LoadMesh(data, "swieci"), Materials.Solid(Materials.SunShadow.None, 1, 1, 1.7f)));

            float[] field = data.Floats("ziemia_0.pole");
            Material ground = Materials.Create("Ziemia");
            ground.SetFloat("_IsDusk", 1);
            ground.SetFloat("_Wet", 0.55f);
            ground.SetTexture("_Map", Pictures.Load("ziemia/brama_0"));
            ground.SetTexture("_Baked", CraneScenery.LightMap(data, "ziemia_0"));
            ground.SetVector("_Field", new Vector4(field[0], field[1], field[2], field[3]));
            Scenery.AddRenderer(parent, "ziemia_0", Shapes.Floor(field[0], field[1], field[2], field[3], field[4], 6), ground);

            AddBoards(parent, scene["przestrzen"]["tablice"]);
            AddHalos(parent, data.Floats("poswiaty"));
            AddBeams(parent, scene["swiatlo"]["lampy"]);
            Atmosphere.AddSky(parent, true);
        }

        /// <summary>Odbicie bramy, murów i lamp w kałużach. Rysuje się po ciemku, gdy gracz staje w nowym miejscu.</summary>
        public static void CapturePuddles(Vector3 eyes, float turnDeg) =>
            MirrorView.Capture("_Mirror", eyes, 0, Quaternion.Euler(0, -turnDeg, 0) * new Vector3(0, 0.12f, 1), 104, 1024, 1024, 420);

        /// <summary>Dwie jasne tablice oparte o ścianę biura. Zamiast tekstu mają nieczytelne linie.</summary>
        private static void AddBoards(Transform parent, Json places)
        {
            Vector2 size = Pictures.SizeOf("rysunek/tablica");
            Material material = Materials.Panel(Pictures.Load("rysunek/tablica"), false, -50);
            // Tablice oświetla lampa nad biurem, reszta światła to zmierzch.
            material.SetColor("_Tint", new Color(0.83f, 0.66f, 0.55f));
            Mesh board = Scenery.Quad(size.x, size.y);
            for (int i = 0; i < places.Count; i++)
            {
                Transform holder = new GameObject("Tablica").transform;
                holder.SetParent(parent, false);
                holder.localPosition = Curves.ToUnity(new Vector3(places[i]["x_m"].Number, 0.02f, places[i]["z_m"].Number));
                holder.localRotation = Quaternion.Euler(BoardLeanDeg, i == 0 ? -2.3f : 1.7f, 0);
                Scenery.AddRenderer(holder, "Deska", board, material).transform.localPosition = new Vector3(0, size.y / 2, 0);
            }
        }

        /// <summary>Okrągłe poświaty wokół lamp i żarówek, zwrócone do placu. Te o jednym kolorze są jedną bryłą.</summary>
        private static void AddHalos(Transform parent, float[] halos)
        {
            var groups = new Dictionary<string, List<int>>();
            for (int at = 0; at < halos.Length; at += 7)
            {
                string color = $"{halos[at + 3]:0.00} {halos[at + 4]:0.00} {halos[at + 5]:0.00}";
                if (!groups.TryGetValue(color, out List<int> group))
                {
                    groups[color] = group = new List<int>();
                }
                group.Add(at);
            }
            var square = new Vector3(0, 1.6f, 1);
            foreach (List<int> group in groups.Values)
            {
                var parts = new List<CombineInstance>();
                foreach (int at in group)
                {
                    var place = new Vector3(halos[at], halos[at + 1], -halos[at + 2]);
                    Vector3 way = place - square;
                    parts.Add(new CombineInstance
                    {
                        mesh = Scenery.Quad(halos[at + 6], halos[at + 6]),
                        // Odrobinę przed żarówką, żeby jej nie przecinała.
                        transform = Matrix4x4.TRS(place - way.normalized * 0.06f, Quaternion.LookRotation(way), Vector3.one),
                    });
                }
                var mesh = new Mesh { name = "Poswiaty" };
                mesh.CombineMeshes(parts.ToArray(), true, true);
                parts.ForEach(part => Object.Destroy(part.mesh));
                var color = new Color(Shown(halos[group[0] + 3]), Shown(halos[group[0] + 4]), Shown(halos[group[0] + 5]));
                MirrorView.Show(Scenery.AddRenderer(parent, "Poswiaty", mesh, Materials.Glow(color, 0.55f, 0.3f)));
            }
        }

        /// <summary>Snopy światła w wieczornej mgle pod latarniami i lampami przy bramie. Słabe, żeby nie zasłaniały ludzi.</summary>
        private static void AddBeams(Transform parent, Json lamps)
        {
            foreach (Json lamp in lamps)
            {
                float height = lamp["y_m"].Number;
                if (height > 8)
                {
                    continue;
                }
                bool isStreet = lamp["slup"].Exists;
                float strength = (isStreet ? 0.085f : 0.06f) * lamp["moc"].Number;
                Material material = Materials.Beam(Palette.Parse(lamp["kolor"].Text), strength);
                GameObject beam = Scenery.AddRenderer(parent, "Snop", Shapes.Beam(height - 0.05f, height * (isStreet ? 0.46f : 0.6f), 4), material);
                beam.transform.localPosition = Curves.ToUnity(new Vector3(lamp["x_m"].Number, height, lamp["z_m"].Number));
            }
        }

        /// <summary>Z ilości światła na barwę ekranu.</summary>
        private static float Shown(float light) => light <= 0.0031308f ? light * 12.92f : 1.055f * Mathf.Pow(light, 1 / 2.4f) - 0.055f;
    }
}
