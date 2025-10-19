# Testing Conexión Backend-Unity - Sistema Sentinel

**Fecha:** 2025-10-19
**Repositorio Nuevo:** `git@github.com:Juanis86/neterprice_oss_surv.git`
**Status:** Backend corriendo, Unity necesita testing

## Estado del Backend (Docker)

### ✅ Servicios Corriendo

```bash
cd deploy/compose
docker-compose -f rtsp-dev.yml -f analytics-dev.yml ps
```

| Servicio | Status | Puerto | Health | Uptime |
|----------|--------|--------|--------|--------|
| **NATS** | ✅ Running | 4222, 8222 | Healthy | 2 hrs |
| **Redis** | ✅ Running | 6381 | Healthy | 2 hrs |
| **MediaMTX (RTSP)** | ✅ Running | 8554 | Healthy | 9 hrs |
| **Video Compositor** | ✅ Running | 8081 | Unhealthy* | 2 hrs |
| **Detection Engine** | ✅ Running | - | Healthy | 2 hrs |
| **UI Gateway** | ✅ Running | 8765 | Healthy | 9 hrs |
| **Snapshot Service** | ✅ Running | 9090 | Healthy | 9 hrs |
| **Video Feeder** | ✅ Running | - | Running | 9 hrs |

*Video Compositor marcado "unhealthy" debido a errores ocasionales de decodificación H.264 (normal), pero sigue funcionando.

## Pantallas Unity Disponibles

### 📱 6 Pantallas Implementadas

1. **SituacionScreen.cs** - Pantalla principal con video wall y KPIs
2. **SaludScreen.cs** - Estado de salud del sistema
3. **AnaliticaScreen.cs** - Analíticas y métricas
4. **MapaScreen.cs** - Vista de mapa con cámaras
5. **IncidentesScreen.cs** - Lista de incidentes/alertas
6. **CamarasScreen.cs** - Gestión de cámaras

## Tests de Conexión

### Test 1: UI Gateway WebSocket

**Endpoint:** `ws://localhost:8765/ws`

**Test Manual:**
```bash
# Usando wscat (npm install -g wscat)
wscat -c ws://localhost:8765/ws

# Esperado: Conexión establecida
Connected (press CTRL+C to quit)
```

**Test desde Unity:**
Unity debe conectarse automáticamente al iniciar. Buscar en logs:
```
🔌 Cliente WebSocket conectado (total: 1)
```

**Comando para verificar logs:**
```bash
docker logs --tail 20 sentinel-ui-gateway | grep "WebSocket"
```

### Test 2: Video Compositor HTTP

**Endpoints:**
- Health: `http://localhost:8081/health`
- Cameras: `http://localhost:8081/cameras`
- Frame: `http://localhost:8081/frame/{camera_id}`

**Test Manual:**
```bash
# 1. Health check
curl http://localhost:8081/health | python3 -m json.tool

# Esperado:
{
    "status": "healthy",
    "nats_connected": true,
    "streams": 4,
    "uptime": ...
}

# 2. Ver cameras
curl http://localhost:8081/cameras | python3 -m json.tool

# Esperado: Array con cam_01, cam_02, cam_03, cam_04

# 3. Descargar frame de test
curl http://localhost:8081/frame/cam_01 --output /tmp/test_frame.jpg

# Verificar imagen
file /tmp/test_frame.jpg  # Debe decir: JPEG image data, 1920x1080
xdg-open /tmp/test_frame.jpg  # Ver imagen
```

**Test desde Unity:**
Unity debe polling automáticamente. Buscar en logs compositor:
```bash
docker logs --tail 50 sentinel-video-compositor | grep Unity

# Esperado:
GET /frame/cam_01 HTTP/1.1" 200 241KB - UnityPlayer/2022.3.10f1
GET /frame/cam_02 HTTP/1.1" 200 192KB - UnityPlayer/2022.3.10f1
...
```

### Test 3: NATS Connectivity

**Endpoint:** `nats://localhost:4222`

**Test Manual:**
```bash
# Usando nats CLI (go install github.com/nats-io/natscli/nats@latest)
nats sub "events.>"

# Esperado: Subscribe exitoso, esperando eventos
```

**Test desde Unity:**
Unity se conecta via UI Gateway WebSocket (test 1).

### Test 4: Detection Engine

**Verific

ar que está procesando:**
```bash
docker logs --tail 30 sentinel-detection-engine

# Esperado:
✅ Detection Engine: Inicializado
✅ YOLOv8 model loaded
✅ Conectado a NATS
Procesando frames...
```

## Testing en Unity

### Opción 1: Unity Editor

1. **Abrir proyecto:**
   ```bash
   cd ui/unity_dashboard
   # Abrir en Unity 2022.3.10f1
   ```

2. **Verificar UIBootstrap config:**
   - Hierarchy → UIBootstrap
   - Inspector:
     - `offlineMode = true` (para desarrollo sin backend)
     - `offlineMode = false` (para conectar a backend)
     - `useWebRTCStreaming = false` (usar compositor)

3. **Presionar Play**

