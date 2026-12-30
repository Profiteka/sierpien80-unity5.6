using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace Sierpien80.Edytor
{
    /// <summary>Ustawia to, czego nie da się wpisać w pliki tekstowe projektu: wtyczkę OpenXR, funkcje gogli i scenę startową.</summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Sierpien80/Start.unity";
        private const string DoneKey = "Sierpien80.Ustawione";

        private static readonly string[] AndroidFeatures =
        {
            "MetaQuestFeature", "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile", "MetaQuestTouchProControllerProfile", "FoveatedRenderingFeature",
        };
        private static readonly string[] ComputerFeatures =
        {
            "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile", "MetaQuestTouchProControllerProfile",
        };

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool(DoneKey, false) && !Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.SetBool(DoneKey, true);
                    if (!System.IO.File.Exists(ScenePath))
                    {
                        Apply();
                    }
                }
            };
        }

        [MenuItem("Sierpień 80/Ustaw projekt od nowa")]
        public static void Apply()
        {
            EnableOpenXr(BuildTargetGroup.Android, AndroidFeatures);
            EnableOpenXr(BuildTargetGroup.Standalone, ComputerFeatures);
            SetPlayer();
            CreateStartScene();
            FixValidationIssues(BuildTargetGroup.Android);
            AssetDatabase.SaveAssets();
            Debug.Log("Projekt ustawiony: OpenXR, gogle Quest, scena startowa.");
        }

        private static void SetPlayer()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
        }

        private static void EnableOpenXr(BuildTargetGroup group, string[] wanted)
        {
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget all);
            if (all == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/XR"))
                {
                    AssetDatabase.CreateFolder("Assets", "XR");
                }
                all = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(all, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, all, true);
            }
            XRGeneralSettings settings = all.SettingsForBuildTarget(group);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettings>();
                settings.name = group + " Settings";
                AssetDatabase.AddObjectToAsset(settings, all);
                all.SetSettingsForBuildTarget(group, settings);
            }
            if (settings.Manager == null)
            {
                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = group + " Providers";
                AssetDatabase.AddObjectToAsset(manager, all);
                settings.Manager = manager;
            }
            settings.InitManagerOnStart = true;
            AssetDatabase.SaveAssets();
            if (!settings.Manager.activeLoaders.Any(loader => loader != null && loader.GetType().Name == "OpenXRLoader")
                && !XRPackageMetadataStore.AssignLoader(settings.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group))
            {
                throw new InvalidOperationException("Nie udało się włączyć OpenXR dla " + group);
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            OpenXRSettings openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXr == null)
            {
                throw new InvalidOperationException("Brak ustawień OpenXR dla " + group);
            }
            openXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            var enabled = new List<string>();
            foreach (OpenXRFeature feature in openXr.GetFeatures<OpenXRFeature>())
            {
                if (wanted.Contains(feature.GetType().Name))
                {
                    feature.enabled = true;
                    KeepPermissionsToMinimum(feature);
                    EditorUtility.SetDirty(feature);
                    enabled.Add(feature.GetType().Name);
                }
            }
            EditorUtility.SetDirty(openXr);
            AssetDatabase.SaveAssets();
            Debug.Log($"OpenXR {group}: {string.Join(", ", enabled)}; brakuje: {string.Join(", ", wanted.Except(enabled))}");
        }

        /// <summary>Wtyczka domyślnie żąda śledzenia wzroku i dostępu do internetu. Gra nie używa ani jednego, ani drugiego.</summary>
        private static void KeepPermissionsToMinimum(OpenXRFeature feature)
        {
            var fields = new SerializedObject(feature);
            Set(fields, "useEyeTracking", false);
            Set(fields, "forceRemoveInternetPermission", true);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(SerializedObject fields, string name, bool value)
        {
            SerializedProperty field = fields.FindProperty(name);
            if (field != null)
            {
                field.boolValue = value;
            }
        }

        /// <summary>Naprawia to, co wtyczka OpenXR uznaje za błąd wstrzymujący budowanie.</summary>
        private static void FixValidationIssues(BuildTargetGroup group)
        {
            // Część reguł wtyczki czyta ustawienia platformy zaznaczonej w oknie budowania, a nie tej, dla której się buduje.
            EditorUserBuildSettings.selectedBuildTargetGroup = group;
            var issues = new List<OpenXRFeature.ValidationRule>();
            OpenXRProjectValidation.GetCurrentValidationIssues(issues, group);
            foreach (OpenXRFeature.ValidationRule issue in issues)
            {
                Debug.Log($"OpenXR {group}: {(issue.error ? "błąd" : "uwaga")}: {issue.message}");
                if (issue.error && issue.fixIt != null && issue.fixItAutomatic)
                {
                    issue.fixIt();
                }
            }
        }

        /// <summary>Scena jest prawie pusta: wszystko buduje kod po starcie.</summary>
        private static void CreateStartScene()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                Scene previous = SceneManager.GetActiveScene();
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.black;
                RenderSettings.fog = false;
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
