using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Sentinel.UI.Editor
{
    public class SceneSetup
    {
        [MenuItem("Sentinel/Setup Scene")]
        public static void SetupDashboardScene()
        {
            Debug.Log("🔧 Setting up Sentinel Dashboard scene...");

            // 1. Ensure EventSystem exists
            EventSystem eventSystem = GameObject.FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
                Debug.Log("✅ Created EventSystem");
            }

            // 2. Ensure Camera exists and is configured
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                mainCamera = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
            }

            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 1f); // Dark blue-gray
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 5;
            mainCamera.nearClipPlane = 0.3f;
            mainCamera.farClipPlane = 1000f;
            Debug.Log("✅ Configured Main Camera");

            // 3. Create Canvas if it doesn't exist
            Canvas canvas = GameObject.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGo = new GameObject("Canvas");
                canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                canvasGo.AddComponent<GraphicRaycaster>();
                Debug.Log("✅ Created Canvas");
            }

            // 4. Create UIBootstrap GameObject if it doesn't exist
            var existing = GameObject.Find("UIBootstrap");
            if (existing == null)
            {
                GameObject bootstrapGo = new GameObject("UIBootstrap");
                var bootstrap = bootstrapGo.AddComponent<Sentinel.UI.Core.UIBootstrap>();

                // Set default values
                bootstrap.natsWsUrl = "ws://localhost:8765/ws";
                bootstrap.verboseLogging = true;

                Debug.Log("✅ Created UIBootstrap GameObject");
            }

            // 5. Mark scene as dirty
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene()
            );

            Debug.Log("🎯 Scene setup complete! Save the scene (Ctrl+S)");
            EditorUtility.DisplayDialog(
                "Scene Setup Complete",
                "Dashboard scene has been configured with:\n\n" +
                "✅ Main Camera\n" +
                "✅ EventSystem\n" +
                "✅ Canvas (1920x1080)\n" +
                "✅ UIBootstrap\n\n" +
                "Press Ctrl+S to save the scene.",
                "OK"
            );
        }
    }
}
