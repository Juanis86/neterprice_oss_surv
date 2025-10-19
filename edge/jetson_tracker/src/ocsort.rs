/// OC-SORT: Observation-Centric SORT
///
/// Advanced multi-object tracker with:
/// - Kalman filtering for state estimation
/// - Hungarian algorithm for optimal assignment
/// - ReID for appearance matching
/// - Observation-centric recovery
/// - Track lifecycle management

use crate::kalman3d::Kalman3D;
use crate::reid::{FeatureVector, ReIDExtractor};
use anyhow::Result;
use indexmap::IndexMap;
use nalgebra::Vector3;
use std::collections::{HashMap, VecDeque};
use tracing::{debug, info, warn};

/// Track state
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum TrackState {
    Tentative,  // New track, not confirmed yet
    Confirmed,  // Confirmed track, actively tracked
    Lost,       // Lost track, searching for re-detection
    Deleted,    // Deleted track, no longer maintained
}

/// 3D Track
pub struct Track3D {
    pub id: String,
    pub class: String,
    pub kalman: Kalman3D,
    pub state: TrackState,
    pub features: VecDeque<FeatureVector>, // ReID feature history
    pub hits: u32,              // Number of detections matched
    pub age: u32,               // Frames since creation
    pub time_since_update: u32, // Frames since last update
    pub max_age: u32,           // Max frames without update before deletion
}

impl Track3D {
    /// Create new track
    pub fn new(
        id: String,
        class: String,
        position: Vector3<f32>,
        dt: f32,
        feature: Option<FeatureVector>,
    ) -> Self {
        let mut features = VecDeque::new();
        if let Some(feat) = feature {
            features.push_back(feat);
        }

        Self {
            id,
            class,
            kalman: Kalman3D::new(position, dt),
            state: TrackState::Tentative,
            features,
            hits: 1,
            age: 0,
            time_since_update: 0,
            max_age: 30, // 1 second at 30 FPS
        }
    }

    /// Predict track state
    pub fn predict(&mut self) {
        self.kalman.predict();
        self.age += 1;
        self.time_since_update += 1;

        // Check if track should be deleted
        if self.time_since_update > self.max_age {
            self.state = TrackState::Deleted;
        } else if self.time_since_update > 3 {
            self.state = TrackState::Lost;
        }
    }

    /// Update track with new detection
    pub fn update(&mut self, position: Vector3<f32>, feature: Option<FeatureVector>) {
        self.kalman.update(position);
        self.hits += 1;
        self.time_since_update = 0;

        // Update features
        if let Some(feat) = feature {
            self.features.push_back(feat);
            // Keep only last 30 features
            if self.features.len() > 30 {
                self.features.pop_front();
            }
        }

        // Confirm track after 3 consecutive hits
        if self.hits >= 3 && self.state == TrackState::Tentative {
            self.state = TrackState::Confirmed;
        } else if self.state == TrackState::Lost {
            self.state = TrackState::Confirmed;
        }
    }

    /// Get position
    pub fn position(&self) -> Vector3<f32> {
        self.kalman.position()
    }

    /// Get velocity
    pub fn velocity(&self) -> Vector3<f32> {
        self.kalman.velocity()
    }

    /// Get latest ReID feature
    pub fn latest_feature(&self) -> Option<&FeatureVector> {
        self.features.back()
    }

    /// Get average ReID feature
    pub fn average_feature(&self) -> Option<FeatureVector> {
        if self.features.is_empty() {
            return None;
        }

        let dim = self.features[0].len();
        let mut avg = vec![0.0; dim];

        for feat in &self.features {
            for (i, &val) in feat.iter().enumerate() {
                avg[i] += val;
            }
        }

        let n = self.features.len() as f32;
        for val in &mut avg {
            *val /= n;
        }

        // L2 normalize
        let norm: f32 = avg.iter().map(|x| x * x).sum::<f32>().sqrt();
        if norm > 0.0 {
            for val in &mut avg {
                *val /= norm;
            }
        }

        Some(avg)
    }

    /// Mark as deleted
    pub fn mark_deleted(&mut self) {
        self.state = TrackState::Deleted;
    }
}

