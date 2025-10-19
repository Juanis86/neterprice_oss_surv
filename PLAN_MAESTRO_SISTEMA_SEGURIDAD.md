# Plan Maestro: Sistema Operativo de Seguridad Sentinel

**Repositorio:** `git@github.com:Juanis86/neterprice_oss_surv.git`
**Objetivo:** Sistema operativo completo para seguridad con capacidades de clase mundial
**Timeline:** 10-14 semanas (2.5-3.5 meses)

## Visión del Sistema Final

**SENTINEL como "Security OS"** - Plataforma edge-native que integra:

1. **Infraestructura Robusta** (base production-ready)
2. **Inteligencia Distribuida** (edge + cloud híbrido)
3. **Capacidades Operacionales** (drones, móviles, decisiones IA)
4. **Compliance & Market Fit** (AI Act EU, NIST AI RMF)

### Diferenciadores Competitivos

vs Milestone/Genetec/Avigilon (VMS tradicionales):
- ✅ Edge-first real (no "cloud with edge add-on")
- ✅ Latencia sub-segundo (vs 2-5s típico)
- ✅ TCO 40-60% menor (procesamiento local)
- ✅ Privacidad by-design (datos no salen del edge)

vs Startups (Verkada, Deep Sentinel):
- ✅ Open architecture (vs vendor lock-in)
- ✅ Multi-vendor hardware (Hailo, Jetson, x86)
- ✅ Integración drones/móviles nativa
- ✅ Motor decisional IA con HITL

## Arquitectura del Sistema Final

