using System;
using System.Collections.Generic;
using System.IO;
using DrillsSoccer.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DrillsSoccer.Editor
{
    /// <summary>All project and build settings live in code here, so CI builds are reproducible
    /// and settings changes are reviewable in pull requests.
    /// CI calls <see cref="BuildAndroid"/> through GameCI's buildMethod option.</summary>
    public static class BuildScript
    {
        public const string ApplicationId = "com.drillsoccer.app"; // must match google-services.json
        public const string ProductName = "Drills Soccer";
        public const string CompanyName = "Drills Soccer";
        public const string MainScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Drills Soccer/Open Main Scene")]
        public static void OpenMainScene()
        {
            EnsureMainScene();
            EditorSceneManager.OpenScene(MainScenePath);
        }

        [MenuItem("Drills Soccer/Apply Project Settings")]
        public static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, ApplicationId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EnsureShadersIncluded();
            EnsureMainScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        /// <summary>Adds every shader the app creates materials from at runtime (<see cref="Materials.RequiredShaders"/>)
        /// to "Always Included Shaders". Without this the build strips them and the 3D view draws pink.</summary>
        public static void EnsureShadersIncluded()
        {
            UnityEngine.Object settings = GraphicsSettings.GetGraphicsSettings();
            if (settings == null) throw new Exception("Graphics settings could not be loaded.");
            var so = new SerializedObject(settings);
            SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (string name in Materials.RequiredShaders)
            {
                Shader shader = Shader.Find(name);
                if (shader == null) throw new Exception($"Shader '{name}' does not exist in this Unity version.");
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) { present = true; break; }
                }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The shaders currently in "Always Included Shaders" (used by tests).</summary>
        public static List<Shader> AlwaysIncludedShaders()
        {
            var result = new List<Shader>();
            UnityEngine.Object settings = GraphicsSettings.GetGraphicsSettings();
            if (settings == null) return result;
            SerializedProperty list = new SerializedObject(settings).FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is Shader s) result.Add(s);
            }
            return result;
        }

        /// <summary>Creates the Main scene if it does not exist. It only holds <see cref="AppBootstrap"/>;
        /// everything else is created at runtime, so the scene never needs hand editing.</summary>
        public static void EnsureMainScene()
        {
            if (File.Exists(MainScenePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("App").AddComponent<AppBootstrap>();
            if (!EditorSceneManager.SaveScene(scene, MainScenePath))
                throw new Exception("Could not save " + MainScenePath);
            AssetDatabase.Refresh();
        }

        /// <summary>Entry point for CI (GameCI unity-builder with buildMethod).</summary>
        public static void BuildAndroid()
        {
            Dictionary<string, string> args = ReadArgs();
            ApplyProjectSettings();

            if (args.TryGetValue("buildVersion", out string version) && !string.IsNullOrEmpty(version) && version != "none")
                PlayerSettings.bundleVersion = version;
            if (args.TryGetValue("androidVersionCode", out string code) && int.TryParse(code, out int versionCode))
                PlayerSettings.Android.bundleVersionCode = versionCode;

            ConfigureSigning(args);

            bool appBundle = args.TryGetValue("androidExportType", out string export) && export == "androidAppBundle";
            EditorUserBuildSettings.buildAppBundle = appBundle;

            string output = args.TryGetValue("customBuildPath", out string path) && !string.IsNullOrEmpty(path)
                ? path
                : Path.Combine("Builds", "Android", appBundle ? "DrillsSoccer.aab" : "DrillsSoccer.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"Build result: {summary.result}, size {summary.totalSize} bytes, errors {summary.totalErrors}, output {output}");
            if (summary.result != BuildResult.Succeeded)
                throw new Exception($"Android build failed: {summary.result}");
        }

        static void ConfigureSigning(Dictionary<string, string> args)
        {
            args.TryGetValue("androidKeystoreName", out string keystore);
            if (string.IsNullOrEmpty(keystore))
            {
                Debug.LogWarning("No keystore given: building with the debug key. Fine locally, not for release.");
                PlayerSettings.Android.useCustomKeystore = false;
                return;
            }

            string keystorePath = Path.IsPathRooted(keystore) ? keystore : Path.GetFullPath(keystore);
            if (!File.Exists(keystorePath))
                throw new Exception($"Keystore not found at {keystorePath}. Check the ANDROID_KEYSTORE_BASE64 secret.");

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystorePath;
            PlayerSettings.Android.keystorePass = Arg(args, "androidKeystorePass");
            PlayerSettings.Android.keyaliasName = Arg(args, "androidKeyaliasName");
            PlayerSettings.Android.keyaliasPass = Arg(args, "androidKeyaliasPass");
        }

        static string Arg(Dictionary<string, string> args, string name)
        {
            if (args.TryGetValue(name, out string value) && !string.IsNullOrEmpty(value)) return value;
            throw new Exception($"Missing build argument -{name}.");
        }

        static Dictionary<string, string> ReadArgs()
        {
            var result = new Dictionary<string, string>();
            string[] argv = Environment.GetCommandLineArgs();
            for (int i = 0; i < argv.Length; i++)
            {
                if (!argv[i].StartsWith("-")) continue;
                string key = argv[i].TrimStart('-');
                string value = i + 1 < argv.Length && !argv[i + 1].StartsWith("-") ? argv[i + 1] : "";
                result[key] = value;
            }
            return result;
        }
    }
}