4. **Verificar Console logs:**
   ```
   ✅ UIBootstrap: Inicialización completa!
      - NATS WebSocket: Conectado
      - Pantalla inicial: Situacion
   ✅ ScreenManager inicializado con 6 pantallas
   📸 HttpSnapshotReceiver: Iniciando polling @ 10 FPS
   ✅ HttpSnapshotReceiver: Primer frame recibido (1920x1080)
   ```

5. **Verificar navegación:**
   - Toolbar superior debe mostrar 6 botones
   - Click en cada uno para navegar entre pantallas
   - Situacion screen debe mostrar 4 video tiles

### Opción 2: Test Script Diagnóstico

**Usa TestVideoDisplay.cs:**

1. Hierarchy → Click derecho → UI → Raw Image
2. Nombrar "VideoTest"
3. Inspector → Add Component → Test Video Display
4. Config:
   - `compositorUrl`: `http://localhost:8081/frame/cam_01`
   - `fps`: 10
5. Press Play
6. Verificar Console:
   ```
   🎬 TestVideoDisplay: Iniciando prueba de video...
   ✅ TestVideoDisplay: Primer frame recibido! Tamaño: 1920x1080
   ```

Si ves el log pero NO ves video → problema de rendering (Material, Canvas, etc.)

## Problemas Comunes y Soluciones

### Problema: Videos no se ven en Unity

**Síntoma:** Unity polling frames (confirmado en logs compositor) pero pantalla negra

**Diagnóstico:**
1. Ver DEBUG_VIDEOS_NO_REPRODUCEN.md
2. Usar TestVideoDisplay.cs para aislar el problema
3. Verificar RawImage tiene Material asignado
4. Verificar Canvas en modo Screen Space - Overlay

**Solución rápida:**
```csharp
// En Inspector de RawImage:
Material: Default UI Material
Color: White (255, 255, 255, 255)
```

### Problema: Unity no conecta a WebSocket

**Síntoma:** No aparece log "WebSocket conectado" en UI Gateway

**Diagnóstico:**
```bash
# Verificar UI Gateway accesible
curl http://localhost:8765/health

# Ver logs
docker logs --tail 50 sentinel-ui-gateway
```

**Solución:**
- Verificar `offlineMode = false` en UIBootstrap
- Verificar firewall no bloquea puerto 8765
- Restart UI Gateway: `docker-compose restart ui-gateway`

### Problema: Compositor no sirve frames

**Síntoma:** `curl http://localhost:8081/frame/cam_01` falla

**Diagnóstico:**
```bash
docker logs --tail 100 sentinel-video-compositor

# Buscar errores:
❌ Error conectando RTSP
❌ NATS connection failed
```

**Solución:**
```bash
# Restart compositor
cd deploy/compose
docker-compose -f rtsp-dev.yml -f analytics-dev.yml restart video-compositor

# Verificar logs
docker logs -f sentinel-video-compositor
```

## Checklist de Testing

### Backend
- [ ] Todos los servicios Docker corriendo (8/8)
- [ ] UI Gateway health OK: `curl http://localhost:8765/health`
- [ ] Compositor health OK: `curl http://localhost:8081/health`
- [ ] Frame download OK: `curl http://localhost:8081/frame/cam_01 -o test.jpg`
- [ ] NATS accessible: `nats pub test "hello"`

### Unity Editor
- [ ] Proyecto abre sin errores de compilación
- [ ] UIBootstrap configurado correctamente
- [ ] Press Play → UI aparece
- [ ] ScreenManager muestra 6 pantallas en toolbar
- [ ] Navegación entre pantallas funciona
- [ ] Console muestra conexión WebSocket (si offlineMode=false)
- [ ] Console muestra polling HTTP (HttpSnapshotReceiver)
- [ ] Video tiles muestran frames (si backend corriendo)

### Unity Build
- [ ] Build Linux x86_64 exitoso: `./build_linux.sh`
- [ ] Ejecutable inicia sin crashes
- [ ] UI aparece correctamente
- [ ] Videos se reproducen

## Comandos Rápidos

```bash
# Ver todos los servicios
cd deploy/compose && docker-compose -f rtsp-dev.yml -f analytics-dev.yml ps

# Restart todo
docker-compose -f rtsp-dev.yml -f analytics-dev.yml restart

# Ver logs compositor
docker logs -f sentinel-video-compositor | grep -E "(Unity|✅|❌)"

# Ver logs UI Gateway
docker logs -f sentinel-ui-gateway | grep -E "(WebSocket|cliente)"

# Test frame download
curl http://localhost:8081/frame/cam_01 --output test.jpg && xdg-open test.jpg

# Test health endpoints
curl http://localhost:8765/health && echo
curl http://localhost:8081/health | python3 -m json.tool
```

## Próximos Pasos

1. ✅ Backend verificado corriendo
2. ⏳ **Testear conexión Unity → UI Gateway WebSocket**
3. ⏳ **Testear conexión Unity → Video Compositor HTTP**
4. ⏳ **Verificar 6 pantallas navegables**
5. ⏳ **Testear visualización de videos**
6. ⏳ **Build y test ejecutable Linux**

---

**Para reportar problemas:**
1. Capturar logs: `docker logs [container] > logs.txt`
2. Capturar Unity console logs
3. Capturar screenshots de Unity hierarchy/inspector
4. Incluir en issue en repositorio
