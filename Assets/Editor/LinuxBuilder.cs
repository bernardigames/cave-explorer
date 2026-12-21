using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CaveExplorer.Editor
{
    /// <summary>
    /// Builds a native Linux x86_64 player.
    /// Batchmode: -executeMethod CaveExplorer.Editor.LinuxBuilder.BuildLinux
    /// Optional: -buildOutput /path/to/CaveExplorer.x86_64 to override the default location.
    /// </summary>
    public static class LinuxBuilder
    {
        public static string DefaultOutputPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Linux/CaveExplorer.x86_64"));

        [MenuItem("Cave Explorer/Build Linux Player")]
        public static void BuildLinux()
        {
            string output = GetArg("-buildOutput") ?? DefaultOutputPath;
            string outputDir = Path.GetDirectoryName(output);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && File.Exists(s.path))
                .Select(s => s.path)
                .ToArray();
            if (scenes.Length == 0)
            {
                scenes = new[] { PrototypeSceneBuilder.ScenePath };
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneLinux64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[LinuxBuilder] Result: {summary.result}, errors: {summary.totalErrors}, size: {summary.totalSize} bytes, output: {output}");

            if (summary.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
                throw new Exception($"Linux build failed: {summary.result} ({summary.totalErrors} errors)");
            }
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
}
