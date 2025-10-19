"""
Detection Service - Complete pipeline
Redis Streams → YOLO → ByteTracker → NATS publish
"""

import asyncio
import base64
import json
import logging
import time
from typing import Dict, List
import numpy as np
import cv2

import redis.asyncio as redis_async
import nats
from nats.aio.client import Client as NATS

from yolo_detector import YOLODetector, Detection
from byte_tracker import ByteTracker, Track

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)


class DetectionService:
    """Detection service: consumes frames from Redis, runs YOLO+tracking, publishes to NATS"""

    def __init__(
        self,
        camera_id: str,
        redis_url: str = "redis://localhost:6379",
        nats_url: str = "nats://localhost:4222",
        model_path: str = "yolov8n.pt",
        site_id: str = "wildtrack",
    ):
        self.camera_id = camera_id
        self.redis_url = redis_url
        self.nats_url = nats_url
        self.site_id = site_id

        self.redis_client = None
        self.nats_client = None
        self.detector = None
        self.tracker = None

        self.model_path = model_path
        self.frame_count = 0

    async def initialize(self):
        """Initialize connections and models"""
        logger.info(f"Initializing detection service for camera {self.camera_id}")

        self.redis_client = await redis_async.from_url(self.redis_url, decode_responses=False)

        self.nats_client = NATS()
        await self.nats_client.connect(self.nats_url)

        logger.info("Loading YOLO model...")
        self.detector = YOLODetector(
            model_path=self.model_path,
            conf_threshold=0.25,
            iou_threshold=0.45,
            img_size=640,
            device="cuda:0" if self._cuda_available() else "cpu",
            use_fp16=True,
        )

        fps = self.detector.get_fps()
        logger.info(f"YOLO FPS: {fps:.1f}")

        logger.info("Initializing ByteTracker...")
        self.tracker = ByteTracker(
            track_thresh=0.5,
            track_buffer=30,
            match_thresh=0.8,
            frame_rate=15,
        )

        logger.info("Detection service initialized")

    @staticmethod
    def _cuda_available() -> bool:
        """Check if CUDA is available"""
        try:
            import torch
            return torch.cuda.is_available()
        except ImportError:
            return False

    async def run(self):
        """Main loop: consume frames from Redis Streams"""
        stream_key = f"sentinel:frames:{self.camera_id}"
        last_id = "0-0"

        logger.info(f"Listening to Redis stream: {stream_key}")

        while True:
            try:
                messages = await self.redis_client.xread(
                    {stream_key: last_id},
                    count=1,
                    block=1000,
                )

                if not messages:
                    continue

                for stream, msg_list in messages:
                    for msg_id, msg_data in msg_list:
                        last_id = msg_id.decode()

                        data_json = msg_data[b"data"].decode()
                        frame_msg = json.loads(data_json)

                        await self.process_frame(frame_msg)

            except Exception as e:
                logger.error(f"Error in main loop: {e}", exc_info=True)
                await asyncio.sleep(1)

    async def process_frame(self, frame_msg: Dict):
        """Process a single frame through detection + tracking"""
        self.frame_count += 1

        frame_base64 = frame_msg["frame_base64"]
        timestamp = frame_msg["timestamp"]
        gps_lat = frame_msg["gps_lat"]
        gps_lon = frame_msg["gps_lon"]

        frame_data = base64.b64decode(frame_base64)
        frame = cv2.imdecode(np.frombuffer(frame_data, np.uint8), cv2.IMREAD_COLOR)

        if frame is None:
            logger.warning("Failed to decode frame")
            return

        detections = self.detector.detect(frame)

        if len(detections) == 0:
            tracks = self.tracker.update([], [], [], [])
        else:
            bboxes = [d.bbox for d in detections]
            scores = [d.confidence for d in detections]
            classes = [d.class_id for d in detections]
            names = [d.class_name for d in detections]

            tracks = self.tracker.update(bboxes, scores, classes, names)

        for track in tracks:
            await self.publish_detection(track, timestamp, gps_lat, gps_lon)

        if self.frame_count % 30 == 0:
            logger.info(
                f"Camera {self.camera_id}: Frame {self.frame_count}, "
                f"Detections: {len(detections)}, Tracks: {len(tracks)}"
            )

    async def publish_detection(self, track: Track, timestamp: float, gps_lat: float, gps_lon: float):
        """Publish detection to NATS"""
        cx = track.bbox[0] + track.bbox[2] / 2
        cy = track.bbox[1] + track.bbox[3] / 2

        detection_msg = {
            "site_id": self.site_id,
            "cam_id": self.camera_id,
            "detection_id": f"{self.camera_id}_track_{track.track_id}_{int(timestamp*1000)}",
            "timestamp": timestamp,
            "frame_number": self.frame_count,
            "class": track.class_name,
            "confidence": track.confidence,
            "bbox": {
                "x": track.bbox[0],
                "y": track.bbox[1],
                "w": track.bbox[2],
                "h": track.bbox[3],
            },
            "position_3d": {
                "x": 0.0,
                "y": 0.0,
                "z": 0.0,
            },
            "velocity": {
                "vx": track.velocity[0] / 15.0,
                "vy": track.velocity[1] / 15.0,
                "vz": 0.0,
            },
            "track_id": f"track_{track.track_id:03d}",
        }

        subject = f"events.detection.{self.site_id}.{self.camera_id}"
        payload = json.dumps(detection_msg).encode()

        await self.nats_client.publish(subject, payload)

    async def shutdown(self):
        """Cleanup resources"""
        if self.nats_client:
            await self.nats_client.close()
        if self.redis_client:
            await self.redis_client.close()
        logger.info("Detection service shutdown complete")


async def main():
    """Main entry point"""
    import argparse

    parser = argparse.ArgumentParser(description="Sentinel Detection Service")
    parser.add_argument("--camera-id", required=True, help="Camera ID")
    parser.add_argument("--redis-url", default="redis://localhost:6379", help="Redis URL")
    parser.add_argument("--nats-url", default="nats://localhost:4222", help="NATS URL")
    parser.add_argument("--model", default="yolov8n.pt", help="YOLO model path")
    parser.add_argument("--site-id", default="wildtrack", help="Site ID")

    args = parser.parse_args()

    service = DetectionService(
        camera_id=args.camera_id,
        redis_url=args.redis_url,
        nats_url=args.nats_url,
        model_path=args.model,
        site_id=args.site_id,
    )

    try:
        await service.initialize()
        await service.run()
    except KeyboardInterrupt:
        logger.info("Shutting down...")
    finally:
        await service.shutdown()


if __name__ == "__main__":
    asyncio.run(main())
