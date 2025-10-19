# 🚀 NEXUS Corp - Roadmap a Producción

**NEXUS Security Operating System**
*Sistema Operativo de Seguridad Multi-Escala*

---

## 📊 Estado Actual vs Producción

### ✅ Lo que TENEMOS (Estado Actual)
- [x] Backend funcionando en Docker (8 servicios)
- [x] Video Compositor sirviendo frames JPEG
- [x] Unity Dashboard (5 pantallas base)
- [x] RTSP ingestion (16 cámaras fijas)
- [x] Detection Engine con YOLOv8
- [x] Redis para tracking
- [x] NATS Core messaging (sin JetStream)
- [x] Repositorio limpio en GitHub

### ❌ Lo que FALTA para Producción
- [ ] **Seguridad**: JWT, TLS, secrets management, rate limiting
- [ ] **NATS JetStream**: Mensajería confiable con ACK y replay
- [ ] **Escalabilidad**: Arquitectura multi-nodo (barrio → provincia)
- [ ] **Multi-protocolo**: SRT, WebRTC, ONVIF PTZ, MAVLink drones
- [ ] **Alert Engine**: Detección de patrones, proximidad espacial
- [ ] **Decision Engine**: HITL, confidence calibration, SOP playbooks
- [ ] **Integración drones**: MAVLink, control autónomo, waypoints
- [ ] **Integración móviles**: WebRTC WHIP, edge streaming
- [ ] **Observabilidad**: Prometheus, Grafana, tracing distribuido
- [ ] **CI/CD**: Pruebas E2E, despliegue automatizado
- [ ] **Compliance**: AI Act EU, GDPR, audit trails
- [ ] **Licenciamiento**: Sistema por escala (barrio/municipio/provincia)

---

## 🎯 Arquitectura Multi-Escala

### 🏢 Topología 1: BARRIO / BANCO (10-50 cámaras)
```
┌─────────────────────────────────────────┐
│  🏦 SINGLE NODE (Todo en un servidor)   │
├─────────────────────────────────────────┤
│  • NATS JetStream (standalone)          │
│  • Redis (standalone)                   │
│  • ClickHouse (single node)             │
│  • Detection Engine (1 GPU)             │
│  • Video Compositor (CPU)               │
│  • Unity Dashboard (1 operador)         │
└─────────────────────────────────────────┘

Hardware: 1 servidor edge (32GB RAM, 1x RTX 3060)
Costo: ~$3,000 USD
Latencia: <100ms
```

### 🏙️ Topología 2: EVENTO (50-200 cámaras temporales)
```
┌─────────────────────────────────────────┐
│  🎪 PORTABLE CLUSTER                    │
├─────────────────────────────────────────┤
│  • NATS Cluster (3 nodos)               │
│  • Redis Sentinel (HA)                  │
│  • ClickHouse (single)                  │
│  • Detection Engines (2x GPU)           │
│  • Mobile Ingestion (WebRTC WHIP)       │
│  • Drone Control (MAVLink)              │
│  • Unity Multi-Operator (3 pantallas)   │
└─────────────────────────────────────────┘

Hardware: 2 servidores + 1 NAS portátil
Despliegue: 2 horas
Costo: ~$15,000 USD
```

### 🏛️ Topología 3: MUNICIPIO (200-2,000 cámaras)
```
┌─ ZONA NORTE ────┐    ┌─ ZONA SUR ─────┐
│ Edge Cluster    │    │ Edge Cluster   │
│ 50 cámaras      │    │ 50 cámaras     │
│ NATS Leaf Node  │───▶│ NATS Leaf Node │
└─────────────────┘    └────────────────┘
         │                      │
         └──────────┬───────────┘
                    ▼
        ┌─ DATACENTER CENTRAL ───────┐
        │ NATS Super-Cluster (HA)    │
        │ ClickHouse Sharded (3 rep) │
        │ Redis Cluster (6 nodos)    │
        │ Unity Control Room (5 ops) │
        └────────────────────────────┘

Hardware: 4-6 edge nodes + 3 servidores centrales
Costo: ~$80,000 USD
Escalabilidad: Hasta 2,000 cámaras
```

