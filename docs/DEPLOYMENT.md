# 🚀 Sentinel Deployment Guide

Complete guide for deploying the Sentinel surveillance system.

---

## Quick Start (5 Minutes)

### Prerequisites
- Docker & Docker Compose installed
- 8GB+ RAM available
- Ports available: 4222, 8222, 8123, 9000, 9001, 6333, 3000, 9090

### One-Command Deployment
```bash
cd /path/to/sentinel
./start_sentinel.sh
```

**What it does:**
1. Creates `sentinel` Docker network
2. Starts NATS JetStream (messaging)
3. Starts ClickHouse (time-series DB)
4. Starts MinIO (object storage)
5. Starts Qdrant (vector DB)
6. Starts Prometheus (metrics)
7. Starts Grafana (dashboards)

**Expected output:**
```
==================================
🛡️  SENTINEL SYSTEM STARTUP
==================================

✓ Docker found
✓ Network created
✓ NATS started
✓ NATS health check passed
✓ ClickHouse started
...
✅ Sentinel infrastructure is UP!
```

---

## Infrastructure Services

### 1. NATS JetStream
**Purpose:** Message broker for all events

**Ports:**
- 4222: Client connections
- 8222: HTTP monitoring

**Verify:**
```bash
curl http://localhost:8222/varz
docker logs sentinel-nats
```

**Subscribe to events:**
```bash
# Install NATS CLI
curl -sf https://binaries.nats.dev/nats-io/natscli/nats@latest | sh

# Subscribe to all events
nats sub "events.>"

# Publish test
nats pub events.test.foo "Hello"
```

### 2. ClickHouse
**Purpose:** Time-series database for detections, tracks, alerts

**Ports:**
- 8123: HTTP API
- 9000: Native protocol

**Credentials:**
- User: `sentinel`
- Password: `sentinel123`
- Database: `sentinel`

**Verify:**
```bash
curl http://localhost:8123/ping
docker exec sentinel-clickhouse clickhouse-client --query "SHOW TABLES FROM sentinel"
```

**Tables:**
- `detections` - Raw object detections (30 day TTL)
- `tracks` - 3D Kalman tracks (90 day TTL)
- `alerts` - Threat alerts (180 day TTL)
- `health_metrics` - System health (14 day TTL)

**Query example:**
```bash
docker exec sentinel-clickhouse clickhouse-client --query \
  "SELECT count(*) FROM sentinel.detections WHERE timestamp >= now() - INTERVAL 1 HOUR"
```

### 3. MinIO
**Purpose:** S3-compatible object storage for video clips

**Ports:**
- 9000: API
- 9001: Web console

**Credentials:**
- User: `sentinel`
- Password: `sentinel123`

**Access:**
- Console: http://localhost:9001

**Buckets:**
- `video-clips` - Video segments
- `snapshots` - Image snapshots
- `models` - ML models

### 4. Qdrant
**Purpose:** Vector database for ReID embeddings

**Ports:**
- 6333: HTTP API
- 6334: gRPC API

**Verify:**
```bash
curl http://localhost:6333/health
```

### 5. Prometheus
**Purpose:** Metrics collection and alerting

**Port:** 9090

**Access:** http://localhost:9090

**Metrics scraped:**
- Node exporter (system metrics)
- NATS server (message stats)
- Application metrics (custom)

### 6. Grafana
**Purpose:** Visualization dashboards

**Port:** 3000

**Credentials:**
- User: `admin`
- Password: `sentinel123`

**Access:** http://localhost:3000

**Dashboards:**
- Edge Performance
- Alert Dashboard
- System Health
- NATS Throughput

---

## Core Services

### Alert Engine
**Purpose:** Process tracks and generate threat alerts

**Build:**
```bash
cd core/alert_engine
go build ./cmd/alert-engine
```

**Run:**
```bash
./alert-engine --config alert_config.yaml
```

