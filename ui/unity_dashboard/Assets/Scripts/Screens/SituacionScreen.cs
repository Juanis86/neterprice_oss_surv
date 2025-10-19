using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Sentinel.UI.Core;
using Sentinel.UI.Components;
using Sentinel.UI.Models;
using Sentinel.UI.Services;

namespace Sentinel.UI.Screens
{
    /// <summary>
    /// Pantalla de Situación - Vista general del sistema.
    ///
    /// Layout ISO 11064:
    /// ┌─────────────────────────────────────────────┐
    /// │  [6 KPI Cards]                              │
    /// ├─────────────────────────────────────────────┤
    /// │                                             │
    /// │  Video Wall (2×4 = 8 cámaras)               │
    /// │                                             │
    /// ├─────────────────────────────────────────────┤
    /// │  [Timeline] │ [Recomendaciones IA]          │
    /// └─────────────────────────────────────────────┘
    ///
    /// KPIs:
    /// 1. Alertas Activas (críticas sin resolver)
    /// 2. Cámaras Online (% disponibilidad)
    /// 3. Personas Detectadas (conteo actual)
    /// 4. Vehículos Detectados (conteo actual)
    /// 5. Eventos Hoy (total del día)
    /// 6. Latencia P95 (performance)
    ///
    /// Actualizaciones:
    /// - KPIs: cada 2 segundos
    /// - Video wall: 30 FPS (via detections)
    /// - Timeline: eventos en tiempo real
    /// - IA: cada 10 segundos
    /// </summary>
    public class SituacionScreen : MonoBehaviour, Sentinel.UI.Core.IDetectionConsumer
    {
        [Header("Services")]
        private NatsWsClient _natsClient;
        private ThemeManager _themeManager;

        [Header("UI Containers")]
        private GameObject _kpiContainer;
        private GameObject _videoWallContainer;
        private GameObject _timelineContainer;
        private GameObject _aiRecommendationsContainer;

        // KPI Cards
        private CardComponent[] _kpiCards;
        private readonly string[] KPI_TITLES = new string[]
        {
            "Alertas Activas",
            "Cámaras Online",
            "Personas",
            "Vehículos",
            "Eventos Hoy",
            "Latencia P95"
        };

        // Video Wall
        private VideoTileController[] _videoTiles;
        private System.Collections.Generic.Dictionary<string, VideoTileController> _tilesByCameraId;
        private const int VIDEO_WALL_COLS = 4;
        private const int VIDEO_WALL_ROWS = 2;
        private const int VIDEO_WALL_COUNT = VIDEO_WALL_COLS * VIDEO_WALL_ROWS; // 8 tiles

        // Data cache
        private int _alertsActive = 0;
        private int _camerasOnline = 0;
        private int _camerasTotal = 8;
        private int _personsDetected = 0;
        private int _vehiclesDetected = 0;
        private int _eventsToday = 0;
        private float _latencyP95 = 0f;

        // Timeline
        private TMP_Text _timelineText;
        private List<string> _recentEvents;
        private const int MAX_TIMELINE_EVENTS = 10;

        // AI Recommendations
        private TMP_Text _aiRecommendationsText;
        private float _lastAiUpdateTime;
        private const float AI_UPDATE_INTERVAL = 10f;

        // Update timers
        private float _lastKpiUpdateTime;
        private const float KPI_UPDATE_INTERVAL = 2f;

        public void Initialize(NatsWsClient natsClient, ThemeManager themeManager)
        {
            _natsClient = natsClient;
            _themeManager = themeManager;

            _recentEvents = new List<string>();
            _tilesByCameraId = new System.Collections.Generic.Dictionary<string, VideoTileController>();

            CreateLayout();
            StartUpdates();

            Debug.Log("✅ SituacionScreen inicializada");
        }