### 🌎 Topología 4: PROVINCIA (2,000-20,000 cámaras)
```
┌─ MUNICIPIO A ─────┐  ┌─ MUNICIPIO B ─────┐
│ NATS Super-Cluster│  │ NATS Super-Cluster│
│ 2,000 cámaras     │  │ 1,500 cámaras     │
└───────────────────┘  └───────────────────┘
         │                      │
         └──────────┬───────────┘
                    ▼
     ┌─ PROVINCIAL DATACENTER ────────┐
     │ NATS Global Gateway            │
     │ ClickHouse Distributed (12 rep)│
     │ S3-compatible Object Storage   │
     │ Unity Federation (20 ops)      │
     │ AI Training Pipeline (offline) │
     └────────────────────────────────┘

Hardware: 15-20 edge clusters + datacenter provincial
Costo: ~$500,000 USD
Capacidad: 20,000 cámaras simultáneas
```

---

## 📅 ROADMAP COMPLETO (16 semanas)

### 🔹 FASE 1: FUNDACIONES (Semanas 1-4)

#### **Semana 1: Seguridad & NATS JetStream**
- [ ] **S1.1** - Implementar JWT en UI Gateway
  - `services/ui/gateway/middleware/auth.go`
  - Secret rotation cada 7 días
  - Refresh tokens con Redis

- [ ] **S1.2** - TLS para todos los servicios
  - Generar certificados con `mkcert` para dev
  - Let's Encrypt para prod
  - mTLS entre servicios internos

- [ ] **S1.3** - Migrar NATS Core → JetStream
  - Crear streams: `detections`, `tracks`, `alerts`, `telemetry`
  - Durable consumers con ACK manual
  - Replay capability para debugging

- [ ] **S1.4** - Secrets management
  - HashiCorp Vault integration
  - `.env.vault` encrypted
  - Rotation automática de API keys

#### **Semana 2: Multi-Protocolo Ingestion**
- [ ] **S2.1** - Soporte SRT (drones/móviles)
  - `core/ingestion/srt_ingest.go`
  - MediaMTX SRT → RTSP conversion
  - Auto-reconnect con backoff

- [ ] **S2.2** - WebRTC WHIP ingestion
  - `core/ingestion/webrtc_whip.go`
  - Pion WebRTC server
  - Mobile app publishing

- [ ] **S2.3** - ONVIF PTZ control
  - `core/actuators/ptz_controller.go`
  - Preset positions
  - Unity joystick integration

#### **Semana 3: Integración Drones**
- [ ] **S3.1** - MAVLink telemetry
  - `core/drones/mavlink_receiver.go`
  - UDP 14550 ingestion
  - GPS, battery, attitude en NATS

- [ ] **S3.2** - Waypoint mission planning
  - `core/drones/mission_planner.go`
  - Unity drag-drop en mapa
  - QGroundControl compatibility

- [ ] **S3.3** - Video streaming desde drone
  - SRT → RTSP pipeline
  - Latencia <500ms
  - Overlay telemetry en compositor

#### **Semana 4: Alert Engine**
- [ ] **S4.1** - Spatial proximity detection
  - `core/analytics/alert_engine/spatial_hash.go`
  - Grid-based O(T) proximity
  - Configurable radius (5m-100m)

- [ ] **S4.2** - Pattern matching
  - Loitering detection (>5min en zona)
  - Velocidad anómala (>30km/h peatón)
  - Agrupación (>3 personas en zona)

- [ ] **S4.3** - Multi-cámara correlation
  - Same person ID across cameras
  - Track handoff entre FOVs
  - Alert escalation rules

---

### 🔹 FASE 2: INTELIGENCIA (Semanas 5-7)

#### **Semana 5: Detection Optimization**
- [ ] **S5.1** - YOLOv8 fine-tuning
  - Dataset con escenas nocturnas
  - Data augmentation (rain, fog)
  - mAP@0.5 target: >0.85

- [ ] **S5.2** - Multi-model ensemble
  - YOLOv8 + Faster R-CNN
  - Model confidence voting
  - Fallback para low-light

- [ ] **S5.3** - TensorRT optimization
  - INT8 quantization
  - 2x speedup @ same accuracy
  - Batch processing (4 frames)

#### **Semana 6: Decision Engine**
- [ ] **S6.1** - HITL framework
  - `core/analytics/decision_engine/hitl.go`
  - Alert → Recommendation → Human confirm
  - Response time SLA: <30s

- [ ] **S6.2** - Confidence calibration
  - Platt scaling para probabilities
  - Confusion matrix logging
  - Threshold auto-tuning

