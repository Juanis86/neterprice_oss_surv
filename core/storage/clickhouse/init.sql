-- ClickHouse Init Schema for Sentinel
-- ======================================

CREATE DATABASE IF NOT EXISTS sentinel;

USE sentinel;

-- ========================================
-- Detections Table (Time-Series)
-- ========================================
CREATE TABLE IF NOT EXISTS detections (
    -- Frame key
    site_id String,
    cam_id String,
    ts DateTime64(3),
    seq UInt64,

    -- Detection
    detection_id String,
    cls String,
    conf Float32,

    -- 2D bbox
    x Float32,
    y Float32,
    w Float32,
    h Float32,

    -- 3D position (optional)
    X Nullable(Float32),
    Y Nullable(Float32),
    Z Nullable(Float32),

    -- Dimensions
    width_m Nullable(Float32),
    height_m Nullable(Float32),
    depth_m Nullable(Float32),

    -- Metadata
    inserted_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(ts)
ORDER BY (site_id, cam_id, ts, detection_id)
TTL ts + INTERVAL 30 DAY;

-- ========================================
-- Tracks Table (Time-Series)
-- ========================================
CREATE TABLE IF NOT EXISTS tracks (
    -- Frame key
    site_id String,
    cam_id String,
    ts DateTime64(3),
    seq UInt64,

    -- Track
    track_id String,
    cls String,
    status String,  -- TENTATIVE, CONFIRMED, LOST

    -- 3D Kalman state
    X Float32,
    Y Float32,
    Z Float32,
    Vx Float32,
    Vy Float32,
    Vz Float32,

    -- Covariance (serialized)
    pos_cov Array(Float32),

    -- ReID
    reid_sim Nullable(Float32),

    -- 2D bbox
    bbox_x Float32,
    bbox_y Float32,
    bbox_w Float32,
    bbox_h Float32,
    conf Float32,

    -- Track metadata
    age UInt32,
    hits UInt32,
    time_since_update UInt32,

    -- Map validation
    on_ground Nullable(UInt8),
    dist_to_ground Nullable(Float32),

    -- Metadata
    inserted_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(ts)
ORDER BY (site_id, cam_id, track_id, ts)
TTL ts + INTERVAL 30 DAY;

-- ========================================
-- Alerts Table
-- ========================================
CREATE TABLE IF NOT EXISTS alerts (
    -- Frame key
    site_id String,
    cam_id String,
    ts DateTime64(3),

    -- Alert
    alert_id String,
    type String,  -- FIGHT, THEFT, INTRUSION, etc.
    severity Float32,
    track_id Nullable(String),
    zone String,

    -- 3D position
    X Nullable(Float32),
    Y Nullable(Float32),
    Z Nullable(Float32),

    -- Description
    description String,
    rule_id String,
    confidence Float32,

    -- Actions
    recommended_actions Array(String),

    -- Evidence URIs
    evidence_uris Array(String),

    -- Timestamps
    created_at DateTime64(3),
    inserted_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(created_at)
ORDER BY (site_id, created_at, alert_id)
TTL created_at + INTERVAL 90 DAY;

-- ========================================
-- Map Deltas Table
-- ========================================
CREATE TABLE IF NOT EXISTS map_deltas (
    site_id String,
    cam_id String,
    ts DateTime64(3),

    -- Delta
    delta_type String,  -- TSDF_PATCH, SEMANTIC_UPDATE, etc.
    bbox_min Array(Float32),  -- [x_min, y_min, z_min]
    bbox_max Array(Float32),  -- [x_max, y_max, z_max]
    map_version UInt64,
    compression String,  -- NONE, GZIP, ZSTD

    -- Payload (reference to MinIO)
    payload_uri String,
    payload_size_bytes UInt64,

    -- Metadata
    inserted_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(ts)
ORDER BY (site_id, map_version, ts)
TTL ts + INTERVAL 7 DAY;

-- ========================================
-- Health Metrics Table
-- ========================================
CREATE TABLE IF NOT EXISTS health_metrics (
    node_id String,
    node_type String,  -- HAILO_INFER, JETSON_TRACKER, etc.
    status String,     -- HEALTHY, DEGRADED, UNHEALTHY, OFFLINE
    ts DateTime64(3),

    uptime_secs UInt64,

    -- Metrics (key-value)
    metric_name String,
    metric_value Float32,

    -- Metadata
    version String,
    inserted_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(ts)
ORDER BY (node_id, ts, metric_name)
TTL ts + INTERVAL 7 DAY;

-- ========================================
-- Commands Table (Audit Log)
-- ========================================
CREATE TABLE IF NOT EXISTS commands (
    cmd_id String,
    cmd_type String,
    target_node String,
    params String,  -- JSON
    priority String,
    issued_by String,

    -- Response
    status String,  -- ACCEPTED, IN_PROGRESS, COMPLETED, FAILED, TIMEOUT
    result Nullable(String),
    error Nullable(String),

    -- Timestamps
    created_at DateTime64(3),
    completed_at Nullable(DateTime64(3)),
    inserted_at DateTime DEFAULT now()
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(created_at)
ORDER BY (target_node, created_at, cmd_id)
TTL created_at + INTERVAL 90 DAY;

-- ========================================
-- Materialized Views for Analytics
-- ========================================

-- Detection counts per camera per minute
CREATE MATERIALIZED VIEW IF NOT EXISTS detections_per_minute
ENGINE = SummingMergeTree()
PARTITION BY toYYYYMM(ts_minute)
ORDER BY (site_id, cam_id, cls, ts_minute)
AS SELECT
    site_id,
    cam_id,
    cls,
    toStartOfMinute(ts) AS ts_minute,
    count() AS detection_count
FROM detections
GROUP BY site_id, cam_id, cls, ts_minute;

-- Alert counts per hour
CREATE MATERIALIZED VIEW IF NOT EXISTS alerts_per_hour
ENGINE = SummingMergeTree()
PARTITION BY toYYYYMM(ts_hour)
ORDER BY (site_id, type, ts_hour)
AS SELECT
    site_id,
    type,
    toStartOfHour(created_at) AS ts_hour,
    count() AS alert_count,
    avg(severity) AS avg_severity
FROM alerts
GROUP BY site_id, type, ts_hour;

-- Track activity per minute
CREATE MATERIALIZED VIEW IF NOT EXISTS tracks_per_minute
ENGINE = SummingMergeTree()
PARTITION BY toYYYYMM(ts_minute)
ORDER BY (site_id, cam_id, ts_minute)
AS SELECT
    site_id,
    cam_id,
    toStartOfMinute(ts) AS ts_minute,
    uniq(track_id) AS unique_tracks,
    count() AS track_updates
FROM tracks
WHERE status = 'CONFIRMED'
GROUP BY site_id, cam_id, ts_minute;

-- ========================================
-- Indexes for faster queries
-- ========================================

-- Index for track_id lookups
ALTER TABLE tracks ADD INDEX IF NOT EXISTS idx_track_id track_id TYPE bloom_filter GRANULARITY 1;

-- Index for alert types
ALTER TABLE alerts ADD INDEX IF NOT EXISTS idx_alert_type type TYPE set(0) GRANULARITY 1;

-- Index for detection classes
ALTER TABLE detections ADD INDEX IF NOT EXISTS idx_detection_cls cls TYPE set(0) GRANULARITY 1;

-- ========================================
-- Success message
-- ========================================
SELECT 'Sentinel ClickHouse schema initialized successfully!' AS message;
