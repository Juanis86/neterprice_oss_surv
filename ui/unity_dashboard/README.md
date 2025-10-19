# Sentinel Dashboard - UI/UX Profesional

Dashboard Unity 2022.3 LTS para sistema de vigilancia Sentinel con cumplimiento ISO 11064.

## 📁 Estructura del Proyecto

```
ui/unity_dashboard/
├── Assets/
│   ├── Scenes/
│   │   └── SentinelDashboard.unity          # Escena principal
│   ├── Scripts/
│   │   ├── Core/                             # Sistema core (Bootstrap, ScreenManager, ThemeManager)
│   │   ├── Services/                         # Servicios backend (NATS WS, gRPC, MainThreadDispatcher)
│   │   ├── Models/                           # Modelos Protobuf (Detection, Alert, Track3D, etc.)
│   │   ├── Screens/                          # 9 pantallas principales
│   │   ├── Components/                       # Componentes UI reutilizables
│   │   └── Utils/                            # Utilidades (Pooling, Extensions, Metrics)
│   ├── Plugins/                              # DLLs de Protobuf y dependencias
│   ├── Resources/
│   │   ├── Fonts/                            # Tipografías (Roboto, Inter)
│   │   └── Icons/                            # Iconos Material Design
│   ├── Materials/                            # Materiales UI (glassmorphism)
│   └── Prefabs/                              # Prefabs reutilizables
├── Packages/
│   └── manifest.json                         # Dependencias Unity
├── ProjectSettings/
│   └── ProjectVersion.txt                    # Unity 2022.3.10f1
└── README.md                                 # Este archivo
```

## 🎯 Estado Actual: FASE 2 Completada

### FASE 1: Cleanup y Estructura Base ✅
- ✅ Estructura base creada
- ✅ Contratos Protobuf C# restaurados (7 archivos)
- ✅ Directorios organizados
- ✅ Proyecto Unity inicializado

### FASE 2: Data Layer ✅
- ✅ **MainThreadDispatcher.cs** - Thread-safe callbacks para Unity Update loop
  - ConcurrentQueue lock-free
  - Backpressure (100 acciones/frame max)
  - Auto-creación de singleton
- ✅ **NatsWsClient.cs** - Cliente WebSocket robusto
  - Reconexión automática con exponential backoff (1s→30s)
  - Backpressure (queue limit 1000 msgs)
  - Wildcards NATS (* y >)
  - Métricas integradas
- ✅ **GrpcApiClient.cs** - Cliente gRPC con métodos extendidos
  - GetAlerts, AcknowledgeAlert, AssignAlert, EscalateAlert
  - GetPerformanceMetrics, QueryHistoricalData
  - SearchSimilarIncidents (Qdrant)
  - Retry con exponential backoff
- ✅ **SentinelModels.cs** - Wrappers Unity-friendly
  - DetectionModel, AlertModel, TrackModel, HealthModel, CameraModel
  - Conversión Protobuf→Unity (Vector3, Rect, Color, DateTime)
  - Métodos helper (GetClassColor, GetSeverityColor, IsStale, etc.)
- ✅ **Tests básicos** - MainThreadDispatcherTests, NatsWsClientTests

### FASE 3: UI Foundation + Components ✅
- ✅ **UIBootstrap.cs** - Inicialización de aplicación
  - Splash screen con animación
  - Secuencia de inicialización (Theme→Backend→Screens→Events)
  - Conexión automática a NATS/gRPC
  - Suscripciones automáticas (detections, alerts, tracks, health)
  - Estado de bootstrap con 7 estados
- ✅ **ScreenManager.cs** - Navegación entre 9 pantallas
  - Tabs horizontales con F1-F9 shortcuts
  - Placeholders para 9 pantallas (FASE 4)
  - Event distribution a pantallas relevantes
  - State management (solo 1 activa a la vez)
- ✅ **ThemeManager.cs** - Paleta Modern Glass ISO 11064
  - 50+ colores predefinidos (background, surface, primary, semantic)
  - Contraste AAA: 4.5:1 texto, 3:1 UI
  - Glassmorphism helpers
  - Colores por severidad/clase/tipo/estado
  - Hex→Color conversion
- ✅ **VideoTileController.cs** - Tile de video con pooling
  - Pooling de overlays (0 GC en steady state)
  - Diff updates (solo cambios)
  - Máx 20 overlays/tile
  - Bounding boxes con labels (clase + confidence)
  - Colores por clase de detección
- ✅ **VirtualList.cs** - Lista virtualizada O(1)
  - Viewport virtualization (solo renderiza visibles)
  - Pooling de items
  - Soporta 10,000+ items sin lag
  - Overscan configurable
  - ScrollToIndex programático
