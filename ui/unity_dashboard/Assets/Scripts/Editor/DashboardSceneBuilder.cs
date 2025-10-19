using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;
using System.IO;

namespace Sentinel.UI.Editor
{
    /// <summary>
    /// Editor tool para construir y configurar la escena del Dashboard desde cero.
    /// Uso: Sentinel → Build Complete Scene
    /// </summary>
    public class DashboardSceneBuilder : EditorWindow
    {
        private string sceneFolder = "Assets/Scenes";
        private string sceneName = "SentinelDashboard";
        private string natsWsUrl = "ws://localhost:8765/ws";
        private bool verboseLogging = true;

        [MenuItem("Sentinel/Build Complete Scene (Window)")]
        public static void ShowWindow()
        {
            var window = GetWindow<DashboardSceneBuilder>("Dashboard Builder");
            window.minSize = new Vector2(400, 300);
        }

        [MenuItem("Sentinel/Build Complete Scene (Quick)")]
        public static void BuildSceneQuick()
        {
            if (!EditorUtility.DisplayDialog(
                "Build Complete Scene",
                "This will create a complete Sentinel Dashboard scene.\n\n" +
                "Existing scene will be backed up.\n\n" +
                "Continue?",
                "Yes", "Cancel"))
            {
                return;
            }

            var builder = CreateInstance<DashboardSceneBuilder>();
            builder.BuildCompleteScene();
            DestroyImmediate(builder);
        }

        void OnGUI()
        {
            GUILayout.Label("Sentinel Dashboard Scene Builder", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUILayout.HelpBox(
                "This will create a complete Sentinel Dashboard scene with:\n\n" +
                "• Main Camera (orthographic, dark background)\n" +
                "• EventSystem (UI input handling)\n" +
                "• Canvas (1920x1080 reference resolution)\n" +
                "• UIBootstrap (main controller)\n" +
                "• Theme and Screen management\n\n" +
                "Any existing scene will be backed up.",
                MessageType.Info
            );

            EditorGUILayout.Space();

            sceneFolder = EditorGUILayout.TextField("Scene Folder", sceneFolder);
            sceneName = EditorGUILayout.TextField("Scene Name", sceneName);
            natsWsUrl = EditorGUILayout.TextField("NATS WebSocket URL", natsWsUrl);
            verboseLogging = EditorGUILayout.Toggle("Verbose Logging", verboseLogging);

            EditorGUILayout.Space();

            if (GUILayout.Button("Build Scene", GUILayout.Height(40)))
            {
                BuildCompleteScene();
            }

            EditorGUILayout.Space();

            if (GUILayout.Button("Test Compilation (No Scene)", GUILayout.Height(30)))
            {
                TestCompilation();
            }
        }

        public void BuildCompleteScene()
        {
            Debug.Log("🚀 Building Sentinel Dashboard Scene...");

            // 1. Create new scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            scene.name = sceneName;

            // 2. Configure Main Camera
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 1f); // #0D0D14
                mainCamera.orthographic = true;
                mainCamera.orthographicSize = 5.4f; // For 1920x1080 UI
                mainCamera.nearClipPlane = 0.3f;
                mainCamera.farClipPlane = 1000f;
                mainCamera.gameObject.tag = "MainCamera";
                Debug.Log("✅ Main Camera configured");
            }

            // 3. Create EventSystem if doesn't exist
            EventSystem eventSystem = FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
                Debug.Log("✅ EventSystem created");
            }

