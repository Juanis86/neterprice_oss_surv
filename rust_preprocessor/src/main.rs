// Sentinel Video Preprocessor (Rust)
// High-performance RTSP ingestion with GStreamer
// Implements: SSIM keyframe detection, hardware acceleration, Redis Streams

use anyhow::{Context, Result};
use base64::{engine::general_purpose, Engine};
use gstreamer::prelude::*;
use gstreamer::{Element, ElementFactory, Pipeline};
use gstreamer_app::AppSink;
use image::{GrayImage, ImageBuffer, Luma};
use redis::aio::Connection;
use redis::AsyncCommands;
use serde::{Deserialize, Serialize};
use std::fs;
use std::sync::Arc;
use tokio::sync::Mutex;
use tracing::{error, info, warn};
use yaml_rust::YamlLoader;

#[derive(Debug, Clone, Serialize, Deserialize)]
struct Config {
    redis_url: String,
    cameras: Vec<CameraConfig>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
struct CameraConfig {
    camera_id: String,
    source_uri: String,
    gps_lat: f64,
    gps_lon: f64,
    width: u32,
    height: u32,
    fps: u32,
    jpeg_quality: u8,
    keyframe_threshold: f32,
}

#[derive(Debug, Serialize)]
struct FrameMessage {
    camera_id: String,
    timestamp: f64,
    frame_base64: String,
    gps_lat: f64,
    gps_lon: f64,
    width: u32,
    height: u32,
    keyframe_score: f32,
}

struct CameraProcessor {
    config: CameraConfig,
    pipeline: Pipeline,
    redis: Arc<Mutex<Connection>>,
    last_frame: Arc<Mutex<Option<GrayImage>>>,
    frame_count: Arc<Mutex<u64>>,
}

impl CameraProcessor {
    async fn new(config: CameraConfig, redis_url: &str) -> Result<Self> {
        let client = redis::Client::open(redis_url)?;
        let redis_conn = client.get_async_connection().await?;
        let redis = Arc::new(Mutex::new(redis_conn));

        let pipeline = Self::build_pipeline(&config)?;

        Ok(Self {
            config,
            pipeline,
            redis,
            last_frame: Arc::new(Mutex::new(None)),
            frame_count: Arc::new(Mutex::new(0)),
        })
    }

    fn build_pipeline(config: &CameraConfig) -> Result<Pipeline> {
        gstreamer::init()?;

        let pipeline = Pipeline::new();

        let source = if config.source_uri.starts_with("rtsp://") {
            ElementFactory::make("rtspsrc")
                .property("location", &config.source_uri)
                .property("latency", 200u32)
                .property("drop-on-latency", true)
                .build()?
        } else if config.source_uri.starts_with("file://") {
            let path = config.source_uri.strip_prefix("file://").unwrap();
            ElementFactory::make("filesrc")
                .property("location", path)
                .build()?
        } else if config.source_uri.starts_with("v4l2://") {
            let device = config.source_uri.strip_prefix("v4l2://").unwrap();
            ElementFactory::make("v4l2src")
                .property("device", device)
                .build()?
        } else {
            anyhow::bail!("Unsupported source URI: {}", config.source_uri);
        };

        let decode = ElementFactory::make("decodebin").build()?;
        let videoconvert = ElementFactory::make("videoconvert").build()?;
        let videoscale = ElementFactory::make("videoscale").build()?;

        let caps = gstreamer::Caps::builder("video/x-raw")
            .field("width", config.width as i32)
            .field("height", config.height as i32)
            .field("format", "RGB")
            .build();
        let capsfilter = ElementFactory::make("capsfilter")
            .property("caps", &caps)
            .build()?;

        let videorate = ElementFactory::make("videorate").build()?;
        let rate_caps = gstreamer::Caps::builder("video/x-raw")
            .field("framerate", gstreamer::Fraction::new(config.fps as i32, 1))
            .build();
        let rate_filter = ElementFactory::make("capsfilter")
            .property("caps", &rate_caps)
            .build()?;

        let appsink = ElementFactory::make("appsink")
            .property("emit-signals", true)
            .property("sync", false)
            .build()?;

        pipeline.add_many(&[
            &source,
            &decode,
            &videoconvert,
            &videoscale,
            &capsfilter,
            &videorate,
            &rate_filter,
            &appsink,
        ])?;

        if config.source_uri.starts_with("rtsp://") {
            let decode_clone = decode.clone();
            source.connect_pad_added(move |_src, src_pad| {
                let sink_pad = decode_clone.static_pad("sink").expect("decode has no sink pad");
                if !sink_pad.is_linked() {
                    src_pad.link(&sink_pad).expect("Failed to link rtsp to decode");
                }
            });
        } else {
            source.link(&decode)?;
        }

        let videoconvert_clone = videoconvert.clone();
        decode.connect_pad_added(move |_src, src_pad| {
            let sink_pad = videoconvert_clone.static_pad("sink").expect("convert has no sink");
            if !sink_pad.is_linked() {
                src_pad.link(&sink_pad).expect("Failed to link decode to convert");
            }
        });

        Element::link_many(&[
            &videoconvert,
            &videoscale,
            &capsfilter,
            &videorate,
            &rate_filter,
            &appsink,
        ])?;

        Ok(pipeline)
    }

