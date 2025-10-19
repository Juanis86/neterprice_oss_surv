/// Jetson Tracker - 3D Multi-Object Tracking with Kalman + ReID
///
/// This component:
/// 1. Subscribes to detections from NATS: events.detection.<site>.<cam>
/// 2. Projects 2D detections to 3D using camera calibration
/// 3. Tracks objects in 3D using OC-SORT (Kalman + ReID)
/// 4. Publishes tracks to NATS: events.track3d.<site>.<cam>
/// 5. Publishes map deltas: map.delta.<site>.<cam>

use anyhow::{Context, Result};
use async_nats::{Client, Subscriber};
use clap::Parser;
use futures::StreamExt;
use nalgebra::{Matrix3, Matrix4, Vector3, Vector4};
use sentinel_contracts::{Detection, FrameKey, Track3D as Track3DMsg};
use std::collections::HashMap;
use std::sync::Arc;
use tokio::sync::Mutex;
use tracing::{debug, error, info, warn};

mod kalman3d;
mod ocsort;
mod reid;

use ocsort::{Detection3D, OCSORTTracker, Track3D};
use reid::ReIDExtractor;

#[derive(Parser, Debug)]
#[command(author, version, about = "Jetson 3D Tracker", long_about = None)]
struct Args {
    /// Site ID
    #[arg(long, env = "SENTINEL_SITE_ID")]
    site_id: String,

    /// Camera ID
    #[arg(long, env = "SENTINEL_CAM_ID")]
    cam_id: String,

    /// NATS server URL
    #[arg(long, env = "NATS_URL", default_value = "nats://localhost:4222")]
    nats_url: String,

    /// ReID model path
    #[arg(long, default_value = "/models/osnet_x1_0.onnx")]
    reid_model: String,

    /// Camera intrinsics: fx,fy,cx,cy
    #[arg(long, value_delimiter = ',')]
    intrinsics: Vec<f32>,

    /// Camera extrinsics (4x4 matrix, row-major)
    #[arg(long, value_delimiter = ',')]
    extrinsics: Option<Vec<f32>>,

    /// Target FPS for tracking
    #[arg(long, default_value = "30")]
    fps: u32,
}

/// Camera calibration
struct CameraCalibration {
    intrinsics: Matrix3<f32>,
    extrinsics: Matrix4<f32>,
}

impl CameraCalibration {
    fn new(intrinsics: &[f32], extrinsics: Option<&[f32]>) -> Result<Self> {
        if intrinsics.len() != 4 {
            anyhow::bail!("Intrinsics must be [fx, fy, cx, cy]");
        }

        let fx = intrinsics[0];
        let fy = intrinsics[1];
        let cx = intrinsics[2];
        let cy = intrinsics[3];

        #[rustfmt::skip]
        let intrinsics = Matrix3::new(
            fx,  0.0, cx,
            0.0, fy,  cy,
            0.0, 0.0, 1.0,
        );

        let extrinsics = if let Some(ext) = extrinsics {
            if ext.len() != 16 {
                anyhow::bail!("Extrinsics must be 4x4 matrix (16 values)");
            }
            Matrix4::from_row_slice(ext)
        } else {
            Matrix4::identity() // Camera at origin
        };

        Ok(Self {
            intrinsics,
            extrinsics,
        })
    }

    /// Project 2D detection to 3D using assumed height
    fn project_to_3d(&self, x: f32, y: f32, w: f32, h: f32, assumed_height: f32) -> Vector3<f32> {
        // Use bottom center of bbox (feet position)
        let u = x + w / 2.0;
        let v = y + h;

        // Inverse of camera intrinsics
        let fx = self.intrinsics[(0, 0)];
        let fy = self.intrinsics[(1, 1)];
        let cx = self.intrinsics[(0, 2)];
        let cy = self.intrinsics[(1, 2)];

        // Assume object is on ground plane (y = 0 in world)
        // and use bbox height to estimate depth
        let depth = (assumed_height * fy) / h; // Simple pinhole model

        // Back-project to 3D camera coordinates
        let x_cam = (u - cx) * depth / fx;
        let y_cam = (v - cy) * depth / fy;
        let z_cam = depth;

        // Transform to world coordinates
        let p_cam = Vector4::new(x_cam, y_cam, z_cam, 1.0);
        let p_world = self.extrinsics * p_cam;

        Vector3::new(p_world[0], p_world[1], p_world[2])
    }
}

/// Tracking state
struct TrackerState {
    tracker: OCSORTTracker,
    reid_extractor: Option<ReIDExtractor>,
    calibration: CameraCalibration,
    frame_count: u64,
}

