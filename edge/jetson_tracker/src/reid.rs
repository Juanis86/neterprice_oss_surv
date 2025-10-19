/// Re-Identification (ReID) Feature Extractor
///
/// Uses deep learning model to extract appearance features
/// for person re-identification across cameras and time.
///
/// Model: OSNet, FastReID, or similar CNN-based ReID network
/// Output: 512 or 2048-dimensional feature vector

use anyhow::{Context, Result};
use image::{DynamicImage, GenericImageView, ImageBuffer, Rgb};
use ndarray::{Array, Array3, Array4, ArrayView4, Axis};
use std::path::Path;
use tracing::{debug, info};

/// ReID feature vector (normalized L2)
pub type FeatureVector = Vec<f32>;

/// Re-ID extractor with ONNX model
pub struct ReIDExtractor {
    session: ort::Session,
    input_width: usize,
    input_height: usize,
    feature_dim: usize,
}

impl ReIDExtractor {
    /// Create new ReID extractor
    pub fn new(model_path: &str) -> Result<Self> {
        info!("Loading ReID model from: {}", model_path);

        // Initialize ONNX Runtime
        let session = ort::Session::builder()?
            .with_optimization_level(ort::GraphOptimizationLevel::Level3)?
            .with_intra_threads(2)?
            .commit_from_file(model_path)
            .with_context(|| format!("Failed to load ReID model: {}", model_path))?;

        // Get input dimensions from model
        let input_shape = session
            .inputs
            .first()
            .context("No inputs found in model")?
            .input_type
            .tensor_dimensions()
            .context("Failed to get input dimensions")?;

        let input_height = input_shape[2] as usize;
        let input_width = input_shape[3] as usize;

        // Get output dimensions
        let output_shape = session
            .outputs
            .first()
            .context("No outputs found in model")?
            .output_type
            .tensor_dimensions()
            .context("Failed to get output dimensions")?;

        let feature_dim = if output_shape.len() == 2 {
            output_shape[1] as usize
        } else {
            512 // Default
        };

        info!(
            "✅ ReID model loaded - Input: {}x{}, Features: {}",
            input_width, input_height, feature_dim
        );

        Ok(Self {
            session,
            input_width,
            input_height,
            feature_dim,
        })
    }

    /// Extract features from image crop
    pub fn extract(&self, image: &DynamicImage) -> Result<FeatureVector> {
        // Preprocess image
        let input_tensor = self.preprocess(image)?;

        // Run inference
        let outputs = self.session.run(ort::inputs![input_tensor]?)?;

        // Extract feature vector
        let features = self.postprocess(&outputs)?;

        debug!("Extracted {} features", features.len());

        Ok(features)
    }

    /// Extract features from bounding box crop
    pub fn extract_bbox(
        &self,
        image: &DynamicImage,
        x: u32,
        y: u32,
        w: u32,
        h: u32,
    ) -> Result<FeatureVector> {
        // Crop image to bbox with padding
        let (img_w, img_h) = image.dimensions();

        // Add 10% padding around bbox
        let pad_x = (w as f32 * 0.1) as u32;
        let pad_y = (h as f32 * 0.1) as u32;

        let x1 = x.saturating_sub(pad_x);
        let y1 = y.saturating_sub(pad_y);
        let x2 = (x + w + pad_x).min(img_w);
        let y2 = (y + h + pad_y).min(img_h);

        let crop_w = x2 - x1;
        let crop_h = y2 - y1;

        if crop_w == 0 || crop_h == 0 {
            anyhow::bail!("Invalid crop dimensions");
        }

        // Crop image
        let cropped = image.crop_imm(x1, y1, crop_w, crop_h);

        // Extract features
        self.extract(&cropped)
    }

    /// Preprocess image for ReID model
    fn preprocess(&self, image: &DynamicImage) -> Result<Array4<f32>> {
        // Resize to model input size
        let resized = image.resize_exact(
            self.input_width as u32,
            self.input_height as u32,
            image::imageops::FilterType::Triangle,
        );

        let rgb = resized.to_rgb8();

        // Convert to ndarray and normalize
        // ImageNet normalization: mean=[0.485, 0.456, 0.406], std=[0.229, 0.224, 0.225]
        let mean = [0.485, 0.456, 0.406];
        let std = [0.229, 0.224, 0.225];

        let mut input = Array4::<f32>::zeros((1, 3, self.input_height, self.input_width));

        for y in 0..self.input_height {
            for x in 0..self.input_width {
                let pixel = rgb.get_pixel(x as u32, y as u32);

                // Normalize each channel
                input[[0, 0, y, x]] = (pixel[0] as f32 / 255.0 - mean[0]) / std[0];
                input[[0, 1, y, x]] = (pixel[1] as f32 / 255.0 - mean[1]) / std[1];
                input[[0, 2, y, x]] = (pixel[2] as f32 / 255.0 - mean[2]) / std[2];
            }
        }

        Ok(input)
    }

