using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System;
using System.IO;
using System.Linq;

namespace Sentinel.UI.Editor
{
    /// <summary>
    /// Sistema de build automatizado para el Sentinel Dashboard.
    /// Soporta builds para Linux, Windows, macOS y WebGL.
    /// </summary>
    public class BuildAutomation
    {
        private const string BUILD_ROOT = "Builds";

        [MenuItem("Sentinel/Build/Linux (Standalone)")]
        public static void BuildLinux()
        {
            BuildPlayer(BuildTarget.StandaloneLinux64, "Linux", "SentinelDashboard.x86_64");
        }

        [MenuItem("Sentinel/Build/Windows (Standalone)")]
        public static void BuildWindows()
        {
            BuildPlayer(BuildTarget.StandaloneWindows64, "Windows", "SentinelDashboard.exe");
        }

        [MenuItem("Sentinel/Build/macOS (Standalone)")]
        public static void BuildMacOS()
        {
            BuildPlayer(BuildTarget.StandaloneOSX, "macOS", "SentinelDashboard.app");
        }

        [MenuItem("Sentinel/Build/WebGL")]
        public static void BuildWebGL()
        {
            BuildPlayer(BuildTarget.WebGL, "WebGL", "");
        }

        [MenuItem("Sentinel/Build/All Platforms")]
        public static void BuildAllPlatforms()
        {
            Debug.Log("🚀 Building all platforms...");

            BuildLinux();
            BuildWindows();
            BuildMacOS();
            BuildWebGL();

            Debug.Log("✅ All platform builds complete!");
            EditorUtility.DisplayDialog("Build Complete", "All platforms built successfully!", "OK");
        }

        /// <summary>
        /// Build desde línea de comandos. Llamar con: -executeMethod Sentinel.UI.Editor.BuildAutomation.BuildFromCommandLine
        /// </summary>
        public static void BuildFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            BuildTarget target = BuildTarget.StandaloneLinux64;
            string customOutput = null;

            // Parse argumentos
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-buildTarget" && i + 1 < args.Length)
                {
                    Enum.TryParse(args[i + 1], out target);
                }
                if (args[i] == "-buildPath" && i + 1 < args.Length)
                {
                    customOutput = args[i + 1];
                }
            }

            Debug.Log($"📦 Building from command line: {target}");

            string platformName = target.ToString().Replace("Standalone", "");
            string executable = GetExecutableForTarget(target);

            string outputPath = customOutput ?? Path.Combine(BUILD_ROOT, platformName, executable);

            BuildPlayerInternal(target, outputPath);
        }

        private static void BuildPlayer(BuildTarget target, string platformName, string executable)
        {
            string outputPath = Path.Combine(BUILD_ROOT, platformName, executable);
            BuildPlayerInternal(target, outputPath);
        }

        private static void BuildPlayerInternal(BuildTarget target, string outputPath)
        {
            Debug.Log($"🔨 Building {target} to: {outputPath}");

            // Verificar que la escena existe en Build Settings
            if (EditorBuildSettings.scenes.Length == 0)
            {
                Debug.LogError("❌ No scenes in Build Settings! Add a scene first.");
                EditorUtility.DisplayDialog(
                    "Build Error",
                    "No scenes found in Build Settings.\n\n" +
                    "Go to: Sentinel → Build Complete Scene",
                    "OK"
                );
                return;
            }

            // Crear directorio de salida
            string directory = Path.GetDirectoryName(outputPath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Configurar opciones de build
            BuildPlayerOptions buildOptions = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                locationPathName = outputPath,
                target = target,
                options = BuildOptions.None
            };

            // Configuraciones específicas por plataforma
            if (target == BuildTarget.WebGL)
            {
                // WebGL optimizations
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.memorySize = 512; // MB
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            }

            // Configuraciones generales
            PlayerSettings.companyName = "Sentinel";
            PlayerSettings.productName = "Sentinel Dashboard";
            PlayerSettings.bundleVersion = "1.0.0";

            // Ejecutar build
            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                long sizeMB = (long)(summary.totalSize / (1024 * 1024));
                Debug.Log($"✅ Build succeeded: {outputPath}");
                Debug.Log($"📊 Size: {sizeMB} MB | Time: {summary.totalTime.TotalSeconds:F1}s");

                EditorUtility.DisplayDialog(
                    "Build Successful",
                    $"Platform: {target}\n" +
                    $"Output: {outputPath}\n" +
                    $"Size: {sizeMB} MB\n" +
                    $"Time: {summary.totalTime.TotalSeconds:F1}s",
                    "OK"
                );

                // Abrir carpeta de salida
                EditorUtility.RevealInFinder(outputPath);
            }
            else if (summary.result == BuildResult.Failed)
            {
                Debug.LogError($"❌ Build failed: {summary.totalErrors} errors, {summary.totalWarnings} warnings");

                EditorUtility.DisplayDialog(
                    "Build Failed",
                    $"Build failed with {summary.totalErrors} errors.\n\n" +
                    $"Check the Console for details.",
                    "OK"
                );
            }
        }

        private static string GetExecutableForTarget(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneLinux64:
                    return "SentinelDashboard.x86_64";
                case BuildTarget.StandaloneWindows64:
                    return "SentinelDashboard.exe";
                case BuildTarget.StandaloneOSX:
                    return "SentinelDashboard.app";
                case BuildTarget.WebGL:
                    return ""; // WebGL no tiene ejecutable único
                default:
                    return "SentinelDashboard";
            }
        }

        [MenuItem("Sentinel/Tools/Clean Build Folder")]
        public static void CleanBuildFolder()
        {
            if (Directory.Exists(BUILD_ROOT))
            {
                if (EditorUtility.DisplayDialog(
                    "Clean Builds",
                    $"Delete all builds in {BUILD_ROOT}?",
                    "Yes", "Cancel"))
                {
                    Directory.Delete(BUILD_ROOT, true);
                    Debug.Log($"🧹 Cleaned build folder: {BUILD_ROOT}");
                }
            }
            else
            {
                Debug.Log("Build folder doesn't exist yet.");
            }
        }

        [MenuItem("Sentinel/Tools/Open Build Folder")]
        public static void OpenBuildFolder()
        {
            if (!Directory.Exists(BUILD_ROOT))
            {
                Directory.CreateDirectory(BUILD_ROOT);
            }
            EditorUtility.RevealInFinder(BUILD_ROOT);
        }
    }
}