        /// <summary>
        /// Crea el layout completo de la pantalla.
        /// </summary>
        private void CreateLayout()
        {
            // Contenedor principal con scrolling
            var scrollRect = gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(transform, false);
            var viewportRect = viewport.AddComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.sizeDelta = Vector2.zero;
            // Usar RectMask2D para clip sin requerir sprite/graphic
            viewport.AddComponent<RectMask2D>();

            var content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var contentRect = content.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1);
            contentRect.sizeDelta = new Vector2(0, 1500); // Altura total

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            float sp = _themeManager != null ? _themeManager.Spacing : 10f;
            int si = Mathf.RoundToInt(sp);
            vlg.spacing = sp;
            vlg.padding = new RectOffset(si, si, si, si);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;

            // 1. KPI Cards (120px altura)
            CreateKPISection(content.transform);

            // 2. Video Wall (600px altura)
            CreateVideoWallSection(content.transform);

            // 3. Timeline + AI (300px altura)
            CreateBottomSection(content.transform);
        }

        /// <summary>
        /// Crea la sección de KPIs (6 cards).
        /// </summary>
        private void CreateKPISection(Transform parent)
        {
            _kpiContainer = new GameObject("KPIContainer");
            _kpiContainer.transform.SetParent(parent, false);

            var rect = _kpiContainer.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0, 120);

            var layout = _kpiContainer.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(310, 110);
            layout.spacing = new Vector2(10, 10);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 6; // 6 columnas

            // Crear 6 KPI cards
            _kpiCards = new CardComponent[6];

