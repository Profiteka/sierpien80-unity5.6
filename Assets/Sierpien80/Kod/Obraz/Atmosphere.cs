using UnityEngine;

namespace Sierpien80
{
    /// <summary>Pora dnia: słońce, niebo, mgła i lampy. Wspólne dla wszystkich programów cieniujących sceny.</summary>
    public static class Atmosphere
    {
        private const int MostLamps = 24;

        /// <summary>Światło pada stromiej, niż stoi tarcza słońca. Inaczej ziemia byłaby prawie cała w cieniu.</summary>
        private const float LightHeightDeg = 19;
        private const float DiscHeightDeg = 5.2f;
        private const float DawnSunTurnDeg = -30;

        /// <summary>Kierunek do słońca o świcie w układzie treści.</summary>
        public static Vector3 TowardsDawnSun => Curves.Around(1, DawnSunTurnDeg, Mathf.Tan(LightHeightDeg * Mathf.Deg2Rad));

        /// <summary>Świt w stoczni: niskie słońce, różowa mgiełka, chmury podświetlone od spodu.</summary>
        public static void SetDawn(DataFile crane)
        {
            Vector3 sun = Curves.ToUnity(TowardsDawnSun).normalized;
            Vector3 disc = Curves.ToUnity(Curves.Around(1, DawnSunTurnDeg, Mathf.Tan(DiscHeightDeg * Mathf.Deg2Rad))).normalized;
            SetSun(sun, disc, Palette.Light("#ffb878", 4 / Mathf.PI));
            SetAmbient(Palette.Light("#cfc9ea", 0.732f), Palette.Light("#b39c94", 0.732f));
            SetFog(Palette.Light("#dfb9ac"), Palette.Light("#ffd0a0", 1.05f), 0.8f, new Vector4(0.00185f, 0, 0, 0));
            // Mgła leży nisko nad ziemią i wodą, 31 metrów pod kabiną.
            Shader.SetGlobalVector("_MistShape", new Vector4(-31.2f, 1 / 9f, 0.0016f, 0.62f));
            SetSky(("#e7bfac", 0), ("#f4c3a0", 0.05f), ("#e0b0b0", 0.16f), ("#aba7cb", 0.4f), ("#7f94c5", 1));
            Shader.SetGlobalVector("_Grade", new Vector4(0.99f, 1.01f, 0.97f, 0.86f));
            SetLamps(null);
            SetShadowMap(crane, "stocznia", "Yard");
            SetShadowMap(crane, "kabina", "Cab");
            Shader.SetGlobalVector("_DepthBias", new Vector4(0.0008f, 0.0022f, 0, 0));
        }

        /// <summary>Zmierzch pod bramą: granatowe niebo, ostatni róż nad horyzontem i ciepłe lampy.</summary>
        public static void SetDusk(Json scene)
        {
            // Słońce już zaszło. Zostaje tylko strona, po której niebo jest najjaśniejsze.
            Vector3 glow = Curves.ToUnity(Curves.Around(1, 24, 0.03f)).normalized;
            SetSun(glow, glow, Vector4.zero);
            SetAmbient(Palette.Light("#6474c4", 0.62f), Palette.Light("#54466e", 0.62f));
            SetFog(Palette.Light("#4a3f7c"), Palette.Light("#a85a86"), 0.55f, new Vector4(0, 20, 1 / 205f, 1));
            Shader.SetGlobalVector("_MistShape", new Vector4(0, 1 / 2.2f, 0.011f, 0.42f));
            SetSky(("#dd7088", 0), ("#ab5c9a", 0.06f), ("#664f9f", 0.16f), ("#2f3d8e", 0.36f), ("#151f55", 1));
            Shader.SetGlobalVector("_Grade", new Vector4(1.03f, 1.01f, 0.95f, 0.84f));
            SetLamps(scene["swiatlo"]["lampy"]);
        }

