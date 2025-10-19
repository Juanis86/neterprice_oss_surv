# ✅ SOLUCIÓN: Unity Muestra Pantalla Negra

## Problema
Unity se ve completamente negro excepto la barra superior.

## Causa
El GameObject `UIBootstrap` en la escena tiene `offlineMode = false` pero el WebSocket gateway no estaba corriendo inicialmente. Ahora el gateway SÍ está corriendo pero Unity necesita cambiar configuración.

## ✅ SOLUCIÓN INMEDIATA (Hacer en Unity Editor):

### Opción 1: Modo Offline (Datos Mock) - MÁS RÁPIDO
1. En Unity, **DETÉN el juego** (botón Stop)
2. En la **Hierarchy**, selecciona el GameObject `UIBootstrap`
3. En el **Inspector**, busca "Backend Configuration"
4. **MARCA la casilla `Offline Mode`** (TRUE/activado)
5. **Dale Play nuevamente**
6. ✅ El UI debería mostrarse con datos mock inmediatamente

### Opción 2: Modo Online (Datos Reales del Backend) - REQUIERE BACKEND
1. En terminal, levanta los servicios base:
   ```bash
   ./start_sentinel_dev.sh          # NATS + UI Gateway (Go) en Docker
   ./start_rtsp_cameras.sh          # MediaMTX + streams de prueba
   ```
2. (Opcional pero recomendado) Lanza detecciones en tiempo real:
   ```bash
   cd edge/hailo_edge_infer
   cargo run --release -- \
     --site-id site0 \
     --cam-id cam01 \
     --rtsp-url rtsp://localhost:8554/test_stream \
     --nats-url nats://localhost:4222
   ```
3. En Unity, **DETÉN el juego** (botón Stop)
4. En la **Hierarchy**, selecciona el GameObject `UIBootstrap`
5. En el **Inspector**, busca "Backend Configuration"
6. **DESMARCA la casilla `Offline Mode`** (FALSE/desactivado)
7. Asegurate de que `Use WebRTC Streaming` esté **desactivado** (usa snapshots via HTTP; evita cerrar el editor).
8. Verifica que las URLs sean correctas:
   - NATS WS URL: `ws://localhost:8765/ws` ✅
   - NATS Native URL: `nats://localhost:4222` ✅
   - gRPC Endpoint: `localhost:50051` ❌ (no se usa aún)
9. **Dale Play nuevamente**
10. ✅ El UI debería conectarse al backend y mostrar datos reales (detecciones, alertas, overlays en las cámaras)

---

## Backend Status (TODO CORRIENDO):

```bash
✅ sentinel-nats            (docker) - puerto 4222 / 8222
✅ sentinel-ui-gateway      (docker) - puerto 8765 (Go bridge Protobuf → JSON)
✅ sentinel-mediamtx        (docker) - puerto 8554 / 8889
✅ sentinel-video-feeder    (docker) - alimenta test_stream
✅ sentinel-snapshot-service (docker) - snapshots HTTP
✅ hailo_edge_infer         (host) - publica detecciones YOLO vía NATS
```

---

## Si Aún Se Ve Negro Después de los Pasos Anteriores:

### Reiniciar Unity Completamente:
1. **Cierra Unity Editor completamente**
2. Reabre el proyecto
3. La escena `SentinelDashboard.unity` se cargará
4. El cambio de código `offlineMode = true` se aplicará
5. Dale Play

### Verificar Console de Unity:
1. Abre la ventana **Console** (Window > General > Console)
2. Busca errores en rojo
3. Los mensajes deberían mostrar:
   - "🚀 UIBootstrap: Iniciando dashboard Sentinel..."
   - "✅ ThemeManager: Paleta Modern Glass cargada"
   - Si offline: "📴 Modo Offline activado"
   - Si online: "🔌 Conectando a backend..."

---

## Archivos Relevantes:

- **Escena**: `ui/unity_dashboard/Assets/Scenes/SentinelDashboard.unity`
- **Script Bootstrap**: `ui/unity_dashboard/Assets/Scripts/Core/UIBootstrap.cs`
- **WebSocket Gateway (Go)**: `ui/gateway/main.go` + Docker (`deploy/compose/ui-dev.yml`)

---

## Para Detener/Reiniciar el WebSocket Gateway:

```bash
# Detener stack backend
docker-compose -f deploy/compose/ui-dev.yml down

# Levantar stack backend
./start_sentinel_dev.sh

# Ver logs
docker-compose -f deploy/compose/ui-dev.yml logs -f ui-gateway
```

---

## Comando Rápido para Verificar Todo:

```bash
# Backend containers esenciales
docker ps --format "table {{.Names}}\t{{.Status}}" | grep sentinel

# WebSocket gateway health
curl -sf http://localhost:8765/health | jq

# Test snapshot service
curl http://localhost:9090/health
```

**La solución más rápida es ACTIVAR `Offline Mode` en Unity Inspector!** 🎯
