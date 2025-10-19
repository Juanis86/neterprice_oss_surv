"""
ByteTracker - Multi-object tracking algorithm
Based on: https://arxiv.org/abs/2110.06864
"""

import numpy as np
from typing import List, Tuple, Optional
from dataclasses import dataclass
from collections import deque
import logging

@dataclass
class TrackState:
    """Track state"""
    TENTATIVE = 1
    CONFIRMED = 2
    DELETED = 3

@dataclass
class Track:
    """Single object track"""
    track_id: int
    bbox: Tuple[float, float, float, float]  # x, y, w, h
    confidence: float
    class_id: int
    class_name: str
    state: int = TrackState.TENTATIVE
    hits: int = 1
    age: int = 1
    time_since_update: int = 0
    velocity: Tuple[float, float] = (0.0, 0.0)  # vx, vy in pixels/frame
    history: deque = None  # History of (x, y) positions

    def __post_init__(self):
        if self.history is None:
            self.history = deque(maxlen=30)
            cx = self.bbox[0] + self.bbox[2] / 2
            cy = self.bbox[1] + self.bbox[3] / 2
            self.history.append((cx, cy))

    def update(self, bbox: Tuple[float, float, float, float], confidence: float):
        """Update track with new detection"""
        old_cx = self.bbox[0] + self.bbox[2] / 2
        old_cy = self.bbox[1] + self.bbox[3] / 2

        self.bbox = bbox
        self.confidence = confidence

        new_cx = bbox[0] + bbox[2] / 2
        new_cy = bbox[1] + bbox[3] / 2

        self.velocity = (new_cx - old_cx, new_cy - old_cy)
        self.history.append((new_cx, new_cy))

        self.hits += 1
        self.time_since_update = 0
        self.age += 1

        if self.state == TrackState.TENTATIVE and self.hits >= 3:
            self.state = TrackState.CONFIRMED

    def predict(self):
        """Predict next position using velocity"""
        self.age += 1
        self.time_since_update += 1

        if self.time_since_update > 30:
            self.state = TrackState.DELETED

        predicted_bbox = (
            self.bbox[0] + self.velocity[0],
            self.bbox[1] + self.velocity[1],
            self.bbox[2],
            self.bbox[3],
        )
        return predicted_bbox

