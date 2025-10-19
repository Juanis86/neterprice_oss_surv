/// Configuration module for Hailo Edge Infer

use anyhow::{Context, Result};
use serde::{Deserialize, Serialize};
use std::fs;
use std::path::Path;

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct HailoConfig {
    /// Site identifier
    pub site_id: String,

    /// Camera identifier
    pub cam_id: String,

    /// RTSP stream URL
    pub rtsp_url: String,

    /// Model path (YOLO ONNX or Hailo HEF)
    pub model_path: String,

    /// Model input width
    pub input_width: usize,

    /// Model input height
    pub input_height: usize,

    /// Confidence threshold
    pub conf_threshold: f32,

    /// NMS IOU threshold
    pub nms_threshold: f32,

    /// Maximum detections per frame
    pub max_detections: usize,

    /// Target FPS for processing
    pub target_fps: u32,

    /// Use Hailo-8 acceleration (requires HailoRT SDK)
    pub use_hailo_accel: bool,

    /// Hailo device ID
    pub hailo_device_id: Option<String>,

    /// GStreamer pipeline customization
    pub gst_pipeline_template: Option<String>,

    /// Buffer size for frame queue
    pub frame_buffer_size: usize,

    /// Enable depth estimation for 3D projection
    pub enable_depth: bool,

    /// Camera intrinsics (fx, fy, cx, cy) for 3D projection
    pub camera_intrinsics: Option<[f32; 4]>,

    /// Camera extrinsics (rotation, translation) - 4x4 matrix flattened
    pub camera_extrinsics: Option<[f32; 16]>,

    /// Class names for YOLO model
    pub class_names: Vec<String>,

    /// Classes to filter (empty = all classes)
    pub filter_classes: Vec<String>,

    /// Health check interval in seconds
    pub health_interval_secs: u64,

    /// NATS JetStream configuration
    pub nats: NatsConfig,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct NatsConfig {
    /// NATS server URL
    pub url: String,

    /// NATS credentials file
    pub creds_file: Option<String>,

    /// Enable JetStream
    pub enable_jetstream: bool,

    /// Stream name for detections
    pub detection_stream: String,

    /// Max age for messages in stream (seconds)
    pub stream_max_age_secs: u64,
}

impl Default for HailoConfig {
    fn default() -> Self {
        Self {
            site_id: "site0".to_string(),
            cam_id: "cam01".to_string(),
            rtsp_url: "rtsp://localhost:8554/stream".to_string(),
            model_path: "/models/yolov8n.onnx".to_string(),
            input_width: 640,
            input_height: 640,
            conf_threshold: 0.25,
            nms_threshold: 0.45,
            max_detections: 100,
            target_fps: 30,
            use_hailo_accel: false,
            hailo_device_id: None,
            gst_pipeline_template: None,
            frame_buffer_size: 10,
            enable_depth: false,
            camera_intrinsics: None,
            camera_extrinsics: None,
            class_names: vec![
                "person", "bicycle", "car", "motorcycle", "airplane", "bus", "train", "truck",
                "boat", "traffic light", "fire hydrant", "stop sign", "parking meter", "bench",
                "bird", "cat", "dog", "horse", "sheep", "cow", "elephant", "bear", "zebra",
                "giraffe", "backpack", "umbrella", "handbag", "tie", "suitcase", "frisbee",
                "skis", "snowboard", "sports ball", "kite", "baseball bat", "baseball glove",
                "skateboard", "surfboard", "tennis racket", "bottle", "wine glass", "cup",
                "fork", "knife", "spoon", "bowl", "banana", "apple", "sandwich", "orange",
                "broccoli", "carrot", "hot dog", "pizza", "donut", "cake", "chair", "couch",
                "potted plant", "bed", "dining table", "toilet", "tv", "laptop", "mouse",
                "remote", "keyboard", "cell phone", "microwave", "oven", "toaster", "sink",
                "refrigerator", "book", "clock", "vase", "scissors", "teddy bear", "hair drier",
                "toothbrush",
            ]
            .iter()
            .map(|s| s.to_string())
            .collect(),
            filter_classes: vec![],
            health_interval_secs: 5,
            nats: NatsConfig::default(),
        }
    }
}

impl Default for NatsConfig {
    fn default() -> Self {
        Self {
            url: "nats://localhost:4222".to_string(),
            creds_file: None,
            enable_jetstream: true,
            detection_stream: "events_detection".to_string(),
            stream_max_age_secs: 3600,
        }
    }
}

impl HailoConfig {
    /// Load configuration from file
    pub fn load<P: AsRef<Path>>(path: P) -> Result<Self> {
        let path = path.as_ref();

        if !path.exists() {
            tracing::warn!("Config file not found at {:?}, using defaults", path);
            return Ok(Self::default());
        }

        let contents = fs::read_to_string(path)
            .with_context(|| format!("Failed to read config file: {:?}", path))?;

        let config: Self = toml::from_str(&contents)
            .with_context(|| format!("Failed to parse config file: {:?}", path))?;

        Ok(config)
    }

    /// Save configuration to file
    pub fn save<P: AsRef<Path>>(&self, path: P) -> Result<()> {
        let contents = toml::to_string_pretty(self)?;
        fs::write(path.as_ref(), contents)?;
        Ok(())
    }

    /// Get COCO class name by index
    pub fn get_class_name(&self, index: usize) -> String {
        self.class_names
            .get(index)
            .cloned()
            .unwrap_or_else(|| format!("class_{}", index))
    }

    /// Check if class should be filtered
    pub fn should_filter_class(&self, class_name: &str) -> bool {
        if self.filter_classes.is_empty() {
            return false;
        }
        !self.filter_classes.contains(&class_name.to_string())
    }
}
