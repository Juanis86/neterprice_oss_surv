using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Sentinel.UI.Core;
using Sentinel.UI.Components;
using Sentinel.UI.Models;

namespace Sentinel.UI.Screens
{
    /// <summary>
    /// Pantalla de Analítica en tiempo real (sin mocks):
    /// - Detecciones por minuto (ventana deslizante)
    /// - Top clase en la última ventana
    /// - Alertas recibidas hoy
    /// - Cámaras online (estimado por detecciones recientes)
    /// - Latencia P95 (si llega vía Health con key "latency_ms")
    /// - Histograma simple por clase (UI bars)
    /// </summary>
    public class AnaliticaScreen : MonoBehaviour, IDetectionConsumer, IAlertConsumer, IHealthConsumer
    {
        [Header("Services")] private ThemeManager _themeManager;

        [Header("UI")]
        private GameObject _kpiGrid;
        private CardComponent _kpiDetectionsPerMin;
        private CardComponent _kpiTopClass;
        private CardComponent _kpiAlertsToday;
        private CardComponent _kpiCamerasOnline;
        private CardComponent _kpiLatencyP95;

        private GameObject _histogramContainer;
        private readonly Dictionary<string, Image> _bars = new Dictionary<string, Image>();

        // Datos en ventana deslizante
        private readonly List<(float t, string cls, string cam)> _detections = new List<(float, string, string)>();
        private readonly Dictionary<string, int> _classCounts = new Dictionary<string, int>();
        private readonly HashSet<string> _activeCameras = new HashSet<string>();
        private readonly TimeSpan _window = TimeSpan.FromSeconds(60);
        private float _lastUpdateUI;

        // Alertas
        private int _alertsToday = 0;

        // Latencia
        private float _latencyP95 = 0f;

        public void Initialize(ThemeManager themeManager)
        {
            _themeManager = themeManager;
            CreateLayout();
            Debug.Log("📊 AnaliticaScreen inicializada");
        }

