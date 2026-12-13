// Ps2Build.cs - builds the Android APK (PS2 > Build Android APK, or ps2cs/build-apk.ps1).
//
// 64-bit (IL2CPP, ARM64), portrait, signed with Unity's debug key: for installing by hand
// (adb install, or copying the file to the phone), not for a store. The APK goes to
// unity/Builds/ (git-ignored, as big files stay out of git).
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PhantasyStar2.EditorTools
{
    public static class Ps2Build
    {
        // raise both with each APK handed out (the Windows build shows the same version)
        const string Version = "0.154";
        const int VersionCode = 154;

        [MenuItem("PS2/Build Android APK")]
        public static void Android()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "ps2.apk"));
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-ps2apk") path = args[i + 1];
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            PlayerSettings.productName = "Phantasy Star II";
            PlayerSettings.companyName = "PS2 Remake";
            // raise both with each APK handed out, so Android installs it over the last one
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.ps2remake.game");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // turns with the phone: upright, or on either side (Ps2TouchPad lays out both)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.useAnimatedAutorotation = true;
            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            string line = $"[ps2] apk: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:F0} s -> {path}";
            Debug.Log(line);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(path), "build.txt"), line + "\n");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>A Windows build (PS2 > Build Windows, or ps2cs/build-win.ps1): a wide window,
        /// 1600 x 900 and resizable, to see the game sideways (fill screen is on at the first start).
        /// Goes to unity/Builds/win/ (git-ignored), ps2.exe and its data folder beside it.</summary>
        [MenuItem("PS2/Build Windows")]
        public static void Windows()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "win", "ps2.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            PlayerSettings.productName = "Phantasy Star II";
            PlayerSettings.companyName = "PS2 Remake";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(sc => sc.enabled).Select(sc => sc.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            string line = $"[ps2] windows: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:F0} s -> {path}";
            Debug.Log(line);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(path), "build.txt"), line + (char)10);
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
