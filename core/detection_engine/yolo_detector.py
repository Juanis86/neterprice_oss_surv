"""
YOLO Detection Engine
Optimized for edge deployment (TensorRT on Jetson Orin or ONNX on CPU)
"""

import numpy as np
import cv2
from typing import List, Tuple, Dict
from dataclasses import dataclass
import logging

try:
    from ultralytics import YOLO
    ULTRALYTICS_AVAILABLE = True
except ImportError:
    ULTRALYTICS_AVAILABLE = False
    logging.warning("ultralytics not available, install with: pip install ultralytics")

@dataclass
class Detection:
    """Single object detection"""
    bbox: Tuple[float, float, float, float]  # x, y, w, h
    confidence: float
    class_id: int
    class_name: str

class YOLODetector:
    """YOLO object detector with TensorRT/ONNX optimization"""

    def __init__(
        self,
        model_path: str = "yolov8n.pt",
        conf_threshold: float = 0.25,
        iou_threshold: float = 0.45,
        img_size: int = 640,
        device: str = "cuda:0",
        use_fp16: bool = True,
    ):
        """
        Args:
            model_path: Path to YOLO model (.pt, .engine, .onnx)
            conf_threshold: Confidence threshold for detections
            iou_threshold: IOU threshold for NMS
            img_size: Input image size
            device: Device to run inference on
            use_fp16: Use FP16 precision (faster on Jetson)
        """
        if not ULTRALYTICS_AVAILABLE:
            raise RuntimeError("ultralytics package required. Install with: pip install ultralytics")

        self.conf_threshold = conf_threshold
        self.iou_threshold = iou_threshold
        self.img_size = img_size
        self.device = device
        self.use_fp16 = use_fp16

        logging.info(f"Loading YOLO model: {model_path}")
        self.model = YOLO(model_path)

        if model_path.endswith(".pt") and device.startswith("cuda"):
            logging.info("Exporting to TensorRT FP16 for optimal performance...")
            try:
                self.model.export(format="engine", half=use_fp16, device=device)
                engine_path = model_path.replace(".pt", ".engine")
                self.model = YOLO(engine_path)
                logging.info(f"TensorRT model loaded: {engine_path}")
            except Exception as e:
                logging.warning(f"TensorRT export failed: {e}. Using PyTorch model.")

        self.class_names = self.model.names
        logging.info(f"YOLO detector initialized with {len(self.class_names)} classes")

    def detect(self, frame: np.ndarray) -> List[Detection]:
        """
        Run detection on a single frame

        Args:
            frame: Input image (BGR format, HxWx3)

        Returns:
            List of Detection objects
        """
        results = self.model.predict(
            frame,
            conf=self.conf_threshold,
            iou=self.iou_threshold,
            imgsz=self.img_size,
            device=self.device,
            half=self.use_fp16,
            verbose=False,
        )

        detections = []

        if len(results) > 0 and results[0].boxes is not None:
            boxes = results[0].boxes

            for i in range(len(boxes)):
                xyxy = boxes.xyxy[i].cpu().numpy()
                conf = float(boxes.conf[i].cpu().numpy())
                cls = int(boxes.cls[i].cpu().numpy())

                x1, y1, x2, y2 = xyxy
                x = x1
                y = y1
                w = x2 - x1
                h = y2 - y1

                detections.append(Detection(
                    bbox=(float(x), float(y), float(w), float(h)),
                    confidence=conf,
                    class_id=cls,
                    class_name=self.class_names[cls],
                ))

        return detections

    def detect_batch(self, frames: List[np.ndarray]) -> List[List[Detection]]:
        """
        Run detection on a batch of frames (more efficient)

        Args:
            frames: List of input images

        Returns:
            List of detection lists (one per frame)
        """
        results = self.model.predict(
            frames,
            conf=self.conf_threshold,
            iou=self.iou_threshold,
            imgsz=self.img_size,
            device=self.device,
            half=self.use_fp16,
            verbose=False,
        )

        batch_detections = []

        for result in results:
            frame_detections = []

            if result.boxes is not None:
                boxes = result.boxes

                for i in range(len(boxes)):
                    xyxy = boxes.xyxy[i].cpu().numpy()
                    conf = float(boxes.conf[i].cpu().numpy())
                    cls = int(boxes.cls[i].cpu().numpy())

                    x1, y1, x2, y2 = xyxy
                    x = x1
                    y = y1
                    w = x2 - x1
                    h = y2 - y1

                    frame_detections.append(Detection(
                        bbox=(float(x), float(y), float(w), float(h)),
                        confidence=conf,
                        class_id=cls,
                        class_name=self.class_names[cls],
                    ))

            batch_detections.append(frame_detections)

        return batch_detections

    def get_fps(self) -> float:
        """Get inference FPS (for benchmarking)"""
        import time
        dummy_frame = np.zeros((640, 640, 3), dtype=np.uint8)

        n_warmup = 10
        for _ in range(n_warmup):
            self.detect(dummy_frame)

        n_test = 100
        start = time.time()
        for _ in range(n_test):
            self.detect(dummy_frame)
        elapsed = time.time() - start

        fps = n_test / elapsed
        return fps