            for (int i = 0; i < 6; i++)
            {
                var cardGO = new GameObject($"KPI_{i}");
                cardGO.transform.SetParent(_kpiContainer.transform, false);

                var card = cardGO.AddComponent<CardComponent>();
                card.SetTitle(KPI_TITLES[i]);
                card.SetValue("--");
                card.ApplyGlassEffect(_themeManager);

                _kpiCards[i] = card;
            }
        }

        /// <summary>
        /// Crea la sección de video wall (2×4 = 8 tiles).
        /// </summary>
        private void CreateVideoWallSection(Transform parent)
        {
            _videoWallContainer = new GameObject("VideoWallContainer");
            _videoWallContainer.transform.SetParent(parent, false);

            var rect = _videoWallContainer.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0, 600);

            var layout = _videoWallContainer.AddComponent<GridLayoutGroup>();
            // Mantener 16:9 para evitar distorsión
            layout.cellSize = new Vector2(480, 270); // 16:9 (~ISO 11064: >280×180)
            float sp = _themeManager != null ? _themeManager.Spacing : 10f;
            layout.spacing = new Vector2(sp, sp);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = VIDEO_WALL_COLS;

            // Crear 8 video tiles
            _videoTiles = new VideoTileController[VIDEO_WALL_COUNT];

            for (int i = 0; i < VIDEO_WALL_COUNT; i++)
            {
                GameObject tileGO = null;
                var prefab = Resources.Load<GameObject>("Prefabs/VideoTile");
                if (prefab != null)
                {
                    tileGO = Instantiate(prefab, _videoWallContainer.transform, false);
                }
                else
                {
                    tileGO = new GameObject($"VideoTile_{i}");
                    tileGO.transform.SetParent(_videoWallContainer.transform, false);
                    tileGO.AddComponent<RectTransform>();
                }

                var tile = tileGO.GetComponent<VideoTileController>();
                if (tile == null)
                {
                    tile = tileGO.AddComponent<VideoTileController>();
                }
                var source = StreamDemoCatalog.Sources[i % StreamDemoCatalog.Sources.Length];
                tile.SetCameraId(source.CameraId);
                tile.SetLabelText($"{source.CameraId} · {source.DisplayName}");

                if (StreamDemoCatalog.UseWebRTCStreaming)
                {
                    tile.SetWebRTCUrl(source.WebRtcUrl);
                }
                else
                {
                    // Usar compositor service para frames con overlays
                    tile.SetCompositorUrl(source.CompositorUrl);
                }

                _videoTiles[i] = tile;
                if (!_tilesByCameraId.ContainsKey(source.CameraId))
                    _tilesByCameraId.Add(source.CameraId, tile);
            }
        }

        // IDetectionConsumer
        public void OnDetectionReceived(DetectionModel detection)
        {
            if (detection == null || string.IsNullOrEmpty(detection.CameraId)) return;
            VideoTileController tile;
            if (_tilesByCameraId != null && _tilesByCameraId.TryGetValue(detection.CameraId, out tile) && tile != null)
            {
                tile.ShowDetection(detection, 0.8f);
            }
        }

        /// <summary>
        /// Crea la sección inferior (Timeline + AI).
        /// </summary>
        private void CreateBottomSection(Transform parent)
        {
            var bottomContainer = new GameObject("BottomContainer");
            bottomContainer.transform.SetParent(parent, false);

            var rect = bottomContainer.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0, 300);

            var layout = bottomContainer.AddComponent<HorizontalLayoutGroup>();
            float sp = _themeManager != null ? _themeManager.Spacing : 10f;
            layout.spacing = sp;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            // Timeline (50% ancho)
            CreateTimeline(bottomContainer.transform);

            // AI Recommendations (50% ancho)
            CreateAIRecommendations(bottomContainer.transform);
        }

        /// <summary>
        /// Crea el panel de timeline.
        /// </summary>
        private void CreateTimeline(Transform parent)
        {
            _timelineContainer = new GameObject("Timeline");
            _timelineContainer.transform.SetParent(parent, false);

            var bg = _timelineContainer.AddComponent<Image>();
            _themeManager?.ApplyGlassEffect(_timelineContainer);

            // Título
            var titleGO = new GameObject("Title");
            titleGO.transform.SetParent(_timelineContainer.transform, false);
            var titleText = titleGO.AddComponent<TextMeshProUGUI>();
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 14;
            titleText.fontSizeMax = 22;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = _themeManager?.GetTextColor("onSurface") ?? Color.white;
            titleText.alignment = TextAlignmentOptions.TopLeft;
            if (_themeManager != null && _themeManager.DefaultTMPFont != null)
            {
                titleText.font = _themeManager.DefaultTMPFont;
            }

            var titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0, 1);
            titleRect.anchorMax = new Vector2(1, 1);
            titleRect.pivot = new Vector2(0, 1);
            float sp = _themeManager != null ? _themeManager.Spacing : 10f;
            titleRect.anchoredPosition = new Vector2(sp, -sp);
            titleRect.sizeDelta = new Vector2(-2f * sp, 30);

            // Content
            var contentGO = new GameObject("Content");
            contentGO.transform.SetParent(_timelineContainer.transform, false);
            _timelineText = contentGO.AddComponent<TextMeshProUGUI>();
            (_timelineText as TextMeshProUGUI).enableAutoSizing = true;
            (_timelineText as TextMeshProUGUI).fontSizeMin = 10;
            (_timelineText as TextMeshProUGUI).fontSizeMax = 16;
            _timelineText.color = _themeManager?.GetTextColor("onSurfaceSecondary") ?? Color.gray;
            _timelineText.alignment = TextAlignmentOptions.TopLeft;
            _timelineText.text = "Esperando eventos...";
            if (_themeManager != null && _themeManager.DefaultTMPFont != null)
            {
                (_timelineText as TextMeshProUGUI).font = _themeManager.DefaultTMPFont;
            }

            var contentRect = _timelineText.rectTransform;
            contentRect.anchorMin = new Vector2(0, 0);
            contentRect.anchorMax = new Vector2(1, 1);
            float sp2 = _themeManager != null ? _themeManager.Spacing : 10f;
            contentRect.offsetMin = new Vector2(sp2, sp2);
            contentRect.offsetMax = new Vector2(-sp2, -(40f + sp2));
        }

        /// <summary>
        /// Crea el panel de recomendaciones IA.
        /// </summary>
        private void CreateAIRecommendations(Transform parent)
        {
            _aiRecommendationsContainer = new GameObject("AIRecommendations");
            _aiRecommendationsContainer.transform.SetParent(parent, false);

            _themeManager?.ApplyGlassEffect(_aiRecommendationsContainer);

            // Título con icono IA
            var titleGO = new GameObject("Title");
            titleGO.transform.SetParent(_aiRecommendationsContainer.transform, false);
            var titleText = titleGO.AddComponent<TextMeshProUGUI>();
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 14;
            titleText.fontSizeMax = 22;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = _themeManager?.GetColor("accent") ?? Color.green;
            titleText.alignment = TextAlignmentOptions.TopLeft;
            if (_themeManager != null && _themeManager.DefaultTMPFont != null)
            {
                titleText.font = _themeManager.DefaultTMPFont;
            }

            var titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0, 1);
            titleRect.anchorMax = new Vector2(1, 1);
            titleRect.pivot = new Vector2(0, 1);
            float sp3 = _themeManager != null ? _themeManager.Spacing : 10f;
            titleRect.anchoredPosition = new Vector2(sp3, -sp3);
            titleRect.sizeDelta = new Vector2(-2f * sp3, 30);

            // Content
            var contentGO = new GameObject("Content");
            contentGO.transform.SetParent(_aiRecommendationsContainer.transform, false);
            _aiRecommendationsText = contentGO.AddComponent<TextMeshProUGUI>();
            (_aiRecommendationsText as TextMeshProUGUI).enableAutoSizing = true;
            (_aiRecommendationsText as TextMeshProUGUI).fontSizeMin = 12;
            (_aiRecommendationsText as TextMeshProUGUI).fontSizeMax = 18;
            _aiRecommendationsText.color = _themeManager?.GetTextColor("onSurface") ?? Color.white;
            _aiRecommendationsText.alignment = TextAlignmentOptions.TopLeft;
            _aiRecommendationsText.text = "• Analizando patrones...\n• Calculando riesgos...\n• Optimizando recursos...";
            if (_themeManager != null && _themeManager.DefaultTMPFont != null)
            {
                (_aiRecommendationsText as TextMeshProUGUI).font = _themeManager.DefaultTMPFont;
            }

            var contentRect = _aiRecommendationsText.rectTransform;
            contentRect.anchorMin = new Vector2(0, 0);
            contentRect.anchorMax = new Vector2(1, 1);
            float sp4 = _themeManager != null ? _themeManager.Spacing : 10f;
            contentRect.offsetMin = new Vector2(sp4, sp4);
            contentRect.offsetMax = new Vector2(-sp4, -(40f + sp4));
        }

        /// <summary>
        /// Inicia los updates periódicos.
        /// </summary>
        private void StartUpdates()
        {
            _lastKpiUpdateTime = Time.time;
            _lastAiUpdateTime = Time.time;

            UpdateKPIs();
            UpdateAIRecommendations();
        }

        private void Update()
        {
            // Update KPIs cada 2s
            if (Time.time - _lastKpiUpdateTime >= KPI_UPDATE_INTERVAL)
            {
                UpdateKPIs();
                _lastKpiUpdateTime = Time.time;
            }

            // Update AI cada 10s
            if (Time.time - _lastAiUpdateTime >= AI_UPDATE_INTERVAL)
            {
                UpdateAIRecommendations();
                _lastAiUpdateTime = Time.time;
            }
        }

        /// <summary>
        /// Actualiza los KPIs.
        /// </summary>
        private void UpdateKPIs()
        {
            // KPI 0: Alertas Activas
            _kpiCards[0].SetValue(_alertsActive);
            _kpiCards[0].SetSeverity(_alertsActive > 5 ? CardSeverity.Error :
                                     _alertsActive > 2 ? CardSeverity.Warning : CardSeverity.Success);

            // KPI 1: Cámaras Online
            float cameraPercent = _camerasTotal > 0 ? (_camerasOnline / (float)_camerasTotal) * 100f : 0f;
            _kpiCards[1].SetValue($"{_camerasOnline}/{_camerasTotal}");
            _kpiCards[1].SetTrend(cameraPercent - 100f, TrendDirection.Up);
            _kpiCards[1].SetSeverity(cameraPercent >= 100f ? CardSeverity.Success :
                                     cameraPercent >= 75f ? CardSeverity.Warning : CardSeverity.Error);

            // KPI 2: Personas
            _kpiCards[2].SetValue(_personsDetected);
            _kpiCards[2].SetSeverity(CardSeverity.Info);

            // KPI 3: Vehículos
            _kpiCards[3].SetValue(_vehiclesDetected);
            _kpiCards[3].SetSeverity(CardSeverity.Info);

            // KPI 4: Eventos Hoy
            _kpiCards[4].SetValue(_eventsToday);
            _kpiCards[4].SetSeverity(CardSeverity.Neutral);

            // KPI 5: Latencia P95
            _kpiCards[5].SetValue($"{_latencyP95:F1}ms");
            _kpiCards[5].SetSeverity(_latencyP95 < 100f ? CardSeverity.Success :
                                     _latencyP95 < 200f ? CardSeverity.Warning : CardSeverity.Error);
        }

        /// <summary>
        /// Actualiza recomendaciones IA (placeholder).
        /// </summary>
        private void UpdateAIRecommendations()
        {
            // TODO: Consultar backend para recomendaciones reales
            // Por ahora, placeholder

            var recommendations = new List<string>
            {
                "• Zona norte: actividad inusual detectada",
                "• Cámara 03: requiere mantenimiento preventivo",
                "• Patrón de loitering en entrada principal",
                "• Densidad alta en zona común (12:00-14:00)",
                "• Recomendado: aumentar cobertura en parking"
            };

            _aiRecommendationsText.text = string.Join("\n", recommendations);
        }

        #region Event Handlers

        /// <summary>
        /// Handler de detecciones (llamado desde ScreenManager).
        /// </summary>
        public void OnDetectionReceived(global::Sentinel.V1.Detection detection)
        {
            var model = DetectionModel.FromProtobuf(detection);
            if (model == null) return;

            // Actualizar contadores
            if (model.Class.ToLower() == "person")
            {
                _personsDetected++;
            }
            else if (model.Class.ToLower() == "vehicle")
            {
                _vehiclesDetected++;
            }

            // Actualizar video tile correspondiente
            string camId = model.CameraId;
            for (int i = 0; i < _videoTiles.Length; i++)
            {
                if (_videoTiles[i].CameraId == camId)
                {
                    // TODO: Acumular detecciones y actualizar en batch
                    break;
                }
            }
        }

        /// <summary>
        /// Handler de alertas.
        /// </summary>
        public void OnAlertReceived(global::Sentinel.V1.Alert alert)
        {
            _alertsActive++;
            _eventsToday++;

            // Agregar a timeline
            var alertModel = AlertModel.FromProtobuf(alert);
            string eventText = $"[{alertModel.GetDateTime():HH:mm:ss}] {alertModel.Type} @ {alertModel.CameraId}";

            _recentEvents.Insert(0, eventText);
            if (_recentEvents.Count > MAX_TIMELINE_EVENTS)
            {
                _recentEvents.RemoveAt(_recentEvents.Count - 1);
            }

            UpdateTimeline();
        }

        /// <summary>
        /// Actualiza el timeline visual.
        /// </summary>
        private void UpdateTimeline()
        {
            if (_timelineText != null)
            {
                _timelineText.text = string.Join("\n", _recentEvents);
            }
        }

        #endregion
    }
}
