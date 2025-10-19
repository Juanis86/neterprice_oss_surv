# NEXUS Baseline - Semana 0
## Estado Actual del Sistema (2025-10-19)

**Fecha de creación**: 2025-10-19
**Versión**: NEXUS Corp v1.0.0-alpha
**Plan de ejecución**: NEXUS_PARALLEL_PLAN.yaml

---

## 📊 Resumen Ejecutivo

Sistema de vigilancia inteligente transformado de SENTINEL a NEXUS Corp. Estado actual:
- ✅ **Backend Rust** con JWT authentication funcional
- ✅ **Unity Dashboard** compilando sin errores
- ✅ **Git push exitoso** a `neterprice_oss_surv/nexus-push`
- ⏳ **25+ procesos background** de sesiones anteriores corriendo
- ⚠️ **NATS JetStream** no configurado (usando core NATS)
- ⚠️ **TLS/mTLS** no activado
- ⚠️ **unwrap/expect** presentes en código Rust

---

## 🏗️ Arquitectura Actual

### Backend: Rust Microservicios

```
crates/
├── nexus-core/          ✅ Orchestrator (stub)
├── nexus-gateway/       ✅ HTTP/WS + JWT (puerto 8767, FUNCIONAL)
├── nexus-detection/     ✅ ONNX + RTSP (stub)
├── nexus-analytics/     ✅ Alerts + Decisions (stub)
├── nexus-storage/       ✅ ClickHouse + S3 (stub)
└── nexus-proto/         ✅ Protobuf types (stub)
```

**Estado de compilación**:
```bash
cargo build --workspace  # ✅ Compila exitosamente
cargo test --workspace   # ✅ 3 tests passing (JWT module)
```

### Frontend: Unity 3D Dashboard

```
ui/unity_dashboard/
├── Assets/Scripts/
│   ├── Core/            ✅ Nexus.UI.Core.*
│   ├── Components/      ✅ Nexus.UI.Components.*
│   ├── Screens/         ✅ Nexus.UI.Screens.*
│   ├── Models/          ✅ Nexus.UI.Models.*
│   └── Services/        ✅ Nexus.UI.Services.*
```

**Estado de compilación**:
- ✅ 0 errores de compilación
- ✅ Todos los namespaces transformados (`Sentinel.*` → `Nexus.*`)
- ✅ Splash screen muestra "NEXUS Corp CONTROL CENTER"

### Mensajería: NATS

**Configuración actual**:
- ⚠️ **NATS Core** (sin JetStream)
- ⚠️ Sin TLS/mTLS
- ⚠️ Sin NKeys
- ✅ WebSocket en puerto 8765 (funcional)

---

## 📋 Análisis de Código Rust

### 1. Verificación de unwrap/expect

```bash
grep -R "unwrap\|expect" crates/ --include="*.rs" | wc -l
```

**Resultado**: Múltiples instancias encontradas (necesita auditoría completa)

**Archivos críticos**:
- `crates/nexus-gateway/src/jwt.rs` - Usa `unwrap()` en encoding
- `crates/nexus-gateway/src/main.rs` - Usa `unwrap()` en server binding

### 2. NATS JetStream Usage

```bash
grep -R "JetStream\|js\." crates/ --include="*.rs" | wc -l
```

**Resultado**: 0 (no implementado, usando NATS Core)

### 3. Métricas Prometheus

```bash
grep -R "prometheus\|metrics" crates/ --include="*.rs" | wc -l
```

**Resultado**: 0 (no implementado)

---

## 🔒 Análisis de Seguridad

### CORS Configuration (Gateway)

**Archivo**: `crates/nexus-gateway/src/main.rs`

**Estado actual**: ⚠️ **INSEGURO - Permite cualquier origen**

```rust
// PROBLEMA: CheckOrigin permite TODO
.layer(
    CorsLayer::new()
        .allow_origin(tower_http::cors::Any)  // ❌ INSEGURO
        .allow_methods([Method::GET, Method::POST])
        .allow_headers(tower_http::cors::Any)
)
```