    /// Post-process model output
    fn postprocess(&self, outputs: &ort::SessionOutputs) -> Result<FeatureVector> {
        // Get output tensor
        let output = outputs
            .first()
            .context("No output found")?
            .try_extract_tensor::<f32>()?;

        // Extract features
        let features: Vec<f32> = if output.ndim() == 2 {
            // Shape: [batch, features]
            output.row(0).iter().copied().collect()
        } else if output.ndim() == 4 {
            // Shape: [batch, features, H, W] - need global pooling
            let batch_features = output.index_axis(Axis(0), 0);
            let features = batch_features.mean_axis(Axis(1)).context("Failed to pool features")?;
            features.mean_axis(Axis(1)).context("Failed to pool features")?.iter().copied().collect()
        } else {
            anyhow::bail!("Unexpected output shape: {:?}", output.shape());
        };

        // L2 normalization
        let norm: f32 = features.iter().map(|x| x * x).sum::<f32>().sqrt();
        let normalized = if norm > 0.0 {
            features.iter().map(|x| x / norm).collect()
        } else {
            features
        };

        Ok(normalized)
    }

    /// Calculate cosine similarity between two feature vectors
    pub fn cosine_similarity(feat1: &[f32], feat2: &[f32]) -> f32 {
        if feat1.len() != feat2.len() {
            return 0.0;
        }

        feat1.iter().zip(feat2.iter()).map(|(a, b)| a * b).sum()
    }

    /// Calculate euclidean distance between two feature vectors
    pub fn euclidean_distance(feat1: &[f32], feat2: &[f32]) -> f32 {
        if feat1.len() != feat2.len() {
            return f32::MAX;
        }

        feat1
            .iter()
            .zip(feat2.iter())
            .map(|(a, b)| (a - b).powi(2))
            .sum::<f32>()
            .sqrt()
    }

    /// Get feature dimension
    pub fn feature_dim(&self) -> usize {
        self.feature_dim
    }
}

/// Feature gallery for ReID matching
pub struct FeatureGallery {
    features: Vec<(String, FeatureVector)>, // (track_id, feature)
    max_size: usize,
}

impl FeatureGallery {
    /// Create new gallery
    pub fn new(max_size: usize) -> Self {
        Self {
            features: Vec::new(),
            max_size,
        }
    }

    /// Add feature to gallery
    pub fn add(&mut self, track_id: String, feature: FeatureVector) {
        self.features.push((track_id.clone(), feature));

        // Remove oldest if exceeds max size
        if self.features.len() > self.max_size {
            self.features.remove(0);
        }
    }

    /// Find best match in gallery
    pub fn find_match(&self, query: &[f32], threshold: f32) -> Option<(String, f32)> {
        let mut best_match = None;
        let mut best_similarity = threshold;

        for (track_id, feature) in &self.features {
            let similarity = ReIDExtractor::cosine_similarity(query, feature);
            if similarity > best_similarity {
                best_similarity = similarity;
                best_match = Some((track_id.clone(), similarity));
            }
        }

        best_match
    }

    /// Find top-k matches
    pub fn find_topk(&self, query: &[f32], k: usize) -> Vec<(String, f32)> {
        let mut matches: Vec<(String, f32)> = self
            .features
            .iter()
            .map(|(track_id, feature)| {
                (
                    track_id.clone(),
                    ReIDExtractor::cosine_similarity(query, feature),
                )
            })
            .collect();

        // Sort by similarity descending
        matches.sort_by(|a, b| b.1.partial_cmp(&a.1).unwrap());

        matches.into_iter().take(k).collect()
    }

    /// Clear gallery
    pub fn clear(&mut self) {
        self.features.clear();
    }

    /// Get number of features
    pub fn len(&self) -> usize {
        self.features.len()
    }

    /// Check if gallery is empty
    pub fn is_empty(&self) -> bool {
        self.features.is_empty()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_cosine_similarity() {
        let feat1 = vec![1.0, 0.0, 0.0];
        let feat2 = vec![1.0, 0.0, 0.0];
        let feat3 = vec![0.0, 1.0, 0.0];

        assert!((ReIDExtractor::cosine_similarity(&feat1, &feat2) - 1.0).abs() < 0.01);
        assert!((ReIDExtractor::cosine_similarity(&feat1, &feat3)).abs() < 0.01);
    }

    #[test]
    fn test_euclidean_distance() {
        let feat1 = vec![0.0, 0.0, 0.0];
        let feat2 = vec![1.0, 0.0, 0.0];
        let feat3 = vec![1.0, 1.0, 1.0];

        assert!((ReIDExtractor::euclidean_distance(&feat1, &feat2) - 1.0).abs() < 0.01);
        assert!((ReIDExtractor::euclidean_distance(&feat1, &feat3) - 1.732).abs() < 0.01);
    }

    #[test]
    fn test_feature_gallery() {
        let mut gallery = FeatureGallery::new(10);

        gallery.add("track1".to_string(), vec![1.0, 0.0, 0.0]);
        gallery.add("track2".to_string(), vec![0.0, 1.0, 0.0]);

        // Query similar to track1
        let query = vec![0.9, 0.1, 0.0];
        let result = gallery.find_match(&query, 0.5);

        assert!(result.is_some());
        let (track_id, similarity) = result.unwrap();
        assert_eq!(track_id, "track1");
        assert!(similarity > 0.8);
    }
}
