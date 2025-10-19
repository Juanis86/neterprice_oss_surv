# Sentinel System - Demo Guide

## 🎥 Complete System Demonstration

Este documento describe cómo ejecutar la demostración completa del sistema Sentinel con monitoreo en tiempo real.

## 🚀 Quick Start

### Opción 1: Demo Automático (Recomendado)

Ejecuta el script de demo que lanza todos los componentes automáticamente:

```bash
cd /media/s4bin86/3a7e5939-5195-4f34-bc2f-cbb00b6c15393/home/s4bin86/dev/sentinel
./scripts/demo_full_system.sh
```

**Parámetros opcionales:**
```bash
./scripts/demo_full_system.sh [SENTINEL_ID] [VIDEO_PATH] [RTSP_PORT]

# Ejemplo con video diferente:
./scripts/demo_full_system.sh cam_parking_001 /home/s4bin86/dev/datasetcv/Wildtrack/cam2.mp4 8554
```

**Componentes que se inician:**
1. 🐋 Prometheus + Grafana (monitoring stack)
2. 📹 RTSP video server (streaming del dataset)
3. 🛡️ Sentinel Edge Node (detección + tracking)
4. 🎯 Central Command Node (coordinación)
5. 🎥 Real-time Viewer (visualización con overlays)

### Opción 2: Lanzamiento Manual por Componentes

#### 1. Iniciar Monitoring Stack

```bash
docker-compose -f docker-compose.monitoring.yml up -d

# Verificar estado
docker ps | grep sentinel
```

**URLs:**
- Prometheus: http://localhost:9090
- Grafana: http://localhost:3000 (admin/admin)

#### 2. Iniciar RTSP Server

```bash
# Transmitir video del dataset por RTSP
VIDEO_PATH="/home/s4bin86/dev/datasetcv/Wildtrack/cam1.mp4"
RTSP_URL="rtsp://localhost:8554/live.stream"

ffmpeg -re -stream_loop -1 -i "$VIDEO_PATH" \
    -c:v libx264 -preset ultrafast -tune zerolatency \
    -b:v 2M -maxrate 2M -bufsize 4M \
    -pix_fmt yuv420p -g 50 -keyint_min 50 \
    -f rtsp "$RTSP_URL" &
```

#### 3. Iniciar Sentinel Edge Node

```bash
# Source ROS2 environment
source /opt/ros/jazzy/setup.bash
source ros2_workspace/install/setup.bash

# Launch node
ros2 run sentinel_edge_autonomous sentinel_node \
    --ros-args \
    -p sentinel_id:=cam_test_001 \
    -p video_source:=rtsp://localhost:8554/live.stream \
    -p mode:=edge
```

**Verificar métricas:**
```bash
curl http://localhost:8000/metrics | grep sentinel_fps
```

#### 4. Iniciar Central Command (Opcional)

```bash
ros2 run sentinel_central central_command_node
```

**Verificar métricas:**
```bash
curl http://localhost:8001/metrics | grep central_command
```

#### 5. Iniciar Real-time Viewer

```bash
# Opción A: Script de lanzamiento
./scripts/launch_realtime_viewer.sh cam_test_001

# Opción B: Comando directo
ros2 run sentinel_edge_autonomous realtime_viewer \
    --ros-args \
    -p sentinel_id:=cam_test_001 \
    -p show_all_detections:=true \
    -p show_metrics:=true
```

## 📊 Visualización y Monitoreo

### Real-time Viewer

El viewer muestra:

1. **Video Stream** con overlays de:
   - ✅ Bounding boxes (detecciones)
   - 🆔 Track IDs
   - 🎯 Confidence scores
   - ⚠️ Threat alerts (con indicador pulsante)

2. **Metrics Overlay** (top-left):
   - Sentinel ID
   - FPS actual
   - Número de detecciones
   - Amenazas activas

3. **Threat Panel** (top-right):
   - Lista de amenazas activas
   - Nivel de riesgo por color
   - Track IDs asociados
   - Fade-out automático (10s)

**Controles de teclado:**
- `q` - Salir del viewer
- `d` - Toggle mostrar/ocultar detecciones
- `m` - Toggle mostrar/ocultar métricas

### Grafana Dashboard

Accede al dashboard pre-configurado:

```
http://localhost:3000/d/sentinel/sentinel-edge-surveillance
```

**Login:** admin / admin

**Panels disponibles:**
1. **Performance**
   - FPS en tiempo real
   - Frames procesados por segundo
   - Latency (p50/p95/p99)

2. **Detection & Tracking**
   - Detecciones por clase
   - Personas detectadas
   - Tracks activos

3. **Threat Detection**
   - Alertas por nivel (CRITICAL, HIGH, MEDIUM, LOW)
   - Amenazas rechazadas
   - Rate de amenazas

4. **Inference Performance**
   - YOLO latency
   - CLIP latency
   - Decision latency

5. **Hardware**
   - GPU utilization
   - GPU temperature
   - GPU memory

6. **Errors**
   - Errores por tipo
   - Error rate

7. **Recognition**
   - ReID matches
   - Face recognition matches

### Prometheus Queries

Accede a Prometheus directamente:

```
http://localhost:9090
```

**Queries útiles:**

```promql
# FPS promedio
avg(sentinel_fps) by (camera_id)

# Latencia p95
histogram_quantile(0.95, rate(sentinel_total_latency_seconds_bucket[5m]))

# Amenazas por nivel
sum(rate(sentinel_threats_total[5m])) by (threat_level)

# GPU temperature
max(sentinel_gpu_temperature_celsius)

# Error rate
sum(rate(sentinel_errors_total[5m])) by (error_type)
```

## 🎬 Videos Disponibles