#[tokio::main]
async fn main() -> Result<()> {
    // Initialize tracing
    tracing_subscriber::fmt()
        .with_env_filter(
            tracing_subscriber::EnvFilter::try_from_default_env()
                .unwrap_or_else(|_| tracing_subscriber::EnvFilter::new("info")),
        )
        .json()
        .init();

    let args = Args::parse();

    info!("🚀 Starting Jetson Tracker v{}", env!("CARGO_PKG_VERSION"));
    info!("📹 Tracking: {}/{}", args.site_id, args.cam_id);

    // Connect to NATS
    info!("🔌 Connecting to NATS at {}", args.nats_url);
    let nats_client = async_nats::connect(&args.nats_url)
        .await
        .context("Failed to connect to NATS")?;
    info!("✅ Connected to NATS");

    // Initialize ReID extractor
    let reid_extractor = match ReIDExtractor::new(&args.reid_model) {
        Ok(extractor) => {
            info!("✅ ReID model loaded");
            Some(extractor)
        }
        Err(e) => {
            warn!("Failed to load ReID model: {:#}, continuing without ReID", e);
            None
        }
    };

    // Initialize camera calibration
    let calibration = CameraCalibration::new(
        &args.intrinsics,
        args.extrinsics.as_deref(),
    )?;
    info!("✅ Camera calibration loaded");

    // Initialize tracker
    let dt = 1.0 / args.fps as f32;
    let tracker = OCSORTTracker::new(dt);
    info!("✅ OC-SORT tracker initialized (dt={:.3}s)", dt);

    // Create tracker state
    let state = Arc::new(Mutex::new(TrackerState {
        tracker,
        reid_extractor,
        calibration,
        frame_count: 0,
    }));

    // Subscribe to detections
    let subject = format!("events.detection.{}.{}", args.site_id, args.cam_id);
    info!("📥 Subscribing to: {}", subject);

    let mut subscriber = nats_client.subscribe(subject).await?;

    info!("🔄 Starting tracking loop...");

    // Main tracking loop
    while let Some(msg) = subscriber.next().await {
        match process_detection(
            msg.payload.clone(),
            &nats_client,
            &state,
            &args.site_id,
            &args.cam_id,
        )
        .await
        {
            Ok(_) => {}
            Err(e) => {
                error!("Error processing detection: {:#}", e);
            }
        }
    }

    Ok(())
}

async fn process_detection(
    payload: bytes::Bytes,
    nats: &Client,
    state: &Arc<Mutex<TrackerState>>,
    site_id: &str,
    cam_id: &str,
) -> Result<()> {
    // Deserialize detection
    let detection: Detection =
        protobuf::Message::parse_from_bytes(&payload).context("Failed to parse detection")?;

    // Group detections by frame (accumulate until timeout or next frame)
    // For simplicity, process each detection immediately
    // In production, buffer detections from same frame

    let mut state_lock = state.lock().await;
    state_lock.frame_count += 1;

    // Project 2D detection to 3D
    let assumed_height = match detection.cls.as_str() {
        "person" => 1.7,      // Average person height
        "car" => 1.5,         // Average car height
        "bicycle" => 1.2,
        "motorcycle" => 1.0,
        _ => 1.5,
    };

    let pos_3d = state_lock.calibration.project_to_3d(
        detection.x,
        detection.y,
        detection.w,
        detection.h,
        assumed_height,
    );

    debug!(
        "Detection {} at 2D({:.1}, {:.1}) -> 3D({:.2}, {:.2}, {:.2})",
        detection.cls, detection.x, detection.y, pos_3d.x, pos_3d.y, pos_3d.z
    );

    // Create 3D detection
    let det_3d = Detection3D {
        position: pos_3d,
        class: detection.cls.clone(),
        confidence: detection.conf,
        feature: None, // Extract ReID feature if needed
        bbox_2d: Some((detection.x, detection.y, detection.w, detection.h)),
    };

    // Update tracker
    let tracks = state_lock.tracker.update(vec![det_3d]);

    info!(
        "Frame {} - {} active tracks",
        state_lock.frame_count,
        tracks.len()
    );

    // Publish tracks to NATS
    for track in tracks {
        let track_msg = create_track_message(
            track,
            site_id,
            cam_id,
            state_lock.frame_count,
        );

        let payload = track_msg
            .write_to_bytes()
            .context("Failed to serialize track")?;

        let subject = format!("events.track3d.{}.{}", site_id, cam_id);
        nats.publish(subject, payload.into()).await?;
    }

    Ok(())
}

fn create_track_message(
    track: &Track3D,
    site_id: &str,
    cam_id: &str,
    frame_seq: u64,
) -> Track3DMsg {
    let mut msg = Track3DMsg::new();

    // Frame key
    let mut key = FrameKey::new();
    key.site_id = site_id.to_string();
    key.cam_id = cam_id.to_string();
    key.ts_ms = chrono::Utc::now().timestamp_millis();
    key.seq = frame_seq;
    msg.key = protobuf::MessageField::some(key);

    // Track info
    msg.track_id = track.id.clone();
    msg.cls = track.class.clone();

    // 3D position
    let pos = track.position();
    msg.X = pos.x;
    msg.Y = pos.y;
    msg.Z = pos.z;

    // Velocity
    let vel = track.velocity();
    msg.Vx = vel.x;
    msg.Vy = vel.y;
    msg.Vz = vel.z;

    // Covariance (flatten 3x3 matrix)
    let cov = track.kalman.position_covariance();
    msg.pos_cov = vec![
        cov[(0, 0)],
        cov[(0, 1)],
        cov[(0, 2)],
        cov[(1, 0)],
        cov[(1, 1)],
        cov[(1, 2)],
        cov[(2, 0)],
        cov[(2, 1)],
        cov[(2, 2)],
    ];

    // ReID feature
    if let Some(feat) = track.latest_feature() {
        msg.reid_feature = feat.clone();
        msg.reid_sim = Some(1.0); // Self-similarity
    }

    // Status
    msg.status = match track.state {
        ocsort::TrackState::Tentative => "tentative".to_string(),
        ocsort::TrackState::Confirmed => "confirmed".to_string(),
        ocsort::TrackState::Lost => "lost".to_string(),
        ocsort::TrackState::Deleted => "deleted".to_string(),
    };

    // Metadata
    msg.metadata.insert("hits".to_string(), track.hits.to_string());
    msg.metadata.insert("age".to_string(), track.age.to_string());
    msg.metadata
        .insert("time_since_update".to_string(), track.time_since_update.to_string());

    msg
}