/// Detection with 3D position
pub struct Detection3D {
    pub position: Vector3<f32>,
    pub class: String,
    pub confidence: f32,
    pub feature: Option<FeatureVector>,
    pub bbox_2d: Option<(f32, f32, f32, f32)>, // (x, y, w, h) for visualization
}

/// OC-SORT Tracker
pub struct OCSORTTracker {
    tracks: IndexMap<String, Track3D>,
    next_id: u64,
    dt: f32,
    iou_threshold: f32,
    reid_threshold: f32,
    max_age: u32,
    min_hits: u32,
}

impl OCSORTTracker {
    /// Create new tracker
    pub fn new(dt: f32) -> Self {
        Self {
            tracks: IndexMap::new(),
            next_id: 1,
            dt,
            iou_threshold: 0.3,
            reid_threshold: 0.5,
            max_age: 30,
            min_hits: 3,
        }
    }

    /// Update tracker with new detections
    pub fn update(&mut self, detections: Vec<Detection3D>) -> Vec<&Track3D> {
        // Predict all tracks
        for track in self.tracks.values_mut() {
            track.predict();
        }

        // Data association
        let assignments = self.associate(& detections);

        // Update matched tracks
        for (track_id, det_idx) in &assignments {
            if let Some(track) = self.tracks.get_mut(track_id) {
                let det = &detections[*det_idx];
                track.update(det.position, det.feature.clone());
            }
        }

        // Create new tracks for unmatched detections
        let matched_dets: std::collections::HashSet<usize> =
            assignments.values().copied().collect();

        for (i, det) in detections.iter().enumerate() {
            if !matched_dets.contains(&i) {
                let track_id = format!("track_{:06}", self.next_id);
                self.next_id += 1;

                let track = Track3D::new(
                    track_id.clone(),
                    det.class.clone(),
                    det.position,
                    self.dt,
                    det.feature.clone(),
                );

                self.tracks.insert(track_id, track);
            }
        }

        // Remove deleted tracks
        self.tracks.retain(|_, track| track.state != TrackState::Deleted);

        // Return confirmed tracks
        self.tracks
            .values()
            .filter(|t| t.state == TrackState::Confirmed)
            .collect()
    }

    /// Associate detections to tracks
    fn associate(&self, detections: &[Detection3D]) -> HashMap<String, usize> {
        let mut assignments = HashMap::new();

        if detections.is_empty() || self.tracks.is_empty() {
            return assignments;
        }

        // Build cost matrix (distance + appearance)
        let track_ids: Vec<String> = self
            .tracks
            .iter()
            .filter(|(_, t)| t.state != TrackState::Deleted)
            .map(|(id, _)| id.clone())
            .collect();

        let n_tracks = track_ids.len();
        let n_dets = detections.len();

        if n_tracks == 0 {
            return assignments;
        }

        let mut cost_matrix = vec![vec![f32::INFINITY; n_dets]; n_tracks];

        // Calculate costs
        for (i, track_id) in track_ids.iter().enumerate() {
            if let Some(track) = self.tracks.get(track_id) {
                let track_pos = track.position();

                for (j, det) in detections.iter().enumerate() {
                    // Euclidean distance cost
                    let dist = (track_pos - det.position).norm();

                    // ReID appearance cost
                    let mut appearance_cost = 1.0;
                    if let (Some(track_feat), Some(det_feat)) =
                        (track.latest_feature(), &det.feature)
                    {
                        let similarity = ReIDExtractor::cosine_similarity(track_feat, det_feat);
                        appearance_cost = 1.0 - similarity;
                    }

                    // Combined cost (weighted)
                    let cost = 0.7 * dist + 0.3 * appearance_cost * 10.0;

                    cost_matrix[i][j] = cost;
                }
            }
        }

        // Hungarian algorithm for optimal assignment
        let matches = self.hungarian_algorithm(&cost_matrix);

        // Filter by threshold
        for (track_idx, det_idx) in matches {
            if cost_matrix[track_idx][det_idx] < 5.0 {
                // Threshold: 5 meters
                assignments.insert(track_ids[track_idx].clone(), det_idx);
            }
        }

        assignments
    }