```
┌─────────────────────────────────────────────────────────────────┐
│                  SENTINEL SECURITY OS                           │
└─────────────────────────────────────────────────────────────────┘

┌─────────────────┐  ┌──────────────┐  ┌─────────────────┐
│  EDGE TIER      │  │  CORE TIER   │  │  UI/DECISION    │
│  (Rust/C++)     │  │  (Go/Python) │  │  (Unity/Go)     │
└─────────────────┘  └──────────────┘  └─────────────────┘

╔═══════════════════════════════════════════════════════════════╗
║ FASE 1: FUNDACIONES (4 semanas)                              ║
╚═══════════════════════════════════════════════════════════════╝

┌─ INGESTA ─────────────────────────────────────────────┐
│ • RTSP (fijo)          [EXISTE]                       │
│ • SRT (móvil/drones)   [NUEVO - P1.2]                │
│ • WebRTC WHIP/WHEP     [NUEVO - P1.2]                │
│ • ONVIF PTZ            [NUEVO - P1.2]                │
│ • MAVLink (drones)     [NUEVO - P1.3]                │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ MENSAJERÍA ──────────────────────────────────────────┐
│ NATS JetStream (TLS + NKeys)  [REFACTOR - P1.1]      │
│ • Streams: detections, tracks, alerts, telemetry     │
│ • Consumers durables con ACK                          │
│ • Msg-Id para deduplicación                          │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ SEGURIDAD ───────────────────────────────────────────┐
│ UI Gateway: JWT + CORS restrictivo  [FIX - P1.1]     │
│ NATS: TLS mutual auth                                 │
│ Rate limiting + ACL por roles                         │
└───────────────────────────────────────────────────────┘

╔═══════════════════════════════════════════════════════════════╗
║ FASE 2: INTELIGENCIA (3 semanas)                             ║
╚═══════════════════════════════════════════════════════════════╝

┌─ DETECCIÓN ───────────────────────────────────────────┐
│ YOLO + ByteTrack          [EXISTE]                    │
│ NMS vectorizada (Torch)   [OPTIMIZAR - P2.1]         │
│ TensorRT export           [NUEVO - P2.1]             │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ ALERTAS ─────────────────────────────────────────────┐
│ 35 reglas (movimiento, espacial, temporal)           │
│ Spatial hashing O(T²)→O(T)  [OPTIMIZAR - P2.2]      │
│ Clustering (DBSCAN)                                   │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ DECISIONES IA + HITL ────────────────────────────────┐
│ Decision Engine (Go)      [NUEVO - P2.3]             │
│ • Confianza calibrada (Platt scaling)                 │
│ • Explicabilidad (LIME/SHAP)                          │
│ • Playbooks SOP (YAML)                                │
│ • HITL timeout-driven                                 │
└───────────────────────────────────────────────────────┘

╔═══════════════════════════════════════════════════════════════╗
║ FASE 3: CAPACIDADES OPERACIONALES (3 semanas)                ║
╚═══════════════════════════════════════════════════════════════╝

┌─ DRONES ──────────────────────────────────────────────┐
│ MAVLink Connector (Rust)  [NUEVO - P3.1]             │
│ • Telemetría: GPS, battery, attitude                  │
│ • Comandos: arm, takeoff, land, goto                  │
│ • ACK/NAK con TTL                                     │
│ • SITL integration (PX4/ArduPilot)                    │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ MÓVILES ─────────────────────────────────────────────┐
│ Body Cams / Patrullas                                 │
│ • Ingesta SRT (low-latency)                          │
│ • WebRTC WHIP peer-to-peer                           │
│ • Hotspots 4G/5G/Starlink                            │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ ACCIÓN (Actuadores) ─────────────────────────────────┐
│ • Sirenas / Luces  (ONVIF I/O)                       │
│ • Cerraduras       (Modbus TCP / GPIO)               │
│ • Barreras         (Relay controllers)               │
│ • Drones policía   (MAVLink dispatch)                │
└───────────────────────────────────────────────────────┘

╔═══════════════════════════════════════════════════════════════╗
║ FASE 4: EXCELLENCE & COMPLIANCE (2 semanas)                  ║
╚═══════════════════════════════════════════════════════════════╝

┌─ OBSERVABILIDAD ──────────────────────────────────────┐
│ • OpenTelemetry uniforme (Rust/Go/Python)             │
│ • Prometheus + Grafana                                │
│ • Jaeger distributed tracing                          │
│ • Métricas: latencia p50/p95/p99, FPS, drop rate     │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ CI/CD & SEGURIDAD ───────────────────────────────────┐
│ • BuildKit multi-arch (amd64, arm64)                  │
│ • SBOM (Syft) + Scan (Trivy)                         │
│ • Image signing (cosign)                              │
│ • Tests: unit, integration, E2E                       │
│ • Benchmarks: Criterion (Rust), Go bench, pytest     │
└───────────────────────────────────────────────────────┘
                      ▼
┌─ COMPLIANCE ──────────────────────────────────────────┐
│ AI Act EU Toolkit:                                    │
│ • No-face-ID mode (toggle)                           │
│ • Audit logs (ClickHouse)                            │
│ • Model cards (datasheets)                           │
│ • Risk assessment (NIST AI RMF 1.0)                  │
│ • GDPR-ready (data minimization, retention)          │
└───────────────────────────────────────────────────────┘
```

---

## Roadmap Detallado por Semana

### **Semanas 1-4: FUNDACIONES**

#### Semana 1: Seguridad Crítica
- [ ] Gateway: JWT + CORS allowlist + rate limits
- [ ] NATS: TLS mutual auth + NKeys
- [ ] Rust edge: eliminar unwrap/expect (15 ocurrencias)
- [ ] Tests: security audit básico

