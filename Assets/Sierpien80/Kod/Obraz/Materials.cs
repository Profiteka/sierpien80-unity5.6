using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Sierpien80
{
    /// <summary>Materiały aplikacji. Programy cieniujące leżą w zasobach, więc każdy trafia do gotowej aplikacji.</summary>
    public static class Materials
    {
        private const int LayerCount = 16;
        private const int LayerSize = 512;

        /// <summary>Skąd bryła bierze cień słońca.</summary>
        public enum SunShadow
        {
            None = 0,
            Vertices = 1,
            Yard = 2,
            Cab = 3,
        }

        private static readonly Dictionary<string, Shader> Shaders = new Dictionary<string, Shader>();
        private static readonly List<Object> Made = new List<Object>();

        /// <summary>Wczytuje tekstury wspólne dla wszystkich brył. Wywołaj raz, na starcie.</summary>
        public static void Prepare()
        {
            Shaders.Clear();
            Made.Clear();
            Shader.SetGlobalTexture("_MaterialA", BuildArray("a"));
            Shader.SetGlobalTexture("_MaterialB", BuildArray("b"));
            Shader.SetGlobalTexture("_Noise", Resources.Load<Texture2D>("Materialy/szum_chmury"));
            Shader.SetGlobalTexture("_Waves", Resources.Load<Texture2D>("Materialy/szum_fale"));
            Shader.SetGlobalTexture("_MirrorTex", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_SeaMirrorTex", Texture2D.blackTexture);
            Shader.SetGlobalFloat("_MirrorShare", 0);
            Shader.SetGlobalFloat("_SeaMirrorShare", 0);
        }

        /// <summary>Zwalnia wszystko, co powstało od ostatniego wywołania. Tekstury wspólne zostają.</summary>
        public static void Release()
        {
            Made.ForEach(Object.Destroy);
            Made.Clear();
        }

        public static Material Solid(SunShadow shadow, float sunScale = 1, float lightScale = 1, float glow = 1)
        {
            Material material = Create("Bryla");
            material.SetFloat("_ShadowKind", (float)shadow);
            material.SetFloat("_SunScale", sunScale);
            material.SetFloat("_LightScale", lightScale);
            material.SetFloat("_GlowStrength", glow);
            return material;
        }

        /// <summary>Bryła tuż przy oczach gracza: drobniejsza tekstura i inny udział rdzy.</summary>
        public static Material Near(Material material, float detail, float rust)
        {
            material.SetFloat("_Detail", detail);
            material.SetFloat("_Rust", rust);
            return material;
        }

        public static Material People(bool isPatterned)
        {
            Material material = Create("Ludzie");
            if (isPatterned)
            {
                material.EnableKeyword("_WZORY");
            }
            material.SetFloat("_UsesYardShadow", isPatterned ? 0 : 1);
            material.SetColor("_RimColor", Palette.Parse(isPatterned ? "#c9a2e8" : "#ffd9b8"));
            material.SetFloat("_RimStrength", isPatterned ? 0.42f : 0.8f);
            return material;
        }

        public static Material PeopleSunShadow()
        {
            Material material = Create("LudzieCien");
            Vector3 sun = Atmosphere.TowardsDawnSun;
            // Kierunek jest w układzie treści, bo tam program spłaszcza sylwetkę.
            material.SetVector("_ShadeWay", new Vector4(-sun.x / sun.y, 0, -sun.z / sun.y, 0));
            material.SetColor("_ShadeColor", Palette.Parse("#6d5266"));
            return material;
        }

        public static Material PeopleContactShade()
        {
            Material material = Create("LudziePlama");
            material.SetVector("_ShadeWay", new Vector4(0, 0.6f, 0, 0));
            material.SetColor("_ShadeColor", Palette.Parse("#1c1438"));
            return material;
        }

        /// <summary>Gładka barwa bez światła sceny.</summary>
        public static Material Unlit(Color color) => Flat(color, 0, BlendMode.One, BlendMode.Zero, true, (int)RenderQueue.Geometry + 20);

        /// <summary>Przezroczysta barwa bez światła sceny.</summary>
        public static Material Veil(Color color, int queue = (int)RenderQueue.Transparent) => Flat(color, 0, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, queue);

        /// <summary>Okrągła poświata, która tylko dodaje światła.</summary>
        public static Material Glow(Color color, float strength, float fogShare = 0)
        {
            Material material = Flat(color, 2, BlendMode.SrcAlpha, BlendMode.One, false, (int)RenderQueue.Transparent + 10);
            material.SetFloat("_Strength", strength);
            material.SetFloat("_FogShare", fogShare);
            return material;
        }

        /// <summary>Snop światła pod lampą: najjaśniejszy u góry i pośrodku.</summary>
        public static Material Beam(Color color, float strength)
        {
            Material material = Flat(color, 3, BlendMode.SrcAlpha, BlendMode.One, false, (int)RenderQueue.Transparent + 8);
            material.SetFloat("_Strength", strength);
            material.SetFloat("_FadeNear", 2.5f);
            return material;
        }

        /// <summary>Napis albo rysunek z przezroczystym tłem.</summary>
        public static Material Panel(Texture texture, bool isOnTop = false, int order = 0)
        {
            Material material = Flat(Color.white, 1, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, (int)RenderQueue.Transparent + 60 + order);
            material.SetTexture("_Map", texture);
            if (isOnTop)
            {
                material.SetFloat("_Test", (float)CompareFunction.Always);
            }
            return material;
        }

        public static Material Glass()
        {
            return Create("Szklo");
        }

        public static Material Hands(bool isInCab)
        {
            Material material = Create("Dlonie");
            material.SetFloat("_InCab", isInCab ? 1 : 0);
            return material;
        }

        public static Material Create(string shader)
        {
            if (!Shaders.TryGetValue(shader, out Shader found) || !found)
            {
                Shaders[shader] = found = Resources.Load<Shader>("Shadery/" + shader);
                if (!found)
                {
                    throw new System.InvalidOperationException($"Brakuje programu cieniującego {shader}");
                }
            }
            return Own(new Material(found) { name = shader });
        }

        /// <summary>Zapisuje rzecz do zwolnienia razem ze sceną.</summary>
        public static T Own<T>(T item) where T : Object
        {
            Made.Add(item);
            return item;
        }

        private static Material Flat(Color color, int kind, BlendMode from, BlendMode to, bool writes, int queue)
        {
            Material material = Create("Plasko");
            material.SetColor("_Tint", color);
            material.SetFloat("_Kind", kind);
            material.SetFloat("_From", (float)from);
            material.SetFloat("_To", (float)to);
            material.SetFloat("_Writes", writes ? 1 : 0);
            material.renderQueue = queue;
            return material;
        }

        /// <summary>Składa szesnaście tekstur materiałów w jedną tablicę, żeby wszystkie bryły rysowały się jednym materiałem.</summary>
        private static Texture BuildArray(string kind)
        {
            var layers = new Texture2D[LayerCount];
            for (int i = 0; i < LayerCount; i++)
            {
                layers[i] = Resources.Load<Texture2D>($"Materialy/mat_{i:00}_{kind}");
            }
            GraphicsFormat format = layers[0].graphicsFormat;
            // Karta w komputerze nie zna zapisu tekstur z gogli, więc w edytorze tekstury trzeba przerysować.
            bool canCopy = (SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes) != 0 && SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample);
            foreach (Texture2D layer in layers)
            {
                canCopy &= layer.graphicsFormat == format && layer.width == LayerSize && layer.height == LayerSize && layer.mipmapCount == layers[0].mipmapCount;
            }
            Texture array = canCopy ? Copied(layers, format) : Drawn(layers);
            array.name = "Materialy_" + kind;
            array.wrapMode = TextureWrapMode.Repeat;
            array.filterMode = FilterMode.Trilinear;
            array.anisoLevel = 2;
            return array;
        }

        private static Texture Copied(Texture2D[] layers, GraphicsFormat format)
        {
            var array = new Texture2DArray(LayerSize, LayerSize, LayerCount, format, TextureCreationFlags.MipChain, layers[0].mipmapCount);
            for (int i = 0; i < LayerCount; i++)
            {
                Graphics.CopyTexture(layers[i], 0, array, i);
            }
            return array;
        }

        private static Texture Drawn(Texture2D[] layers)
        {
            var array = new RenderTexture(LayerSize, LayerSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = LayerCount,
                useMipMap = true,
                autoGenerateMips = false,
            };
            array.Create();
            for (int i = 0; i < LayerCount; i++)
            {
                Graphics.Blit(layers[i], array, 0, i);
            }
            array.GenerateMips();
            return array;
        }
    }
}