**Config:** `core/alert_engine/alert_config.yaml`
```yaml
nats_url: nats://localhost:4222
site_id: site0
check_interval: 1s
track_timeout: 5s
rules:
  loitering:
    enabled: true
    max_speed: 0.5  # m/s
    min_duration: 30  # seconds
  intrusion_zones:
    - name: "restricted_area"
      enabled: true
      type: sphere
      center: [0, 0, 0]
      radius: 5.0
  crowd_density:
    enabled: true
    max_density: 5  # people/m²
```

**Alert Types:**
- LOITERING - Slow movement in small area
- INTRUSION - Entry into restricted zones
- CROWD_DENSITY - Too many people in area
- RUNNING - High-speed movement
- ERRATIC_MOVEMENT - Suspicious behavior

### Storage Sink
**Purpose:** Persist all events to ClickHouse

**Build:**
```bash
cd core/storage_sink
go build ./cmd/storage-sink
```

**Run:**
```bash
./storage-sink --config storage_config.yaml
```

**Config:** `core/storage_sink/storage_config.yaml`
```yaml
nats_url: nats://localhost:4222
clickhouse_addr: localhost:9000
clickhouse_db: sentinel
clickhouse_user: sentinel
clickhouse_pass: sentinel123
batch_size: 1000
flush_interval: 5s
```

**Features:**
- Batch inserts for performance
- Auto-retry on failure
- Separate buffers for detections/tracks/alerts
- Metrics export

---

## Edge Services

### Hailo Edge Inference
**Purpose:** Real-time object detection from RTSP cameras

**Build:**
```bash
cd edge/hailo_edge_infer
cargo build --release
```

**Run:**
```bash
./target/release/hailo_edge_infer \
  --config hailo_config.toml \
  --site-id site0 \
  --cam-id cam01 \
  --rtsp-url rtsp://camera/stream \
  --nats-url nats://localhost:4222
```

**Config:** `edge/hailo_edge_infer/hailo_config.toml`
```toml
site_id = "site0"
model_path = "models/yolov8s.onnx"

[[cameras]]
cam_id = "cam01"
rtsp_url = "rtsp://admin:password@192.168.1.10/stream"
```

**Output:** Publishes to `events.detection.<site>.<cam>`

### Jetson Tracker (Optional)
**Purpose:** 3D Kalman tracking with ReID

**Build:**
```bash
cd edge/jetson_tracker
cargo build --release
```

---

## Monitoring & Operations

### Check System Health
```bash
# All containers
docker ps | grep sentinel

# Logs
docker logs -f sentinel-nats
docker logs -f sentinel-clickhouse

# Resource usage
docker stats sentinel-nats sentinel-clickhouse
```

### NATS Monitoring
```bash
# Server info
curl http://localhost:8222/varz

# Connections
curl http://localhost:8222/connz

# Subscriptions
curl http://localhost:8222/subsz
```

### ClickHouse Queries
```bash
# Recent detections
docker exec sentinel-clickhouse clickhouse-client --query \
  "SELECT * FROM sentinel.detections ORDER BY timestamp DESC LIMIT 10"

# Detection rate (last hour)
docker exec sentinel-clickhouse clickhouse-client --query \
  "SELECT toStartOfMinute(timestamp) as minute, count() as detections
   FROM sentinel.detections
   WHERE timestamp >= now() - INTERVAL 1 HOUR
   GROUP BY minute ORDER BY minute"

# Active alerts
docker exec sentinel-clickhouse clickhouse-client --query \
  "SELECT * FROM sentinel.alerts WHERE resolved = 0 ORDER BY timestamp DESC"
```

### Prometheus Queries
Access http://localhost:9090 and use:
```promql
# NATS message rate
rate(nats_messages_total[5m])

# ClickHouse query duration
histogram_quantile(0.95, rate(clickhouse_query_duration_seconds_bucket[5m]))

# System CPU
100 - (avg by (instance) (rate(node_cpu_seconds_total{mode="idle"}[5m])) * 100)
```

---

## Troubleshooting

### NATS Won't Start
```bash
# Check logs
docker logs sentinel-nats

# Remove and restart
docker stop sentinel-nats
docker rm sentinel-nats
./start_sentinel.sh
```