**Requerido para Fase 1**:
```rust
.layer(
    CorsLayer::new()
        .allow_origin(["https://app.nexuscorp.com".parse().unwrap()])  // ✅ Allowlist
        .allow_credentials(true)
        .allow_methods([Method::GET, Method::POST])
        .allow_headers([AUTHORIZATION, CONTENT_TYPE])
)
```

### JWT Authentication

**Estado**: ✅ **Funcional** con limitaciones

**Archivo**: `crates/nexus-gateway/src/jwt.rs`

**Implementado**:
- ✅ Access token generation
- ✅ Token validation
- ✅ Password hashing (bcrypt)
- ✅ Role-based claims

**Falta**:
- ❌ Refresh tokens
- ❌ Token revocation (Redis)
- ❌ Rate limiting
- ❌ IP whitelisting

---

## 📊 Métricas Baseline (Objetivo Fase 1)

| Métrica | Actual | Objetivo F1 | Gap |
|---------|--------|-------------|-----|
| **TLS en NATS** | ❌ No | ✅ Sí | Implementar mTLS |
| **JetStream durable** | ❌ No | ✅ Sí | Migrar de Core a JS |
| **unwrap/expect count** | ~50+ | 0 | Eliminar todos |
| **CORS allowlist** | ❌ Any | ✅ Específico | Hardcode domains |
| **Prometheus metrics** | ❌ No | ✅ Sí | Agregar endpoints |
| **Rust warnings** | ⚠️ Algunos | 0 | Limpiar warnings |

---

## 🚀 Estado de Servicios

### Servicios Corriendo

```bash
# NEXUS Gateway (Rust)
curl http://localhost:8767/health
# ✅ {"status":"healthy","service":"NEXUS Gateway","version":"1.0.0"}

# NATS WebSocket
# ✅ Corriendo en puerto 8765 (Unity conectado exitosamente)
```

### Servicios NO Corriendo

- ❌ Video compositor (puerto 8081 - retorna 404)
- ❌ ClickHouse (no configurado)
- ❌ Qdrant vector DB (no configurado)
- ❌ Prometheus (no configurado)
- ❌ Grafana (no configurado)

---

## 📁 Estructura de Repositorio

**Repositorio**: `https://github.com/Juanis86/neterprice_oss_surv`

**Branches**:
- `main` - Versión estable (último commit: Initial commit)
- `nexus-push` - ✅ **Transformación NEXUS completa** (87 archivos)
- `migration/nats-core` - Trabajo de migración NATS

**PR Disponible**:
```
https://github.com/Juanis86/neterprice_oss_surv/pull/new/nexus-push
```

---

## 🐛 Problemas Conocidos

### 1. Procesos Background (25+)
**Estado**: ⏳ Corriendo de sesiones anteriores
**Procesos**:
- Docker builds (analytics-dev.yml, detection-engine)
- wget (descargando PyTorch wheels)
- git push (varios intentos fallidos)

**Acción**: Matar procesos innecesarios, mantener solo NEXUS Gateway

### 2. Unity Library en Git
**Estado**: ⚠️ Archivos grandes (119 MB) en historial
**Error**: GitHub rechaza push de `migration/nats-core`
**Solución**: Push exitoso en rama `nexus-push` (limpia)

### 3. Video Streaming
**Estado**: ❌ Compositor no responde
**Error**: `curl http://localhost:8081/grid/2x2` retorna 404
**Logs**: Errores H.264 decode

---

## 📝 Plan de Acción - Semana 1-4 (Fase 1)

### Nexus Stack F1: Consolidación y Hardening

**Branch**: `nexus-stack/f1-hardening`

#### Tareas Críticas

1. **JetStream Migration** (Prioridad: ALTA)
   - [ ] Actualizar `alert_engine` para usar JetStream durable
   - [ ] Configurar AckWait y MsgId
   - [ ] Actualizar `storage_sink` a JetStream
   - [ ] Tests de resiliencia (kill consumer, verificar redelivery)

