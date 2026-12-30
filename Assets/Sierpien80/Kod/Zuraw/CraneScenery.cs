using System.Collections.Generic;
using UnityEngine;

namespace Sierpien80
{
    /// <summary>Kabina, stocznia, morze i niebo sceny z żurawiem. Zero to podłoga kabiny pod graczem.</summary>
    public sealed class CraneScenery
    {
        private const float WaterM = -33.2f;
        /// <summary>Słońce w kabinie świeci mocniej niż na placu, bo oko przyzwyczaja się do jasnego wnętrza.</summary>
        private const float CabSun = 1.63f;

        // Obrys okien kabiny. Te same liczby ma kabina w pliku z bryłami.
        private const float SillM = 0.66f;
        private const float RoofM = 2.12f;
        private const float SideGlassEndM = 0.25f;
        private const float RoofGlassEndM = -0.25f;
        private static readonly Vector2 SideCorner = new Vector2(1.15f, -0.5f);
        private static readonly Vector2 FrontCorner = new Vector2(0.55f, -1.25f);
        private static readonly Vector2 SideFloor = new Vector2(1.12f, -0.12f);
        private static readonly Vector2 FrontFloor = new Vector2(0.34f, -0.72f);

        /// <summary>Tyle pól ma narysowaną nawierzchnię. Dalsze mają tylko policzone cienie.</summary>
        private const int PaintedFields = 3;
        private static readonly Color BareGround = Palette.Parse("#b9a297");

        /// <summary>Plac stoczni. Jego zero to oś żurawia na ziemi.</summary>
        public readonly Transform Yard;
        public readonly Material Moving;
        public readonly Material Steel;

        public CraneScenery(Transform parent, DataFile data, Json scene)
        {
            Json cab = scene["kabina"];
            Yard = new GameObject("Stocznia").transform;
            Yard.SetParent(parent, false);
            Yard.localPosition = Curves.ToUnity(new Vector3(0, -cab["podloga_nad_ziemia_m"].Number, cab["przed_osia_zurawia_m"].Number));

            Steel = Materials.Near(Materials.Solid(Materials.SunShadow.Cab, CabSun), 2.6f, 0.15f);
            Moving = Materials.Near(Outside(Materials.SunShadow.Yard), 1.5f, 0.75f);
            Scenery.AddRenderer(parent, "kabina", Scenery.LoadMesh(data, "kabina"), Steel);
            Scenery.AddRenderer(parent, "kabina_dodatki", Scenery.LoadMesh(data, "kabina_dodatki"), Steel);
            AddAll(parent, data, "stocznia_", Moving);
            Material distant = Outside(Materials.SunShadow.Vertices);
            AddAll(parent, data, "dal_", distant);
            AddAll(parent, data, "port_", distant);
            AddAll(parent, data, "nabrzeze", distant);
            AddGround(parent, data);
            Scenery.AddRenderer(parent, "morze", Scenery.PlainMesh("morze", data.Floats("woda.p"), data.Ints("woda.i")), Materials.Create("Woda"));
            Scenery.AddRenderer(parent, "szyby", Shapes.Panes(Panes()), Materials.Glass());
            Atmosphere.AddSky(parent, false);
        }

        /// <summary>Rysuje odbicie statków, żurawi i nabrzeża w wodzie. Raz, zanim gracz zobaczy scenę.</summary>
        public static void CaptureSea(Vector3 eyes) => MirrorView.Capture("_SeaMirror", eyes, WaterM, new Vector3(0, -0.02f, 1), 118, 1536, 512, 5000);

        private static void AddAll(Transform parent, DataFile data, string start, Material material)
        {
            foreach (string name in Scenery.Names(data, start))
            {
                MirrorView.Show(Scenery.AddRenderer(parent, name, Scenery.LoadMesh(data, name), material));
            }
        }

        private static Material Outside(Materials.SunShadow shadow)
        {
            Material material = Materials.Solid(shadow);
            material.SetFloat("_WaterY", WaterM);
            return material;
        }