            // 4. Create Canvas
            GameObject canvasGo = new GameObject("Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100;

            canvasGo.AddComponent<GraphicRaycaster>();
            Debug.Log("✅ Canvas created (1920x1080)");

            // 5. Create Background Panel (dark blue-gray)
            GameObject bgPanel = new GameObject("Background");
            bgPanel.transform.SetParent(canvasGo.transform, false);
            Image bgImage = bgPanel.AddComponent<Image>();
            bgImage.color = new Color(0.05f, 0.05f, 0.08f, 1f); // Match camera background
            RectTransform bgRect = bgPanel.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            Debug.Log("✅ Background panel created");

            // 6. Create ContentRoot (where screens will be instantiated)
            GameObject contentRoot = new GameObject("ContentRoot");
            contentRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform contentRect = contentRoot.AddComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero;
            contentRect.anchorMax = Vector2.one;
            contentRect.sizeDelta = Vector2.zero;
            Debug.Log("✅ ContentRoot created");

            // 7. Create UIBootstrap GameObject
            GameObject bootstrapGo = new GameObject("UIBootstrap");
            var bootstrap = bootstrapGo.AddComponent<Sentinel.UI.Core.UIBootstrap>();

            // Use reflection to set private fields since they might not be public
            var type = typeof(Sentinel.UI.Core.UIBootstrap);
            var natsField = type.GetField("natsWsUrl", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            var verboseField = type.GetField("verboseLogging", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            if (natsField != null) natsField.SetValue(bootstrap, natsWsUrl);
            if (verboseField != null) verboseField.SetValue(bootstrap, verboseLogging);

            Debug.Log($"✅ UIBootstrap created with NATS URL: {natsWsUrl}");

            // 8. Create Managers GameObject (for ThemeManager, etc.)
            GameObject managersGo = new GameObject("Managers");
            var themeManager = managersGo.AddComponent<Sentinel.UI.Core.ThemeManager>();
            Debug.Log("✅ ThemeManager created");

            // 9. Save scene
            if (!Directory.Exists(sceneFolder))
            {
                Directory.CreateDirectory(sceneFolder);
                AssetDatabase.Refresh();
            }

            string scenePath = $"{sceneFolder}/{sceneName}.unity";

            // Backup existing scene if it exists
            if (File.Exists(scenePath))
            {
                string backupPath = $"{sceneFolder}/{sceneName}_backup_{System.DateTime.Now:yyyyMMdd_HHmmss}.unity";
                File.Copy(scenePath, backupPath);
                Debug.Log($"📦 Backed up existing scene to: {backupPath}");
            }

            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"💾 Scene saved to: {scenePath}");

            // 10. Add scene to Build Settings
            AddSceneToBuildSettings();

            // 11. Mark objects as dirty
            EditorUtility.SetDirty(mainCamera.gameObject);
            EditorUtility.SetDirty(canvasGo);
            EditorUtility.SetDirty(bootstrapGo);

            Debug.Log("🎉 Scene build complete!");

            EditorUtility.DisplayDialog(
                "Scene Build Complete",
                $"Sentinel Dashboard scene created successfully!\n\n" +
                $"Scene: {scenePath}\n\n" +
                $"Components:\n" +
                $"✅ Main Camera (orthographic)\n" +
                $"✅ EventSystem\n" +
                $"✅ Canvas (1920x1080)\n" +
                $"✅ UIBootstrap\n" +
                $"✅ ThemeManager\n\n" +
                $"Next: Press Play (▶️) to test!",
                "OK"
            );
        }

        private void AddSceneToBuildSettings()
        {
            string scenePath = $"{sceneFolder}/{sceneName}.unity";

            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

            // Remove any existing entry for this scene
            scenes.RemoveAll(s => s.path == scenePath);

            // Add at index 0 (main scene)
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));

            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log($"✅ Scene added to Build Settings at index 0");
        }

        private void TestCompilation()
        {
            Debug.Log("🔍 Testing C# compilation...");

            if (EditorApplication.isCompiling)
            {
                EditorUtility.DisplayDialog(
                    "Compilation In Progress",
                    "Unity is currently compiling scripts. Please wait...",
                    "OK"
                );
                return;
            }

            // Force recompilation
            AssetDatabase.Refresh();

            // Check for compilation errors
            var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
            int sentinelAssemblies = 0;

            foreach (var asm in assemblies)
            {
                if (asm.FullName.Contains("Sentinel") || asm.FullName.Contains("Assembly-CSharp"))
                {
                    sentinelAssemblies++;
                    Debug.Log($"✅ Assembly loaded: {asm.GetName().Name}");
                }
            }

            string message = $"Compilation test complete!\n\n" +
                           $"Sentinel assemblies found: {sentinelAssemblies}\n\n" +
                           $"If you see errors in the Console, fix them before building the scene.";

            EditorUtility.DisplayDialog("Compilation Test", message, "OK");
        }
    }
}
