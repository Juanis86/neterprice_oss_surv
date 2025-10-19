using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Script de prueba para verificar que Unity está renderizando UI.
/// ADJUNTAR A UN GAMEOBJECT VACIO EN LA ESCENA.
/// </summary>
public class TestUIVisible : MonoBehaviour
{
    void Start()
    {
        // Crear Canvas
        var canvasGO = new GameObject("TestCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999; // Al frente de todo
        canvasGO.AddComponent<CanvasScaler>();
        canvasGO.AddComponent<GraphicRaycaster>();

        // Crear fondo rojo brillante
        var bgGO = new GameObject("Background");
        bgGO.transform.SetParent(canvasGO.transform, false);
        var bgImage = bgGO.AddComponent<Image>();
        bgImage.color = Color.red;
        bgImage.rectTransform.anchorMin = Vector2.zero;
        bgImage.rectTransform.anchorMax = Vector2.one;
        bgImage.rectTransform.sizeDelta = Vector2.zero;

        // Crear texto gigante
        var textGO = new GameObject("TestText");
        textGO.transform.SetParent(canvasGO.transform, false);
        var text = textGO.AddComponent<Text>();
        text.text = "SI VES ESTO\nLA UI FUNCIONA";
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 100;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.fontStyle = FontStyle.Bold;

        var textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;

        Debug.Log("===================================");
        Debug.Log("TEST UI: Canvas creado con fondo rojo y texto blanco");
        Debug.Log("Si NO ves un fondo rojo con texto blanco gigante,");
        Debug.Log("entonces Unity NO está renderizando la UI correctamente.");
        Debug.Log("===================================");
    }
}