### ClickHouse Connection Failed
```bash
# Check if ready
docker logs sentinel-clickhouse | grep "Ready for connections"

# Manual connection test
docker exec sentinel-clickhouse clickhouse-client --query "SELECT 1"

# Reinitialize
docker stop sentinel-clickhouse
docker rm sentinel-clickhouse
docker volume rm sentinel_clickhouse_data
./start_sentinel.sh
```

### Storage Sink Not Inserting
```bash
# Check logs
./storage-sink --config storage_config.yaml -v

# Verify ClickHouse tables exist
docker exec sentinel-clickhouse clickhouse-client --query "SHOW TABLES FROM sentinel"

# Check NATS connection
nats sub "events.>"
```

### High Memory Usage
```bash
# Check per container
docker stats

# Limit ClickHouse memory
docker update --memory=4g sentinel-clickhouse

# Clean old data
docker exec sentinel-clickhouse clickhouse-client --query \
  "OPTIMIZE TABLE sentinel.detections FINAL"
```

---

## Production Deployment

### Hardware Requirements

**Minimum (Single Site):**
- CPU: 8 cores
- RAM: 16GB
- Disk: 500GB SSD
- Network: 1Gbps

**Recommended (Multi-Camera):**
- CPU: 16+ cores
- RAM: 32GB
- Disk: 2TB NVMe SSD
- Network: 10Gbps

**Edge Devices:**
- Jetson AGX Orin: 32GB RAM, 275 TOPS
- Hailo-8: 26 TOPS INT8

### Security Checklist
- [ ] Change default passwords
- [ ] Enable TLS/mTLS for NATS
- [ ] Configure ClickHouse authentication
- [ ] Set up firewall rules
- [ ] Enable Grafana HTTPS
- [ ] Implement RBAC policies
- [ ] Rotate credentials regularly
- [ ] Enable audit logging

### High Availability
```bash
# Run 3 NATS nodes in cluster
docker run -d --name nats-1 nats -cluster nats://0.0.0.0:6222 -routes nats://nats-2:6222,nats://nats-3:6222
docker run -d --name nats-2 nats -cluster nats://0.0.0.0:6222 -routes nats://nats-1:6222,nats://nats-3:6222
docker run -d --name nats-3 nats -cluster nats://0.0.0.0:6222 -routes nats://nats-1:6222,nats://nats-2:6222

# ClickHouse replication (configure in config.xml)
# MinIO distributed mode (4+ nodes)
```

### Backup & Recovery
```bash
# Backup ClickHouse
docker exec sentinel-clickhouse clickhouse-client --query \
  "BACKUP DATABASE sentinel TO Disk('backups', 'sentinel_backup.zip')"

# Backup MinIO
mc mirror sentinel-minio/video-clips /backup/minio/

# Backup Qdrant
docker exec sentinel-qdrant curl -X POST http://localhost:6333/snapshots
```

---

## Scaling

### Horizontal Scaling (Multi-Site)
```yaml
# site1.yml
services:
  nats:
    command: ["-js", "--cluster", "nats://site0-nats:6222"]

  alert-engine:
    environment:
      - SITE_ID=site1
```

### Vertical Scaling (Resource Limits)
```yaml
services:
  clickhouse:
    deploy:
      resources:
        limits:
          cpus: '8'
          memory: 16G
```

---

## Next Steps

1. **Deploy Edge Services**
   - Build Rust binaries
   - Configure cameras
   - Deploy to Jetson/Hailo

2. **Configure Alerts**
   - Define intrusion zones
   - Set loitering thresholds
   - Configure notifications

3. **Set Up Monitoring**
   - Import Grafana dashboards
   - Configure Prometheus alerts
   - Set up log aggregation

4. **Install Unity UI**
   - Install Unity 2022.3 LTS
   - Open `ui/unity_dashboard`
   - Build standalone executable

---

**For complete implementation details, see:**
- Architecture: `ARCHITECTURE.md`
- Implementation: `docs/IMPLEMENTATION_GUIDE.md`
- Security: `SECURITY.md`
- API Reference: `docs/API_REFERENCE.md`
