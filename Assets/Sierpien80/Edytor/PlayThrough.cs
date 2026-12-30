using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Sierpien80.Edytor
{
    /// <summary>
    /// Próby bez gogli: komputer sam przechodzi obie sceny albo zatrzymuje się w wybranym miejscu i robi zdjęcia.
    /// Wyniki trafiają do folderu Raport: proba.txt oraz obrazy w Raport/obraz.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayThrough
    {
        private const string RequestKey = "Sierpien80.Proba";
        private const string PicturesFolder = "Raport/obraz";
        private const float FrameS = 0.05f;
        /// <summary>Tyle sekund bez ani jednej klatki znaczy, że gra się nie uruchomiła albo stanęła.</summary>
        private const double StuckAfterS = 60;

        private static readonly StringBuilder Report = new StringBuilder();
        private static Autopilot pilot;
        private static int errors;
        private static double lastStepAt;

        static PlayThrough()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.ExitingPlayMode || change == PlayModeStateChange.EnteredEditMode)
                {
                    CleanUp();
                }
            };
            // Po przeładowaniu kodu przy wejściu w tryb gry prośba o próbę czeka w sesji edytora.
            if (SessionState.GetString(RequestKey, "").Length > 0 && EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Prepare(SessionState.GetString(RequestKey, ""));
            }
        }

        [MenuItem("Sierpień 80/Przejdź obie sceny samodzielnie")]
        public static void Whole() => Begin("cale");

        /// <summary>Zdjęcia z wybranego miejsca: „scena etap sekundy prawo,góra,szerokość …”, na przykład „1 S1-4 12 0,-10,80 60,0,80”.</summary>
        public static void Pictures(string argument) => Begin(argument);

        private static void Begin(string request)
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Unity już jest w trybie gry.");
            }
            SessionState.SetString(RequestKey, request);
            Prepare(request);
            EditorSceneManager.OpenScene(ProjectSetup.ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static void Prepare(string request)
        {
            Report.Clear();
            errors = 0;
            Directory.CreateDirectory(PicturesFolder);
            Application.logMessageReceived -= CountErrors;
            Application.logMessageReceived += CountErrors;
            pilot = new Autopilot(Write, TakePicture);
            string[] words = request.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words[0] == "cale")
            {
                App.StartAt = (Director.StartScreen, null);
                pilot.PlayEverything();
            }
            else
            {
                int scene = int.Parse(words[0], CultureInfo.InvariantCulture);
                App.StartAt = (scene, words[1] == "-" ? null : words[1]);
                pilot.TakePictures(scene, Number(words[2]), words.Skip(3).Select(ViewOf).ToList());
            }
            Rehearsal.Drive = Step;
            lastStepAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Watch;
            EditorApplication.update += Watch;
        }

        private static void Watch()
        {
            if (EditorApplication.isPlaying && EditorApplication.timeSinceStartup - lastStepAt > StuckAfterS)
            {
                Write("BŁĄD: gra się nie uruchomiła albo stanęła.");
                Finish();
            }
        }

        private static void Step(float deltaS)
        {
            // Każda klatka to tyle samo czasu w grze, bez względu na to, jak szybko rysuje ją ten komputer.
            Time.captureDeltaTime = FrameS;
            lastStepAt = EditorApplication.timeSinceStartup;
            try
            {
                pilot.Step(deltaS);
            }
            catch (Exception exception)
            {
                Write("BŁĄD: " + exception);
                Finish();
                return;
            }
            if (pilot.IsDone)
            {
                Finish();
            }
        }

        private static void Finish()
        {
            Write($"błędy w dzienniku: {errors}; wynik: {(errors == 0 && !pilot.HasFailed ? "DOBRZE" : "ŹLE")}");
            CleanUp();
            EditorApplication.ExitPlaymode();
        }

        private static void CleanUp()
        {
            SessionState.EraseString(RequestKey);
            Application.logMessageReceived -= CountErrors;
            EditorApplication.update -= Watch;
            Rehearsal.Drive = null;
            Time.captureDeltaTime = 0;
        }

        private static void Write(string line)
        {
            Report.AppendLine(line);
            File.WriteAllText("Raport/proba.txt", Report.ToString());
        }

        private static void CountErrors(string message, string stack, LogType type)
        {
            // Bez podłączonych gogli wtyczka OpenXR zgłasza brak urządzenia. Próba go nie potrzebuje.
            bool isMissingHeadset = message.Contains("OpenXR") || message.Contains("XR Plug-in") || stack.Contains("XR.Management");
            if (type != LogType.Log && type != LogType.Warning && !isMissingHeadset)
            {
                errors++;
                if (errors <= 10)
                {
                    Write("   błąd z dziennika: " + message.Split('\n')[0]);
                }
            }
        }

        private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

        private static (float Right, float Up, float Wide) ViewOf(string text)
        {
            float[] values = text.Split(',').Select(Number).ToArray();
            return (values[0], values.Length > 1 ? values[1] : 0, values.Length > 2 ? values[2] : 80);
        }

        /// <summary>Rysuje to, co widzi gracz, po obróceniu głowy o podane kąty.</summary>
        private static bool TakePicture(string name, float right, float up, float wide)
        {
            const int width = 1500;
            const int height = 1000;
            PlayerRig rig = App.Current.Rig;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var holder = new GameObject("Aparat");
            var camera = holder.AddComponent<Camera>();
            camera.CopyFrom(rig.Camera);
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.aspect = (float)width / height;
            camera.fieldOfView = Camera.HorizontalToVerticalFieldOfView(wide, camera.aspect);
            Vector3 ahead = Vector3.ProjectOnPlane(rig.Head.forward, Vector3.up);
            camera.transform.SetPositionAndRotation(rig.Eyes, Quaternion.LookRotation(ahead) * Quaternion.Euler(0, right, 0) * Quaternion.Euler(-up, 0, 0));
            camera.targetTexture = target;
            UniversalAdditionalCameraData settings = camera.GetUniversalAdditionalCameraData();
            settings.allowXRRendering = false;
            settings.renderPostProcessing = false;
            settings.renderShadows = false;
            camera.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes($"{PicturesFolder}/{name}.jpg", image.EncodeToJPG(88));
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(holder);
            target.Release();
            UnityEngine.Object.Destroy(target);
            Write($"   zdjęcie {name}: rysowań {UnityStats.drawCalls}, zmian materiału {UnityStats.setPassCalls}, trójkątów {UnityStats.triangles}");
            return true;
        }
    }
}