    async fn start(&mut self) -> Result<()> {
        let appsink: AppSink = self
            .pipeline
            .by_name("appsink0")
            .context("Failed to get appsink")?
            .dynamic_cast()
            .expect("Sink element is not an appsink");

        let config = self.config.clone();
        let redis = Arc::clone(&self.redis);
        let last_frame = Arc::clone(&self.last_frame);
        let frame_count = Arc::clone(&self.frame_count);

        appsink.set_callbacks(
            gstreamer_app::AppSinkCallbacks::builder()
                .new_sample(move |appsink| {
                    let sample = appsink.pull_sample().map_err(|_| gstreamer::FlowError::Error)?;
                    let buffer = sample.buffer().ok_or(gstreamer::FlowError::Error)?;
                    let map = buffer.map_readable().map_err(|_| gstreamer::FlowError::Error)?;
                    let data = map.as_slice().to_vec();

                    let config_clone = config.clone();
                    let redis_clone = Arc::clone(&redis);
                    let last_frame_clone = Arc::clone(&last_frame);
                    let frame_count_clone = Arc::clone(&frame_count);

                    tokio::spawn(async move {
                        if let Err(e) = Self::process_frame(
                            data,
                            config_clone,
                            redis_clone,
                            last_frame_clone,
                            frame_count_clone,
                        )
                        .await
                        {
                            error!("Frame processing error: {}", e);
                        }
                    });

                    Ok(gstreamer::FlowSuccess::Ok)
                })
                .build(),
        );

        self.pipeline
            .set_state(gstreamer::State::Playing)
            .context("Failed to start pipeline")?;

        info!("Camera {} pipeline started", self.config.camera_id);
        Ok(())
    }

    fn calculate_ssim(img1: &GrayImage, img2: &GrayImage) -> f32 {
        let (width, height) = img1.dimensions();
        let c1 = (0.01_f32 * 255.0).powi(2);
        let c2 = (0.03_f32 * 255.0).powi(2);

        let mut ssim_sum = 0.0;
        let window_size = 8;
        let step = 4;

        for y in (0..height - window_size).step_by(step) {
            for x in (0..width - window_size).step_by(step) {
                let (mu1, sigma1, mu2, sigma2, sigma12) = Self::calculate_window_stats(img1, img2, x, y, window_size);

                let numerator = (2.0 * mu1 * mu2 + c1) * (2.0 * sigma12 + c2);
                let denominator = (mu1 * mu1 + mu2 * mu2 + c1) * (sigma1 + sigma2 + c2);

                ssim_sum += numerator / denominator;
            }
        }

        let num_windows = ((height - window_size) / step as u32) * ((width - window_size) / step as u32);
        (ssim_sum / num_windows as f32).max(0.0).min(1.0)
    }

    fn calculate_window_stats(img1: &GrayImage, img2: &GrayImage, x: u32, y: u32, size: u32) -> (f32, f32, f32, f32, f32) {
        let mut sum1 = 0.0;
        let mut sum2 = 0.0;
        let mut sum1_sq = 0.0;
        let mut sum2_sq = 0.0;
        let mut sum12 = 0.0;
        let n = (size * size) as f32;

        for dy in 0..size {
            for dx in 0..size {
                let p1 = img1.get_pixel(x + dx, y + dy)[0] as f32;
                let p2 = img2.get_pixel(x + dx, y + dy)[0] as f32;

                sum1 += p1;
                sum2 += p2;
                sum1_sq += p1 * p1;
                sum2_sq += p2 * p2;
                sum12 += p1 * p2;
            }
        }

        let mu1 = sum1 / n;
        let mu2 = sum2 / n;
        let sigma1 = sum1_sq / n - mu1 * mu1;
        let sigma2 = sum2_sq / n - mu2 * mu2;
        let sigma12 = sum12 / n - mu1 * mu2;

        (mu1, sigma1, mu2, sigma2, sigma12)
    }

    fn rgb_to_gray(rgb_data: &[u8], width: u32, height: u32) -> GrayImage {
        let mut gray = ImageBuffer::new(width, height);

        for y in 0..height {
            for x in 0..width {
                let idx = ((y * width + x) * 3) as usize;
                let r = rgb_data[idx] as f32;
                let g = rgb_data[idx + 1] as f32;
                let b = rgb_data[idx + 2] as f32;

                let gray_val = (0.299 * r + 0.587 * g + 0.114 * b) as u8;
                gray.put_pixel(x, y, Luma([gray_val]));
            }
        }

        gray
    }