        private void CreateLayout()
        {
            // GRID KPI (fila de 5 cards)
            _kpiGrid = new GameObject("KPIGrid");
            _kpiGrid.transform.SetParent(transform, false);
            var krect = _kpiGrid.AddComponent<RectTransform>();
            krect.anchorMin = new Vector2(0, 1);
            krect.anchorMax = new Vector2(1, 1);
            krect.pivot = new Vector2(0.5f, 1);
            krect.sizeDelta = new Vector2(0, 130);
            var grid = _kpiGrid.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(370, 120);
            grid.spacing = new Vector2(_themeManager != null ? _themeManager.Spacing : 10f, _themeManager != null ? _themeManager.Spacing : 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;

            _kpiDetectionsPerMin = CreateCard(_kpiGrid.transform, "Detecciones/min");
            _kpiTopClass = CreateCard(_kpiGrid.transform, "Top Clase");
            _kpiAlertsToday = CreateCard(_kpiGrid.transform, "Alertas (hoy)");
            _kpiCamerasOnline = CreateCard(_kpiGrid.transform, "Cámaras Online");
            _kpiLatencyP95 = CreateCard(_kpiGrid.transform, "Latencia P95");

            // Histograma por clase (barra simple)
            _histogramContainer = new GameObject("Histogram");
            _histogramContainer.transform.SetParent(transform, false);
            var hrect = _histogramContainer.AddComponent<RectTransform>();
            hrect.anchorMin = new Vector2(0, 0);
            hrect.anchorMax = new Vector2(1, 1);
            hrect.offsetMin = new Vector2(10, 10);
            hrect.offsetMax = new Vector2(-10, -160);
            _themeManager?.ApplyGlassEffect(_histogramContainer);

            var titleGO = new GameObject("Title");
            titleGO.transform.SetParent(_histogramContainer.transform, false);
            var title = titleGO.AddComponent<UnityEngine.UI.Text>();
            title.text = "Detecciones por clase (últ. 60s)";
            title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title.fontSize = 18; title.fontStyle = FontStyle.Bold;
            title.color = _themeManager != null ? _themeManager.GetTextColor("onSurface") : Color.white;
            title.alignment = TextAnchor.UpperLeft;
            var trect = title.rectTransform; trect.anchorMin = new Vector2(0, 1); trect.anchorMax = new Vector2(1, 1);
            trect.pivot = new Vector2(0, 1); trect.anchoredPosition = new Vector2(10, -10); trect.sizeDelta = new Vector2(-20, 30);

            // Barra base container
            var barsGO = new GameObject("Bars");
            barsGO.transform.SetParent(_histogramContainer.transform, false);
            var barsRect = barsGO.AddComponent<RectTransform>();
            barsRect.anchorMin = new Vector2(0, 0);
            barsRect.anchorMax = new Vector2(1, 1);
            barsRect.offsetMin = new Vector2(10, 10);
            barsRect.offsetMax = new Vector2(-10, -50);
        }

        private CardComponent CreateCard(Transform parent, string title)
        {
            var go = new GameObject(title.Replace(" ", "_"));
            go.transform.SetParent(parent, false);
            var card = go.AddComponent<CardComponent>();
            card.SetTitle(title);
            card.SetValue("--");
            card.ApplyGlassEffect(_themeManager);
            return card;
        }

        private void Update()
        {
            // Refrescar UI cada 0.2s
            if (Time.time - _lastUpdateUI > 0.2f)
            {
                _lastUpdateUI = Time.time;
                UpdateKPIs();
                UpdateHistogram();
            }
        }

        private void UpdateKPIs()
        {
            // Limpiar ventana antigua
            float now = Time.time;
            for (int i = _detections.Count - 1; i >= 0; i--)
            {
                if (now - _detections[i].t > (float)_window.TotalSeconds)
                {
                    _detections.RemoveAt(i);
                }
            }

            // Detecciones/min
            _kpiDetectionsPerMin?.SetValue(_detections.Count.ToString());

            // Top clase
            _classCounts.Clear();
            foreach (var d in _detections)
            {
                if (!_classCounts.ContainsKey(d.cls)) _classCounts[d.cls] = 0;
                _classCounts[d.cls]++;
            }
            string topClass = "--"; int topCount = 0;
            foreach (var kv in _classCounts)
            {
                if (kv.Value > topCount) { topCount = kv.Value; topClass = kv.Key; }
            }
            _kpiTopClass?.SetValue(topClass);

            // Cámaras online (por actividad en ventana)
            _activeCameras.Clear();
            foreach (var d in _detections) _activeCameras.Add(d.cam);
            _kpiCamerasOnline?.SetValue(_activeCameras.Count.ToString());

            // Alertas hoy
            _kpiAlertsToday?.SetValue(_alertsToday.ToString());

            // Latencia P95 (si se actualizó)
            if (_latencyP95 > 0) _kpiLatencyP95?.SetValue($"{_latencyP95:F1}ms");
        }

        private void UpdateHistogram()
        {
            // Crear barras simples por clase (máx 8 para no saturar)
            var parent = _histogramContainer.transform.Find("Bars") as RectTransform;
            if (parent == null) return;

            // preparar top-N clases
            var list = new List<KeyValuePair<string, int>>(_classCounts);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            int n = Mathf.Min(8, list.Count);
            float total = 0;
            for (int i = 0; i < n; i++) total += list[i].Value;
            total = Mathf.Max(total, 1);

            // limpiar hijos existentes
            foreach (Transform child in parent) Destroy(child.gameObject);
            _bars.Clear();

            float spacing = 10f;
            float barWidth = (parent.rect.width - spacing * (n + 1)) / Mathf.Max(1, n);
            float maxHeight = parent.rect.height - 20f;

            for (int i = 0; i < n; i++)
            {
                var kv = list[i];
                float frac = kv.Value / total;
                float h = Mathf.Lerp(10f, maxHeight, frac);

                var barGO = new GameObject($"Bar_{kv.Key}");
                barGO.transform.SetParent(parent, false);
                var img = barGO.AddComponent<Image>();
                img.color = ClassToColor(kv.Key);
                var rect = img.rectTransform;
                rect.pivot = new Vector2(0.5f, 0);
                rect.anchorMin = new Vector2(0, 0);
                rect.anchorMax = new Vector2(0, 0);
                rect.sizeDelta = new Vector2(barWidth, h);
                rect.anchoredPosition = new Vector2(spacing + i * (barWidth + spacing), 0);

                // label
                var labelGO = new GameObject("Label");
                labelGO.transform.SetParent(barGO.transform, false);
                var txt = labelGO.AddComponent<UnityEngine.UI.Text>();
                txt.text = $"{kv.Key}\n{kv.Value}";
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                txt.fontSize = 12; txt.alignment = TextAnchor.UpperCenter;
                txt.color = Color.white;
                var lrect = txt.rectTransform;
                lrect.pivot = new Vector2(0.5f, 0);
                lrect.anchorMin = new Vector2(0.5f, 1);
                lrect.anchorMax = new Vector2(0.5f, 1);
                lrect.anchoredPosition = new Vector2(0, h + 2);

                _bars[kv.Key] = img;
            }
        }

        private Color ClassToColor(string cls)
        {
            switch (cls.ToLower())
            {
                case "person": return new Color(0.2f, 0.8f, 0.3f);
                case "vehicle": return new Color(0.3f, 0.5f, 1.0f);
                case "car": return new Color(0.3f, 0.5f, 1.0f);
                case "dog": return new Color(1.0f, 0.5f, 0.2f);
                default: return new Color(0.6f, 0.6f, 0.7f);
            }
        }

        // Consumers
        public void OnDetectionReceived(DetectionModel detection)
        {
            if (detection == null) return;
            float now = Time.time;
            _detections.Add((now, detection.Class ?? "unknown", detection.CameraId ?? ""));
        }

        public void OnAlertReceived(global::Sentinel.V1.Alert alert)
        {
            if (alert?.CreatedAt != null)
            {
                var dt = System.DateTimeOffset.FromUnixTimeSeconds(alert.CreatedAt.Seconds).ToLocalTime().Date;
                if (dt == System.DateTimeOffset.Now.Date)
                {
                    _alertsToday++;
                }
            }
            else
            {
                _alertsToday++;
            }
        }

        public void OnHealthReceived(global::Sentinel.V1.Health health)
        {
            if (health?.Metrics != null && health.Metrics.ContainsKey("latency_ms"))
            {
                _latencyP95 = health.Metrics["latency_ms"];
            }
        }
    }
}

