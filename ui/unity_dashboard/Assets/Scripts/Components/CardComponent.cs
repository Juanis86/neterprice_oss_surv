using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Sentinel.UI.Core;

namespace Sentinel.UI.Components
{
    /// <summary>
    /// Componente de tarjeta (card) reutilizable para KPIs y métricas.
    ///
    /// Diseño Modern Glass:
    /// - Fondo translúcido con glassmorphism
    /// - Borde sutil con glow
    /// - Icono + título + valor + tendencia
    /// - Animación de actualización (opcional)
    ///
    /// Uso en pantallas:
    /// - Situación: 6 KPIs principales (alertas activas, cámaras online, etc.)
    /// - Salud: Métricas de servicios (latencias, throughput)
    /// - Analítica: Stats agregados
    ///
    /// Ejemplo:
    ///   card.SetTitle("Alertas Activas");
    ///   card.SetValue("24");
    ///   card.SetTrend(+12, TrendDirection.Up);
    ///   card.SetSeverity(CardSeverity.Warning);
    /// </summary>
    public class CardComponent : MonoBehaviour
    {
        [Header("UI References")]
        public Image backgroundImage;
        public Image iconImage;
        public TMP_Text titleText;
        public TMP_Text valueText;
        public TMP_Text trendText;
        public Image trendArrow;

        [Header("Configuration")]
        public CardSeverity severity = CardSeverity.Neutral;
        public bool animateValueChange = true;

        // Referencias
        private ThemeManager _themeManager;

        // Animación
        private float _currentValue;
        private float _targetValue;
        private bool _isAnimating;

        private void Awake()
        {
            CreateCardUI();
        }

        /// <summary>
        /// Crea la UI de la card si no existe.
        /// </summary>
        private void CreateCardUI()
        {
            // Background
            if (backgroundImage == null)
            {
                backgroundImage = gameObject.GetComponent<Image>();
                if (backgroundImage == null)
                {
                    backgroundImage = gameObject.AddComponent<Image>();
                }

                backgroundImage.color = new Color(0.14f, 0.18f, 0.20f, 0.95f); // Glass effect
            }

            var cardRect = GetComponent<RectTransform>();
            if (cardRect == null)
            {
                cardRect = gameObject.AddComponent<RectTransform>();
            }

            // Icono (top-left)
            if (iconImage == null)
            {
                var iconGO = new GameObject("Icon");
                iconGO.transform.SetParent(transform, false);
                iconImage = iconGO.AddComponent<Image>();

                var iconRect = iconImage.rectTransform;
                iconRect.anchorMin = new Vector2(0, 1);
                iconRect.anchorMax = new Vector2(0, 1);
                iconRect.pivot = new Vector2(0, 1);
                iconRect.anchoredPosition = new Vector2(16, -16);
                iconRect.sizeDelta = new Vector2(32, 32);

                iconImage.color = new Color(0.6f, 0.8f, 1.0f, 1f); // Light blue
            }

            // Título (debajo del icono)
            if (titleText == null)
            {
                var titleGO = new GameObject("Title");
                titleGO.transform.SetParent(transform, false);
                titleText = titleGO.AddComponent<TextMeshProUGUI>();

                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 12;
                titleText.fontSizeMax = 18;
                titleText.color = new Color(0.8f, 0.85f, 0.9f, 1f);
                titleText.alignment = TextAlignmentOptions.TopLeft;
                titleText.text = "KPI Title";
                if (Sentinel.UI.Core.ThemeManager.Instance != null && Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont != null)
                {
                    titleText.font = Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont;
                }

                var titleRect = titleText.rectTransform;
                titleRect.anchorMin = new Vector2(0, 1);
                titleRect.anchorMax = new Vector2(1, 1);
                titleRect.pivot = new Vector2(0, 1);
                titleRect.anchoredPosition = new Vector2(16, -56);
                titleRect.sizeDelta = new Vector2(-32, 20);
            }

            // Valor (centro, grande)
            if (valueText == null)
            {
                var valueGO = new GameObject("Value");
                valueGO.transform.SetParent(transform, false);
                valueText = valueGO.AddComponent<TextMeshProUGUI>();

                valueText.enableAutoSizing = true;
                valueText.fontSizeMin = 20;
                valueText.fontSizeMax = 48;
                valueText.fontStyle = FontStyles.Bold;
                valueText.color = Color.white;
                valueText.alignment = TextAlignmentOptions.Center;
                valueText.text = "0";
                if (Sentinel.UI.Core.ThemeManager.Instance != null && Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont != null)
                {
                    valueText.font = Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont;
                }

                var valueRect = valueText.rectTransform;
                valueRect.anchorMin = new Vector2(0, 0.3f);
                valueRect.anchorMax = new Vector2(1, 0.7f);
                valueRect.sizeDelta = Vector2.zero;
            }

            // Tendencia (bottom-right)
            if (trendText == null)
            {
                var trendGO = new GameObject("Trend");
                trendGO.transform.SetParent(transform, false);
                trendText = trendGO.AddComponent<TextMeshProUGUI>();

                trendText.enableAutoSizing = true;
                trendText.fontSizeMin = 10;
                trendText.fontSizeMax = 16;
                trendText.color = new Color(0.4f, 0.9f, 0.4f, 1f); // Green default
                trendText.alignment = TextAlignmentOptions.BottomRight;
                trendText.text = "+0%";
                if (Sentinel.UI.Core.ThemeManager.Instance != null && Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont != null)
                {
                    trendText.font = Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont;
                }

                var trendRect = trendText.rectTransform;
                trendRect.anchorMin = new Vector2(0, 0);
                trendRect.anchorMax = new Vector2(1, 0);
                trendRect.pivot = new Vector2(1, 0);
                trendRect.anchoredPosition = new Vector2(-16, 16);
                trendRect.sizeDelta = new Vector2(-32, 20);
            }
        }

