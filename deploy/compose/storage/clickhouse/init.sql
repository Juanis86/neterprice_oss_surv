-- Sentinel ClickHouse Schema
-- Time-series database for detections, tracks, and alerts

CREATE DATABASE IF NOT EXISTS sentinel;

USE sentinel;

-- Detections table: raw object detections from edge inference
CREATE TABLE IF NOT EXISTS detections (
    site_id String,
    cam_id String,
    timestamp DateTime64(3),
    detection_id String,
    cls String,
    conf Float32,
    x Float32,
    y Float32,
    w Float32,
    h Float32,
    X Float32,
    Y Float32,
    Z Float32,
    attrs Map(String, String),
    ingestion_time DateTime64(3) DEFAULT now64(3)
) ENGINE = MergeTree()
PARTITION BY toYYYYMMDD(timestamp)
ORDER BY (site_id, cam_id, timestamp, detection_id)
TTL timestamp + INTERVAL 30 DAY  -- Retain for 30 days
SETTINGS index_granularity = 8192;

-- Tracks table: 3D Kalman-filtered object tracks
CREATE TABLE IF NOT EXISTS tracks (
    site_id String,
    cam_id String,
    timestamp DateTime64(3),
    track_id String,
    cls String,
    X Float32,
    Y Float32,
    Z Float32,
    Vx Float32,
    Vy Float32,
    Vz Float32,
    bbox_x Float32,
    bbox_y Float32,
    bbox_w Float32,
    bbox_h Float32,
    conf Float32,
    status String,  -- TENTATIVE, CONFIRMED, LOST
    age UInt32,
    hits UInt32,
    time_since_update UInt32,
    reid_sim Float32,
    on_ground UInt8,
    dist_to_ground Float32,
    attrs Map(String, String),
    ingestion_time DateTime64(3) DEFAULT now64(3)
) ENGINE = MergeTree()
PARTITION BY toYYYYMMDD(timestamp)
ORDER BY (site_id, cam_id, timestamp, track_id)
TTL timestamp + INTERVAL 90 DAY  -- Retain for 90 days
SETTINGS index_granularity = 8192;

-- Alerts table: threat detection alerts
CREATE TABLE IF NOT EXISTS alerts (
    alert_id String,
    site_id String,
    timestamp DateTime64(3),
    severity String,  -- LOW, MEDIUM, HIGH, CRITICAL
    alert_type String,
    description String,
    zone_id String,
    track_ids Array(String),
    evidence_urls Array(String),
    acknowledged UInt8 DEFAULT 0,
    acknowledged_by String,
    acknowledged_at Nullable(DateTime64(3)),
    resolved UInt8 DEFAULT 0,
    resolved_at Nullable(DateTime64(3)),
    metadata Map(String, String),
    ingestion_time DateTime64(3) DEFAULT now64(3)
) ENGINE = MergeTree()
PARTITION BY toYYYYMMDD(timestamp)
ORDER BY (site_id, timestamp, severity, alert_id)
TTL timestamp + INTERVAL 180 DAY  -- Retain for 180 days
SETTINGS index_granularity = 8192;

-- Health metrics table: system health monitoring
CREATE TABLE IF NOT EXISTS health_metrics (
    site_id String,
    node_id String,
    timestamp DateTime64(3),
    node_type String,  -- edge_infer, tracker, core_service
    status String,     -- HEALTHY, DEGRADED, UNHEALTHY
    cpu_percent Float32,
    memory_mb Float32,
    fps Float32,
    latency_ms Float32,
    error_count UInt32,
    metadata Map(String, String),
    ingestion_time DateTime64(3) DEFAULT now64(3)
) ENGINE = MergeTree()
PARTITION BY toYYYYMMDD(timestamp)
ORDER BY (site_id, node_id, timestamp)
TTL timestamp + INTERVAL 14 DAY  -- Retain for 14 days
SETTINGS index_granularity = 8192;

-- Materialized views for analytics

-- Detection rate per camera (1-minute aggregation)
CREATE MATERIALIZED VIEW IF NOT EXISTS detection_rate_1m
ENGINE = SummingMergeTree()
PARTITION BY toYYYYMMDD(minute_ts)
ORDER BY (site_id, cam_id, minute_ts)
AS SELECT
    site_id,
    cam_id,
    toStartOfMinute(timestamp) AS minute_ts,
    count(*) AS detection_count,
    avg(conf) AS avg_confidence
FROM detections
GROUP BY site_id, cam_id, minute_ts;

-- Active tracks per camera (1-minute aggregation)
CREATE MATERIALIZED VIEW IF NOT EXISTS active_tracks_1m
ENGINE = ReplacingMergeTree()
PARTITION BY toYYYYMMDD(minute_ts)
ORDER BY (site_id, cam_id, minute_ts, track_id)
AS SELECT
    site_id,
    cam_id,
    toStartOfMinute(timestamp) AS minute_ts,
    track_id,
    any(status) AS status,
    max(timestamp) AS last_seen
FROM tracks
WHERE status = 'CONFIRMED'
GROUP BY site_id, cam_id, minute_ts, track_id;

-- Alert summary per hour
CREATE MATERIALIZED VIEW IF NOT EXISTS alert_summary_1h
ENGINE = SummingMergeTree()
PARTITION BY toYYYYMMDD(hour_ts)
ORDER BY (site_id, hour_ts, severity)
AS SELECT
    site_id,
    toStartOfHour(timestamp) AS hour_ts,
    severity,
    count(*) AS alert_count,
    countIf(acknowledged = 1) AS acknowledged_count,
    countIf(resolved = 1) AS resolved_count
FROM alerts
GROUP BY site_id, hour_ts, severity;

-- Performance metrics per node (5-minute aggregation)
CREATE MATERIALIZED VIEW IF NOT EXISTS node_performance_5m
ENGINE = AggregatingMergeTree()
PARTITION BY toYYYYMMDD(period_ts)
ORDER BY (site_id, node_id, period_ts)
AS SELECT
    site_id,
    node_id,
    toStartOfFiveMinute(timestamp) AS period_ts,
    avgState(cpu_percent) AS avg_cpu,
    avgState(memory_mb) AS avg_memory,
    avgState(fps) AS avg_fps,
    avgState(latency_ms) AS avg_latency,
    sumState(error_count) AS total_errors
FROM health_metrics
GROUP BY site_id, node_id, period_ts;

-- Indexes for common queries
-- Detection lookup by time range and camera
CREATE INDEX IF NOT EXISTS idx_detections_time ON detections(timestamp) TYPE minmax GRANULARITY 1;

-- Track lookup by track_id
CREATE INDEX IF NOT EXISTS idx_tracks_id ON tracks(track_id) TYPE bloom_filter GRANULARITY 1;

-- Alert lookup by severity and resolution status
CREATE INDEX IF NOT EXISTS idx_alerts_severity ON alerts(severity, resolved) TYPE set(10) GRANULARITY 1;

-- Health status lookup
CREATE INDEX IF NOT EXISTS idx_health_status ON health_metrics(status) TYPE set(5) GRANULARITY 1;

-- Grant permissions
GRANT SELECT, INSERT ON sentinel.* TO sentinel;

-- Create user for read-only analytics
CREATE USER IF NOT EXISTS analytics IDENTIFIED WITH plaintext_password BY 'analytics123';
GRANT SELECT ON sentinel.* TO analytics;

-- Optimization settings
ALTER TABLE detections MODIFY SETTING max_compress_block_size = 1048576;
ALTER TABLE tracks MODIFY SETTING max_compress_block_size = 1048576;
ALTER TABLE alerts MODIFY SETTING max_compress_block_size = 1048576;
