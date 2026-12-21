#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BrassEngine.Editor
{
    public static class WebGLBuildTool
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Brass/Build WebGL (BrassP2P)")]
        public static void BuildWebGL()
        {
            string outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "WebGL"));
            Directory.CreateDirectory(outputDir);

            // Ensure a saved scene exists and is added to Build Settings
            string[] scenes = EnsureBuildScene();

            // Use the custom PeerJS template and disable compression so any static host / local server works without special headers
            PlayerSettings.WebGL.template = "PROJECT:BrassP2P";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"WebGL build succeeded: {outputDir}");
                EditorUtility.RevealInFinder(Path.Combine(outputDir, "index.html"));
            }
            else
            {
                Debug.LogError($"WebGL build failed: {report.summary.result}");
            }
        }

        private static string[] EnsureBuildScene()
        {
            if (EditorBuildSettings.scenes.Length > 0)
            {
                var existing = new System.Collections.Generic.List<string>();
                foreach (var s in EditorBuildSettings.scenes)
                {
                    if (s.enabled && !string.IsNullOrEmpty(s.path) && File.Exists(s.path))
                        existing.Add(s.path);
                }
                if (existing.Count > 0) return existing.ToArray();
            }

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Scenes"));
            if (!File.Exists(MainScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, MainScenePath);
                AssetDatabase.Refresh();
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };
            return new[] { MainScenePath };
        }
    }
}
#endif
