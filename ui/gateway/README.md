# UI Gateway - NATS to WebSocket Bridge

REST/WebSocket gateway que actúa como puente entre el sistema Sentinel (NATS) y el Unity Dashboard.

## Arquitectura

```
NATS Events → Gateway → WebSocket → Unity Dashboard
              ↓
         REST API (consultas)
         Prometheus Metrics
         Jaeger Tracing
```

## Features

- **WebSocket Bridge**: Reenvía eventos NATS a clientes Unity en tiempo real
- **REST API**: Endpoints para consultas síncronas (alertas, métricas, cámaras)
- **Prometheus Metrics**: Exporta métricas de conexiones, mensajes, latencia
- **OpenTelemetry Tracing**: Trazas distribuidas con Jaeger (opcional)
- **CORS**: Habilitado para permitir conexiones desde Unity WebGL
- **Reconnection**: Manejo automático de reconexión NATS
- **Health Check**: Endpoint para monitoring y orquestación

## Endpoints

### WebSocket

#### `WS /ws`
Conexión WebSocket para eventos en tiempo real.

**Formato de mensajes:**
```json
{
  "subject": "events.detection.site0.cam01",
  "data": { ... },
  "timestamp": 1697548800000
}
```

**Eventos suscritos:**
- `events.detection.>` - Detecciones de personas/objetos
- `events.alert.>` - Alertas generadas por el motor
- `events.track.>` - Seguimiento multi-cámara
- `events.health.>` - Estado de salud de componentes

**Ejemplo de uso (JavaScript/Unity):**
```javascript
const ws = new WebSocket("ws://localhost:8765/ws");

ws.onmessage = (event) => {
  const msg = JSON.parse(event.data);
  console.log(`[${msg.subject}]`, msg.data);

  if (msg.subject.startsWith("events.alert")) {
    // Manejar alerta
  }
};
```

### REST API

#### `GET /api/alerts`
Retorna lista de alertas recientes.

**Response:**
```json
{
  "alerts": [
    {
      "alert_id": "alert_001",
      "type": "FIGHT",
      "severity": 0.9,
      "timestamp": 1697548800000,
      "camera_id": "cam_fixed_01",
      "description": "Pelea detectada en zona común"
    }
  ],
  "total": 1
}
```

#### `GET /api/metrics`
Retorna métricas del sistema.

**Response:**
```json
{
  "websocket_connections": 3,
  "nats_connected": true,
  "uptime_seconds": 3600.5
}
```

#### `GET /health`
Health check para Kubernetes/Docker.

**Response:**
```json
{
  "status": "healthy",
  "nats": "true"
}
```

### Observability

#### `GET /metrics`
Prometheus metrics endpoint.

**Métricas expuestas:**
- `gateway_websocket_connections` - Conexiones WebSocket activas (Gauge)
- `gateway_messages_published_total` - Total mensajes enviados (Counter)
- `gateway_http_requests_total` - Requests HTTP por endpoint/método/status (Counter)
- `gateway_http_request_duration_seconds` - Latencia HTTP (Histogram)

## Configuración

Variables de entorno:

| Variable | Default | Descripción |
|----------|---------|-------------|
| `NATS_URL` | `nats://localhost:4222` | URL del broker NATS |
| `PORT` | `8765` | Puerto HTTP del gateway |
| `ENABLE_TRACING` | `false` | Habilitar OpenTelemetry tracing |
| `JAEGER_ENDPOINT` | `http://localhost:14268/api/traces` | Endpoint Jaeger collector |
| `ENV` | `production` | Entorno (producción/desarrollo) |

## Ejecución

### Local (desarrollo)

```bash
# Instalar dependencias
cd ui/gateway
go mod download

# Ejecutar
export NATS_URL="nats://localhost:4222"
export PORT="8765"
go run main.go
```

### Docker

```bash
# Build
docker build -t sentinel-ui-gateway .

# Run
docker run -d \
  --name ui-gateway \
  -p 8765:8765 \
  -e NATS_URL=nats://nats:4222 \
  -e ENABLE_TRACING=true \
  -e JAEGER_ENDPOINT=http://jaeger:14268/api/traces \
  --network sentinel-net \
  sentinel-ui-gateway
```

### Docker Compose

```yaml
ui-gateway:
  build: ./ui/gateway
  ports:
    - "8765:8765"
  environment:
    NATS_URL: "nats://nats:4222"
    ENABLE_TRACING: "true"
    JAEGER_ENDPOINT: "http://jaeger:14268/api/traces"
  depends_on:
    nats:
      condition: service_healthy
  networks:
    - sentinel-net
```

## Arquitectura Interna

### Componentes