        private static void AddGround(Transform parent, DataFile data)
        {
            float groundY = 0;
            for (int i = 0; data.Has($"ziemia_{i}.pole"); i++)
            {
                float[] field = data.Floats($"ziemia_{i}.pole");
                groundY = field[4];
                Material material = Materials.Create("Ziemia");
                if (i < PaintedFields)
                {
                    material.SetTexture("_Map", Pictures.Load("ziemia/zuraw_" + i));
                }
                else
                {
                    material.SetFloat("_HasMap", 0);
                    material.SetColor("_Tint", BareGround);
                }
                material.SetTexture("_Baked", LightMap(data, $"ziemia_{i}"));
                material.SetVector("_Field", new Vector4(field[0], field[1], field[2], field[3]));
                Scenery.AddRenderer(parent, "ziemia_" + i, Shapes.Floor(field[0], field[1], field[2], field[3], groundY, 8), material);
            }
            // Dalej ląd nie ma już własnego rysunku, tylko ziarno i zacieki.
            Material land = Materials.Create("Ziemia");
            land.SetFloat("_HasMap", 0);
            land.SetColor("_Tint", BareGround);
            land.SetVector("_Field", new Vector4(-9000, 9000, -9000, 9000));
            land.SetTexture("_Baked", DryLight());
            Scenery.AddRenderer(parent, "lad", Shapes.Land(data.Floats("lad.obrys"), groundY - 0.25f), land);
        }

        /// <summary>Policzone wcześniej słońce, zasłonięcie nieba i kałuże.</summary>
        public static Texture2D LightMap(DataFile data, string name)
        {
            int[] size = data.Ints(name + ".rozmiar");
            var texture = new Texture2D(size[0], size[1], TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            texture.SetPixelData(data.Bytes(name + ".swiatlo"), 0);
            texture.Apply(true, true);
            return Materials.Own(texture);
        }

        private static Texture2D DryLight()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "Pelne_swiatlo" };
            texture.SetPixel(0, 0, new Color(0.85f, 0.95f, 0, 1));
            texture.Apply(false, true);
            return Materials.Own(texture);
        }

        /// <summary>Szyby w ścianach: trzy z przodu, trzy pod nimi i po jednej z boku, a do tego szyba w dachu.</summary>
        private static IEnumerable<Vector3[]> Panes()
        {
            var sideEnd = new Vector2(SideCorner.x, SideGlassEndM);
            yield return Pane(Mirrored(FrontCorner), FrontCorner, SillM, Mirrored(FrontCorner), FrontCorner, RoofM);
            yield return Pane(Mirrored(FrontFloor), FrontFloor, 0, Mirrored(FrontCorner), FrontCorner, SillM);
            yield return Pane(FrontCorner, SideCorner, SillM, FrontCorner, SideCorner, RoofM);
            yield return Pane(FrontFloor, SideFloor, 0, FrontCorner, SideCorner, SillM);
            yield return Pane(SideCorner, sideEnd, SillM, SideCorner, sideEnd, RoofM);
            yield return Pane(Mirrored(SideCorner), Mirrored(FrontCorner), SillM, Mirrored(SideCorner), Mirrored(FrontCorner), RoofM);
            yield return Pane(Mirrored(SideFloor), Mirrored(FrontFloor), 0, Mirrored(SideCorner), Mirrored(FrontCorner), SillM);
            yield return Pane(Mirrored(sideEnd), Mirrored(SideCorner), SillM, Mirrored(sideEnd), Mirrored(SideCorner), RoofM);
            var roofEnd = new Vector2(SideCorner.x, RoofGlassEndM);
            var roof = new[] { roofEnd, SideCorner, FrontCorner, Mirrored(FrontCorner), Mirrored(SideCorner), Mirrored(roofEnd) };
            yield return System.Array.ConvertAll(roof, point => new Vector3(point.x, RoofM, point.y));
        }

        private static Vector3[] Pane(Vector2 lowLeft, Vector2 lowRight, float lowM, Vector2 highLeft, Vector2 highRight, float highM) => new[]
        {
            new Vector3(lowLeft.x, lowM, lowLeft.y),
            new Vector3(lowRight.x, lowM, lowRight.y),
            new Vector3(highRight.x, highM, highRight.y),
            new Vector3(highLeft.x, highM, highLeft.y),
        };

        private static Vector2 Mirrored(Vector2 point) => new Vector2(-point.x, point.y);
    }
}