### Wildtrack Dataset

Videos multi-cámara de vigilancia en un paseo público:

```bash
ls -lh /home/s4bin86/dev/datasetcv/Wildtrack/*.mp4
```

- `cam1.mp4` - Cámara 1 (frontal)
- `cam2.mp4` - Cámara 2 (lateral izquierda)
- `cam3.mp4` - Cámara 3 (lateral derecha)
- `cam4.mp4` - Cámara 4 (trasera)
- `cam5.mp4` - Cámara 5 (cenital)
- `cam6.mp4` - Cámara 6 (diagonal)
- `cam7.mp4` - Cámara 7 (perspectiva elevada)

**Características:**
- Multi-person tracking ideal
- Escenas concurridas
- Diferentes ángulos de cámara
- Iluminación natural

## 🔍 Testing & Validation

### Test de Métricas (Sin Video Real)

Si solo quieres probar el stack de monitoreo sin video:

```bash
./scripts/test_prometheus_monitoring.sh
```

Este script:
- ✅ Inicia Prometheus + Grafana
- ✅ Simula métricas de Sentinel (30s de procesamiento)
- ✅ Valida endpoints de métricas
- ✅ Verifica Prometheus scraping
- ✅ Muestra resumen de métricas

### Verificación Manual

**1. Verificar ROS2 topics:**
```bash
ros2 topic list | grep sentinel
ros2 topic hz /sentinel/cam_test_001/detections
ros2 topic echo /sentinel/cam_test_001/threats --once
```

**2. Verificar métricas:**
```bash
# Edge node
curl http://localhost:8000/metrics | grep sentinel_

# Central command
curl http://localhost:8001/metrics | grep central_command_
```

**3. Verificar Prometheus targets:**
```bash
curl http://localhost:9090/api/v1/targets | python3 -m json.tool
```

## 🛑 Detener el Sistema

### Demo Automático

Si usaste `demo_full_system.sh`, simplemente presiona `Ctrl+C` o cierra el viewer (tecla `q`). El script limpiará automáticamente todos los procesos.

### Lanzamiento Manual

```bash
# Detener ROS2 nodes
pkill -f sentinel_node
pkill -f central_command_node
pkill -f realtime_viewer

# Detener RTSP server
pkill -f "ffmpeg.*rtsp"

# Detener monitoring stack
docker-compose -f docker-compose.monitoring.yml down
```

## 🐛 Troubleshooting

### Problema: "Video not found"

**Solución:**
```bash
# Verificar videos disponibles
ls -lh /home/s4bin86/dev/datasetcv/Wildtrack/*.mp4

# Usar ruta absoluta completa
./scripts/demo_full_system.sh cam_test_001 /home/s4bin86/dev/datasetcv/Wildtrack/cam1.mp4
```

### Problema: "Failed to connect to RTSP"

**Solución:**
```bash
# Verificar que RTSP server esté corriendo
ps aux | grep ffmpeg

# Ver logs
tail -f /tmp/rtsp_server.log

# Probar conexión
ffprobe rtsp://localhost:8554/live.stream
```

### Problema: "No metrics in Prometheus"

**Solución:**
```bash
# 1. Verificar que el node esté exponiendo métricas
curl http://localhost:8000/metrics

# 2. Verificar Prometheus targets
curl http://localhost:9090/api/v1/targets

# 3. Verificar config de Prometheus
cat config/prometheus/prometheus.yml

# 4. Restart Prometheus
docker-compose -f docker-compose.monitoring.yml restart prometheus
```

### Problema: "Viewer no muestra video"

**Solución:**
```bash
# 1. Verificar que el topic esté publicando
ros2 topic hz /sentinel/cam_test_001/video/compressed

# 2. Verificar que sentinel_node esté corriendo
ps aux | grep sentinel_node

# 3. Ver logs del node
tail -f /tmp/sentinel_node.log

# 4. Probar con detecciones desactivadas
ros2 run sentinel_edge_autonomous realtime_viewer \
    --ros-args \
    -p sentinel_id:=cam_test_001 \
    -p show_all_detections:=false
```

### Problema: "GPU out of memory"

**Solución:**
```bash
# 1. Verificar uso de GPU
nvidia-smi

# 2. Liberar memoria GPU
pkill -f python3
pkill -f sentinel_node

# 3. Usar modelo más ligero (editar config/sentinel_config.yaml)
yolo_model: 'yolov8n.pt'  # Cambiar a nano model

# 4. Reducir batch size para CLIP
clip_batch_size: 4  # En vez de 8
```

## 📝 Logs

Todos los logs se guardan en `/tmp/`:

```bash
# Sentinel Edge Node
tail -f /tmp/sentinel_node.log

# Central Command
tail -f /tmp/central_command.log

# RTSP Server
tail -f /tmp/rtsp_server.log
```

## 🎯 Próximos Pasos

Después de completar la demo:

1. ✅ Explorar dashboard de Grafana
2. ✅ Experimentar con diferentes videos
3. ✅ Ajustar umbrales de detección
4. ✅ Configurar alertas personalizadas
5. ✅ Agregar más Sentinel nodes (multi-cámara)
6. ✅ Configurar Alertmanager para notificaciones

---

**Documentación adicional:**
- [PROMETHEUS_MONITORING.md](./PROMETHEUS_MONITORING.md) - Guía de monitoreo
- [ARCHITECTURE.md](./ARCHITECTURE.md) - Arquitectura del sistema
- [PRODUCTION_DEPLOYMENT_PLAN.md](./PRODUCTION_DEPLOYMENT_PLAN.md) - Plan de deployment

**Autor**: Claude Code
**Fecha**: 2025-10-16
**Versión**: 1.0
