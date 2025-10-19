/// Hailo Edge Infer - RTSP Video Ingest + YOLO Detection
///
/// This component:
/// 1. Connects to RTSP camera stream
/// 2. Runs YOLO inference (Hailo-8 accelerated in production)
/// 3. Publishes detections to NATS: events.detection.<site>.<cam>
/// 4. Publishes health metrics: health.hailo.<node>

use anyhow::{Context, Result};
use async_nats::Client;
use clap::Parser;
use sentinel_contracts::{Detection, FrameKey};
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::Arc;
use std::time::{SystemTime, UNIX_EPOCH};
use tracing::{error, info, warn};

mod config;
mod infer;
mod video;

use config::HailoConfig;
use infer::YoloInferenceEngine;
use video::RtspCapture;

#[derive(Parser, Debug)]
#[command(author, version, about = "Hailo Edge Inference Node", long_about = None)]
struct Args {
    /// Configuration file path
    #[arg(short, long, default_value = "hailo_config.toml")]
    config: String,

    /// Site ID
    #[arg(long, env = "SENTINEL_SITE_ID")]
    site_id: Option<String>,

    /// Camera ID
    #[arg(long, env = "SENTINEL_CAM_ID")]
    cam_id: Option<String>,

    /// RTSP URL
    #[arg(long, env = "RTSP_URL")]
    rtsp_url: Option<String>,

    /// NATS server URL
    #[arg(long, env = "NATS_URL", default_value = "nats://localhost:4222")]
    nats_url: String,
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

    info!("🚀 Starting Hailo Edge Infer v{}", env!("CARGO_PKG_VERSION"));

    // Load configuration
    let mut config = HailoConfig::load(&args.config)?;

    // Override with CLI args
    if let Some(site_id) = args.site_id {
        config.site_id = site_id;
    }
    if let Some(cam_id) = args.cam_id {
        config.cam_id = cam_id;
    }
    if let Some(rtsp_url) = args.rtsp_url {
        config.rtsp_url = rtsp_url;
    }

    info!(
        "📹 Camera: {}/{}, RTSP: {}",
        config.site_id, config.cam_id, config.rtsp_url
    );

    // Connect to NATS
    info!("🔌 Connecting to NATS at {}", args.nats_url);
    let nats_client = async_nats::connect(&args.nats_url)
        .await
        .context("Failed to connect to NATS")?;

    info!("✅ Connected to NATS");

    // Initialize inference engine
    info!("🧠 Initializing YOLO inference engine...");
    let inference_engine = YoloInferenceEngine::new(&config.model_path)?;
    info!("✅ Inference engine ready");

    // Initialize video capture
    info!("📹 Opening RTSP stream...");
    let mut capture = RtspCapture::new(&config.rtsp_url)?;
    info!("✅ Video capture started");

    // Frame sequence counter
    let seq_counter = Arc::new(AtomicU64::new(0));

    // Main processing loop
    info!("🔄 Starting processing loop...");
    loop {
        match process_frame(
            &mut capture,
            &inference_engine,
            &nats_client,
            &config,
            &seq_counter,
        )
        .await
        {
            Ok(_) => {}
            Err(e) => {
                error!("Error processing frame: {:#}", e);
                tokio::time::sleep(tokio::time::Duration::from_millis(100)).await;
            }
        }
    }
}

async fn process_frame(
    capture: &mut RtspCapture,
    engine: &YoloInferenceEngine,
    nats: &Client,
    config: &HailoConfig,
    seq_counter: &Arc<AtomicU64>,
) -> Result<()> {
    // Capture frame
    let frame = capture.read_frame()?;

    let seq = seq_counter.fetch_add(1, Ordering::SeqCst);
    let now_ms = SystemTime::now()
        .duration_since(UNIX_EPOCH)?
        .as_millis() as i64;

    // Run inference
    let detections = engine.detect(&frame)?;

    info!(
        "Frame {} - Detected {} objects",
        seq,
        detections.len()
    );

    // Publish each detection to NATS
    for (idx, det) in detections.iter().enumerate() {
        let mut frame_key = FrameKey::new();
        frame_key.site_id = config.site_id.clone();
        frame_key.cam_id = config.cam_id.clone();
        frame_key.ts_ms = now_ms;
        frame_key.seq = seq;

        let mut detection = Detection::new();
        detection.key = protobuf::MessageField::some(frame_key);
        detection.detection_id = format!("{}_{}_{}_{}", config.site_id, config.cam_id, seq, idx);
        detection.cls = det.class.clone();
        detection.conf = det.confidence;
        detection.x = det.bbox.x;
        detection.y = det.bbox.y;
        detection.w = det.bbox.w;
        detection.h = det.bbox.h;

        // Serialize and publish
        let payload = detection
            .write_to_bytes()
            .context("Failed to serialize detection")?;

        let subject = format!("events.detection.{}.{}", config.site_id, config.cam_id);
        nats.publish(subject, payload.into())
            .await
            .context("Failed to publish detection")?;
    }

    Ok(())
}