        /// <summary>
        /// Establece el título de la card.
        /// </summary>
        public void SetTitle(string title)
        {
            if (titleText != null)
            {
                titleText.text = title;
            }
        }

        /// <summary>
        /// Establece el valor (puede ser numérico o texto).
        /// </summary>
        public void SetValue(string value)
        {
            if (valueText != null)
            {
                valueText.text = value;
            }
        }

        /// <summary>
        /// Establece el valor numérico con animación opcional.
        /// </summary>
        public void SetValue(float value)
        {
            if (animateValueChange && _currentValue != value)
            {
                _targetValue = value;
                _isAnimating = true;
            }
            else
            {
                _currentValue = value;
                SetValue(FormatValue(value));
            }
        }

        /// <summary>
        /// Establece la tendencia (cambio porcentual).
        /// </summary>
        public void SetTrend(float changePercent, TrendDirection direction)
        {
            if (trendText != null)
            {
                string sign = changePercent >= 0 ? "+" : "";
                trendText.text = $"{sign}{changePercent:F1}%";

                // Color según dirección
                switch (direction)
                {
                    case TrendDirection.Up:
                        trendText.color = changePercent >= 0
                            ? new Color(0.4f, 0.9f, 0.4f, 1f) // Verde (positivo)
                            : new Color(0.9f, 0.4f, 0.4f, 1f); // Rojo (negativo)
                        break;

                    case TrendDirection.Down:
                        trendText.color = changePercent <= 0
                            ? new Color(0.4f, 0.9f, 0.4f, 1f) // Verde (positivo porque bajó)
                            : new Color(0.9f, 0.4f, 0.4f, 1f); // Rojo (negativo porque subió)
                        break;

                    case TrendDirection.Neutral:
                        trendText.color = new Color(0.7f, 0.7f, 0.7f, 1f); // Gris
                        break;
                }
            }
        }

        /// <summary>
        /// Establece la severidad (afecta el color del borde).
        /// </summary>
        public void SetSeverity(CardSeverity newSeverity)
        {
            severity = newSeverity;

            if (_themeManager == null)
            {
                _themeManager = FindObjectOfType<ThemeManager>();
            }

            if (_themeManager != null && backgroundImage != null)
            {
                Color borderColor = Color.gray;

                switch (severity)
                {
                    case CardSeverity.Success:
                        borderColor = _themeManager.GetColor("success");
                        break;
                    case CardSeverity.Warning:
                        borderColor = _themeManager.GetColor("warning");
                        break;
                    case CardSeverity.Error:
                        borderColor = _themeManager.GetColor("error");
                        break;
                    case CardSeverity.Info:
                        borderColor = _themeManager.GetColor("info");
                        break;
                    case CardSeverity.Neutral:
                        borderColor = _themeManager.GetColor("gray600");
                        break;
                }

                // Aplicar outline
                var outline = backgroundImage.gameObject.GetComponent<Outline>();
                if (outline == null)
                {
                    outline = backgroundImage.gameObject.AddComponent<Outline>();
                }

                outline.effectColor = borderColor;
                outline.effectDistance = new Vector2(2, -2);
            }
        }

        /// <summary>
        /// Establece el icono.
        /// </summary>
        public void SetIcon(Sprite iconSprite)
        {
            if (iconImage != null)
            {
                iconImage.sprite = iconSprite;
            }
        }

        private void Update()
        {
            // Animación de valor
            if (_isAnimating)
            {
                _currentValue = Mathf.Lerp(_currentValue, _targetValue, Time.deltaTime * 5f);

                if (Mathf.Abs(_currentValue - _targetValue) < 0.1f)
                {
                    _currentValue = _targetValue;
                    _isAnimating = false;
                }

                SetValue(FormatValue(_currentValue));
            }
        }

        /// <summary>
        /// Formatea un valor numérico para display.
        /// </summary>
        private string FormatValue(float value)
        {
            if (value >= 1000000)
            {
                return $"{value / 1000000f:F1}M";
            }
            else if (value >= 1000)
            {
                return $"{value / 1000f:F1}K";
            }
            else
            {
                return $"{value:F0}";
            }
        }

        /// <summary>
        /// Aplica efecto glassmorphism al fondo.
        /// </summary>
        public void ApplyGlassEffect(ThemeManager themeManager)
        {
            _themeManager = themeManager;
            if (_themeManager != null && backgroundImage != null)
            {
                _themeManager.ApplyGlassEffect(backgroundImage.gameObject);
            }
        }
    }

    /// <summary>
    /// Severidad de la card (afecta color de borde).
    /// </summary>
    public enum CardSeverity
    {
        Neutral,
        Success,
        Warning,
        Error,
        Info
    }

    /// <summary>
    /// Dirección de tendencia.
    /// </summary>
    public enum TrendDirection
    {
        Up,       // Subida es bueno (e.g., throughput, cámaras online)
        Down,     // Bajada es bueno (e.g., latencia, errores)
        Neutral   // No tiene dirección preferida
    }
}