**Entregables:**
- Gateway hardened (ui/gateway/main.go)
- NATS config con TLS (deploy/compose/nats/)
- Rust sin panics (edge/*, rust_preprocessor/)

#### Semana 2: NATS JetStream
- [ ] Crear streams (detections, tracks, alerts, telemetry, health)
- [ ] Consumers durables con ACK
- [ ] Migrar Go services (alert_engine, storage_sink, gateway)
- [ ] Migrar Rust publishers (hailo_infer, jetson_tracker)

**Entregables:**
- Scripts NATS init (scripts/nats_init_streams.sh)
- Migración completa a JetStream
- Replay capability habilitado

#### Semana 3: Ingesta Multi-Protocolo
- [ ] SRT listener (Rust/GStreamer)
- [ ] WebRTC WHIP/WHEP server (Go/Pion)
- [ ] ONVIF discovery + PTZ (Go)
- [ ] Normalización telemetry bus

**Entregables:**
- edge/srt_ingest/ (Rust)
- core/webrtc_ingest/ (Go)
- core/onvif_adapter/ (Go)

#### Semana 4: Drones MAVLink
- [ ] MAVLink connector (UDP 14550 → NATS)
- [ ] Telemetría: GPS, battery, attitude, mode
- [ ] Comandos: arm, takeoff, land, goto, RTL
- [ ] ACK/NAK con timeout + retry
- [ ] SITL testing (PX4 gazebo)

**Entregables:**
- edge/mavlink_connector/ (Rust)
- Integración SITL (scripts/sitl/)
- Docs de comandos (docs/drones/)

### **Semanas 5-7: INTELIGENCIA**

#### Semana 5: Optimización Detección
- [ ] NMS vectorizada (torchvision.ops.batched_nms)
- [ ] TensorRT export (YOLO → .engine)
- [ ] Benchmarks: FPS, latencia p50/p95/p99
- [ ] torch.compile (PyTorch 2.x) si AVX2

**Entregables:**
- core/detection_engine/ optimizado
- Benchmarks (tests/benchmarks/detection/)
- TensorRT models (models/tensorrt/)

#### Semana 6: Alert Engine Performance
- [ ] Spatial hashing (grid 2D) para proximidad
- [ ] Benchmark O(T²) vs O(T) con T∈{50,100,200}
- [ ] Métricas por regla (alerts_emitted_total{rule})
- [ ] Tests unitarios (22 reglas)

**Entregables:**
- core/alert_engine/pkg/spatial/ (Go)
- Benchmarks (core/alert_engine/*_bench_test.go)
- Tests (core/alert_engine/*_test.go)

#### Semana 7: Decision Engine + HITL
- [ ] REST API (Go) con OpenAPI spec
- [ ] Confianza calibrada (Platt scaling)
- [ ] Playbooks SOP (YAML parser)
- [ ] HITL timeout + confirmation
- [ ] Audit trail (ClickHouse)

**Entregables:**
- core/decision_engine/ (Go)
- OpenAPI spec (api/decision_engine.yaml)
- Playbooks examples (config/sops/)

### **Semanas 8-10: CAPACIDADES OPERACIONALES**

#### Semana 8: Actuadores & SOP
- [ ] ONVIF I/O adapter (sirenas/luces)
- [ ] Modbus TCP client (cerraduras/barreras)
- [ ] GPIO controller (Raspberry Pi / Jetson)
- [ ] Drone dispatch (MAVLink takeoff/goto)
- [ ] Fail-safe logic

**Entregables:**
- core/actuator_adapters/ (Go)
- SOPs de ejemplo (config/sops/intrusion.yaml)
- Safety interlocks (docs/safety/)

#### Semana 9: UI Guardia (Focus Mode)
- [ ] Unity "Focus Mode" screen
- [ ] Action Cards con countdown timer
- [ ] 1-tap confirmaciones
- [ ] Audio alerts (Text-to-Speech)
- [ ] Mapa táctico con waypoints

**Entregables:**
- ui/unity_dashboard/Assets/Scripts/Screens/FocusModeScreen.cs
- UI prefabs (Action Cards)
- Audio pipeline (TTS integration)

#### Semana 10: Integración E2E
- [ ] Tests E2E (drone → detect → alert → decision → action)
- [ ] Simulación SITL (PX4) + synthetic video
- [ ] Latencia E2E < 2s (p95)
- [ ] Stress test (100 tracks simultáneos)

**Entregables:**
- tests/e2e/ (Go/Python scripts)
- Métricas E2E (Grafana dashboard)
- Load test reports (K6 / Locust)

### **Semanas 11-12: EXCELLENCE**

#### Semana 11: Observabilidad & Métricas
- [ ] OpenTelemetry en todos los servicios
- [ ] Grafana dashboards (latencia, FPS, drop rate)
- [ ] Jaeger tracing distribuido
- [ ] Alertas (Prometheus Alertmanager)

**Entregables:**
- deploy/grafana/ (dashboards)
- deploy/prometheus/ (rules, alerts)
- Distributed tracing configurado

#### Semana 12: CI/CD & Compliance
- [ ] BuildKit multi-arch (buildx)
- [ ] SBOM (Syft) en CI
- [ ] Image scanning (Trivy) con policy
- [ ] Cosign signing
- [ ] AI Act compliance pack

**Entregables:**
- .github/workflows/ (CI/CD completo)
- SBOM artifacts
- Compliance docs (docs/compliance/)

### **Semanas 13-14: POLISH & DOCS**

#### Semana 13: Documentación
- [ ] Architecture Decision Records (ADRs)
- [ ] Operator manual (runbooks SRE)
- [ ] API reference (OpenAPI/Swagger UI)
- [ ] Deployment guide (k8s, docker-compose)

**Entregables:**
- docs/ reorganizado y completo
- ADRs (docs/adr/)
- Runbooks (docs/runbooks/)

#### Semana 14: Market & Launch
- [ ] Landing page (características, demos)
- [ ] Video demo (3-5 min)
- [ ] Case studies (3 verticales)
- [ ] Pricing model (tiered: Community/Pro/Enterprise)

**Entregables:**
- Marketing site
- Demo video (YouTube/Vimeo)
- Sales deck (PDF)

---

## Métricas de Éxito (KPIs Técnicos)

### Performance
- **Latencia E2E:** < 2s p95 (RTSP→alert)
- **FPS detección:** ≥ 15 FPS @ 1080p (Hailo-8/Jetson)
- **Drop rate:** < 0.5% frames
- **NATS throughput:** ≥ 10k msgs/s
- **Decision latency:** < 150ms p99

### Fiabilidad
- **Uptime edge:** ≥ 99.5%
- **NATS message loss:** < 0.01%
- **Reconnection time:** < 5s (RTSP/SRT/MAVLink)
- **JetStream replay:** 100% mensajes recuperables

### Seguridad
- **Auth success rate:** 100% (JWT)
- **TLS everywhere:** NATS, HTTP, WebRTC
- **Audit coverage:** 100% acciones críticas
- **Vulnerability scan:** 0 HIGH/CRITICAL (Trivy)

### Compliance
- **AI Act readiness:** 100% (toggle biometría)
- **GDPR:** data minimization + retention policies
- **NIST AI RMF:** risk assessment completo
- **Audit trail:** 100% decisiones IA

---

## Stack Tecnológico Final

### Edge Tier
- **Rust:** ingesta (GStreamer), MAVLink, SRT
- **C++:** TensorRT inference (opcional)
- **Hardware:** Hailo-8/15, Jetson Orin, x86 + dGPU

### Core Tier
- **Go:** gateway, alerting, decision engine, actuators
- **Python:** YOLO/ByteTrack, calibración modelos
- **NATS JetStream:** mensajería at-least-once
- **ClickHouse:** timeseries + audit logs
- **Redis:** caching, rate limiting

### UI Tier
- **Unity (C#):** dashboard 3D, Focus Mode
- **Go:** REST/WS gateway
- **WebRTC:** video P2P

### Infra
- **Docker + BuildKit:** multi-stage, multi-arch
- **Prometheus + Grafana:** métricas
- **Jaeger:** tracing distribuido
- **Trivy + Cosign:** security scanning + signing

---

## Modelo de Monetización

### Tiers

#### **Community (Free/OSS)**
- Core platform (RTSP, detección básica)
- 4 cámaras, 1 site
- Community support (GitHub)

#### **Professional ($299/mes por site)**
- Hasta 32 cámaras
- Reglas avanzadas (35 eventos)
- SRT/WebRTC ingesta
- Email/Slack alerts
- 30 días retención

#### **Enterprise (Custom)**
- Cámaras ilimitadas
- Drones + MAVLink
- Decision Engine + HITL
- Actuadores (sirenas, cerraduras)
- AI Act compliance pack
- 90 días retención + cold storage
- SLA 99.9% + soporte 24/7

### Add-ons
- **Forensic Pack:** $99/mes (replay, exportación, chain of custody)
- **Mobile Pack:** $149/mes (body cams, patrullas, hotspots)
- **Drone Fleet:** $499/mes/10 drones (MAVLink, dispatch, telemetría)
- **AI Training:** $2k one-time (fine-tuning YOLOv8 con datos del cliente)

---

## Go-to-Market (GTM)

### Verticales Prioritarios

1. **Logística/Warehouses** (Amazon, DHL, FedEx locales)
   - Pain: robos, safety (near-miss), eficiencia operacional
   - Pitch: latencia < 1s, privacidad (edge), TCO 50% menor

2. **Retail (Loss Prevention)** (cadenas supermercados, malls)
   - Pain: shrinkage, aforos COVID, análisis colas
   - Pitch: detección anónima, compliance GDPR/AI Act

3. **Infraestructura Crítica** (utilities, telco, data centers)
   - Pain: perimetro, acceso no autorizado, sabotaje
   - Pitch: drones de patrullaje, multi-site, redundancia

### Canales

- **Direct:** equipos de seguridad de Fortune 500 (LinkedIn/ABM)
- **System Integrators:** partnerships con SI locales (10-20% comisión)
- **Marketplaces:** AWS/Azure/GCP marketplace (SaaS listing)
- **Open Source:** GitHub + docs + demos → community → conversión

### Milestones

- **Q1 2025:** 3 pilotos pagos (1 por vertical)
- **Q2 2025:** 10 clientes Pro + 1 Enterprise
- **Q3 2025:** 50 sites activos, ARR $200k
- **Q4 2025:** 150 sites, ARR $750k, seed funding ($2-3M)

---

## Riesgos y Mitigaciones

### Técnicos

| Riesgo | Probabilidad | Impacto | Mitigación |
|--------|--------------|---------|------------|
| Latencia E2E > 2s | Media | Alto | Benchmark continuo, profiling (perf/flamegraph) |
| Pérdida mensajes NATS | Baja | Alto | JetStream + durable consumers + Msg-Id |
| Panics Rust en producción | Media | Medio | Eliminar unwrap/expect, fuzzing, panic hooks |
| Unity build > 500MB | Alta | Bajo | IL2CPP strip, compression, WebGL target |

### Operacionales

| Riesgo | Probabilidad | Impacto | Mitigación |
|--------|--------------|---------|------------|
| Drones crashed/lost | Media | Alto | Geofencing, RTL automático, low-battery alerts |
| Falsos positivos (alertas) | Alta | Medio | Calibración confianza, HITL obligatorio |
| Sobrecarga guardias | Media | Alto | Focus Mode (3-5 cards max), priorización IA |

### Mercado/Regulatorio

| Riesgo | Probabilidad | Impacto | Mitigación |
|--------|--------------|---------|------------|
| AI Act compliance gap | Media | Alto | Toolkit integrado, auditoría legal, toggles |
| Competencia (Verkada/Deep Sentinel) | Alta | Medio | Diferenciación edge-native + open arch |
| Adopción lenta (legacy VMS) | Media | Medio | Integración VMS (ONVIF/RTSP bridges) |

---

## Próximos Pasos Inmediatos

### Esta Semana (Semana 1)

1. **Día 1-2:** Gateway hardening (JWT + CORS)
2. **Día 3:** NATS TLS config
3. **Día 4-5:** Rust unwrap/expect cleanup
4. **Testing:** Security audit (OWASP ZAP, manual)

### Comandos de Inicio

```bash
# 1. Clonar nuevo repo
git clone git@github.com:Juanis86/neterprice_oss_surv.git
cd neterprice_oss_surv

# 2. Verificar backend actual
cd deploy/compose
docker-compose -f rtsp-dev.yml -f analytics-dev.yml ps

# 3. Ejecutar tests de conexión (si Unity corriendo)
# Ver CONEXION_BACKEND_UNITY_TEST.md

# 4. Iniciar Fase 1.1 (Seguridad)
git checkout -b feat/phase1-security
# ... implementar cambios según Plan Maestro

# 5. PR + Review + Merge
git push origin feat/phase1-security
# Crear PR en GitHub
```

---

## Conclusión

Este plan combina:
- ✅ **Excelencia técnica** (Plan 2: production-ready, performance, observabilidad)
- ✅ **Diferenciación competitiva** (Plan 1: drones, móviles, decisiones IA)
- ✅ **Market positioning** (edge-native, compliance, TCO optimizado)

**Timeline realista:** 10-14 semanas para MVP production-ready con capacidades avanzadas.

**Siguiente acción:** ¿Comenzamos con Fase 1.1 (Seguridad Gateway + NATS TLS)?
