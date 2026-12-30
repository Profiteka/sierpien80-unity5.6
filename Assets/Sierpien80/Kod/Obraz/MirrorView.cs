using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Sierpien80
{
    /// <summary>
    /// Odbicie w wodzie i kałużach. Rysuje scenę raz, z miejsca, w którym byłoby oko gracza odbite w tafli.
    /// Oczy prawie się nie przemieszczają, więc jeden obraz wystarcza na cały postój, a gogle nie rysują sceny dwa razy na klatkę.
    /// </summary>
    public static class MirrorView
    {
        /// <summary>Warstwa z bryłami, które widać w odbiciu.</summary>
        public const int Layer = 8;

        /// <param name="name">początek nazw w programie cieniującym: „_Mirror” albo „_SeaMirror”</param>
        /// <param name="eyes">oczy gracza w układzie Unity</param>
        /// <param name="planeY">wysokość tafli</param>
        /// <param name="look">w którą stronę patrzy odbite oko</param>
        public static void Capture(string name, Vector3 eyes, float planeY, Vector3 look, float widthDeg, int width, int height, float farM)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Odbicie" + name,
                antiAliasing = 4,
                wrapMode = TextureWrapMode.Clamp,
            };
            target.Create();
            Materials.Own(target);
            var holder = new GameObject("Oko_odbicia");
            var camera = holder.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.transform.SetPositionAndRotation(new Vector3(eyes.x, 2 * planeY - eyes.y, eyes.z), Quaternion.LookRotation(look));
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = farM;
            camera.aspect = (float)width / height;
            camera.fieldOfView = Camera.HorizontalToVerticalFieldOfView(widthDeg, camera.aspect);
            camera.clearFlags = CameraClearFlags.SolidColor;
            // Przezroczyste tło mówi wodzie, że w tym miejscu odbija się samo niebo.
            camera.backgroundColor = Color.clear;
            camera.cullingMask = 1 << Layer;
            camera.targetTexture = target;
            UniversalAdditionalCameraData settings = camera.GetUniversalAdditionalCameraData();
            settings.allowXRRendering = false;
            settings.renderPostProcessing = false;
            settings.renderShadows = false;
            Matrix4x4 view = camera.projectionMatrix * camera.worldToCameraMatrix;
            // Pod taflą nie ma nic do odbicia, więc zaczynamy rysować dopiero nad nią.
            Vector3 point = camera.worldToCameraMatrix.MultiplyPoint(new Vector3(0, planeY + 0.03f, 0));
            Vector3 normal = camera.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
            camera.projectionMatrix = camera.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
            Shader.SetGlobalFloat(name + "Share", 0);
            camera.Render();
            camera.targetTexture = null;
            Object.Destroy(holder);
            Shader.SetGlobalTexture(name + "Tex", target);
            Shader.SetGlobalMatrix(name + "View", view);
            Shader.SetGlobalFloat(name + "Share", 1);
        }

        /// <summary>Przenosi obiekt i wszystko, co zawiera, na warstwę widoczną w odbiciu.</summary>
        public static void Show(GameObject root)
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                item.gameObject.layer = Layer;
            }
        }
    }
}
