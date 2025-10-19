# 📚 Sentinel Documentation Index

Complete documentation for the Sentinel surveillance system.

---

## 🚀 Getting Started

Start here for quick deployment and overview.

### [README.md](../README.md)
**Main project overview**
- System architecture
- Quick start guide
- Feature list
- Technology stack
- Performance metrics

**Audience:** Everyone
**Priority:** ⭐⭐⭐ Essential

---

## 📖 User Guides

### [DEPLOYMENT.md](DEPLOYMENT.md)
**Complete deployment guide**
- Prerequisites & requirements
- One-command deployment
- Service-by-service setup
- Configuration examples
- Troubleshooting
- Production deployment
- Scaling strategies

**Audience:** DevOps, System Administrators
**Priority:** ⭐⭐⭐ Essential

### [IMPLEMENTATION_GUIDE.md](IMPLEMENTATION_GUIDE.md)
**Deep technical implementation details**
- Architecture layers
- Core services deep dive
- Alert engine algorithms
- Database schema
- Protobuf contracts
- Unity integration
- Extension points
- Performance tuning

**Audience:** Developers, Software Engineers
**Priority:** ⭐⭐ Recommended

---

## 🏗️ Architecture

### [ARCHITECTURE.md](../ARCHITECTURE.md)
**System architecture documentation**
- Component diagram
- Data flow
- Technology choices
- Design decisions
- Scaling patterns

**Audience:** Architects, Technical Leads
**Priority:** ⭐⭐ Recommended

### [MIGRATION_INVENTORY.md](../MIGRATION_INVENTORY.md)
**Legacy system baseline**
- Current system inventory
- Gaps analysis
- Migration path
- Baseline metrics
- Feature comparison

**Audience:** Project Managers, Architects
**Priority:** ⭐ Reference

---

## 🔒 Security

### [SECURITY.md](../SECURITY.md)
**Security considerations and best practices**
- Authentication methods
- Encryption (TLS/mTLS)
- Network isolation
- Secrets management
- RBAC policies
- Security checklist

**Audience:** Security Engineers, DevOps
**Priority:** ⭐⭐⭐ Essential

---

## 📦 Component Documentation

### Edge Services

#### Hailo Edge Inference
**Location:** `edge/hailo_edge_infer/`
**Language:** Rust
**Purpose:** Real-time object detection from RTSP cameras

**Key Files:**
- `src/main.rs` - Entry point (181 lines)
- `src/video.rs` - RTSP capture
- `src/infer.rs` - YOLO inference
- `src/config.rs` - Configuration

**Documentation:** Inline code comments + README.md

---

#### Jetson Tracker
**Location:** `edge/jetson_tracker/`
**Language:** Rust
**Purpose:** 3D Kalman tracking with ReID
**Status:** In development

---

### Core Services

#### Alert Engine
**Location:** `core/alert_engine/`
**Language:** Go
**Purpose:** Threat detection from 3D tracks

**Key Files:**
- `cmd/alert-engine/main.go` (560 lines)
- `alert_config.yaml` - Configuration

**Alerts Implemented:**
1. Loitering detection
2. Intrusion zone detection
3. Crowd density analysis
4. Running detection
5. Erratic movement detection

