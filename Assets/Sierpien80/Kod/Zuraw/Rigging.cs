using UnityEngine;

namespace Sierpien80
{
    /// <summary>
    /// Obrotowa część żurawia: wysięgnik nad dachem kabiny, liny, hak i ładunek. Obraca się wokół osi żurawia
    /// i tylko ona się rusza. Liny, hak i ładunek wiszą na czubku jako jedno sztywne wahadło.
    /// </summary>
    public sealed class Rigging
    {
        private const float FootAheadM = 1.2f;
        private const float FootHeightM = 3.3f;
        private const float TipHeightM = 13.5f;
        private const float SlingM = 4.5f;
        private const float BlockM = 1.6f;
        private const float ShadeM = 0.35f;

        /// <summary>Kołysanie: tłumione wahadło, które odchyla się przeciwnie do ruchu. Wychylenie w metrach przy ładunku.</summary>
        private const float SwayPerDegS = 0.16f;
        private const float SwayStiffness = 1.5f;
        private const float SwayDamping = 0.9f;
        private const float CalmBelowM = 4;

        public readonly GameObject Root;
        private readonly Transform boom;
        private readonly Transform pendulum;
        private readonly Transform ropes;
        private readonly Transform hook;
        private readonly Transform load;
        private readonly Transform shade;
        private readonly Material shadeMaterial;
        private readonly float floorM;
        private readonly float loadHeightM;
        private readonly float boomM;
        private float swayM;
        private float swaySpeed;
        private float? lastSlewDeg;

        public Rigging(Transform parent, DataFile data, Json scene, Material material)
        {
            Json size = scene["przestrzen"]["ladunek"];
            loadHeightM = size["wysokosc_m"].Number;
            floorM = scene["kabina"]["podloga_nad_ziemia_m"].Number;
            float supportsM = scene["przestrzen"]["podpory"]["promien_m"].Number;
            boomM = new Vector2(supportsM - FootAheadM, TipHeightM - FootHeightM).magnitude;

            Root = new GameObject("Zuraw");
            Root.transform.SetParent(parent, false);
            Root.transform.localPosition = Curves.ToUnity(new Vector3(0, 0, scene["kabina"]["przed_osia_zurawia_m"].Number));
            Scenery.AddRenderer(Root.transform, "obrotnica", Scenery.LoadMesh(data, "obrotnica"), material);
            boom = Scenery.AddRenderer(Root.transform, "wysiegnik", Scenery.LoadMesh(data, "wysiegnik"), material).transform;
            boom.localPosition = new Vector3(0, FootHeightM, FootAheadM);
            pendulum = new GameObject("wahadlo").transform;
            pendulum.SetParent(Root.transform, false);
            ropes = Scenery.AddRenderer(pendulum, "liny", Scenery.LoadMesh(data, "liny"), material).transform;
            hook = Scenery.AddRenderer(pendulum, "hak", Scenery.LoadMesh(data, "hak"), material).transform;
            load = Scenery.AddRenderer(pendulum, "ladunek", Scenery.LoadMesh(data, "ladunek"), material).transform;

            shadeMaterial = Materials.Panel(SoftSpot(), false, -40);
            shade = Scenery.AddRenderer(Root.transform, "Cien_ladunku", Scenery.Quad(size["dlugosc_m"].Number * 1.35f, size["szerokosc_m"].Number * 1.45f), shadeMaterial).transform;
            shade.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        }

        public void Update(float deltaS, CraneState crane)
        {
            UpdateSway(deltaS, crane);
            float radiusM = crane.RadiusM;
            float loadY = crane.LoadBottomM - floorM;
            float hookY = loadY + loadHeightM + SlingM;

            Root.transform.localRotation = Quaternion.Euler(0, -crane.SlewDeg, 0);
            float lift = Mathf.Acos((radiusM - FootAheadM) / boomM);
            float tipY = FootHeightM + boomM * Mathf.Sin(lift);
            boom.localRotation = Quaternion.Euler(-lift * Mathf.Rad2Deg, 0, 0);

            // Zero wahadła jest na czubku wysięgnika, więc obrót odchyla liny, hak i ładunek razem.
            pendulum.localPosition = new Vector3(0, tipY, radiusM);
            pendulum.localRotation = Quaternion.Euler(0, 0, Mathf.Atan(swayM / (tipY - loadY)) * Mathf.Rad2Deg);
            ropes.localScale = new Vector3(1, tipY - hookY - BlockM, 1);
            hook.localPosition = new Vector3(0, hookY - tipY, 0);
            load.localPosition = new Vector3(0, loadY - tipY, 0);

            // Cień pod ładunkiem pokazuje, nad czym wisi. Im niżej ładunek, tym cień ciemniejszy.
            shade.localPosition = new Vector3(swayM, ShadeM - floorM, radiusM);
            shadeMaterial.SetColor("_Tint", new Color(0.13f, 0.1f, 0.17f, Mathf.Clamp01(0.62f - 0.02f * crane.LoadBottomM)));
        }

        /// <summary>Lekkie kołysanie po ruszeniu i zatrzymaniu. Tylko na oko: nie zmienia miejsca odłożenia.</summary>
        private void UpdateSway(float deltaS, CraneState crane)
        {
            float slewDegS = lastSlewDeg == null || deltaS <= 0 ? 0 : (crane.SlewDeg - lastSlewDeg.Value) / deltaS;
            lastSlewDeg = crane.SlewDeg;
            // Obrót w lewo jest dodatni, a w układzie wysięgnika „w prawo” to oś X. Ładunek zostaje z tyłu.
            float restM = crane.LoadBottomM < CalmBelowM ? 0 : slewDegS * SwayPerDegS;
            swaySpeed += ((restM - swayM) * SwayStiffness - swaySpeed * SwayDamping) * deltaS;
            swayM += swaySpeed * deltaS;
            if (crane.IsPlaced)
            {
                swayM *= Mathf.Max(0, 1 - 4 * deltaS);
            }
        }

        /// <summary>Miękka prostokątna plama: cień ładunku nie ma ostrych brzegów.</summary>
        private static Texture2D SoftSpot()
        {
            const int width = 96;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "Cien", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float across = Curves.Smooth(0, 0.3f, Mathf.Min(x, width - 1 - x) / (float)width);
                    float along = Curves.Smooth(0, 0.34f, Mathf.Min(y, height - 1 - y) / (float)height);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(255 * across * along));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return Materials.Own(texture);
        }
    }
}