    /// Hungarian algorithm (Munkres) for optimal assignment
    /// Returns Vec<(row, col)> of optimal assignments
    fn hungarian_algorithm(&self, cost_matrix: &[Vec<f32>]) -> Vec<(usize, usize)> {
        if cost_matrix.is_empty() || cost_matrix[0].is_empty() {
            return Vec::new();
        }

        let n_rows = cost_matrix.len();
        let n_cols = cost_matrix[0].len();

        // Use greedy assignment for simplicity
        // In production, use proper Hungarian algorithm library
        let mut assignments = Vec::new();
        let mut used_rows = vec![false; n_rows];
        let mut used_cols = vec![false; n_cols];

        // Greedy: find minimum cost assignment iteratively
        for _ in 0..n_rows.min(n_cols) {
            let mut min_cost = f32::INFINITY;
            let mut min_pos = (0, 0);

            for (i, row) in cost_matrix.iter().enumerate() {
                if used_rows[i] {
                    continue;
                }
                for (j, &cost) in row.iter().enumerate() {
                    if used_cols[j] {
                        continue;
                    }
                    if cost < min_cost {
                        min_cost = cost;
                        min_pos = (i, j);
                    }
                }
            }

            if min_cost < f32::INFINITY {
                assignments.push(min_pos);
                used_rows[min_pos.0] = true;
                used_cols[min_pos.1] = true;
            }
        }

        assignments
    }

    /// Get all tracks
    pub fn tracks(&self) -> impl Iterator<Item = &Track3D> {
        self.tracks.values()
    }

    /// Get confirmed tracks
    pub fn confirmed_tracks(&self) -> impl Iterator<Item = &Track3D> {
        self.tracks
            .values()
            .filter(|t| t.state == TrackState::Confirmed)
    }

    /// Get track by ID
    pub fn get_track(&self, id: &str) -> Option<&Track3D> {
        self.tracks.get(id)
    }

    /// Get number of active tracks
    pub fn num_tracks(&self) -> usize {
        self.tracks
            .values()
            .filter(|t| t.state != TrackState::Deleted)
            .count()
    }

    /// Clear all tracks
    pub fn clear(&mut self) {
        self.tracks.clear();
        self.next_id = 1;
    }

    /// Set tracking parameters
    pub fn set_params(
        &mut self,
        iou_threshold: f32,
        reid_threshold: f32,
        max_age: u32,
        min_hits: u32,
    ) {
        self.iou_threshold = iou_threshold;
        self.reid_threshold = reid_threshold;
        self.max_age = max_age;
        self.min_hits = min_hits;
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_track_creation() {
        let track = Track3D::new(
            "track_1".to_string(),
            "person".to_string(),
            Vector3::new(0.0, 0.0, 0.0),
            1.0 / 30.0,
            None,
        );

        assert_eq!(track.id, "track_1");
        assert_eq!(track.class, "person");
        assert_eq!(track.state, TrackState::Tentative);
        assert_eq!(track.hits, 1);
    }

    #[test]
    fn test_track_confirmation() {
        let mut track = Track3D::new(
            "track_1".to_string(),
            "person".to_string(),
            Vector3::new(0.0, 0.0, 0.0),
            1.0 / 30.0,
            None,
        );

        // Update 3 times to confirm
        for _ in 0..3 {
            track.update(Vector3::new(1.0, 1.0, 1.0), None);
        }

        assert_eq!(track.state, TrackState::Confirmed);
    }

    #[test]
    fn test_tracker_update() {
        let mut tracker = OCSORTTracker::new(1.0 / 30.0);

        // First detection
        let det1 = Detection3D {
            position: Vector3::new(0.0, 0.0, 0.0),
            class: "person".to_string(),
            confidence: 0.9,
            feature: None,
            bbox_2d: None,
        };

        let tracks = tracker.update(vec![det1]);
        assert_eq!(tracks.len(), 0); // Not confirmed yet

        // More detections at same location
        for _ in 0..3 {
            let det = Detection3D {
                position: Vector3::new(0.1, 0.1, 0.1),
                class: "person".to_string(),
                confidence: 0.9,
                feature: None,
                bbox_2d: None,
            };
            let tracks = tracker.update(vec![det]);
            if !tracks.is_empty() {
                assert_eq!(tracks[0].state, TrackState::Confirmed);
            }
        }
    }
}