- [ ] **S6.3** - SOP playbooks
  - YAML-based response rules
  - Actuator chaining (siren → lock → alert)
  - Role-based permissions

#### **Semana 7: Unity Dashboard Pro**
- [ ] **S7.1** - WebRTC video streaming
  - Pion → Unity WebRTC
  - Sub-second latency
  - Adaptive bitrate

- [ ] **S7.2** - Multi-operator views
  - Role-based screens (operator/supervisor/admin)
  - Collaborative annotations
  - Audit log viewer

- [ ] **S7.3** - Map integration
  - OpenStreetMap tiles
  - Camera FOV overlay
  - Drone flight paths

---

### 🔹 FASE 3: OPERACIONES (Semanas 8-10)

#### **Semana 8: Mobile Integration**
- [ ] **S8.1** - Mobile app (React Native)
  - WebRTC WHIP publishing
  - GPS tagging
  - Push notifications

- [ ] **S8.2** - Body-cam mode
  - Battery-aware streaming
  - Offline queueing
  - Encrypted upload

#### **Semana 9: Actuators**
- [ ] **S9.1** - Siren control
  - `core/actuators/siren_controller.go`
  - MQTT/Modbus integration
  - Zone-based activation

- [ ] **S9.2** - Access control
  - Barrier/door unlock via API
  - Emergency override
  - Audit trail logging

#### **Semana 10: Edge Computing**
- [ ] **S10.1** - Edge AI deployment
  - Detection en edge nodes
  - NATS leaf → central
  - Bandwidth reduction 80%

- [ ] **S10.2** - Offline capability
  - Local ClickHouse buffering
  - Sync when online
  - Conflict resolution

---

### 🔹 FASE 4: EXCELENCIA (Semanas 11-16)

#### **Semana 11-12: Observabilidad**
- [ ] **S11.1** - Prometheus metrics
  - Detection FPS, latency, queue depth
  - Custom dashboards en Grafana

- [ ] **S11.2** - Distributed tracing
  - Jaeger integration
  - Request → Detection → Alert trace

- [ ] **S11.3** - Log aggregation
  - Loki/Elasticsearch
  - Structured JSON logs

#### **Semana 13-14: CI/CD**
- [ ] **S13.1** - Automated testing
  - Unit tests (80% coverage)
  - Integration tests (E2E flows)
  - Load testing (1000 req/s)

- [ ] **S13.2** - GitOps deployment
  - GitHub Actions pipelines
  - ArgoCD for Kubernetes
  - Blue-green deployments

#### **Semana 15-16: Compliance & Docs**
- [ ] **S15.1** - AI Act EU toolkit
  - No-face-ID mode toggle
  - Data retention policies (30 días)
  - DPIA templates

- [ ] **S15.2** - Documentation
  - API docs (OpenAPI 3.0)
  - Deployment guides (Docker/K8s)
  - Operator manual

- [ ] **S15.3** - Security audit
  - Penetration testing
  - Dependency scanning (Snyk)
  - CVE monitoring

---

## 💰 Modelo de Licenciamiento

### 📦 NEXUS Barrio (10-50 cámaras)
- **Precio**: $299/mes o $2,990/año
- **Incluye**:
  - Single-node deployment
  - 50 cámaras RTSP
  - 1 operador
  - Detección básica (personas, vehículos)
  - Soporte email (48h)

### 📦 NEXUS Evento (50-200 cámaras, temporal)
- **Precio**: $1,999/evento (hasta 7 días)
- **Incluye**:
  - Portable cluster (2 servidores)
  - 200 cámaras (RTSP + WebRTC)
  - 10 móviles simultáneos
  - 3 operadores
  - Soporte on-site

### 📦 NEXUS Municipio (200-2,000 cámaras)
- **Precio**: $4,999/mes o $49,990/año
- **Incluye**:
  - Multi-node deployment
  - 2,000 cámaras
  - Drones (hasta 5)
  - 50 móviles
  - 10 operadores
  - Alert Engine avanzado
  - Soporte 24/7 (SLA 2h)

### 📦 NEXUS Provincia (2,000-20,000 cámaras)
- **Precio**: Cotización personalizada (~$50,000/mes)
- **Incluye**:
  - Distributed deployment
  - Cámaras ilimitadas
  - Federación de municipios
  - ClickHouse sharded
  - AI training pipeline
  - SLA 99.9% uptime
  - Soporte dedicado

---

## ✅ Checklist de Producción

