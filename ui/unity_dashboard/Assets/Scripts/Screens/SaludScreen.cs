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
    /// Pantalla de Salud del Sistema - Monitoreo de servicios.
    ///
    /// Muestra:
    /// - Estado de servicios (Healthy/Degraded/Unhealthy/Down)
    /// - Métricas P50/P95/P99 latencias
    /// - Throughput (msgs/min)
    /// - Error rates
    /// - CPU/Memory usage
    /// - Uptime
    ///
    /// Layout: Grid de cards, una por servicio
    /// </summary>
    public class SaludScreen : MonoBehaviour, Sentinel.UI.Core.IHealthConsumer
    {
        [Header("Services")]
        private ThemeManager _themeManager;

        [Header("UI")]
        private GameObject _servicesGrid;
        private List<CardComponent> _serviceCards;
        private Dictionary<string, CardComponent> _cardsByNodeId;

        // Services to monitor
        private readonly string[] SERVICES = new string[]
        {
            "detection_engine",
            "alert_engine",
            "tracking_service",
            "storage_sink",
            "context_engine",
            "nats_server",
            "clickhouse",
            "qdrant"
        };

        private Dictionary<string, HealthModel> _healthData;

        public void Initialize(ThemeManager themeManager)
        {
            _themeManager = themeManager;

            _serviceCards = new List<CardComponent>();
            _healthData = new Dictionary<string, HealthModel>();
            _cardsByNodeId = new Dictionary<string, CardComponent>();

            CreateLayout();
            StartMonitoring();

            Debug.Log("✅ SaludScreen inicializada");
        }

        private void CreateLayout()
        {
            _servicesGrid = new GameObject("ServicesGrid");
            _servicesGrid.transform.SetParent(transform, false);

            var rect = _servicesGrid.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            var grid = _servicesGrid.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(450, 200);
            grid.spacing = new Vector2(10, 10);
            grid.padding = new RectOffset(10, 10, 10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            // Inicialmente sin tarjetas fijas: se crearán al recibir health
        }

        private void CreateServiceCard(string serviceName)
        {
            var cardGO = new GameObject($"Service_{serviceName}");
            cardGO.transform.SetParent(_servicesGrid.transform, false);

            var card = cardGO.AddComponent<CardComponent>();
            card.SetTitle(serviceName);
            card.SetValue("--");
            card.ApplyGlassEffect(_themeManager);

            _serviceCards.Add(card);
        }

        private void StartMonitoring()
        {
            InvokeRepeating(nameof(UpdateHealthUI), 0f, 5f); // Cada 5 segundos
        }

        private void UpdateHealthUI()
        {
            try
            {
                // Actualizar tarjetas a partir de _healthData
                foreach (var kvp in _healthData)
                {
                    var nodeId = kvp.Key;
                    var h = kvp.Value;
                    CardComponent card;
                    if (!_cardsByNodeId.TryGetValue(nodeId, out card) || card == null)
                    {
                        CreateServiceCard(nodeId);
                        card = _serviceCards[_serviceCards.Count - 1];
                        _cardsByNodeId[nodeId] = card;
                    }

                    float latency = h.LatencyMs;
                    card.SetTitle(nodeId);
                    card.SetValue(latency > 0 ? $"{latency:F1} ms" : "--");

                    // Estimar tendencia con último valor previo si existiera
                    float baseline = 100f;
                    float delta = latency - baseline;
                    card.SetTrend((delta / Mathf.Max(1f, baseline)) * 100f, TrendDirection.Down);

                    // Severidad basada en HealthStatus
                    switch (h.Status)
                    {
                        case HealthStatus.Healthy: card.SetSeverity(CardSeverity.Success); break;
                        case HealthStatus.Degraded: card.SetSeverity(CardSeverity.Warning); break;
                        case HealthStatus.Unhealthy: card.SetSeverity(CardSeverity.Error); break;
                        case HealthStatus.Down: card.SetSeverity(CardSeverity.Error); break;
                        default: card.SetSeverity(CardSeverity.Neutral); break;
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"⚠️ Error actualizando health: {ex.Message}");
            }
        }

        public void OnHealthReceived(global::Sentinel.V1.Health health)
        {
            var healthModel = HealthModel.FromProtobuf(health);
            if (healthModel == null) return;
            _healthData[healthModel.NodeId] = healthModel;
        }
    }
}
