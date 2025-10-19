# Prometheus Monitoring for Sentinel

## 📊 Overview

El sistema de monitoreo de Sentinel utiliza **Prometheus** para recolección de métricas y **Grafana** para visualización. Este stack proporciona observability completa del sistema en producción.

## 🎯 Métricas Disponibles

### Frame Processing
- `sentinel_frames_processed_total` - Total frames procesados (Counter)
- `sentinel_fps` - Frames por segundo actual (Gauge)

### Detections
- `sentinel_detections_total{class_name}` - Detecciones por clase (Counter)
- `sentinel_person_detections_total` - Detecciones de personas (Counter)
- `sentinel_active_tracks` - Tracks activos actuales (Gauge)

### Threats
- `sentinel_threats_total{threat_level, threat_type}` - Alertas de amenazas (Counter)
- `sentinel_threats_rejected_total{reason}` - Amenazas rechazadas (Counter)

### Performance (Histogramas con percentiles p50/p95/p99)
- `sentinel_yolo_latency_seconds` - Latencia de inferencia YOLO
- `sentinel_clip_latency_seconds` - Latencia de inferencia CLIP
- `sentinel_decision_latency_seconds` - Latencia de decisión de amenazas
- `sentinel_total_latency_seconds` - Latencia total del pipeline

### Hardware
- `sentinel_gpu_utilization_percent{device_id}` - Utilización GPU (%)
- `sentinel_gpu_temperature_celsius{device_id}` - Temperatura GPU (°C)
- `sentinel_gpu_memory_used_mb{device_id}` - Memoria GPU usada (MB)

### Tracking & Recognition
- `sentinel_reid_matches_total` - Matches de Re-Identificación (Counter)
- `sentinel_face_matches_total{identity}` - Matches de reconocimiento facial (Counter)

### Errors
- `sentinel_errors_total{error_type}` - Errores por tipo (Counter)

## 🚀 Quick Start

### 1. Instalar Dependencia

```bash
pip install prometheus-client
```

### 2. Iniciar Stack de Monitoreo

```bash
# Iniciar Prometheus + Grafana
docker-compose -f docker-compose.monitoring.yml up -d

# Verificar estado
docker-compose -f docker-compose.monitoring.yml ps
```

### 3. Iniciar Sentinel Node

El servidor de métricas se inicia automáticamente en el puerto 8000:

```bash
# ROS2
ros2 run sentinel_edge_autonomous sentinel_node --ros-args -p sentinel_id:=cam_test_001

# Python directo
python3 ros2_workspace/src/sentinel_edge_autonomous/sentinel_edge_autonomous/sentinel_node.py
```

Verifica que las métricas estén expuestas:

```bash
curl http://localhost:8000/metrics
```

### 4. Acceder a Dashboards

- **Grafana**: http://localhost:3000
  - Usuario: `admin`
  - Contraseña: `admin`
  - Dashboard: "Sentinel Edge Surveillance"

- **Prometheus**: http://localhost:9090
  - Query examples: `sentinel_fps`, `rate(sentinel_frames_processed_total[1m])`

## 📈 Dashboard Panels

### Performance Overview
- **FPS**: Frame rate en tiempo real con threshold < 15 FPS
- **Frames Processed**: Rate de frames procesados por segundo
- **Total Latency**: p50/p95/p99 latency del pipeline completo (threshold > 200ms)

### Detection & Tracking
- **Detection Counts**: Detecciones por clase en tiempo real
- **Person Detections**: Contador específico de personas
- **Active Tracks**: Número de tracks activos (threshold > 20)

### Threat Detection
- **Threat Alerts by Level**: Alertas por nivel de amenaza (CRITICAL, HIGH, MEDIUM, LOW)
- **Rejected Threats**: Amenazas rechazadas por razón (low_score, duplicate, normal_activity)
- **Alert**: Alerta automática si rate > 0.1 alerts/sec

### Inference Performance
- **YOLO Latency**: p50/p95/p99 de latencia YOLO
- **CLIP Latency**: p50/p95/p99 de latencia CLIP
- **Decision Latency**: p50/p95/p99 de latencia de decisión

### Hardware Monitoring
- **GPU Utilization**: % de uso GPU (threshold > 90%)
- **GPU Temperature**: Temperatura GPU (threshold > 80°C)
- **GPU Memory**: Memoria GPU usada

### Errors
- **Errors by Type**: Rate de errores por tipo
- **Alert**: Alerta automática si error rate > 0.1 errors/sec

### Recognition
- **ReID Matches**: Matches de re-identificación de personas
- **Face Matches**: Matches de reconocimiento facial por identidad

## 🔔 Alertas Configuradas

### Performance Alerts
- **LowFPS**: FPS < 10 por 1 minuto (Warning)
- **CriticalLowFPS**: FPS < 5 por 30 segundos (Critical)
- **HighLatency**: p95 latency > 200ms por 2 minutos (Warning)
- **CriticalHighLatency**: p95 latency > 500ms por 1 minuto (Critical)

### GPU Alerts
- **HighGPUUtilization**: GPU > 90% por 5 minutos (Warning)
- **HighGPUTemperature**: GPU > 75°C por 2 minutos (Warning)
- **CriticalGPUTemperature**: GPU > 85°C por 1 minuto (Critical)
- **HighGPUMemory**: GPU memory > 7000MB por 5 minutos (Warning)

### Threat Alerts
- **HighThreatRate**: > 0.1 threats/sec por 2 minutos (Warning)
- **CriticalThreatDetected**: Amenaza CRITICAL detectada (Critical, inmediato)

