# NEXUS Stack - NATS JetStream Configuration

## Overview

This directory contains the production-hardened NATS server configuration with JetStream enabled for durable message streaming.

**Version**: 1.1.0 (Stack F1 - Hardening Phase)
**Updated**: 2025-10-19

## Files

- `nats-server.conf` - Main NATS server configuration
- `jetstream-init.json` - Stream and consumer definitions
- `init-jetstream.sh` - Initialization script
- `README.md` - This file

## Architecture

### Accounts

1. **NEXUS** (Main production account)
   - JetStream enabled (1.5GB memory, 15GB file storage)
   - Users: nexus_gateway, alert_engine, storage_sink, detection_engine, edge_device
   - Permissions: Role-based access control per service

2. **$SYS** (System/Admin account)
   - Monitoring and administration
   - User: admin

3. **MONITORING** (Metrics account)
   - Read-only access to events and health
   - User: prometheus
   - Imports streams from NEXUS account

### Streams

| Stream Name         | Subjects            | Max Messages | Max Size | Retention | Storage |
|---------------------|---------------------|--------------|----------|-----------|---------|
| EVENTS_DETECTION    | events.detection.>  | 1M           | 5GB      | 7 days    | file    |
| EVENTS_ALERT        | events.alert.>      | 500K         | 2GB      | 30 days   | file    |
| EVENTS_TRACK        | events.track.>      | 500K         | 3GB      | 3 days    | file    |
| HEALTH              | health.>            | 100K         | 500MB    | 1 day     | file    |
| COMMANDS            | cmd.>               | 50K          | 100MB    | 1 hour    | memory  |

### Consumers

| Stream              | Consumer        | Purpose                    | AckWait | MaxDeliver | MaxAckPending |
|---------------------|-----------------|----------------------------|---------|------------|---------------|
| EVENTS_DETECTION    | alert_engine    | Process detections         | 30s     | 5          | 1000          |
| EVENTS_DETECTION    | storage_sink    | Store detections           | 60s     | 10         | 5000          |
| EVENTS_ALERT        | storage_sink    | Store alerts               | 60s     | 10         | 5000          |
| EVENTS_ALERT        | dashboard       | Real-time dashboard alerts | 15s     | 3          | 100           |
| EVENTS_TRACK        | storage_sink    | Store tracking data        | 60s     | 10         | 5000          |
| HEALTH              | monitoring      | Health metrics             | 30s     | 3          | 1000          |
| HEALTH              | dashboard       | Service health display     | 10s     | 2          | 50            |

## Setup

### Prerequisites

```bash
# Install jq (JSON processor)
sudo apt-get install jq

# Install NATS CLI (optional but recommended)
curl -sf https://binaries.nats.dev/nats-io/nats/v2@latest | sh
```

### Initialize JetStream

```bash
# Make init script executable
chmod +x deploy/compose/nats/init-jetstream.sh

# Run initialization (assumes NATS is running on localhost:4222)
./deploy/compose/nats/init-jetstream.sh

# Or specify custom NATS URL
./deploy/compose/nats/init-jetstream.sh nats://nats:4222 nexus_gateway nexus_gw_2025_temp
```

### Verify Setup

```bash
# List all streams
nats stream list --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp

# Check stream info
nats stream info EVENTS_DETECTION --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp

# List consumers for a stream
nats consumer list EVENTS_DETECTION --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp

# Monitor stream in real-time
nats stream view EVENTS_DETECTION --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp
```

### Monitor via HTTP

```bash
# Server info
curl http://localhost:8222/varz

# JetStream stats
curl http://localhost:8222/jsz

# Connections
curl http://localhost:8222/connz

# Stream stats
curl http://localhost:8222/jsz?streams=true
```

## Configuration Changes from Baseline

### Server Level
- ✅ Renamed server from `sentinel-site0-nats` to `nexus-site0-nats`
- ✅ Increased `max_connections` from 1000 to 2000
- ✅ Increased `max_subscriptions` from 10000 to 20000
- ✅ Increased `max_pending` from 128MB to 256MB
- ✅ Increased JetStream `max_memory_store` from 1GB to 2GB
- ✅ Increased JetStream `max_file_store` from 10GB to 20GB
- ✅ Added `write_deadline: "10s"` for reliability

