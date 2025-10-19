# 📋 Sentinel Contracts v1

**Protobuf schemas para el sistema Sentinel**

---

## 📦 Schemas Disponibles

| Schema | Descripción | Publisher | NATS Subject |
|--------|-------------|-----------|--------------|
| `frame_key.proto` | Identificador único de frame | - | - |
| `detection.proto` | Detecciones de objetos | hailo_edge_infer | `events.detection.<site>.<cam>` |
| `track3d.proto` | Tracks 3D con Kalman | jetson_tracker | `events.track3d.<site>.<cam>` |
| `alert.proto` | Alertas de amenazas | alert_engine | `events.alert.<site>` |
| `mapdelta.proto` | Deltas de mapa 3D | map_unit | `map.delta.<site>` |
| `command.proto` | Comandos a nodos | api_gateway | `cmd.edge.*`, `cmd.drone.*` |
| `health.proto` | Health checks | todos los nodos | `health.<node_id>` |

---

## 🔧 Generación de Bindings

### Requisitos

```bash
# Protobuf compiler
sudo apt install -y protobuf-compiler

# Python tools
pip install grpcio-tools mypy-protobuf

# Rust tools
cargo install protobuf-codegen

# Go tools
go install google.golang.org/protobuf/cmd/protoc-gen-go@latest

# TypeScript tools (opcional)
npm install -g protoc-gen-ts
```

### Generar todos los lenguajes

```bash
cd contracts/
make all
```

### Generar solo un lenguaje

```bash
make python     # Solo Python
make rust       # Solo Rust
make go         # Solo Go
make typescript # Solo TypeScript
```

### Validar schemas

```bash
make validate
```

### Limpiar generados

```bash
make clean
```

---

## 📚 Uso

### Python

```python
from contracts.gen.python import detection_pb2, track3d_pb2

# Crear detección
det = detection_pb2.Detection(
    key=detection_pb2.FrameKey(
        site_id="site0",
        cam_id="cam_001",
        ts_ms=1697500000000
    ),
    cls="person",
    conf=0.92,
    x=100, y=200, w=50, h=150,
    X=5.2, Y=0.1, Z=10.5
)

# Serializar
data = det.SerializeToString()

# Deserializar
det2 = detection_pb2.Detection()
det2.ParseFromString(data)
```

### Rust

```rust
use sentinel_contracts::detection::Detection;
use sentinel_contracts::frame_key::FrameKey;

// Crear detección
let det = Detection {
    key: Some(FrameKey {
        site_id: "site0".to_string(),
        cam_id: "cam_001".to_string(),
        ts_ms: 1697500000000,
        seq: 0,
    }),
    cls: "person".to_string(),
    conf: 0.92,
    x: 100.0,
    y: 200.0,
    w: 50.0,
    h: 150.0,
    X: Some(5.2),
    Y: Some(0.1),
    Z: Some(10.5),
    ..Default::default()
};

// Serializar
let bytes = det.write_to_bytes()?;
```

### Go

```go
import (
    pb "sentinel/contracts/gen/go"
)

// Crear detección
det := &pb.Detection{
    Key: &pb.FrameKey{
        SiteId: "site0",
        CamId:  "cam_001",
        TsMs:   1697500000000,
    },
    Cls:  "person",
    Conf: 0.92,
    X:    100.0,
    Y:    200.0,
    W:    50.0,
    H:    150.0,
    X_3D: proto.Float32(5.2),
    Y_3D: proto.Float32(0.1),
    Z_3D: proto.Float32(10.5),
}

// Serializar
data, err := proto.Marshal(det)
```

---

## 📊 Tamaño de Mensajes (Estimado)

| Mensaje | Campos | Tamaño Típico | Batch (10x) |
|---------|--------|---------------|-------------|
| Detection | ~15 | ~120 bytes | ~1.2 KB |
| Track3D | ~25 | ~250 bytes | ~2.5 KB |
| Alert | ~15 | ~300 bytes | - |
| MapDelta (TSDF) | - | ~10-50 KB | - |
| Health | ~10 | ~150 bytes | - |
| Command | ~8 | ~100 bytes | - |

---

## 🔄 Versionado

**Versión actual**: `v1`

Política de compatibilidad:
- ✅ Agregar campos opcionales → compatible
- ✅ Agregar enums → compatible (con unknown)
- ❌ Remover campos → **breaking change**
- ❌ Cambiar tipos → **breaking change**

Para breaking changes:
1. Crear `v2/` en paralelo
2. Mantener `v1` por ≥ 6 meses
3. Deprecar explícitamente

---

## 📋 NATS Subject Standard

### Events

```
events.detection.<site_id>.<cam_id>      # Detecciones
events.track3d.<site_id>.<cam_id>        # Tracks 3D
events.alert.<site_id>                   # Alertas
```

### Map Updates

```
map.delta.<site_id>                      # Deltas de mapa
```

### Commands

```
cmd.edge.<site_id>.<cam_id>              # Comandos a edge
cmd.drone.<site_id>.<drone_id>           # Comandos a drones
```

### Health

```
health.<node_id>                         # Heartbeats
```

### Wildcards

```
events.detection.site0.*                 # Todas las cámaras de site0
events.detection.site0.cam_001           # Solo cam_001
events.detection.>                       # Todas las detecciones
```

---

## 🧪 Testing

```bash
# Generar schemas de test
make python

# Test Python
python -c "
from contracts.gen.python import detection_pb2
det = detection_pb2.Detection()
det.cls = 'person'
print(f'Detection class: {det.cls}')
"
```

---

## 📦 Empaquetado

```bash
# Crear paquete distribuible
make package

# Resultado:
# sentinel-contracts-v1.tar.gz
```

---

## 🔗 Referencias

- [Protocol Buffers v3](https://protobuf.dev/)
- [NATS JetStream](https://docs.nats.io/nats-concepts/jetstream)
- [Sentinel Architecture](../docs/ARCHITECTURE.md)

---

*Última actualización: 2025-10-16*
