using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Sentinel.UI.Core;
using Sentinel.UI.Components;
using Sentinel.UI.Models;
using Sentinel.UI.Services;

namespace Sentinel.UI.Screens
{
    /// <summary>
    /// Pantalla de Incidentes - Triaje de alertas.
    ///
    /// Layout:
    /// ┌──────────────────────────────────────────┐
    /// │ [Filtros] [Estados] [Búsqueda]           │
    /// ├──────────────────────────────────────────┤
    /// │                                          │
    /// │  VirtualList de Alertas                  │
    /// │  (1000s de items, scroll O(1))           │
    /// │                                          │
    /// └──────────────────────────────────────────┘
    ///
    /// Estados de alert:
    /// - Pending: Nueva, sin revisar
    /// - Acknowledged: Reconocida por operador
    /// - Assigned: Asignada a operador específico
    /// - Resolved: Resuelta
    ///
    /// Acciones:
    /// - Acknowledge: Marcar como vista
    /// - Assign: Asignar a operador
    /// - Escalate: Aumentar severidad
    /// - Resolve: Marcar como resuelta
    /// </summary>
    public class IncidentesScreen : MonoBehaviour, Sentinel.UI.Core.IAlertConsumer
    {
        [Header("Services")]
        private ThemeManager _themeManager;

        [Header("UI")]
        private GameObject _filterBar;
        private GameObject _alertListContainer;
        private VirtualAlertList _virtualList;

        // Data
        private List<AlertModel> _allAlerts;
        private List<AlertModel> _filteredAlerts;

        // Filters
        private string _severityFilter = "ALL";
        private string _statusFilter = "PENDING";

        public void Initialize(ThemeManager themeManager)
        {
            _themeManager = themeManager;

            _allAlerts = new List<AlertModel>();
            _filteredAlerts = new List<AlertModel>();

            CreateLayout();
            ApplyFilters();

            Debug.Log("✅ IncidentesScreen inicializada");
        }

        private void CreatePlaceholder()
        {
            var textGO = new GameObject("PlaceholderText");
            textGO.transform.SetParent(transform, false);

            var text = textGO.AddComponent<UnityEngine.UI.Text>();
            text.text = "Incidentes\n\n(Pantalla en desarrollo - VirtualList requiere implementación no-genérica)";
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.color = new Color(0.6f, 0.6f, 0.6f, 1f);
            text.alignment = TextAnchor.MiddleCenter;

            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        /// <summary>
        /// Crea el layout de la pantalla.
        /// </summary>
        private void CreateLayout()
        {
            // Filter bar (top)
            CreateFilterBar();

            // Alert list (main)
            CreateAlertList();
        }

        /// <summary>
        /// Crea la barra de filtros.
        /// </summary>
        private void CreateFilterBar()
        {
            _filterBar = new GameObject("FilterBar");
            _filterBar.transform.SetParent(transform, false);

            var rect = _filterBar.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 60);

            var bg = _filterBar.AddComponent<Image>();
            bg.color = _themeManager?.GetColor("surface") ?? new Color(0.1f, 0.1f, 0.15f, 0.95f);

            var layout = _filterBar.AddComponent<HorizontalLayoutGroup>();
            float sp = _themeManager != null ? _themeManager.Spacing : 10f;
            int si = Mathf.RoundToInt(sp);
            layout.spacing = sp;
            layout.padding = new RectOffset(si, si, si, si);
            layout.childControlWidth = false;
            layout.childControlHeight = true;

            // Severity filter
            CreateFilterDropdown("Severidad:", new[] { "ALL", "CRITICAL", "ALERT", "WARNING", "INFO" },
                (value) => { _severityFilter = value; ApplyFilters(); });

            // Status filter
            CreateFilterDropdown("Estado:", new[] { "ALL", "PENDING", "ACKNOWLEDGED", "ASSIGNED", "RESOLVED" },
                (value) => { _statusFilter = value; ApplyFilters(); });
        }

