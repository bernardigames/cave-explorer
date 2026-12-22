using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CaveExplorer.Editor
{
    /// <summary>
    /// Builds a WebGL (browser) player that runs from any plain static HTTP server
    /// (e.g. <c>python3 -m http.server</c>) — Brotli with decompression fallback means no
    /// special Content-Encoding headers are required.
    /// Batchmode: -buildTarget WebGL -executeMethod CaveExplorer.Editor.WebGLBuilder.BuildWebGL
    /// Optional: -buildOutput /path/to/dir to override the default output folder.
    /// </summary>
    public static class WebGLBuilder
    {
        private static readonly string[] LevelScenes =
        {
            "Assets/Scenes/Level1_LimestoneHollows.unity",
            "Assets/Scenes/Level2_SunkenFloodways.unity",
            "Assets/Scenes/Level3_CrystalAbyss.unity",
            "Assets/Scenes/Level4_ForgottenCatacombs.unity",
            "Assets/Scenes/Level5_DeepSanctum.unity",
        };

        public static string DefaultOutputPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/WebGL"));

        [MenuItem("Cave Explorer/Build WebGL Player")]
        public static void BuildWebGL()
        {
            string output = GetArg("-buildOutput") ?? DefaultOutputPath;
            Directory.CreateDirectory(output);

            ConfigureWebGLSettings();
            string[] scenes = EnsureLevelScenesInBuildSettings();

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[WebGLBuilder] Result: {summary.result}, errors: {summary.totalErrors}, size: {summary.totalSize} bytes, scenes: {scenes.Length}, output: {output}");

            if (summary.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
                throw new Exception($"WebGL build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            StampBuildVersion(output);
        }

        public const string BuildVersionToken = "__BUILD_VERSION__";

        /// <summary>
        /// Replaces __BUILD_VERSION__ in the built index.html with a unique per-build version
        /// (UTC timestamp by default) so browsers and Unity's IndexedDB data cache fetch fresh assets.
        /// Returns false if index.html is missing or was already stamped.
        /// </summary>
        public static bool StampBuildVersion(string buildDir, string version = null)
        {
            string indexPath = Path.Combine(buildDir, "index.html");
            if (!File.Exists(indexPath))
            {
                Debug.LogWarning($"[WebGLBuilder] Cannot stamp build version, missing {indexPath}");
                return false;
            }

            string html = File.ReadAllText(indexPath);
            if (!html.Contains(BuildVersionToken))
            {
                return false; // already stamped (or template lacks the token)
            }

            version = version ?? DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            File.WriteAllText(indexPath, html.Replace(BuildVersionToken, version));
            Debug.Log($"[WebGLBuilder] Stamped build version {version} into {indexPath}");
            return true;
        }

        private static void ConfigureWebGLSettings()
        {
            // Brotli + JS decompression fallback: small downloads, works on any static server.
            // Hashed file names let deployed files be cached as immutable.
            PlayerSettings.WebGL.template = "PROJECT:CaveExplorer";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.runInBackground = true;
        }

        private static string[] EnsureLevelScenesInBuildSettings()
        {
            var missingOnDisk = LevelScenes.Where(p => !File.Exists(p)).ToArray();
            if (missingOnDisk.Length > 0)
            {
                throw new Exception("[WebGLBuilder] Missing level scenes: " + string.Join(", ", missingOnDisk));
            }

            var current = EditorBuildSettings.scenes;
            bool needsUpdate = LevelScenes.Any(p => !current.Any(s => s.enabled && s.path == p));
            if (needsUpdate)
            {
                var merged = LevelScenes.Select(p => new EditorBuildSettingsScene(p, true))
                    .Concat(current.Where(s => !LevelScenes.Contains(s.path)))
                    .ToArray();
                EditorBuildSettings.scenes = merged;
                Debug.Log("[WebGLBuilder] Added missing level scenes to EditorBuildSettings.");
            }

            return EditorBuildSettings.scenes
                .Where(s => s.enabled && File.Exists(s.path))
                .Select(s => s.path)
                .ToArray();
        }

        private static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }

    /// <summary>Stamps a fresh cache-busting version into every WebGL build, including Build Profiles builds.</summary>
    public class WebGLCacheBustPostprocessor : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL)
            {
                return;
            }
            WebGLBuilder.StampBuildVersion(report.summary.outputPath);
        }
    }
}