class ByteTracker:
    """
    ByteTracker multi-object tracker
    Implements association with high and low confidence detections
    """

    def __init__(
        self,
        track_thresh: float = 0.5,
        track_buffer: int = 30,
        match_thresh: float = 0.8,
        frame_rate: int = 30,
    ):
        """
        Args:
            track_thresh: Detection confidence threshold for tracking
            track_buffer: Frames to wait before deleting a track
            match_thresh: IOU threshold for matching
            frame_rate: Video frame rate (for velocity estimation)
        """
        self.track_thresh = track_thresh
        self.track_buffer = track_buffer
        self.match_thresh = match_thresh
        self.frame_rate = frame_rate

        self.tracked_tracks: List[Track] = []
        self.lost_tracks: List[Track] = []
        self.removed_tracks: List[Track] = []

        self.frame_id = 0
        self.track_id_count = 0

        logging.info(f"ByteTracker initialized (thresh={track_thresh}, buffer={track_buffer})")

    def update(self, detections: List, scores: List[float], classes: List[int], class_names: List[str]) -> List[Track]:
        """
        Update tracker with new detections

        Args:
            detections: List of bboxes [(x, y, w, h), ...]
            scores: List of confidence scores
            classes: List of class IDs
            class_names: List of class names

        Returns:
            List of active tracks
        """
        self.frame_id += 1

        activated_tracks = []
        refind_tracks = []
        lost_tracks = []
        removed_tracks = []

        if len(detections) == 0:
            for track in self.tracked_tracks:
                track.predict()
                if track.time_since_update > self.track_buffer:
                    lost_tracks.append(track)
                else:
                    activated_tracks.append(track)

            self.tracked_tracks = activated_tracks
            self.lost_tracks = lost_tracks
            return self.tracked_tracks

        scores = np.array(scores)
        classes = np.array(classes)

        remain_inds = scores > self.track_thresh
        inds_low = scores > 0.1
        inds_high = scores < self.track_thresh

        inds_second = np.logical_and(inds_low, inds_high)

        dets_first = [detections[i] for i in range(len(detections)) if remain_inds[i]]
        scores_first = scores[remain_inds]
        classes_first = classes[remain_inds]
        names_first = [class_names[i] for i in range(len(class_names)) if remain_inds[i]]

        dets_second = [detections[i] for i in range(len(detections)) if inds_second[i]]
        scores_second = scores[inds_second]
        classes_second = classes[inds_second]
        names_second = [class_names[i] for i in range(len(class_names)) if inds_second[i]]

        for track in self.tracked_tracks:
            track.predict()

        tracked_tracks_copy = [t for t in self.tracked_tracks]
        matched, unmatched_tracks_first, unmatched_dets_first = self._associate(
            tracked_tracks_copy, dets_first, scores_first, classes_first, names_first
        )

        for itracked, idet in matched:
            track = tracked_tracks_copy[itracked]
            det = dets_first[idet]
            score = scores_first[idet]
            track.update(det, score)
            activated_tracks.append(track)

        lost_tracks_copy = [t for t in self.lost_tracks]
        matched_lost, unmatched_lost, unmatched_dets_second_first = self._associate(
            lost_tracks_copy, dets_first[unmatched_dets_first],
            scores_first[unmatched_dets_first],
            classes_first[unmatched_dets_first],
            [names_first[i] for i in unmatched_dets_first],
        )

        for itracked, idet in matched_lost:
            track = lost_tracks_copy[itracked]
            actual_idet = unmatched_dets_first[idet]
            det = dets_first[actual_idet]
            score = scores_first[actual_idet]
            track.update(det, score)
            refind_tracks.append(track)

        for it in unmatched_tracks_first:
            track = tracked_tracks_copy[it]
            if track.time_since_update <= self.track_buffer:
                lost_tracks.append(track)
            else:
                removed_tracks.append(track)

        for inew in unmatched_dets_second_first:
            actual_inew = unmatched_dets_first[inew]
            det = dets_first[actual_inew]
            score = scores_first[actual_inew]
            cls = classes_first[actual_inew]
            name = names_first[actual_inew]

            new_track = Track(
                track_id=self._next_id(),
                bbox=det,
                confidence=score,
                class_id=cls,
                class_name=name,
                state=TrackState.TENTATIVE,
            )
            activated_tracks.append(new_track)

        if len(dets_second) > 0:
            matched_second, unmatched_tracks_second, unmatched_dets_second_second = self._associate(
                [t for t in unmatched_tracks_first if tracked_tracks_copy[t].time_since_update == 1],
                dets_second,
                scores_second,
                classes_second,
                names_second,
            )

            for itracked, idet in matched_second:
                track = tracked_tracks_copy[unmatched_tracks_first[itracked]]
                det = dets_second[idet]
                score = scores_second[idet]
                track.update(det, score)
                activated_tracks.append(track)

        for it in unmatched_lost:
            track = lost_tracks_copy[it]
            if track.time_since_update > self.track_buffer:
                removed_tracks.append(track)
            else:
                lost_tracks.append(track)

        self.tracked_tracks = [t for t in activated_tracks if t.state == TrackState.CONFIRMED]
        self.tracked_tracks.extend(refind_tracks)
        self.lost_tracks = lost_tracks
        self.removed_tracks.extend(removed_tracks)

        return self.tracked_tracks

    def _associate(
        self,
        tracks: List[Track],
        detections: List,
        scores: List[float],
        classes: List[int],
        class_names: List[str],
    ) -> Tuple[List, List, List]:
        """Associate tracks with detections using IOU"""
        if len(tracks) == 0 or len(detections) == 0:
            return [], list(range(len(tracks))), list(range(len(detections)))

        iou_matrix = np.zeros((len(tracks), len(detections)), dtype=np.float32)

        for t, track in enumerate(tracks):
            for d, det in enumerate(detections):
                iou_matrix[t, d] = self._iou(track.bbox, det)

        matched_indices = []
        unmatched_tracks = []
        unmatched_detections = []

        track_indices = set(range(len(tracks)))
        det_indices = set(range(len(detections)))

        for _ in range(min(len(tracks), len(detections))):
            if iou_matrix.size == 0:
                break

            max_iou = np.max(iou_matrix)
            if max_iou < self.match_thresh:
                break

            max_idx = np.unravel_index(np.argmax(iou_matrix), iou_matrix.shape)
            t_idx, d_idx = max_idx

            matched_indices.append((t_idx, d_idx))
            track_indices.discard(t_idx)
            det_indices.discard(d_idx)

            iou_matrix[t_idx, :] = 0
            iou_matrix[:, d_idx] = 0

        unmatched_tracks = list(track_indices)
        unmatched_detections = list(det_indices)

        return matched_indices, unmatched_tracks, unmatched_detections

    @staticmethod
    def _iou(bbox1: Tuple[float, float, float, float], bbox2: Tuple[float, float, float, float]) -> float:
        """Calculate IOU between two bboxes"""
        x1, y1, w1, h1 = bbox1
        x2, y2, w2, h2 = bbox2

        x1_max = x1 + w1
        y1_max = y1 + h1
        x2_max = x2 + w2
        y2_max = y2 + h2

        xi1 = max(x1, x2)
        yi1 = max(y1, y2)
        xi2 = min(x1_max, x2_max)
        yi2 = min(y1_max, y2_max)

        inter_area = max(0, xi2 - xi1) * max(0, yi2 - yi1)

        bbox1_area = w1 * h1
        bbox2_area = w2 * h2

        union_area = bbox1_area + bbox2_area - inter_area

        if union_area == 0:
            return 0.0

        return inter_area / union_area

    def _next_id(self) -> int:
        """Generate next track ID"""
        self.track_id_count += 1
        return self.track_id_count

    def reset(self):
        """Reset tracker"""
        self.tracked_tracks = []
        self.lost_tracks = []
        self.removed_tracks = []
        self.frame_id = 0
        self.track_id_count = 0
