using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ZhukovskyGames.DebugBridge.Editor {
    /// <summary>
    /// Builds a normal (non-development) player with the DEBUG_BRIDGE define, so it looks and runs
    /// exactly like the release build but can be driven with -debugbridge.
    /// Batch mode: -executeMethod ZhukovskyGames.DebugBridge.Editor.DebugBridgeBuild.BuildWindows -debugBridgeBuildPath &lt;exe&gt;
    /// </summary>
    public static class DebugBridgeBuild {
        public const string Define = "DEBUG_BRIDGE";

        [MenuItem("Tools/Debug Bridge/Build Windows Player With Bridge...")]
        private static void BuildWindowsMenu() {
            string path = EditorUtility.SaveFilePanel("Bridge build", "", Application.productName + ".exe", "exe");
            if (!string.IsNullOrEmpty(path)) {
                Build(path, BuildTarget.StandaloneWindows64);
            }
        }

        public static void BuildWindows() {
            string path = GetArg("-debugBridgeBuildPath");
            if (string.IsNullOrEmpty(path)) {
                Debug.LogError("[DebugBridge] pass -debugBridgeBuildPath <path to exe>");
                EditorApplication.Exit(2);
                return;
            }

            bool ok = Build(path, BuildTarget.StandaloneWindows64);
            if (Application.isBatchMode) {
                EditorApplication.Exit(ok ? 0 : 1);
            }
        }

        public static bool Build(string path, BuildTarget target) {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
            var options = new BuildPlayerOptions {
                scenes = scenes,
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { Define }
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[DebugBridge] bridge build {report.summary.result}: {path}");
            return ok;
        }

        private static string GetArg(string name) {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
