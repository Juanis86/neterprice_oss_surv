using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;
using System.Text;
using System.Linq;

namespace Sentinel.UI.Editor
{
    /// <summary>
    /// Herramienta de diagnóstico para Sentinel Dashboard.
    /// Detecta problemas comunes y sugiere soluciones.
    /// </summary>
    public class DiagnosticTool : EditorWindow
    {
        private Vector2 scrollPos;
        private StringBuilder report = new StringBuilder();
        private bool hasIssues = false;

        [MenuItem("Sentinel/Diagnostics/Run Full Diagnostic")]
        public static void ShowWindow()
        {
            var window = GetWindow<DiagnosticTool>("Sentinel Diagnostics");
            window.minSize = new Vector2(600, 400);
            window.RunDiagnostics();
        }

        [MenuItem("Sentinel/Diagnostics/Quick Fix All")]
        public static void QuickFixAll()
        {
            if (!EditorUtility.DisplayDialog(
                "Quick Fix",
                "This will attempt to automatically fix common issues:\n\n" +
                "• Missing Canvas\n" +
                "• Missing EventSystem\n" +
                "• Camera configuration\n" +
                "• UIBootstrap setup\n\n" +
                "Continue?",
                "Yes", "Cancel"))
            {
                return;
            }

            ApplyAllFixes();
            EditorUtility.DisplayDialog("Quick Fix Complete", "All fixes applied!\n\nPress Play to test.", "OK");
        }

        void OnGUI()
        {
            GUILayout.Label("Sentinel Dashboard Diagnostics", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            if (GUILayout.Button("Run Diagnostics", GUILayout.Height(30)))
            {
                RunDiagnostics();
            }

            if (hasIssues)
            {
                if (GUILayout.Button("Apply All Fixes", GUILayout.Height(30)))
                {
                    ApplyAllFixes();
                    RunDiagnostics(); // Re-run after fixes
                }
            }

            EditorGUILayout.Space();
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
            EditorGUILayout.TextArea(report.ToString(), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void RunDiagnostics()
        {
            report.Clear();
            hasIssues = false;

            report.AppendLine("🔍 SENTINEL DASHBOARD DIAGNOSTICS");
            report.AppendLine("=".PadRight(60, '='));
            report.AppendLine();

            CheckScene();
            CheckCamera();
            CheckCanvas();
            CheckEventSystem();
            CheckUIBootstrap();
            CheckScripts();
            CheckBuildSettings();

            report.AppendLine();
            report.AppendLine("=".PadRight(60, '='));
            if (!hasIssues)
            {
                report.AppendLine("✅ NO ISSUES FOUND - Dashboard should work correctly!");
            }
            else
            {
                report.AppendLine("⚠️  ISSUES DETECTED - Click 'Apply All Fixes' to fix them");
            }

            Repaint();
        }

        private void CheckScene()
        {
            report.AppendLine("📋 SCENE CHECK");
            report.AppendLine("-".PadRight(60, '-'));

            var scene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                report.AppendLine("❌ No scene loaded or scene not saved");
                hasIssues = true;
            }
            else
            {
                report.AppendLine($"✅ Scene: {scene.name}");
                report.AppendLine($"   Path: {scene.path}");
            }
            report.AppendLine();
        }

        private void CheckCamera()
        {
            report.AppendLine("📷 CAMERA CHECK");
            report.AppendLine("-".PadRight(60, '-'));

            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                report.AppendLine("❌ No Main Camera found!");
                hasIssues = true;
            }
            else
            {
                report.AppendLine($"✅ Main Camera found: {mainCamera.name}");

                if (!mainCamera.orthographic)
                {
                    report.AppendLine("⚠️  Camera should be Orthographic for UI");
                    hasIssues = true;
                }
                else
                {
                    report.AppendLine($"   ✓ Projection: Orthographic (size: {mainCamera.orthographicSize})");
                }

                if (mainCamera.clearFlags != CameraClearFlags.SolidColor)
                {
                    report.AppendLine($"⚠️  Clear Flags should be SolidColor (is: {mainCamera.clearFlags})");
                    hasIssues = true;
                }
                else
                {
                    Color bg = mainCamera.backgroundColor;
                    report.AppendLine($"   ✓ Clear Flags: SolidColor (#{ColorUtility.ToHtmlStringRGBA(bg)})");
                }
            }
            report.AppendLine();
        }

        private void CheckCanvas()
        {
            report.AppendLine("🎨 CANVAS CHECK");
            report.AppendLine("-".PadRight(60, '-'));

            Canvas[] canvases = FindObjectsOfType<Canvas>();
            if (canvases.Length == 0)
            {
                report.AppendLine("❌ No Canvas found in scene!");
                hasIssues = true;
            }
            else
            {
                report.AppendLine($"✅ Found {canvases.Length} Canvas(es)");

                foreach (var canvas in canvases)
                {
                    report.AppendLine($"\n   Canvas: {canvas.name}");
                    report.AppendLine($"   • Active: {canvas.gameObject.activeInHierarchy}");
                    report.AppendLine($"   • Render Mode: {canvas.renderMode}");

                    if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    {
                        report.AppendLine("     ⚠️  Should be ScreenSpaceOverlay for always-visible UI");
                        hasIssues = true;
                    }

                    var scaler = canvas.GetComponent<CanvasScaler>();
                    if (scaler == null)
                    {
                        report.AppendLine("     ⚠️  Missing CanvasScaler component!");
                        hasIssues = true;
                    }
                    else
                    {
                        report.AppendLine($"   • Scaler: {scaler.uiScaleMode} ({scaler.referenceResolution})");
                    }

                    var raycaster = canvas.GetComponent<GraphicRaycaster>();
                    if (raycaster == null)
                    {
                        report.AppendLine("     ⚠️  Missing GraphicRaycaster!");
                        hasIssues = true;
                    }

                    // Check child count
                    int childCount = canvas.transform.childCount;
                    report.AppendLine($"   • Children: {childCount}");
                    if (childCount == 0)
                    {
                        report.AppendLine("     ⚠️  Canvas has no children - UI will be empty!");
                        hasIssues = true;
                    }
                }
            }
            report.AppendLine();
        }

        private void CheckEventSystem()
        {
            report.AppendLine("🎮 EVENT SYSTEM CHECK");
            report.AppendLine("-".PadRight(60, '-'));

            EventSystem eventSystem = FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                report.AppendLine("❌ No EventSystem found - UI input will not work!");
                hasIssues = true;
            }
            else
            {
                report.AppendLine($"✅ EventSystem found: {eventSystem.name}");

                var inputModule = eventSystem.GetComponent<StandaloneInputModule>();
                if (inputModule == null)
                {
                    report.AppendLine("   ⚠️  Missing StandaloneInputModule!");
                    hasIssues = true;
                }
                else
                {
                    report.AppendLine("   ✓ StandaloneInputModule present");
                }
            }
            report.AppendLine();
        }