        /// <summary>
        /// Crea un dropdown de filtro.
        /// </summary>
        private void CreateFilterDropdown(string label, string[] options, System.Action<string> onValueChanged)
        {
            var containerGO = new GameObject($"Filter_{label}");
            containerGO.transform.SetParent(_filterBar.transform, false);

            var containerRect = containerGO.AddComponent<RectTransform>();
            containerRect.sizeDelta = new Vector2(200, 40);

            // Label
            var labelGO = new GameObject("Label");
            labelGO.transform.SetParent(containerGO.transform, false);
            var labelText = labelGO.AddComponent<Text>();
            labelText.text = label;
            labelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelText.fontSize = 14;
            labelText.color = _themeManager?.GetTextColor("onSurface") ?? Color.white;
            labelText.alignment = TextAnchor.MiddleLeft;

            var labelRect = labelText.rectTransform;
            labelRect.anchorMin = new Vector2(0, 0.5f);
            labelRect.anchorMax = new Vector2(0, 0.5f);
            labelRect.pivot = new Vector2(0, 0.5f);
            labelRect.anchoredPosition = new Vector2(0, 0);
            labelRect.sizeDelta = new Vector2(80, 30);

            // Dropdown (simplified - solo muestra primera opción)
            var dropdownGO = new GameObject("Dropdown");
            dropdownGO.transform.SetParent(containerGO.transform, false);

            var dropdownRect = dropdownGO.AddComponent<RectTransform>();
            dropdownRect.anchorMin = new Vector2(0, 0.5f);
            dropdownRect.anchorMax = new Vector2(1, 0.5f);
            dropdownRect.pivot = new Vector2(0, 0.5f);
            dropdownRect.anchoredPosition = new Vector2(85, 0);
            dropdownRect.sizeDelta = new Vector2(-85, 30);

            var dropdownBg = dropdownGO.AddComponent<Image>();
            dropdownBg.color = new Color(0.15f, 0.18f, 0.22f, 1f);

            var dropdownText = new GameObject("Text");
            dropdownText.transform.SetParent(dropdownGO.transform, false);
            var text = dropdownText.AddComponent<Text>();
            text.text = options[0];
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 12;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;

            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;
        }

        /// <summary>
        /// Crea la lista virtual de alertas.
        /// </summary>
        private void CreateAlertList()
        {
            _alertListContainer = new GameObject("AlertList");
            _alertListContainer.transform.SetParent(transform, false);

            var rect = _alertListContainer.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 1);
            rect.offsetMin = new Vector2(0, 0);      // Bottom
            rect.offsetMax = new Vector2(0, -60);    // Top (espacio para filtros)

            // Virtual list
            _virtualList = _alertListContainer.AddComponent<VirtualAlertList>();

            // Crear item prefab
            var itemPrefab = CreateAlertItemPrefab();
            _virtualList.Initialize(itemPrefab);
            _virtualList.itemHeight = 100f;
            _virtualList.spacing = (_themeManager != null ? _themeManager.Spacing : 10f) * 0.5f;
        }

        /// <summary>
        /// Crea el prefab de item de alerta.
        /// </summary>
        private GameObject CreateAlertItemPrefab()
        {
            var itemGO = new GameObject("AlertItemPrefab");
            itemGO.SetActive(false);

            var rect = itemGO.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0, 95);

            var bg = itemGO.AddComponent<Image>();
            _themeManager?.ApplyGlassEffect(itemGO);

            // Severity bar (left)
            var severityBarGO = new GameObject("SeverityBar");
            severityBarGO.transform.SetParent(itemGO.transform, false);
            var severityBar = severityBarGO.AddComponent<Image>();

            var severityRect = severityBar.rectTransform;
            severityRect.anchorMin = new Vector2(0, 0);
            severityRect.anchorMax = new Vector2(0, 1);
            severityRect.pivot = new Vector2(0, 0.5f);
            severityRect.sizeDelta = new Vector2(5, 0);

            // Type label
            var typeGO = new GameObject("Type");
            typeGO.transform.SetParent(itemGO.transform, false);
            var typeText = typeGO.AddComponent<Text>();
            typeText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            typeText.fontSize = 16;
            typeText.fontStyle = FontStyle.Bold;
            typeText.alignment = TextAnchor.UpperLeft;

            var typeRect = typeText.rectTransform;
            typeRect.anchorMin = new Vector2(0, 1);
            typeRect.anchorMax = new Vector2(0.5f, 1);
            typeRect.offsetMin = new Vector2(15, -25);
            typeRect.offsetMax = new Vector2(0, -5);