### Error Alerts
- **HighErrorRate**: > 0.1 errors/sec por 2 minutos (Warning)
- **GPUOutOfMemory**: OOM errors detectados (Critical)

### System Alerts
- **SentinelNodeDown**: Node no responde por 1 minuto (Critical)
- **NoFramesProcessed**: Sin frames procesados por 5 minutos (Critical)
- **TooManyActiveTracks**: > 50 tracks activos por 5 minutos (Warning)

## 📊 Queries Útiles de Prometheus

### Performance
```promql
# FPS promedio por cámara
avg(sentinel_fps) by (camera_id)

# p95 latency total
histogram_quantile(0.95, rate(sentinel_total_latency_seconds_bucket[5m]))

# Frames procesados por segundo
rate(sentinel_frames_processed_total[1m])
```

### Detections
```promql
# Detecciones por clase
sum(rate(sentinel_detections_total[5m])) by (class_name)

# Personas detectadas por minuto
rate(sentinel_person_detections_total[1m]) * 60
```

### Threats
```promql
# Amenazas por nivel
sum(rate(sentinel_threats_total[5m])) by (threat_level)

# Rate de amenazas críticas
rate(sentinel_threats_total{threat_level="CRITICAL"}[5m])

# Razones de rechazo más comunes
topk(5, sum(rate(sentinel_threats_rejected_total[5m])) by (reason))
```

### GPU
```promql
# GPU utilization promedio
avg(sentinel_gpu_utilization_percent)

# GPU temperature máxima
max(sentinel_gpu_temperature_celsius)

# GPU memory total usada
sum(sentinel_gpu_memory_used_mb)
```

### Errors
```promql
# Errores por tipo
sum(rate(sentinel_errors_total[5m])) by (error_type)

# Rate de errores GPU OOM
rate(sentinel_errors_total{error_type=~".*_gpu_oom"}[5m])
```

## 🔧 Configuración

### Múltiples Sentinel Nodes

Edita `config/prometheus/prometheus.yml`:

```yaml
scrape_configs:
  - job_name: 'sentinel_edge_nodes'
    static_configs:
      - targets: ['192.168.1.100:8000']
        labels:
          sentinel_id: 'cam_entrance_001'

      - targets: ['192.168.1.101:8000']
        labels:
          sentinel_id: 'cam_parking_001'

      - targets: ['192.168.1.102:8000']
        labels:
          sentinel_id: 'cam_warehouse_001'
```

Recarga Prometheus:

```bash
curl -X POST http://localhost:9090/-/reload
```

### Cambiar Puerto de Métricas

En `sentinel_node.py`:

```python
# Default: port 8000
start_http_server(8000)

# Custom port:
start_http_server(8001)  # Change to 8001
```

Actualiza `prometheus.yml` con el nuevo puerto.

### Retención de Datos

Edita `docker-compose.monitoring.yml`:

```yaml
command:
  - '--storage.tsdb.retention.time=30d'  # Cambiar a 60d para 2 meses
  - '--storage.tsdb.retention.size=10GB'  # Cambiar a 20GB
```

## 📝 Troubleshooting

### No Metrics Visible

1. Verifica que el servidor esté corriendo:
   ```bash
   curl http://localhost:8000/metrics | grep sentinel_fps
   ```

2. Verifica que Prometheus esté scrapeando:
   ```bash
   curl http://localhost:9090/api/v1/targets
   ```

3. Revisa logs de Prometheus:
   ```bash
   docker logs sentinel_prometheus
   ```

### Grafana Dashboard Vacío

1. Verifica datasource:
   - Grafana → Configuration → Data Sources → Prometheus
   - Test connection debe ser exitoso

2. Verifica query:
   - Dashboard → Panel → Edit
   - Query debe ser válida en Prometheus UI primero

3. Verifica time range:
   - Dashboard → Time Range (top right)
   - Asegúrate de que hay datos en ese rango

### Alertas No Funcionan

1. Verifica que `alert_rules.yml` esté cargado:
   ```bash
   curl http://localhost:9090/api/v1/rules
   ```

2. Revisa estado de alertas:
   - Prometheus UI → Alerts
   - Verifica condiciones y thresholds

## 📚 Resources

- **Prometheus Docs**: https://prometheus.io/docs/
- **Grafana Docs**: https://grafana.com/docs/
- **PromQL Guide**: https://prometheus.io/docs/prometheus/latest/querying/basics/
- **Histogram Percentiles**: https://prometheus.io/docs/practices/histograms/

## 🎯 Best Practices

1. **Scrape Interval**: 5s es bueno para surveillance. Para producción con muchas cámaras, considerar 10s-15s.

2. **Retention**: 30 días es suficiente para análisis. Incrementar si necesitas historical analysis.

3. **Histograms**: Usa percentiles (p50/p95/p99) en vez de promedios para latency metrics.

4. **Labels**: No uses high-cardinality labels (e.g., timestamps, IDs únicos) - usa solo camera_id, threat_level, etc.

5. **Alerting**: Configura alertas críticas con menor duración (`for: 30s`) y warnings con mayor duración (`for: 5m`).

## 📊 Production Checklist

- [ ] Prometheus + Grafana corriendo en docker-compose
- [ ] Todos los Sentinel nodes exponiendo métricas en puerto 8000
- [ ] Grafana dashboard cargado y visualizando métricas
- [ ] Alertas configuradas y testeadas
- [ ] Retention policy configurado (30d recommended)
- [ ] Backups de Prometheus data configurados
- [ ] Grafana admin password cambiado del default
- [ ] Alertmanager configurado (opcional, para notificaciones)

---

**Autor**: Claude Code
**Fecha**: 2025-10-16
**Versión**: 1.0