        private void CheckUIBootstrap()
        {
            report.AppendLine("🚀 UIBOOTSTRAP CHECK");
            report.AppendLine("-".PadRight(60, '-'));

            var bootstrap = FindObjectOfType<Sentinel.UI.Core.UIBootstrap>();
            if (bootstrap == null)
            {
                report.AppendLine("❌ No UIBootstrap found - Dashboard will not initialize!");
                hasIssues = true;
            }
            else
            {
                report.AppendLine($"✅ UIBootstrap found: {bootstrap.name}");
                report.AppendLine($"   • Active: {bootstrap.gameObject.activeInHierarchy}");
                report.AppendLine($"   • Enabled: {bootstrap.enabled}");
            }
            report.AppendLine();
        }

        private void CheckScripts()
        {
            report.AppendLine("📝 SCRIPTS CHECK");
            report.AppendLine("-".PadRight(60, '-'));

            if (EditorApplication.isCompiling)
            {
                report.AppendLine("⏳ Scripts are currently compiling...");
            }
            else
            {
                report.AppendLine("✅ Scripts compiled successfully");
            }

            // Check for missing scripts
            var allObjects = FindObjectsOfType<GameObject>();
            int missingCount = 0;
            foreach (var obj in allObjects)
            {
                var components = obj.GetComponents<Component>();
                foreach (var comp in components)
                {
                    if (comp == null)
                    {
                        missingCount++;
                        report.AppendLine($"   ⚠️  Missing script on: {obj.name}");
                        hasIssues = true;
                    }
                }
            }

            if (missingCount == 0)
            {
                report.AppendLine("   ✓ No missing scripts");
            }
            report.AppendLine();
        }

        private void CheckBuildSettings()
        {
            report.AppendLine("🔧 BUILD SETTINGS CHECK");
            report.AppendLine("-".PadRight(60, '-'));

            if (EditorBuildSettings.scenes.Length == 0)
            {
                report.AppendLine("⚠️  No scenes in Build Settings!");
                hasIssues = true;
            }
            else
            {
                report.AppendLine($"✅ {EditorBuildSettings.scenes.Length} scene(s) in Build Settings:");
                foreach (var scene in EditorBuildSettings.scenes)
                {
                    report.AppendLine($"   • {scene.path} (enabled: {scene.enabled})");
                }
            }
            report.AppendLine();
        }

        private static void ApplyAllFixes()
        {
            Debug.Log("🔧 Applying fixes...");

            // Fix 1: Ensure Main Camera
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                mainCamera = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
                Debug.Log("✅ Created Main Camera");
            }

            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 1f);
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 5.4f;
            Debug.Log("✅ Fixed Main Camera configuration");

            // Fix 2: Ensure EventSystem
            EventSystem eventSystem = FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
                Debug.Log("✅ Created EventSystem");
            }

            // Fix 3: Ensure Canvas
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGo = new GameObject("Canvas");
                canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                canvasGo.AddComponent<GraphicRaycaster>();
                Debug.Log("✅ Created Canvas");
            }

            // Fix 4: Ensure UIBootstrap
            var bootstrap = FindObjectOfType<Sentinel.UI.Core.UIBootstrap>();
            if (bootstrap == null)
            {
                GameObject bootstrapGo = new GameObject("UIBootstrap");
                bootstrapGo.AddComponent<Sentinel.UI.Core.UIBootstrap>();
                Debug.Log("✅ Created UIBootstrap");
            }

            // Mark scene dirty
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("🎉 All fixes applied! Save the scene (Ctrl+S)");
        }
    }
}