### Account Level
- ✅ Renamed account from `SENTINEL` to `NEXUS`
- ✅ Added granular permissions per service (alert_engine, storage_sink, detection_engine, edge_device)
- ✅ Added MONITORING account for Prometheus
- ✅ Configured stream exports/imports between accounts
- ✅ Replaced placeholder passwords (TODO: Replace with NKeys in Stack F1 Task 4)

### JetStream Level
- ✅ Defined 5 production streams with clear purposes
- ✅ Defined 7 durable consumers with specific configurations
- ✅ Added flow control and heartbeat for reliability
- ✅ Configured proper retention policies (limits-based)
- ✅ Set appropriate AckWait and MaxDeliver per use case

### Security (Stack F1 Tasks)
- ⏳ TLS/mTLS configuration prepared but disabled (Task 4)
- ⏳ NKeys authentication prepared but not implemented (Task 4)
- ⏳ Temporary passwords in use (will be replaced in Task 4)
- ✅ Role-based permissions per service

## Performance Tuning

### High Throughput Services
- `storage_sink`: max_ack_pending=5000 (handles bulk writes)
- `alert_engine`: max_ack_pending=1000 (moderate throughput)

### Low Latency Services
- `dashboard`: ack_wait=10-15s, deliver_policy=last_per_subject (real-time)
- `monitoring`: ack_wait=30s, deliver_policy=last_per_subject (metrics)

### Reliability
- All consumers have `flow_control: true` and `idle_heartbeat` enabled
- Detection stream has 7-day retention for replay/debugging
- Alert stream has 30-day retention for compliance

## Security Notes

### Current State (Development)
- Basic username/password authentication
- No TLS encryption
- Temporary passwords (marked with `_temp` suffix)
- Default authorization for development convenience

### Production Roadmap (Stack F1 Task 4)
- [ ] Replace passwords with NKeys authentication
- [ ] Enable TLS for all connections
- [ ] Generate and configure certificates (self-signed for dev, Let's Encrypt for prod)
- [ ] Remove default authorization
- [ ] Implement mTLS for inter-service communication
- [ ] Store credentials in secure vault (HashiCorp Vault or similar)

## Troubleshooting

### Streams not appearing

```bash
# Check if JetStream is enabled
nats server info --server=nats://localhost:4222 --user=admin --password=nexus_admin_2025_temp

# Check account permissions
nats account info --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp
```

### Consumers not processing messages

```bash
# Check consumer status
nats consumer info EVENTS_DETECTION alert_engine --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp

# Check for unacknowledged messages
nats stream view EVENTS_DETECTION --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp
```

### High memory/disk usage

```bash
# Check JetStream usage
curl http://localhost:8222/jsz?streams=true&consumers=true | jq

# Purge old messages if needed
nats stream purge EVENTS_DETECTION --server=nats://localhost:4222 --user=nexus_gateway --password=nexus_gw_2025_temp
```

## Next Steps

1. ✅ **Task 2 Complete**: JetStream configuration hardened
2. **Task 3**: Migrate alert_engine to use JetStream consumers (see [crates/nexus-gateway/](../../../crates/nexus-gateway/))
3. **Task 4**: Activate TLS + NKeys authentication
4. **Task 5**: Close CORS in ui/gateway
5. **Task 6**: Unify Prometheus/OpenTelemetry metrics

## References

- [NATS JetStream Documentation](https://docs.nats.io/nats-concepts/jetstream)
- [NATS CLI Documentation](https://docs.nats.io/running-a-nats-service/nats_admin/nats_cli)
- [Stack F1 Plan](../../../ui/NEXUS_PARALLEL_PLAN.yaml)
- [Week 0 Baseline](../../../NEXUS_BASELINE_WEEK0.md)
- [Weekly Report](../../../WEEKLY_REPORT_WEEK0.md)