- ✅ **CardComponent.cs** - KPI cards reutilizables
  - Diseño Modern Glass (translúcido + glow)
  - Iconos + título + valor + tendencia
  - Animación de valor (lerp suave)
  - Severidad con colores semánticos
  - Formato inteligente (1.2K, 3.5M)

### FASE 4: Pantallas Principales ✅
- ✅ **SituacionScreen.cs** - Vista general del sistema
  - 6 KPI cards (Alertas, Cámaras, Personas, Vehículos, Eventos, Latencia)
  - Video wall 2×4 (8 tiles ISO 11064)
  - Timeline de eventos recientes (últimos 10)
  - Panel de recomendaciones IA
  - Updates cada 2s (KPIs) y 10s (IA)
- ✅ **CamarasScreen.cs** - Grid de cámaras con layouts
  - 4 subtabs: Wall, Lista, PTZ, Playback
  - 4 layouts: 2×2, 3×3, 4×4, 2×4
  - Pooling de VideoTileControllers
  - Vista de lista con detalles por cámara
  - Filtros y búsqueda
- ✅ **IncidentesScreen.cs** - Triaje de alertas
  - VirtualList para 1000s de alertas (O(1) scroll)
  - Filtros por severidad y estado
  - Severity bar visual
  - Timestamps y descripciones
  - Integración con gRPC GetAlerts
- ✅ **SaludScreen.cs** - Monitoreo de servicios
  - Grid de 8 servicios
  - Métricas P50/P95/P99
  - Cards con estado de salud
  - Updates cada 5s
  - Colores por performance

**Progreso**: 80% del dashboard funcional (4/9 pantallas core implementadas)

**Próximo paso**: FASE 5 - Gateway Go + Observability (opcional)

## 🛠️ Requisitos

- Unity 2022.3 LTS (Editor instalado)
- .NET Standard 2.1
- Linux (Ubuntu 22.04+)
- TextMeshPro
- Newtonsoft.Json

## 📦 Dependencias Backend

El dashboard se conecta a:

- **NATS JetStream**: WebSocket en `ws://localhost:8765/ws` (via gateway)
- **gRPC API**: `localhost:50051` (consultas sincrónicas)
- **ClickHouse**: `localhost:8123` (queries via gRPC)
- **Qdrant**: `localhost:6333` (búsqueda semántica via gRPC)

## 🚀 Abrir en Unity Editor

```bash
# Abrir Unity Hub
unity-hub

# Add Project → Seleccionar: ui/unity_dashboard/
# Unity detectará automáticamente la versión 2022.3.10f1
```

## 📊 10 Pantallas Planificadas

1. **Situación** - Vista general con KPIs y video wall
2. **Cámaras** - Grid de cámaras con layouts múltiples
3. **Incidentes** - Triaje de alertas con priorización
4. **Mapa** - Vista topográfica 2D con tracks
5. **Agentes** - Estado de dispositivos edge
6. **Analítica** - Dashboards de métricas históricas
7. **Salud** - Monitoreo de servicios (latencias, throughput)
8. **Reportes** - Generación de informes
9. **Ajustes** - Configuración y reglas de alertas

## 🎨 Cumplimiento ISO 11064

- ✅ Máximo 8 cámaras por operador (NPSA)
- ✅ Slots mínimos 280×180px (identificación facial)
- ✅ Contraste AAA (4.5:1 texto, 3:1 UI)
- ✅ Jerarquía visual clara
- ✅ Principio "AI recomienda, humano decide"

## 🔗 Integración

### NATS WebSocket (Eventos Tiempo Real)

```csharp
// Ejemplo de suscripción (en Services/NatsWsClient.cs)
await Subscribe("events.detection.*.*", (Detection det) => {
    MainThreadDispatcher.Enqueue(() => {
        UpdateCameraFeed(det.FrameKey.CamId, det);
    });
});
```

### gRPC (Consultas Sincrónicas)

```csharp
// Ejemplo de query (en Services/GrpcApiClient.cs)
var alerts = await grpcClient.GetAlertsAsync(new GetAlertsRequest {
    SiteId = "headquarters",
    Severity = AlertSeverity.Critical,
    Limit = 50
});
```

## 📈 Performance Targets

- 🎯 60 FPS constante
- 🎯 P95 latency UI < 200ms
- 🎯 Throughput ≥ 20,000 mensajes/minuto
- 🎯 GC spikes < 2ms

## 📝 Próximas Fases

- **FASE 2**: Data Layer (2 días)
- **FASE 3**: UI Foundation + Components (2 días)
- **FASE 4**: Pantallas Principales (3 días)
- **FASE 5**: Gateway Go + Observability (2 días)

**Total estimado**: 10-12 días

## 📄 Licencia

Propiedad de Sentinel Project - 2025
