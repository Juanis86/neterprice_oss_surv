using UnityEngine;

namespace Sentinel.UI.Core
{
    /// <summary>
    /// ScriptableObject con tokens de diseño (paleta y espaciado)
    /// para personalizar el look & feel sin tocar código.
    /// </summary>
    [CreateAssetMenu(fileName = "ThemeTokens", menuName = "Sentinel/Theme Tokens", order = 10)]
    public class ThemeTokens : ScriptableObject
    {
        [Header("Paleta personalizada (opcional)")]
        public bool useCustomPalette = false;
        public Color primary = new Color(0.2f, 0.6f, 1f);
        public Color accent = new Color(0.06f, 0.73f, 0.51f);
        public Color background = new Color(0.05f, 0.05f, 0.08f);
        public Color surface = new Color(0.08f, 0.09f, 0.13f, 0.95f);

        [Header("Glassmorphism")]
        [Range(0f, 1f)]
        public float glassAlpha = 0.95f;

        [Header("Layout tokens")]
        public float spacing = 12f;
        public float cornerRadius = 8f;
    }
}
