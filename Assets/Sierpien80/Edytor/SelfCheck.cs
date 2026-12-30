using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace Sierpien80.Edytor
{
    /// <summary>Krótka kontrola bez uruchamiania scen: szkielet postaci, programy cieniujące i komplet zasobów. Wynik w Raport/kontrola.txt.</summary>
    public static class SelfCheck
    {
        private const float PoseToleranceM = 0.002f;

        [MenuItem("Sierpień 80/Sprawdź zasoby")]
        public static void Run()
        {
            var report = new StringBuilder();
            bool isRight = CheckSkeleton(report) & CheckShaders(report) & CheckContent(report);
            report.AppendLine(isRight ? "WYNIK: DOBRZE" : "WYNIK: ŹLE");
            Directory.CreateDirectory("Raport");
            File.WriteAllText("Raport/kontrola.txt", report.ToString());
            Debug.Log(report.ToString());
        }

        /// <summary>Pozy policzone tutaj muszą być takie same jak pozy, z których powstały ruchy.</summary>
        private static bool CheckSkeleton(StringBuilder report)
        {
            DataFile people = DataFile.Load("ludzie");
            float[] expected = people.Floats("proba.pozy");
            var moves = new MoveLibrary(people);
            var pose = new float[Skeleton.FloatsPerPose];
            var stance = new Stance();
            float worst = 0;
            string[] names = { "rozmawia", "slucha" };
            for (int i = 0; i < names.Length; i++)
            {
                moves.Pose(moves[names[i]], 0.25f, stance);
                Skeleton.WritePose(stance, pose, 0);
                for (int value = 0; value < pose.Length; value++)
                {
                    worst = Mathf.Max(worst, Mathf.Abs(pose[value] - expected[i * Skeleton.FloatsPerPose + value]));
                }
            }
            UnityEngine.Object.DestroyImmediate(moves.Texture);
            report.AppendLine($"szkielet: największa różnica {worst:0.00000}");
            return worst < PoseToleranceM;
        }

        private static bool CheckShaders(StringBuilder report)
        {
            bool isRight = true;
            foreach (Shader shader in Resources.LoadAll<Shader>("Shadery"))
            {
                ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader);
                int errors = messages.Count(message => message.severity == ShaderCompilerMessageSeverity.Error);
                report.AppendLine($"{shader.name}: działa {shader.isSupported}, błędy {errors}, uwagi {messages.Length - errors}");
                foreach (ShaderMessage message in messages.Take(12))
                {
                    report.AppendLine($"   {message.severity} {message.platform} {Path.GetFileName(message.file)}({message.line}): {message.message} {message.messageDetails}".TrimEnd());
                }
                isRight &= errors == 0 && shader.isSupported;
            }
            return isRight;
        }

        private static bool CheckContent(StringBuilder report)
        {
            int missing = 0;
            foreach (int scene in new[] { 1, 2 })
            {
                SceneContent content = SceneContent.Get(scene);
                foreach (string id in content.Lines.Keys)
                {
                    if (Resources.Load<AudioClip>("Dzwieki/mowa/" + id) == null)
                    {
                        missing++;
                        report.AppendLine("brakuje nagrania " + id);
                    }
                }
                foreach (string label in content.Buttons)
                {
                    report.AppendLine($"scena {scene}, przycisk „{label}”");
                }
            }
            report.AppendLine($"brakujące nagrania: {missing}");
            return missing == 0;
        }
    }
}