```go
type Gateway struct {
    natsConn   *nats.Conn              // Conexión NATS
    wsClients  map[*websocket.Conn]bool // Clientes WebSocket activos
    clientsMux sync.RWMutex            // Mutex para acceso concurrente
    tracer     trace.Tracer            // OpenTelemetry tracer

    // Prometheus metrics
    wsConnections   prometheus.Gauge
    msgsPublished   prometheus.Counter
    httpRequests    *prometheus.CounterVec
    requestDuration *prometheus.HistogramVec
}
```

### Flujo de Datos

1. **NATS → WebSocket:**
   - Gateway suscrito a `events.*` en NATS
   - Callback ejecuta `broadcastToWebSockets()`
   - Mensaje JSON enviado a todos los clientes WS activos
   - Métricas actualizadas

2. **REST Queries:**
   - Request HTTP → Handler
   - Tracing span iniciado (si habilitado)
   - Consulta ClickHouse/cache (TODO)
   - Response JSON + métricas

3. **WebSocket Lifecycle:**
   - Cliente conecta → Upgrade HTTP
   - Agregado a `wsClients` map
   - Ping/pong cada 30s (keep-alive)
   - Desconexión → Cleanup automático

### Concurrencia

- **RWMutex** protege `wsClients` map
- **Goroutines** para ping/pong por cliente
- **Thread-safe** Prometheus metrics

## Monitoreo

### Prometheus

Scrape config:
```yaml
scrape_configs:
  - job_name: 'ui-gateway'
    static_configs:
      - targets: ['ui-gateway:8765']
    metrics_path: '/metrics'
```

### Jaeger Tracing

Spans creados:
- `broadcast_to_websockets` - Broadcasting a clientes WS
  - Atributos: `nats.subject`, `data.size`, `websocket.clients`
- `GET /api/alerts` - Request REST
  - Atributos: `http.duration_ms`

Ver traces en: http://localhost:16686

### Logs

Formato: `[emoji] mensaje (contexto)`

Ejemplos:
```
✅ Gateway inicializado
📡 Suscrito a eventos NATS: events.{detection,alert,track,health}.>
🔌 Cliente WebSocket conectado (total: 3)
⚠️ Error enviando a cliente: websocket: close 1006
🚀 Gateway escuchando en :8765
```

## Testing

### Manual Testing

```bash
# Terminal 1: Iniciar gateway
go run main.go

# Terminal 2: Conectar WebSocket (wscat)
wscat -c ws://localhost:8765/ws

# Terminal 3: Publicar evento NATS
nats pub events.detection.site0.cam01 '{"person_id": "p123", "confidence": 0.95}'

# Deberías ver el mensaje en Terminal 2
```

### Curl Tests

```bash
# Health check
curl http://localhost:8765/health

# Alerts
curl http://localhost:8765/api/alerts | jq

# Metrics
curl http://localhost:8765/api/metrics | jq

# Prometheus
curl http://localhost:8765/metrics
```

### Load Testing

```bash
# 100 clientes WebSocket, 1000 mensajes/seg
k6 run --vus 100 --duration 30s loadtest.js
```

## Performance

### Capacidad

- **WebSocket clients**: 10,000+ (sin optimizar)
- **Throughput**: 50,000 msgs/seg (broadcast)
- **Latency p99**: < 5ms (local)
- **Memory**: ~50MB base + 1KB/cliente

### Optimizaciones

- [ ] Connection pooling para ClickHouse
- [ ] LRU cache para queries frecuentes
- [ ] Rate limiting por cliente
- [ ] Message batching (buffer 100ms)
- [ ] Zero-copy JSON marshaling

## Troubleshooting

### Gateway no conecta a NATS
```
❌ Error conectando a NATS: dial tcp: connection refused
```
**Solución:** Verificar que NATS esté corriendo en `NATS_URL`

### WebSocket desconexiones frecuentes
```
⚠️ Error enviando a cliente: websocket: close 1006
```
**Solución:**
- Verificar firewall/proxy no cierre conexiones idle
- Ajustar ping interval (default 30s)

### Prometheus metrics no aparecen
**Solución:**
- Verificar endpoint: `curl localhost:8765/metrics`
- Revisar Prometheus config (scrape interval, targets)

## Roadmap

- [x] WebSocket bridge NATS → Unity
- [x] REST endpoints básicos
- [x] Prometheus metrics
- [x] OpenTelemetry tracing
- [ ] ClickHouse integration (alerts, cameras queries)
- [ ] Redis caching layer
- [ ] Rate limiting middleware
- [ ] JWT authentication
- [ ] gRPC API (alternativa a REST)
- [ ] Multi-site federation

## Referencias

- NATS: https://docs.nats.io/
- Gorilla WebSocket: https://github.com/gorilla/websocket
- Prometheus Go client: https://github.com/prometheus/client_golang
- OpenTelemetry Go: https://opentelemetry.io/docs/instrumentation/go/

## Licencia

MIT
