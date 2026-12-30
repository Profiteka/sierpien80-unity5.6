using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Sierpien80.Edytor
{
    /// <summary>Buduje aplikację na gogle: plik Budowa/Sierpien80.apk w folderze projektu.</summary>
    public static class BuildApk
    {
        public const string ApkPath = "Budowa/Sierpien80.apk";

        [MenuItem("Sierpień 80/Zbuduj APK na gogle")]
        public static void Build()
        {
            Run(BuildOptions.CompressWithLz4HC);
        }

        /// <summary>Szybsza budowa do prób: z dziennikiem i pomiarami.</summary>
        [MenuItem("Sierpień 80/Zbuduj APK do prób")]
        public static void BuildForTests()
        {
            Run(BuildOptions.Development | BuildOptions.CompressWithLz4);
        }

        private static void Run(BuildOptions options)
        {
            if (!File.Exists(ProjectSetup.ScenePath))
            {
                ProjectSetup.Apply();
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android
                && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                throw new InvalidOperationException("Nie da się przełączyć projektu na Androida. Czy moduł Android Build Support jest zainstalowany?");
            }
            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = options,
            });
            BuildSummary summary = report.summary;
            string errors = string.Join("\n", report.steps.SelectMany(step => step.messages).Where(message => message.type == LogType.Error || message.type == LogType.Exception).Select(message => message.content));
            string text = $"Budowa: {summary.result}, {summary.totalSize / 1048576f:0.0} MB, {summary.totalTime.TotalMinutes:0.0} min, błędy {summary.totalErrors}\n{errors}";
            Directory.CreateDirectory("Raport");
            File.WriteAllText("Raport/budowa.txt", text);
            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(text);
            }
            Debug.Log(text);
        }
    }
}