        /// <summary>Wielka kula z niebem. Program cieniujący odsuwa ją na koniec widzenia.</summary>
        public static GameObject AddSky(Transform parent, bool isDusk)
        {
            Material material = Materials.Create("Niebo");
            if (isDusk)
            {
                material.SetColor("_HaloColor", new Color(0.88f, 0.46f, 0.5f, 0.55f));
                material.SetColor("_DiscColor", new Color(0, 0, 0, 0));
                material.SetColor("_CloudLit", Palette.Parse("#c77aa0"));
                material.SetColor("_CloudShade", Palette.Parse("#4a4283"));
                material.SetVector("_CloudShape", new Vector4(0.21f, 0.5f, 0.24f, 0.72f));
                material.SetVector("_CloudDrift", new Vector4(0.0009f, 0.0005f, 0, 0));
                material.SetFloat("_Stars", 0.7f);
            }
            else
            {
                material.SetColor("_HaloColor", new Color(1, 0.84f, 0.62f, 0.95f));
                material.SetColor("_DiscColor", Palette.Parse("#fff1c9"));
                material.SetColor("_CloudLit", Palette.Parse("#ffd9bd"));
                material.SetColor("_CloudShade", Palette.Parse("#a793b8"));
                material.SetVector("_CloudShape", new Vector4(0.17f, 0.46f, 0.26f, 0.88f));
                material.SetVector("_CloudDrift", new Vector4(0.0011f, 0.0006f, 0, 0));
            }
            GameObject sky = Scenery.AddRenderer(parent, "Niebo", Shapes.Sphere(1, 24, 48), material);
            sky.GetComponent<MeshFilter>().sharedMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000);
            return sky;
        }

        private static void SetSun(Vector3 light, Vector3 disc, Vector4 color)
        {
            Shader.SetGlobalVector("_SunDir", light);
            Shader.SetGlobalVector("_SunSeen", disc);
            Shader.SetGlobalVector("_SunColor", color);
        }

        private static void SetAmbient(Vector4 sky, Vector4 earth)
        {
            Shader.SetGlobalVector("_SkyLight", sky);
            Shader.SetGlobalVector("_EarthLight", earth);
        }

        private static void SetFog(Vector4 color, Vector4 towardsSun, float sunShare, Vector4 shape)
        {
            towardsSun.w = sunShare;
            Shader.SetGlobalVector("_FogColor", color);
            Shader.SetGlobalVector("_FogSunColor", towardsSun);
            Shader.SetGlobalVector("_FogShape", shape);
        }

        private static void SetSky(params (string Color, float Height)[] stops)
        {
            var values = new Vector4[stops.Length];
            for (int i = 0; i < stops.Length; i++)
            {
                values[i] = Palette.Light(stops[i].Color);
                values[i].w = stops[i].Height;
            }
            Shader.SetGlobalVectorArray("_SkyStops", values);
        }

        private static void SetLamps(Json lamps)
        {
            var places = new Vector4[MostLamps];
            var colors = new Vector4[MostLamps];
            int count = 0;
            if (lamps != null)
            {
                foreach (Json lamp in lamps)
                {
                    if (count == MostLamps)
                    {
                        break;
                    }
                    float reach = lamp["zasieg_m"].Number;
                    Vector3 place = Curves.ToUnity(new Vector3(lamp["x_m"].Number, lamp["y_m"].Number, lamp["z_m"].Number));
                    places[count] = new Vector4(place.x, place.y, place.z, 1 / (reach * reach));
                    colors[count] = Palette.Light(lamp["kolor"].Text, lamp["moc"].Number);
                    count++;
                }
            }
            Shader.SetGlobalVectorArray("_LampPlace", places);
            Shader.SetGlobalVectorArray("_LampColor", colors);
            Shader.SetGlobalInteger("_LampCount", count);
        }

        /// <summary>Mapa cieni policzona razem z bryłami. Pokazuje, jak głęboko w świetle leży pierwsza przeszkoda.</summary>
        private static void SetShadowMap(DataFile data, string name, string shaderName)
        {
            float[] about = data.Floats(name + ".cien.opis");
            int width = (int)about[12];
            int height = (int)about[13];
            // Szesnastobitowy zapis jest dwa razy mniejszy, ale nie każda karta graficzna go zna.
            bool isShort = SystemInfo.SupportsTextureFormat(TextureFormat.R16);
            var map = new Texture2D(width, height, isShort ? TextureFormat.R16 : TextureFormat.RFloat, false, true) { name = "Cien_" + name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (isShort)
            {
                map.SetPixelData(data.Bytes(name + ".cien"), 0);
            }
            else
            {
                map.SetPixelData(System.Array.ConvertAll(data.UShorts(name + ".cien"), depth => depth / 65535f), 0);
            }
            map.Apply(false, true);
            Materials.Own(map);
            Shader.SetGlobalTexture($"_{shaderName}Depth", map);
            Shader.SetGlobalVector($"_{shaderName}Size", new Vector4(width, height, 1f / width, 1f / height));
            var rows = new Vector4[3];
            for (int row = 0; row < 3; row++)
            {
                rows[row] = new Vector4(about[row * 4], about[row * 4 + 1], about[row * 4 + 2], about[row * 4 + 3]);
            }
            Shader.SetGlobalVectorArray($"_{shaderName}Rows", rows);
        }
    }
}