    async fn process_frame(
        frame_data: Vec<u8>,
        config: CameraConfig,
        redis: Arc<Mutex<Connection>>,
        last_frame: Arc<Mutex<Option<GrayImage>>>,
        frame_count: Arc<Mutex<u64>>,
    ) -> Result<()> {
        let mut count = frame_count.lock().await;
        *count += 1;
        let current_count = *count;
        drop(count);

        let current_gray = Self::rgb_to_gray(&frame_data, config.width, config.height);

        let (is_keyframe, keyframe_score) = {
            let mut last = last_frame.lock().await;
            match last.as_ref() {
                Some(prev_gray) => {
                    let ssim = Self::calculate_ssim(prev_gray, &current_gray);
                    let is_kf = ssim < config.keyframe_threshold;
                    (is_kf, 1.0 - ssim)
                },
                None => (true, 1.0),
            }
        };

        if is_keyframe {
            let img = image::RgbImage::from_raw(
                config.width,
                config.height,
                frame_data.clone(),
            )
            .context("Failed to create image")?;

            let mut jpeg_buf = Vec::new();
            let mut encoder = image::codecs::jpeg::JpegEncoder::new_with_quality(
                &mut jpeg_buf,
                config.jpeg_quality,
            );
            encoder.encode_image(&img).context("Failed to encode JPEG")?;

            let frame_base64 = general_purpose::STANDARD.encode(&jpeg_buf);

            let message = FrameMessage {
                camera_id: config.camera_id.clone(),
                timestamp: chrono::Utc::now().timestamp_millis() as f64 / 1000.0,
                frame_base64,
                gps_lat: config.gps_lat,
                gps_lon: config.gps_lon,
                width: config.width,
                height: config.height,
                keyframe_score,
            };

            let stream_key = format!("sentinel:frames:{}", config.camera_id);
            let json_data = serde_json::to_string(&message)?;

            let mut conn = redis.lock().await;
            conn.xadd(&stream_key, "*", &[("data", json_data)])
                .await
                .context("Failed to publish to Redis")?;

            if current_count % 30 == 0 {
                info!(
                    "Camera {}: Published keyframe {} (SSIM score: {:.3})",
                    config.camera_id, current_count, keyframe_score
                );
            }
        }

        let mut last = last_frame.lock().await;
        *last = Some(current_gray);

        Ok(())
    }

    async fn stop(&self) -> Result<()> {
        self.pipeline.set_state(gstreamer::State::Null)?;
        info!("Camera {} pipeline stopped", self.config.camera_id);
        Ok(())
    }
}

fn load_config(path: &str) -> Result<Config> {
    let contents = fs::read_to_string(path)
        .context("Failed to read config file")?;
    let docs = YamlLoader::load_from_str(&contents)
        .context("Failed to parse YAML")?;
    let doc = &docs[0];

    let redis_url = doc["redis_url"]
        .as_str()
        .context("Missing redis_url")?
        .to_string();

    let mut cameras = Vec::new();
    for cam in doc["cameras"].as_vec().context("Missing cameras array")? {
        cameras.push(CameraConfig {
            camera_id: cam["camera_id"].as_str().context("Missing camera_id")?.to_string(),
            source_uri: cam["source_uri"].as_str().context("Missing source_uri")?.to_string(),
            gps_lat: cam["gps_lat"].as_f64().context("Missing gps_lat")?,
            gps_lon: cam["gps_lon"].as_f64().context("Missing gps_lon")?,
            width: cam["width"].as_i64().context("Missing width")? as u32,
            height: cam["height"].as_i64().context("Missing height")? as u32,
            fps: cam["fps"].as_i64().context("Missing fps")? as u32,
            jpeg_quality: cam["jpeg_quality"].as_i64().context("Missing jpeg_quality")? as u8,
            keyframe_threshold: cam["keyframe_threshold"].as_f64().context("Missing keyframe_threshold")? as f32,
        });
    }

    Ok(Config { redis_url, cameras })
}

#[tokio::main]
async fn main() -> Result<()> {
    tracing_subscriber::fmt()
        .with_max_level(tracing::Level::INFO)
        .init();

    info!("🛡️  Sentinel Video Preprocessor (Rust)");
    info!("==========================================");

    let config_path = std::env::var("CONFIG_PATH")
        .unwrap_or_else(|_| "config/preprocessor.yaml".to_string());
    let config = load_config(&config_path)?;

    let mut processors = Vec::new();
    for cam_config in config.cameras {
        info!("Starting camera: {}", cam_config.camera_id);
        let mut processor = CameraProcessor::new(cam_config, &config.redis_url).await?;
        processor.start().await?;
        processors.push(processor);
    }

    info!("All cameras started. Press Ctrl+C to stop.");

    tokio::signal::ctrl_c().await?;

    info!("Shutting down...");
    for processor in processors {
        processor.stop().await?;
    }

    Ok(())
}
