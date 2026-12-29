using UnityEditor;
using UnityEngine;

namespace Suffer.Editor
{
    /// <summary>
    /// Build Script (M7).
    /// Automated AAB build for Play Store submission.
    /// Usage: unity -executeMethod Suffer.Editor.BuildScript.BuildAAB -quit -nographics
    /// </summary>
    public class BuildScript
    {
        // ────────────────────────────────────────────────────────────────────────────────────────────

        [MenuItem("Build/Build Android AAB")]
        public static void BuildAAB()
        {
            Debug.Log("[BuildScript] Starting AAB build...");

            // Scenes to include
            string[] scenes = new[]
            {
                "Assets/_Project/Scenes/Boot.unity",
                "Assets/_Project/Scenes/Gameplay.unity",
                "Assets/_Project/Scenes/UI.unity",
            };

            // Build settings
            var buildOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "Builds/Android/Suffer-board.aab",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None, // Release build (no debug)
            };

            // Configure Android settings
            ConfigureAndroidSettings();

            // Build
            var report = BuildPipeline.BuildPlayer(buildOptions);

            // Check result
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildScript] ✓ Build succeeded!");
                Debug.Log($"[BuildScript] Size: {report.summary.totalSize / (1024f * 1024f):F1} MB");
                Debug.Log($"[BuildScript] Output: {buildOptions.locationPathName}");
            }
            else if (report.summary.result == BuildResult.Failed)
            {
                Debug.LogError("[BuildScript] ✗ Build failed!");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Build/Build Android APK (Debug)")]
        public static void BuildAPKDebug()
        {
            Debug.Log("[BuildScript] Starting debug APK build...");

            string[] scenes = new[]
            {
                "Assets/_Project/Scenes/Boot.unity",
                "Assets/_Project/Scenes/Gameplay.unity",
                "Assets/_Project/Scenes/UI.unity",
            };

            var buildOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "Builds/Android/Suffer-board-debug.apk",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development, // Debug mode
            };

            var report = BuildPipeline.BuildPlayer(buildOptions);

            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildScript] ✓ Debug APK built!");
                Debug.Log($"[BuildScript] Output: {buildOptions.locationPathName}");
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private static void ConfigureAndroidSettings()
        {
            // Player settings
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = System.Environment.GetEnvironmentVariable("HOME") + "/.android/sufferboard.keystore";
            PlayerSettings.Android.keystorePass = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS") ?? "placeholder";
            PlayerSettings.Android.keyaliasName = "sufferboard";
            PlayerSettings.Android.keyaliasPass = System.Environment.GetEnvironmentVariable("ANDROID_KEY_PASS") ?? "placeholder";

            // Build settings
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.suffergames.sufferboard");

            // Graphics
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            GraphicsDeviceType[] graphicsAPIs = { GraphicsDeviceType.OpenGLES3 };
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, graphicsAPIs);

            // IL2CPP
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // Optimization
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.High);

            // App bundle
            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            Debug.Log("[BuildScript] Android settings configured");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        [MenuItem("Build/Print Build Info")]
        public static void PrintBuildInfo()
        {
            Debug.Log("=== BUILD INFORMATION ===");
            Debug.Log($"Platform: {EditorUserBuildSettings.activeBuildTarget}");
            Debug.Log($"Bundle Version: {PlayerSettings.bundleVersion}");
            Debug.Log($"Build Number: {PlayerSettings.Android.bundleVersionCode}");
            Debug.Log($"Package Name: {PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)}");
            Debug.Log($"Scripting Backend: {PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android)}");
            Debug.Log($"Target Architectures: {PlayerSettings.Android.targetArchitectures}");
            Debug.Log($"Build App Bundle: {EditorUserBuildSettings.buildAppBundle}");
            Debug.Log("========================");
        }
    }
}
