using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Sentinel.UI.Components;
using Sentinel.UI.Core;

public static class SentinelPrefabTools
{
    [MenuItem("Tools/Sentinel/Create VideoTile Prefab")] 
    public static void CreateVideoTilePrefab()
    {
        // Ensure folders
        string resourcesDir = "Assets/Resources/Prefabs";
        System.IO.Directory.CreateDirectory(resourcesDir);

        // Build hierarchy
        var root = new GameObject("VideoTile");
        var rect = root.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(480, 270);

        var tileBg = root.AddComponent<Image>();
        tileBg.color = new Color(0.2f, 0.2f, 0.25f, 1f);
        root.AddComponent<Outline>().effectDistance = new Vector2(2, -2);

        var controller = root.AddComponent<VideoTileController>();

        // Video image
        var videoGO = new GameObject("VideoImage");
        videoGO.transform.SetParent(root.transform, false);
        var raw = videoGO.AddComponent<RawImage>();
        var videoRect = raw.rectTransform;
        videoRect.anchorMin = Vector2.zero;
        videoRect.anchorMax = Vector2.one;
        videoRect.offsetMin = new Vector2(5, 5);
        videoRect.offsetMax = new Vector2(-5, -5);
        raw.color = new Color(0.15f, 0.15f, 0.2f, 1f);

        // Camera label
        var labelBgGO = new GameObject("CameraLabelBg");
        labelBgGO.transform.SetParent(root.transform, false);
        var labelBg = labelBgGO.AddComponent<Image>();
        labelBg.color = new Color(0, 0, 0, 0.6f);
        var labelBgRect = labelBgGO.GetComponent<RectTransform>();
        labelBgRect.anchorMin = new Vector2(0, 1);
        labelBgRect.anchorMax = new Vector2(1, 1);
        labelBgRect.pivot = new Vector2(0, 1);
        labelBgRect.sizeDelta = new Vector2(0, 25);
        labelBgRect.anchoredPosition = new Vector2(5, -5);

        var labelGO = new GameObject("CameraLabel");
        labelGO.transform.SetParent(labelBgGO.transform, false);
        var label = labelGO.AddComponent<TextMeshProUGUI>();
        label.enableAutoSizing = true;
        label.fontSizeMin = 12; label.fontSizeMax = 20;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Left;
        var labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
        labelRect.sizeDelta = Vector2.zero; labelRect.anchoredPosition = new Vector2(5, 0);

        // Status overlay
        var statusOverlay = new GameObject("StatusOverlay");
        statusOverlay.transform.SetParent(root.transform, false);
        var statusImg = statusOverlay.AddComponent<Image>();
        statusImg.color = new Color(0f, 0f, 0f, 0.45f);
        var statusRect = statusOverlay.GetComponent<RectTransform>();
        statusRect.anchorMin = Vector2.zero; statusRect.anchorMax = Vector2.one;
        statusRect.offsetMin = Vector2.zero; statusRect.offsetMax = Vector2.zero;
        statusOverlay.SetActive(false);

        var statusTextGO = new GameObject("StatusText");
        statusTextGO.transform.SetParent(statusOverlay.transform, false);
        var statusText = statusTextGO.AddComponent<TextMeshProUGUI>();
        statusText.text = "";
        statusText.alignment = TextAlignmentOptions.Center;
        statusText.color = Color.white;
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin = 14; statusText.fontSizeMax = 28;
        var stRect = statusText.rectTransform;
        stRect.anchorMin = new Vector2(0.5f, 0.5f);
        stRect.anchorMax = new Vector2(0.5f, 0.5f);
        stRect.anchoredPosition = Vector2.zero;
        stRect.sizeDelta = new Vector2(400, 60);

        // Wire references
        controller.videoImage = raw;
        controller.labelText = label;

        // Save prefab
        string path = System.IO.Path.Combine(resourcesDir, "VideoTile.prefab");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        GameObject.DestroyImmediate(root);
        if (prefab != null)
        {
            Debug.Log($"✅ VideoTile prefab creado en {path}");
        }
    }

    [MenuItem("Tools/Sentinel/Create Default Theme Tokens")]
    public static void CreateDefaultThemeTokens()
    {
        string dir = "Assets/Resources/Settings";
        System.IO.Directory.CreateDirectory(dir);
        var asset = ScriptableObject.CreateInstance<ThemeTokens>();
        string path = System.IO.Path.Combine(dir, "ThemeTokens.asset");
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        Debug.Log($"✅ ThemeTokens creado en {path}");
        Selection.activeObject = asset;
    }
}

