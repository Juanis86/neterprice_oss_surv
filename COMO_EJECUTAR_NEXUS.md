# 🔷 NEXUS Corp - Manual de Ejecución

## Sistema Operativo de Seguridad - Guía Completa

---

## 🚀 ESTADO ACTUAL DEL SISTEMA

### ✅ Backend (FUNCIONANDO)

**8 Servicios Docker Corriendo:**
```bash
$ docker ps --format "table {{.Names}}\t{{.Status}}"

sentinel-detection-engine   Up 5 hours (healthy)
sentinel-analytics-redis    Up 5 hours
sentinel-video-compositor   Up 6 hours
sentinel-analytics-nats     Up 6 hours
sentinel-snapshot-service   Up 13 hours (healthy)
sentinel-video-feeder       Up 13 hours
sentinel-mediamtx           Up 13 hours
sentinel-ui-gateway         Up 13 hours (healthy)
```

**NEXUS Gateway Rust (FUNCIONANDO):**
```bash
$ ./target/debug/nexus-gateway -p 8767

🔷 NEXUS Gateway v1.0.0
   HTTP API + JWT Authentication

✅ HTTP API listening on http://0.0.0.0:8767
   Endpoints:
   - GET  /health
   - POST /auth/login

🔒 Default credentials:
   - admin / nexus2025 (role: admin)
   - operator / operator123 (role: operator)
   - viewer / viewer123 (role: viewer)
```

---

## 📋 CÓMO EJECUTAR NEXUS COMPLETO

### Opción 1: Ejecutar Backend + Gateway Rust (RECOMENDADO)

```bash
# Terminal 1: Backend Docker
cd deploy/compose
docker-compose -f rtsp-dev.yml -f analytics-dev.yml up -d

# Terminal 2: NEXUS Gateway Rust
cargo run --bin nexus-gateway -- -p 8767

# Terminal 3: NEXUS Core (Orquestador)
cargo run --bin nexus

# Terminal 4: Unity Control Center (requiere X11)
cd ui/unity_dashboard
./launch_nexus_unity.sh
```

### Opción 2: Solo Gateway Rust + Test con curl

```bash
# Terminal 1: Ejecutar gateway
cargo run --bin nexus-gateway -- -p 8767

# Terminal 2: Probar login
curl -X POST http://localhost:8767/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"nexus2025"}'

# Respuesta esperada:
{
  "access_token": "eyJ0eXAiOiJKV1QiLCJhbGciOiJIUzI1NiJ9...",
  "token_type": "Bearer",
  "expires_in": 3600,
  "role": "admin",
  "username": "admin"
}
```

---

## 🎮 Unity Control Center

### Lanzamiento Manual

```bash
cd ui/unity_dashboard

# Opción 1: Con script
./launch_nexus_unity.sh

# Opción 2: Directo (requiere X11)
DISPLAY=:0 ./app.x86_64
```

### Configuración Unity

Unity se conectará automáticamente a:
- **NEXUS Gateway (Rust)**: `http://localhost:8767` (JWT authentication)
- **Legacy Gateway (Python)**: `ws://localhost:8765` (sin auth, legacy)

**Credenciales Default**:
- Username: `admin`
- Password: `nexus2025`
- Role: `admin`

---

## 🔧 Compilar desde Fuentes

### Compilar NEXUS Core + Gateway Rust

```bash
# Compilar workspace completo
cargo build

# Compilar específico
cargo build --bin nexus-core
cargo build --bin nexus-gateway

# Release optimizado
cargo build --release

# Ejecutar tests
cargo test --all
```

### Compilar Unity Dashboard

```bash
cd ui/unity_dashboard

# Requiere Unity 2022.3 LTS
unity-editor -quit -batchmode \
  -projectPath . \
  -buildLinux64Player app.x86_64

# O usar script de build
./build_linux.sh
```

---

## 📊 Verificar Estado del Sistema

### Check Backend Docker

```bash
docker ps
docker logs sentinel-analytics-nats
docker logs sentinel-detection-engine
docker logs sentinel-video-compositor
```

### Check NEXUS Gateway Rust

```bash
# Health check
curl http://localhost:8767/health

# Resultado esperado:
{"status":"healthy","service":"NEXUS Gateway","version":"1.0.0"}
```

### Check NATS

```bash
# Listar subjects
nats sub "events.>"

# Ver streams (si JetStream está configurado)
nats stream list
```

---

## 🐛 Troubleshooting

### Unity no arranca

**Problema**: `DISPLAY not set` o `Exit 127`

**Solución**:
```bash
# Verificar X11 display
echo $DISPLAY

# Si está vacío, configurar
export DISPLAY=:0

# Verificar que X11 está corriendo
ps aux | grep X

# Dar permisos al display
xhost +local:
```

### Gateway Rust no compila

**Problema**: Errores de compilación

**Solución**:
```bash
# Actualizar Rust
rustup update

# Limpiar cache
cargo clean

# Rebuild
cargo build
```

### Puerto ya en uso

**Problema**: `Address already in use (os error 98)`

**Solución**:
```bash
# Encontrar proceso usando puerto 8767
lsof -i :8767

# Matar proceso
kill -9 <PID>

# O usar puerto diferente
cargo run --bin nexus-gateway -- -p 8768
```

---

## 📈 Arquitectura del Sistema

```
┌─────────────────────────────────────────┐
│     NEXUS Security Operating System     │
└─────────────────────────────────────────┘

┌─ LAYER 1: Ingestion ─────────────────────┐
│  RTSP (MediaMTX) → NATS                  │
│  SRT (Drones) → NATS                     │
│  WebRTC (Mobile) → NATS                  │
└──────────────────────────────────────────┘
              ▼
┌─ LAYER 2: Processing ────────────────────┐
│  Detection Engine (YOLOv8 + ONNX)        │
│  Alert Engine (Spatial + Temporal)       │
│  Decision Engine (HITL + SOP)            │
└──────────────────────────────────────────┘
              ▼
┌─ LAYER 3: Storage ───────────────────────┐
│  ClickHouse (time-series)                │
│  Redis (real-time cache)                 │
│  S3/MinIO (video archives)               │
└──────────────────────────────────────────┘
              ▼
┌─ LAYER 4: Control ───────────────────────┐
│  NEXUS Gateway (Rust + JWT)              │
│  Unity Control Center (C# + WebSocket)   │
└──────────────────────────────────────────┘
```

---

## 🎯 Siguiente Sesión: Pasos Pendientes

### Week 1 (Completar)
- [ ] Implementar WebSocket en nexus-gateway Rust
- [ ] Integrar NATS JetStream (4 streams)
- [ ] Compilar Unity con NexusWebSocketClient.cs
- [ ] Testing E2E Unity → Gateway → NATS

### Week 2
- [ ] Detection Engine completo en Rust (ONNX)
- [ ] Alert Engine básico (spatial proximity)
- [ ] TLS/mTLS entre servicios

---

## 📞 Soporte

**Logs importantes**:
- NEXUS Gateway: `stdout` (ver terminal)
- Unity: `ui/unity_dashboard/Logs/Player.log`
- Docker: `docker logs <container_name>`

**Archivos de configuración**:
- Cargo workspace: `Cargo.toml`
- Docker compose: `deploy/compose/*.yml`
- Unity project: `ui/unity_dashboard/`

---

🔷 **NEXUS Corp** - *Sistema Operativo de Seguridad*  
🦀 **Powered by Rust** | 🔐 **Secured by JWT** | 🚀 **Built to Scale**

**v1.0.0** - 2025-10-19