            // Timestamp
            var timeGO = new GameObject("Time");
            timeGO.transform.SetParent(itemGO.transform, false);
            var timeText = timeGO.AddComponent<Text>();
            timeText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            timeText.fontSize = 12;
            timeText.alignment = TextAnchor.UpperRight;

            var timeRect = timeText.rectTransform;
            timeRect.anchorMin = new Vector2(0.5f, 1);
            timeRect.anchorMax = new Vector2(1, 1);
            timeRect.offsetMin = new Vector2(0, -25);
            timeRect.offsetMax = new Vector2(-10, -5);

            // Description
            var descGO = new GameObject("Description");
            descGO.transform.SetParent(itemGO.transform, false);
            var descText = descGO.AddComponent<Text>();
            descText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            descText.fontSize = 12;
            descText.alignment = TextAnchor.UpperLeft;

            var descRect = descText.rectTransform;
            descRect.anchorMin = new Vector2(0, 0);
            descRect.anchorMax = new Vector2(1, 1);
            descRect.offsetMin = new Vector2(15, 10);
            descRect.offsetMax = new Vector2(-10, -30);

            return itemGO;
        }

        /// <summary>
        /// Carga alertas desde el backend.
        /// </summary>
        private void LoadAlerts()
        {
            try
            {
                // Carga inicial sin mock: mantener vacío; eventos irán llegando vía OnAlertReceived
                _allAlerts.Clear();
                ApplyFilters(); // Muestra "0 alertas" inicialmente
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"❌ Error cargando alertas: {ex.Message}");
            }
        }

        /// <summary>
        /// Aplica filtros a la lista de alertas.
        /// </summary>
        private void ApplyFilters()
        {
            _filteredAlerts.Clear();

            foreach (var alert in _allAlerts)
            {
                bool matchesSeverity = _severityFilter == "ALL" ||
                                      alert.GetSeverityLabel() == _severityFilter;

                bool matchesStatus = _statusFilter == "ALL" ||
                                    (_statusFilter == "PENDING" && !alert.Acknowledged) ||
                                    (_statusFilter == "ACKNOWLEDGED" && alert.Acknowledged);

                if (matchesSeverity && matchesStatus)
                {
                    _filteredAlerts.Add(alert);
                }
            }

            // Actualizar virtual list
            _virtualList.SetData(_filteredAlerts, RenderAlertItem);

            Debug.Log($"📋 {_filteredAlerts.Count}/{_allAlerts.Count} alertas mostradas");
        }

        /// <summary>
        /// Renderiza un item de alerta en la virtual list.
        /// </summary>
        private void RenderAlertItem(AlertModel alert, GameObject itemGO)
        {
            // Severity bar
            var severityBar = itemGO.transform.Find("SeverityBar")?.GetComponent<Image>();
            if (severityBar != null)
            {
                severityBar.color = alert.GetSeverityColor();
            }

            // Type
            var typeText = itemGO.transform.Find("Type")?.GetComponent<Text>();
            if (typeText != null)
            {
                typeText.text = alert.Type.ToString();
                typeText.color = alert.GetSeverityColor();
            }

            // Time
            var timeText = itemGO.transform.Find("Time")?.GetComponent<Text>();
            if (timeText != null)
            {
                timeText.text = alert.GetDateTime().ToString("HH:mm:ss");
                timeText.color = _themeManager?.GetTextColor("onSurfaceSecondary") ?? Color.gray;
            }

            // Description
            var descText = itemGO.transform.Find("Description")?.GetComponent<Text>();
            if (descText != null)
            {
                descText.text = alert.Description;
                descText.color = _themeManager?.GetTextColor("onSurface") ?? Color.white;
            }
        }

        /// <summary>
        /// Handler de alerta recibida.
        /// </summary>
        public void OnAlertReceived(global::Sentinel.V1.Alert alert)
        {
            var alertModel = AlertModel.FromProtobuf(alert);
            if (alertModel == null) return;
            _allAlerts.Insert(0, alertModel);
            ApplyFilters();
            _virtualList.ScrollToIndex(0);
        }
    }
}
