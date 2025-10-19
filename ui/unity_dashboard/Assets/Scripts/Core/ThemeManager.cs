using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace Sentinel.UI.Core
{
    /// <summary>
    /// Gestor de tema visual con paleta Modern Glass.
    ///
    /// Cumple con ISO 11064:
    /// - Contraste AAA: 4.5:1 para texto, 3:1 para UI
    /// - Jerarquía visual clara (primary/secondary/tertiary)
    /// - Colores semánticos (success, warning, error, info)
    /// - Glassmorphism: transparencias con blur
    ///
    /// Paleta Modern Glass:
    /// - Background: #0D0D14 (muy oscuro, bajo brillo)
    /// - Surface: #141820 (paneles con alpha 0.95)
    /// - Primary: #3399FF (azul brillante, acciones principales)
    /// - Secondary: #8B5CF6 (púrpura, acciones secundarias)
    /// - Accent: #10B981 (verde, elementos destacados)
    ///
    /// Semánticos:
    /// - Success: #10B981 (verde)
    /// - Warning: #F59E0B (amarillo/naranja)
    /// - Error: #EF4444 (rojo)
    /// - Info: #3B82F6 (azul)
    ///
    /// Uso:
    ///   var color = themeManager.GetColor("primary");
    ///   var textColor = themeManager.GetTextColor("onPrimary");
    ///   themeManager.ApplyGlassEffect(panel, blurRadius: 10);
    /// </summary>
    public class ThemeManager : MonoBehaviour
    {
        public static ThemeManager Instance { get; private set; }
        [Header("Theme Tokens (opcional)")]
        public ThemeTokens tokens;
        // Paleta de colores
        private Dictionary<string, Color> _colors;
        private Dictionary<string, Color> _textColors;

        // Configuración de glassmorphism
        [Header("Glassmorphism Settings")]
        [Range(0f, 1f)]
        public float glassAlpha = 0.95f;

        [Range(0f, 20f)]
        public float glassBlur = 10f;

        [Header("Typography")] public TMP_FontAsset defaultTMPFont;

        private void Awake()
        {
            Instance = this;
            // Cargar tokens si no se asignaron
            if (tokens == null)
            {
                tokens = Resources.Load<ThemeTokens>("Settings/ThemeTokens");
            }

            InitializeColors();
            InitializeTextColors();

            // Aplicar tokens
            if (tokens != null)
            {
                glassAlpha = tokens.glassAlpha;
                // Sobrescribir paleta base si se solicitó
                if (tokens.useCustomPalette)
                {
                    _colors["primary"] = tokens.primary;
                    _colors["accent"] = tokens.accent;
                    _colors["background"] = tokens.background;
                    _colors["surface"] = tokens.surface;
                }
            }

            Debug.Log("🎨 ThemeManager: Paleta Modern Glass cargada (ISO 11064 AAA)");

            // TMP font fallback robusto (evitar LegacyRuntime.ttf que no incluye datos)
            if (defaultTMPFont == null)
            {
                try
                {
                    // 1) Usar configuración TMP si existe
                    // Nota: 'defaultFontAsset' es miembro estático en TMP_Settings, no acceder vía instancia
                    if (TMP_Settings.defaultFontAsset != null)
                    {
                        defaultTMPFont = TMP_Settings.defaultFontAsset;
                    }
                }
                catch { /* ignore */ }

                try
                {
                    if (defaultTMPFont == null)
                    {
                        // 2) Probar cargar LiberationSans SDF (suele venir con TMP Essentials)
                        var fallback = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                        if (fallback != null) defaultTMPFont = fallback;
                    }
                }
                catch { /* ignore */ }

                // Intento adicional en Player (no Editor): crear desde fuentes del SO
                // para asegurar tipografías en Build & Run cuando no hay TMP Essentials.
#if !UNITY_EDITOR
                try
                {
                    if (defaultTMPFont == null)
                    {
                        string[] candidates = new[]
                        {
                            "Noto Sans", "DejaVu Sans", "Liberation Sans", "Arial", "Roboto", "Segoe UI", "Helvetica"
                        };
                        foreach (var name in candidates)
                        {
                            try
                            {
                                var sys = Font.CreateDynamicFontFromOSFont(name, 16);
                                if (sys != null)
                                {
                                    var created = TMP_FontAsset.CreateFontAsset(sys);
                                    if (created != null)
                                    {
                                        created.name = $"SentinelTMP_{name.Replace(" ", "")}";
                                        defaultTMPFont = created;
                                        break;
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { /* ignore */ }
#endif
            }
        }

        /// <summary>
        /// Inicializa la paleta de colores principal.
        /// </summary>
        private void InitializeColors()
        {
            _colors = new Dictionary<string, Color>
            {
                // Backgrounds
                ["background"] = HexToColor("#0D0D14"),      // Very dark blue-black
                ["surface"] = HexToColor("#141820", 0.95f),   // Dark surface with alpha
                ["surfaceElevated"] = HexToColor("#1A1F2E", 0.98f),

                // Brand colors
                ["primary"] = HexToColor("#3399FF"),         // Bright blue
                ["primaryDark"] = HexToColor("#2563EB"),
                ["primaryLight"] = HexToColor("#60A5FA"),

                ["secondary"] = HexToColor("#8B5CF6"),       // Purple
                ["secondaryDark"] = HexToColor("#7C3AED"),
                ["secondaryLight"] = HexToColor("#A78BFA"),

                ["accent"] = HexToColor("#10B981"),          // Green
                ["accentDark"] = HexToColor("#059669"),
                ["accentLight"] = HexToColor("#34D399"),

                // Semantic colors (ISO 11064 compliant)
                ["success"] = HexToColor("#10B981"),         // Green (3:1 contrast)
                ["warning"] = HexToColor("#F59E0B"),         // Amber (3:1 contrast)
                ["error"] = HexToColor("#EF4444"),           // Red (3:1 contrast)
                ["info"] = HexToColor("#3B82F6"),            // Blue (3:1 contrast)

                // Grayscale
                ["gray50"] = HexToColor("#F9FAFB"),
                ["gray100"] = HexToColor("#F3F4F6"),
                ["gray200"] = HexToColor("#E5E7EB"),
                ["gray300"] = HexToColor("#D1D5DB"),
                ["gray400"] = HexToColor("#9CA3AF"),
                ["gray500"] = HexToColor("#6B7280"),
                ["gray600"] = HexToColor("#4B5563"),
                ["gray700"] = HexToColor("#374151"),
                ["gray800"] = HexToColor("#1F2937"),
                ["gray900"] = HexToColor("#111827"),

                // Alert severity colors (mapped from AlertModel)
                ["severityInfo"] = HexToColor("#3B82F6"),      // Blue
                ["severityWarning"] = HexToColor("#F59E0B"),   // Amber
                ["severityAlert"] = HexToColor("#F97316"),     // Orange
                ["severityCritical"] = HexToColor("#DC2626"),  // Red intense

                // Detection class colors
                ["classPerson"] = HexToColor("#34D399"),       // Green
                ["classVehicle"] = HexToColor("#60A5FA"),      // Blue
                ["classWeapon"] = HexToColor("#EF4444"),       // Red
                ["classFire"] = HexToColor("#FB923C"),         // Orange

                // Camera type colors
                ["cameraFixed"] = HexToColor("#60A5FA"),       // Blue
                ["cameraPtz"] = HexToColor("#C084FC"),         // Purple
                ["cameraBodyCam"] = HexToColor("#34D399"),     // Green
                ["cameraDrone"] = HexToColor("#FBBF24"),       // Gold

                // Health status colors
                ["healthHealthy"] = HexToColor("#10B981"),     // Green
                ["healthDegraded"] = HexToColor("#FBBF24"),    // Yellow
                ["healthUnhealthy"] = HexToColor("#FB923C"),   // Orange
                ["healthDown"] = HexToColor("#DC2626"),        // Red

                // UI Elements
                ["border"] = HexToColor("#374151", 0.3f),      // Subtle border
                ["divider"] = HexToColor("#4B5563", 0.2f),     // Subtle divider
                ["overlay"] = HexToColor("#000000", 0.7f),     // Modal overlay
                ["focus"] = HexToColor("#3399FF", 0.3f),       // Focus ring
            };
        }

        /// <summary>
        /// Inicializa colores de texto (AAA contrast ratio 4.5:1).
        /// </summary>
        private void InitializeTextColors()
        {
            _textColors = new Dictionary<string, Color>
            {
                // Text on dark backgrounds
                ["onBackground"] = HexToColor("#F9FAFB"),      // Near white
                ["onBackgroundSecondary"] = HexToColor("#D1D5DB"), // Gray for secondary text
                ["onBackgroundTertiary"] = HexToColor("#9CA3AF"),  // Gray for tertiary text

                // Text on surfaces
                ["onSurface"] = HexToColor("#F9FAFB"),
                ["onSurfaceSecondary"] = HexToColor("#D1D5DB"),
                ["onSurfaceTertiary"] = HexToColor("#9CA3AF"),

                // Text on primary
                ["onPrimary"] = HexToColor("#FFFFFF"),         // White on blue

                // Text on semantic colors
                ["onSuccess"] = HexToColor("#FFFFFF"),
                ["onWarning"] = HexToColor("#000000"),         // Black on amber
                ["onError"] = HexToColor("#FFFFFF"),
                ["onInfo"] = HexToColor("#FFFFFF"),

                // Disabled
                ["disabled"] = HexToColor("#6B7280"),          // Gray
            };
        }

        /// <summary>
        /// Obtiene un color de la paleta.
        /// </summary>
        public Color GetColor(string colorName)
        {
            if (_colors.TryGetValue(colorName, out Color color))
            {
                return color;
            }

            Debug.LogWarning($"⚠️ ThemeManager: Color '{colorName}' no encontrado, retornando magenta");
            return Color.magenta;
        }

        /// <summary>
        /// Obtiene un color de texto.
        /// </summary>
        public Color GetTextColor(string textColorName)
        {
            if (_textColors.TryGetValue(textColorName, out Color color))
            {
                return color;
            }

            Debug.LogWarning($"⚠️ ThemeManager: Text color '{textColorName}' no encontrado");
            return Color.white;
        }

        /// <summary>
        /// Aplica efecto glassmorphism a un panel.
        /// </summary>
        public void ApplyGlassEffect(GameObject panel, float blurRadius = -1)
        {
            if (panel == null) return;

            var image = panel.GetComponent<UnityEngine.UI.Image>();
            if (image == null)
            {
                image = panel.AddComponent<UnityEngine.UI.Image>();
            }

            // Color de superficie con transparencia
            Color surfaceColor = GetColor("surface");
            surfaceColor.a = glassAlpha;
            image.color = surfaceColor;

            // TODO: Para blur real, necesitaríamos un shader custom o UI Blur package
            // Por ahora usamos solo transparencia
            // En producción: usar shader con GrabPass + blur kernel

            if (blurRadius < 0) blurRadius = glassBlur;
        }

        /// <summary>
        /// Retorna color de severity para alertas.
        /// </summary>
        public Color GetSeverityColor(string severity)
        {
            switch (severity.ToUpper())
            {
                case "INFO": return GetColor("severityInfo");
                case "WARNING": return GetColor("severityWarning");
                case "ALERT": return GetColor("severityAlert");
                case "CRITICAL": return GetColor("severityCritical");
                default: return GetColor("gray500");
            }
        }

        /// <summary>
        /// Retorna color de clase de detección.
        /// </summary>
        public Color GetClassColor(string className)
        {
            switch (className.ToLower())
            {
                case "person": return GetColor("classPerson");
                case "vehicle": return GetColor("classVehicle");
                case "weapon": return GetColor("classWeapon");
                case "fire": return GetColor("classFire");
                default: return GetColor("gray500");
            }
        }

        /// <summary>
        /// Retorna color de tipo de cámara.
        /// </summary>
        public Color GetCameraTypeColor(string cameraType)
        {
            switch (cameraType.ToLower())
            {
                case "fixed": return GetColor("cameraFixed");
                case "ptz": return GetColor("cameraPtz");
                case "bodycam": return GetColor("cameraBodyCam");
                case "drone": return GetColor("cameraDrone");
                default: return GetColor("gray500");
            }
        }

        /// <summary>
        /// Retorna color de estado de salud.
        /// </summary>
        public Color GetHealthColor(string healthStatus)
        {
            switch (healthStatus.ToLower())
            {
                case "healthy": return GetColor("healthHealthy");
                case "degraded": return GetColor("healthDegraded");
                case "unhealthy": return GetColor("healthUnhealthy");
                case "down": return GetColor("healthDown");
                default: return GetColor("gray500");
            }
        }

        /// <summary>
        /// Convierte hex a Color.
        /// </summary>
        private Color HexToColor(string hex, float alpha = 1f)
        {
            hex = hex.Replace("#", "");

            if (hex.Length == 6)
            {
                float r = int.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
                float g = int.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
                float b = int.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber) / 255f;

                return new Color(r, g, b, alpha);
            }

            Debug.LogError($"❌ ThemeManager: Hex inválido '{hex}'");
            return Color.magenta;
        }

        /// <summary>
        /// Crea un gradiente vertical para fondos.
        /// </summary>
        public Gradient CreateBackgroundGradient()
        {
            var gradient = new Gradient();

            var colorKeys = new GradientColorKey[2];
            colorKeys[0] = new GradientColorKey(GetColor("background"), 0f);
            colorKeys[1] = new GradientColorKey(GetColor("surfaceElevated"), 1f);

            var alphaKeys = new GradientAlphaKey[2];
            alphaKeys[0] = new GradientAlphaKey(1f, 0f);
            alphaKeys[1] = new GradientAlphaKey(1f, 1f);

            gradient.SetKeys(colorKeys, alphaKeys);

            return gradient;
        }

        // Propiedades públicas
        public IReadOnlyDictionary<string, Color> Colors => _colors;
        public IReadOnlyDictionary<string, Color> TextColors => _textColors;

        // Espaciado estándar (px) para layouts
        public float Spacing => tokens != null ? tokens.spacing : 10f;

        public TMP_FontAsset DefaultTMPFont => defaultTMPFont;
    }
}