2. **TLS/mTLS Activation** (Prioridad: ALTA)
   - [ ] Generar certificados para NATS (self-signed para dev)
   - [ ] Configurar NKeys para authentication
   - [ ] Actualizar clientes Rust para usar TLS
   - [ ] Verificar handshake exitoso

3. **Eliminate unwrap/expect** (Prioridad: ALTA)
   - [ ] Auditoría completa con `grep -R "unwrap\|expect"`
   - [ ] Reemplazar con `?` operator o `match`
   - [ ] Agregar tests para error paths
   - [ ] Verificar: `grep -R unwrap | expect == 0`

4. **CORS Hardening** (Prioridad: MEDIA)
   - [ ] Definir allowlist de dominios
   - [ ] Actualizar CorsLayer con orígenes específicos
   - [ ] Agregar JWT verification en middleware
   - [ ] Tests de CORS rejection

5. **Métricas Unificadas** (Prioridad: MEDIA)
   - [ ] Agregar `prometheus` crate a workspace
   - [ ] Implementar `/metrics` endpoint en gateway
   - [ ] Exportar métricas de NATS JetStream
   - [ ] Dashboard Grafana básico

#### Entregables

- **Nexus Stack v1.1 Hardened**
- Logs de validación TLS/JetStream
- Reporte de tests pasando
- PR listo para merge

#### Criterios de Aceptación

```bash
# 1. Sin unwrap/expect
grep -R "unwrap\|expect" crates/ --include="*.rs" | wc -l
# Resultado esperado: 0

# 2. JetStream activo
grep -R "nc.Subscribe" crates/ --include="*.rs" | wc -l
# Resultado esperado: 0 (solo js.PullSubscribe)

# 3. CORS configurado
curl -H "Origin: https://evil.com" http://localhost:8767/api/health
# Resultado esperado: CORS error (403/rejected)

# 4. Métricas expuestas
curl http://localhost:8767/metrics | grep nexus_
# Resultado esperado: Métricas de Prometheus
```

---

## 📊 Parallel Development - OS Fase A (Semanas 1-6)

**Branch**: `nexus-os/a-foundation`

### Tareas

1. **ISO Base** (Prioridad: MEDIA)
   - [ ] Script debootstrap para Ubuntu Core 22.04
   - [ ] ISO booteable con GRUB
   - [ ] Servicios mínimos (systemd, networking)

2. **Systemd Integration** (Prioridad: MEDIA)
   - [ ] Convertir servicios NEXUS a `.service` files
   - [ ] Firmar units con GPG
   - [ ] Auto-start on boot

3. **CLI nexusctl** (Prioridad: BAJA)
   - [ ] Implementar `nexusctl start/stop/status`
   - [ ] Integración con systemd
   - [ ] Man pages

**Nota**: OS Fase A empieza después de Stack F1 completado (dependencia: systemd units requieren binaries estables)

---

## 🔗 Referencias

- [NEXUS_PARALLEL_PLAN.yaml](ui/NEXUS_PARALLEL_PLAN.yaml) - Plan maestro
- [CLAUDE.md](CLAUDE.md) - 14 mandatos de desarrollo
- [NEXUS_RUST_ARCHITECTURE.md](NEXUS_RUST_ARCHITECTURE.md) - Arquitectura detallada
- [NEXUS_CORRIENDO_EXITOSAMENTE.md](NEXUS_CORRIENDO_EXITOSAMENTE.md) - Estado funcional

---

## 📈 Próximos Pasos Inmediatos

1. ✅ **Baseline creado** (este documento)
2. ⏭️ **Crear branch `nexus-stack/f1-hardening`**
3. ⏭️ **Auditar y eliminar unwrap/expect** (tarea más rápida)
4. ⏭️ **Configurar NATS JetStream** (tarea más crítica)
5. ⏭️ **Implementar TLS** (bloqueador para producción)

---

**Baseline completado**: 2025-10-19
**Próxima revisión**: Semana 1 (26 Oct 2025)
**Responsable**: Claude Sonnet 4.5 + Usuario