**Documentation:** See [IMPLEMENTATION_GUIDE.md](IMPLEMENTATION_GUIDE.md#alert-engine)

---

#### Storage Sink
**Location:** `core/storage_sink/`
**Language:** Go
**Purpose:** Persist events to ClickHouse

**Key Files:**
- `cmd/storage-sink/main.go` (418 lines)
- `storage_config.yaml` - Configuration

**Features:**
- Batch inserts (1000 rows)
- Auto-retry logic
- Multiple table support

**Documentation:** See [IMPLEMENTATION_GUIDE.md](IMPLEMENTATION_GUIDE.md#storage-sink)

---

### UI

#### Unity Dashboard
**Location:** `ui/unity_dashboard/`
**Language:** C# (Unity)
**Purpose:** Real-time operational dashboard

**Key Components:**
- `NatsWebSocketClient.cs` - NATS integration
- `GrpcApiClient.cs` - API client
- Generated protobuf bindings (7 files)

**Status:** NATS client complete, screens in development

---

### Infrastructure

#### Protobuf Contracts
**Location:** `contracts/`
**Purpose:** Strongly-typed message definitions

**Schemas (7):**
- `frame_key.proto` - Frame identifier
- `detection.proto` - Object detection
- `track3d.proto` - 3D track
- `alert.proto` - Threat alert
- `mapdelta.proto` - Map update
- `health.proto` - System health
- `command.proto` - Control commands

**Generated Bindings:**
- Python: `gen/python/`
- Go: `gen/go/`
- C#: `gen/csharp/`

**Build:** `make all` in contracts directory

---

#### Database Schema
**Location:** `deploy/compose/storage/clickhouse/init.sql`
**Database:** ClickHouse

**Tables (4):**
- `detections` - Raw detections (30 day TTL)
- `tracks` - 3D tracks (90 day TTL)
- `alerts` - Alerts (180 day TTL)
- `health_metrics` - Health data (14 day TTL)

**Materialized Views (4):**
- `detection_rate_1m` - Per-minute aggregation
- `active_tracks_1m` - Active tracks
- `alert_summary_1h` - Hourly alerts
- `node_performance_5m` - Performance metrics

**Documentation:** See [IMPLEMENTATION_GUIDE.md](IMPLEMENTATION_GUIDE.md#database-schema)

---

## 🛠️ Operations

### Monitoring

**Prometheus:**
- Endpoint: `http://localhost:9090`
- Config: `deploy/compose/observability.yml`

**Grafana:**
- Endpoint: `http://localhost:3000`
- Credentials: admin/sentinel123
- Dashboards: TBD

**Key Metrics:**
```promql
rate(sentinel_detections_total[1m])
rate(nats_in_msgs[5m])
histogram_quantile(0.95, sentinel_batch_size_bucket)
```

**Documentation:** See [DEPLOYMENT.md](DEPLOYMENT.md#monitoring--operations)

---

### Logging

**NATS Logs:**
```bash
docker logs -f sentinel-nats
```

**ClickHouse Logs:**
```bash
docker logs -f sentinel-clickhouse
```

**Application Logs:**
- Alert Engine: stdout/stderr (JSON format)
- Storage Sink: stdout/stderr (JSON format)
- Edge Services: stdout/stderr (tracing format)

---

### Backup & Recovery

**ClickHouse Backup:**
```bash
docker exec sentinel-clickhouse clickhouse-client --query \
  "BACKUP DATABASE sentinel TO Disk('backups', 'backup.zip')"
```

**MinIO Backup:**
```bash
mc mirror sentinel-minio/video-clips /backup/minio/
```

**Documentation:** See [DEPLOYMENT.md](DEPLOYMENT.md#backup--recovery)

---

## 🔧 Development

### Building Services

**Edge (Rust):**
```bash
cd edge/hailo_edge_infer
cargo build --release
```

**Core (Go):**
```bash
cd core/alert_engine
go build ./cmd/alert-engine
```

**Protobuf:**
```bash
cd contracts
make all
```

**Documentation:** See [IMPLEMENTATION_GUIDE.md](IMPLEMENTATION_GUIDE.md#extension-points)

---

### Testing

**Unit Tests:**
```bash
# Rust
cargo test

# Go
go test ./...
```

**Integration Tests:**
```bash
./scripts/test_pipeline.sh
```

**Load Tests:**
```bash
nats bench events.detection.site0.cam01 --msgs=60000 --pub=10
```

---

### Code Style

**Rust:**
- Format: `cargo fmt`
- Lint: `cargo clippy`

**Go:**
- Format: `go fmt ./...`
- Lint: `golangci-lint run`

**C#:**
- Unity coding standards
- .editorconfig rules

---

## 📁 Repository Structure

```
sentinel/
├── README.md                    # Main overview
├── ARCHITECTURE.md              # Architecture docs
├── SECURITY.md                  # Security guide
├── MIGRATION_INVENTORY.md       # Legacy baseline
├── start_sentinel.sh            # Quick start script
│
├── contracts/                   # Protobuf contracts
│   ├── proto/                   # Schema definitions
│   ├── gen/                     # Generated bindings
│   └── Makefile                 # Build automation
│
├── edge/                        # Edge services (Rust)
│   ├── hailo_edge_infer/        # Object detection
│   ├── jetson_tracker/          # 3D tracking
│   ├── map_unit/                # 3D mapping
│   └── edge_agent/              # Policy enforcement
│
├── core/                        # Core services (Go)
│   ├── alert_engine/            # Threat detection
│   ├── storage_sink/            # Data persistence
│   ├── api_gateway/             # API layer (TBD)
│   └── federation/              # Multi-site (TBD)
│
├── ui/                          # User interfaces
│   └── unity_dashboard/         # Unity dashboard
│
├── deploy/                      # Deployment configs
│   ├── compose/                 # Docker Compose files
│   └── helm/                    # Kubernetes charts
│
├── docs/                        # Documentation
│   ├── INDEX.md                 # This file
│   ├── DEPLOYMENT.md            # Deployment guide
│   ├── IMPLEMENTATION_GUIDE.md  # Developer guide
│   └── archive/                 # Old documentation
│
└── tools/                       # Utility scripts
    └── bridges/                 # ROS2-NATS bridges
```

---

## 🆘 Support & Resources

### Internal Resources
- Documentation: `docs/`
- Code comments: Inline in source files
- Configuration examples: `*.yaml` files

### External Resources
- **NATS.io:** https://docs.nats.io/
- **ClickHouse:** https://clickhouse.com/docs/
- **Unity:** https://docs.unity3d.com/
- **Rust:** https://doc.rust-lang.org/
- **Go:** https://go.dev/doc/

### Getting Help
1. Check documentation in `docs/`
2. Review code comments
3. Search archive for historical context
4. Contact team lead

---

## 📝 Documentation Standards

### File Naming
- Use UPPERCASE for root-level docs (README.md)
- Use Title Case for guides (Implementation_Guide.md)
- Use lowercase for code docs (api.md)

### Structure
1. Title with emoji
2. Brief description
3. Table of contents (if >500 lines)
4. Main content
5. See also / References

### Code Examples
- Always include working examples
- Show both commands and expected output
- Include error handling examples

---

## 🔄 Changelog

**v1.0 (2025-10-17):**
- Initial production-ready release
- 7,200+ lines of code
- 6 core services implemented
- Complete deployment automation

**v0.4 (2025-10-16):**
- Migration baseline established
- Architecture defined
- Protobuf contracts created

---

## 📌 Quick Reference

| Task | Command | Documentation |
|------|---------|---------------|
| Deploy system | `./start_sentinel.sh` | [DEPLOYMENT.md](DEPLOYMENT.md) |
| Build edge service | `cargo build --release` | [IMPLEMENTATION_GUIDE.md](IMPLEMENTATION_GUIDE.md) |
| Generate protobuf | `make all` | [Contracts README](../contracts/README.md) |
| View logs | `docker logs -f <container>` | [DEPLOYMENT.md](DEPLOYMENT.md#monitoring--operations) |
| Run tests | `cargo test` / `go test ./...` | [IMPLEMENTATION_GUIDE.md](IMPLEMENTATION_GUIDE.md#testing) |
| Check health | `curl localhost:8222/varz` | [DEPLOYMENT.md](DEPLOYMENT.md#infrastructure-services) |

---

**Last Updated:** 2025-10-17
**Maintained By:** Development Team
**Version:** 1.0