### 🔒 Seguridad
- [ ] JWT con refresh tokens
- [ ] TLS 1.3 en todos los endpoints
- [ ] Secrets en Vault (no en .env)
- [ ] Rate limiting (100 req/min/IP)
- [ ] CORS configurado correctamente
- [ ] SQL injection prevention
- [ ] XSS headers (CSP, X-Frame-Options)
- [ ] Dependency scanning semanal

### 📊 Performance
- [ ] Detection latency <200ms (p95)
- [ ] Alert delivery <500ms (p99)
- [ ] Video streaming <1s latency
- [ ] API response <100ms (p95)
- [ ] DB queries <50ms (p95)
- [ ] Memory leaks: 0
- [ ] CPU usage <70% promedio

### 🧪 Testing
- [ ] Unit tests (80% coverage)
- [ ] Integration tests (critical paths)
- [ ] E2E tests (5 flows principales)
- [ ] Load testing (1000 cámaras simultáneas)
- [ ] Chaos engineering (kill random pods)
- [ ] Security testing (OWASP Top 10)

### 📚 Documentación
- [ ] API reference (OpenAPI)
- [ ] Deployment guide (Docker/K8s)
- [ ] Operator manual
- [ ] Troubleshooting guide
- [ ] Architecture diagrams
- [ ] Video tutorials (15min)

### 🚀 DevOps
- [ ] CI/CD pipelines (GitHub Actions)
- [ ] Automated rollbacks
- [ ] Blue-green deployments
- [ ] Health checks en todos los servicios
- [ ] Backup automatizado (diario)
- [ ] Disaster recovery plan (RTO 4h)

### 📏 Compliance
- [ ] GDPR compliance (EU)
- [ ] AI Act EU (privacy-by-design)
- [ ] Data retention policy (30 días)
- [ ] Audit trail inmutable
- [ ] Consent management
- [ ] DPIA completed

---

## 🎯 Prioridades INMEDIATAS (Próximas 2 semanas)

### ✅ Week 1 Tasks (CRÍTICO)
1. **Seguridad básica**
   - [ ] JWT en UI Gateway
   - [ ] TLS self-signed para dev
   - [ ] Mover secrets a `.env.vault`

2. **NATS JetStream**
   - [ ] Crear 4 streams básicos
   - [ ] Migrar Detection Engine a JetStream
   - [ ] Testing con ACK/NACK

3. **Unity video fix**
   - [ ] Diagnosticar por qué RawImage no renderiza
   - [ ] Probar WebRTC vs HTTP polling
   - [ ] 16 tiles simultáneos

### ✅ Week 2 Tasks (IMPORTANTE)
1. **Alert Engine básico**
   - [ ] Spatial proximity (5m radius)
   - [ ] Loitering detection (>5min)
   - [ ] Unity notification toast

2. **Documentación**
   - [ ] README.md principal
   - [ ] INSTALL.md (paso a paso)
   - [ ] ARCHITECTURE.md (diagramas)

3. **Demo video**
   - [ ] 5 minutos mostrando NEXUS completo
   - [ ] Subir a YouTube
   - [ ] Slides de pitch para clientes

---

## 📈 Métricas de Éxito

### Technical KPIs
- **Uptime**: 99.5% (target prod: 99.9%)
- **Detection accuracy**: mAP@0.5 > 0.80
- **False positive rate**: <5%
- **Alert latency**: p95 <500ms
- **Video latency**: <1s (WebRTC)

### Business KPIs
- **Clientes piloto**: 3 en primeros 3 meses
- **Cámaras gestionadas**: 500 en 6 meses
- **Uptime SLA compliance**: >98%
- **Customer satisfaction**: NPS >40

---

## 🚀 Próximos Pasos

**AHORA** (esta sesión):
1. Renombrar proyecto → NEXUS Corp en todos los archivos
2. Crear `README.md` principal con branding NEXUS
3. Fix Unity video rendering (diagnosticar)
4. Implementar JWT básico en Gateway

**ESTA SEMANA**:
- NATS JetStream setup completo
- Alert Engine spatial proximity
- Demo funcionando end-to-end

**ESTE MES**:
- Seguridad completa (TLS + Vault)
- Multi-protocolo (SRT + WebRTC)
- Primera versión documentada

---

**NEXUS Corp** - *Vigilancia Inteligente Edge-First*
🔒 Seguro | 🚀 Escalable | 🧠 Inteligente
