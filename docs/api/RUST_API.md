# Sentinel Rust Utilities - API Reference

**Version:** 0.1.0
**Language:** Python API for Rust-accelerated utilities
**Performance:** 15-157x faster than pure Python implementations

---

## Overview

The `sentinel_rust_utils` package provides high-performance implementations of computationally intensive operations used in the Sentinel surveillance system. All functions are implemented in Rust with Python bindings via PyO3.

## Installation

```bash
# Install from wheel
pip3 install sentinel_rust_utils-0.1.0-*.whl

# Or build from source
cd sentinel_rust_utils
maturin build --release
pip3 install target/wheels/*.whl
```

## Usage

```python
import sentinel_rust_utils as rust

# ByteTracker
tracker = rust.ByteTracker(iou_threshold=0.5)

# Geospatial
distance = rust.haversine_distance(lat1, lon1, lat2, lon2)

# Image utilities
encoded = rust.encode_base64(image_bytes)
```

---

## API Reference

### 1. ByteTracker

**High-performance multi-object tracking with IoU-based association.**

Performance: **157x faster** than pure Python for IoU calculations.

#### Constructor

```python
ByteTracker(iou_threshold: float) -> ByteTracker
```

**Parameters:**
- `iou_threshold` (float): Minimum IoU for matching detections to tracks. Range: [0.0, 1.0]

**Returns:**
- `ByteTracker` instance

**Example:**
```python
tracker = rust.ByteTracker(iou_threshold=0.5)
```

---

#### ByteTracker.update()

Update tracker with new detections from current frame.

```python
tracker.update(detections: np.ndarray) -> List[Tuple[int, List[float]]]
```

**Parameters:**
- `detections` (np.ndarray): Nx5 float32 array with format `[x1, y1, x2, y2, confidence]`
  - `x1, y1`: Top-left corner coordinates
  - `x2, y2`: Bottom-right corner coordinates
  - `confidence`: Detection confidence score [0.0, 1.0]

**Returns:**
- List of `(track_id, bbox)` tuples:
  - `track_id` (int): Unique track identifier
  - `bbox` (List[float]): `[x1, y1, x2, y2, score]`

**Notes:**
- Tracks require **3 consecutive hits** before being returned (reduces false positives)
- Tracks are removed after **30 frames** without matches (configurable in Rust source)
- Empty detections are handled gracefully

**Example:**
```python
# Frame 1: Initial detections
detections = np.array([
    [100, 100, 200, 200, 0.95],  # Person 1
    [300, 300, 400, 400, 0.87]   # Person 2
], dtype=np.float32)

tracks = tracker.update(detections)
# First few frames return empty (needs 3 hits)

# Frame 4+: Get active tracks
for track_id, bbox in tracks:
    x1, y1, x2, y2, score = bbox
    print(f"Track {track_id}: ({x1:.0f}, {y1:.0f}, {x2:.0f}, {y2:.0f}) conf={score:.2f}")
```

---

#### ByteTracker.calculate_iou_matrix()

Calculate IoU matrix between two sets of bounding boxes.

```python
tracker.calculate_iou_matrix(boxes1: np.ndarray, boxes2: np.ndarray) -> np.ndarray
```

**Parameters:**
- `boxes1` (np.ndarray): Nx4 float32 array `[x1, y1, x2, y2]`
- `boxes2` (np.ndarray): Mx4 float32 array `[x1, y1, x2, y2]`

**Returns:**
- `np.ndarray`: NxM float32 matrix where `result[i, j]` = IoU between `boxes1[i]` and `boxes2[j]`

**Performance:**
- 50x50 matrix: **0.033ms** (vs 5.28ms Python)
- 100x100 matrix: **0.13ms** (vs 21ms Python)

**Example:**
```python
boxes1 = np.array([
    [100, 100, 200, 200],
    [150, 150, 250, 250]
], dtype=np.float32)

boxes2 = np.array([
    [110, 110, 210, 210],  # High overlap with box1[0]
    [500, 500, 600, 600]   # No overlap
], dtype=np.float32)

iou_matrix = tracker.calculate_iou_matrix(boxes1, boxes2)
# Result shape: (2, 2)
# iou_matrix[0, 0] ≈ 0.68 (high overlap)
# iou_matrix[0, 1] ≈ 0.0  (no overlap)
```

---

### 2. Geospatial Utilities

**High-performance geospatial calculations for camera positioning.**

Performance: **14.7x faster** than pure Python.

#### haversine_distance()

Calculate great-circle distance between two GPS coordinates.

```python
haversine_distance(lat1: float, lon1: float, lat2: float, lon2: float) -> float
```

**Parameters:**
- `lat1` (float): Latitude of point 1 (degrees, range: [-90, 90])
- `lon1` (float): Longitude of point 1 (degrees, range: [-180, 180])
- `lat2` (float): Latitude of point 2 (degrees, range: [-90, 90])
- `lon2` (float): Longitude of point 2 (degrees, range: [-180, 180])

**Returns:**
- `float`: Distance in **meters**

**Formula:**
- Uses Haversine formula with Earth radius = 6,371,000 meters
- Accurate for distances up to ~1000 km

**Example:**
```python
# Distance between NYC and London
nyc_lat, nyc_lon = 40.7128, -74.0060
london_lat, london_lon = 51.5074, -0.1278

distance_m = rust.haversine_distance(nyc_lat, nyc_lon, london_lat, london_lon)
distance_km = distance_m / 1000

print(f"NYC to London: {distance_km:.1f} km")
# Output: NYC to London: 5570.2 km
```

---

#### calculate_bearing()

Calculate compass bearing from point A to point B.

```python
calculate_bearing(lat1: float, lon1: float, lat2: float, lon2: float) -> float
```

**Parameters:**
- Same as `haversine_distance()`

**Returns:**
- `float`: Bearing in degrees [0, 360)
  - 0° = North
  - 90° = East
  - 180° = South
  - 270° = West

**Example:**
```python
# Bearing from NYC to LA
nyc_lat, nyc_lon = 40.7128, -74.0060
la_lat, la_lon = 34.0522, -118.2437

bearing = rust.calculate_bearing(nyc_lat, nyc_lon, la_lat, la_lon)
print(f"NYC to LA bearing: {bearing:.1f}°")
# Output: NYC to LA bearing: 273.7° (West-Southwest)
```

---

### 3. Image Utilities

**Base64 encoding/decoding and image preprocessing.**

Performance: **8.7x faster** for image statistics (other ops have PyO3 overhead).

#### encode_base64()

Encode image bytes to base64 string.

```python
encode_base64(image_bytes: List[int]) -> str
```

**Parameters:**
- `image_bytes` (List[int]): List of byte values [0, 255]

**Returns:**
- `str`: Base64-encoded string

**Example:**
```python
# Encode JPEG bytes
with open('frame.jpg', 'rb') as f:
    image_bytes = list(f.read())

encoded = rust.encode_base64(image_bytes)
print(f"Encoded length: {len(encoded)} chars")
```

---

#### decode_base64()

Decode base64 string to image bytes.

```python
decode_base64(base64_str: str) -> List[int]
```

**Parameters:**
- `base64_str` (str): Base64-encoded string

**Returns:**
- `List[int]`: Decoded byte values [0, 255]

**Example:**
```python
decoded_bytes = rust.decode_base64(encoded_str)

# Write to file
with open('output.jpg', 'wb') as f:
    f.write(bytes(decoded_bytes))
```

---

#### batch_encode_base64()

Encode multiple images in batch.

```python
batch_encode_base64(images: List[List[int]]) -> List[str]
```

**Parameters:**
- `images` (List[List[int]]): List of image byte arrays

**Returns:**
- `List[str]`: List of base64-encoded strings

**Example:**
```python
images = [list(img1_bytes), list(img2_bytes), list(img3_bytes)]
encoded_batch = rust.batch_encode_base64(images)

for i, encoded in enumerate(encoded_batch):
    print(f"Image {i}: {len(encoded)} chars")
```

---

#### batch_decode_base64()

Decode multiple base64 strings in batch.

```python
batch_decode_base64(base64_strs: List[str]) -> List[List[int]]
```

**Parameters:**
- `base64_strs` (List[str]): List of base64-encoded strings

**Returns:**
- `List[List[int]]`: List of decoded byte arrays

**Example:**
```python
encoded_strs = ["iVBORw0KG...", "R0lGODlh...", "...]
decoded_batch = rust.batch_decode_base64(encoded_strs)

print(f"Decoded {len(decoded_batch)} images")
```

---

#### resize_nearest()

Resize image using nearest neighbor interpolation (fast, for preprocessing).

```python
resize_nearest(image: np.ndarray, target_height: int, target_width: int) -> np.ndarray
```

**Parameters:**
- `image` (np.ndarray): Input image (H×W×C uint8 array)
- `target_height` (int): Target height in pixels
- `target_width` (int): Target width in pixels

**Returns:**
- `np.ndarray`: Resized image (target_height × target_width × C uint8)

**Example:**
```python
# Resize 1080p to 224x224 for model input
image = cv2.imread('frame.jpg')  # (1080, 1920, 3)

resized = rust.resize_nearest(image, 224, 224)
print(resized.shape)  # (224, 224, 3)
```

---

#### image_stats()

Calculate mean and standard deviation per channel.

```python
image_stats(image: np.ndarray) -> Tuple[List[float], List[float]]
```

**Parameters:**
- `image` (np.ndarray): Input image (H×W×C uint8 array)

**Returns:**
- `Tuple[List[float], List[float]]`: `(means, stds)` where each is a C-element list

**Performance:**
- 640×480 image: **1.5ms** (vs 13.3ms NumPy) - **8.7x faster**

**Example:**
```python
image = cv2.imread('frame.jpg')

means, stds = rust.image_stats(image)

print(f"Mean RGB: {means}")
print(f"Std RGB:  {stds}")
# Mean RGB: [123.4, 145.2, 98.7]
# Std RGB:  [45.6, 52.1, 38.9]
```

---

#### normalize_image()

Normalize image to [0, 1] range (divide by 255).

```python
normalize_image(image: np.ndarray) -> np.ndarray
```

**Parameters:**
- `image` (np.ndarray): Input image (H×W×C uint8)

**Returns:**
- `np.ndarray`: Normalized image (H×W×C float32), values in [0.0, 1.0]

**Example:**
```python
image = cv2.imread('frame.jpg')  # uint8, [0, 255]

normalized = rust.normalize_image(image)  # float32, [0.0, 1.0]

assert normalized.min() >= 0.0
assert normalized.max() <= 1.0
assert normalized.dtype == np.float32
```

---

## Performance Summary

| Function | Python Baseline | Rust | Speedup |
|----------|----------------|------|---------|
| **ByteTracker IoU** | 473K ops/sec | **74.8M ops/sec** | **157.94x** ⚡⚡⚡ |
| **Haversine Distance** | 174K ops/sec | **2.56M ops/sec** | **14.69x** ⚡⚡ |
| **Image Stats** | 75 ops/sec | **658 ops/sec** | **8.72x** ⚡⚡ |
| **Base64 Encode** | 26.8K ops/sec | 1.6K ops/sec | 0.06x (slower) |
| **Resize Nearest** | 10.6K ops/sec | 5.4K ops/sec | 0.51x (slower) |

**Note:** Base64 and resize are slower due to PyO3 overhead. For these operations, use Python's native `base64` module and OpenCV, which are highly optimized C implementations.

**When to Use Rust:**
- ✅ **ByteTracker** - Always (157x faster)
- ✅ **Geospatial** - Always (14.7x faster)
- ✅ **Image Stats** - Always (8.7x faster)
- ⚠️ **Base64** - Use Python's `base64` module
- ⚠️ **Resize** - Use OpenCV `cv2.resize()`

---

## Error Handling

All Rust functions return PyResult, which raises Python exceptions on error:

```python
import sentinel_rust_utils as rust

try:
    # Invalid base64 string
    decoded = rust.decode_base64("invalid!@#$")
except ValueError as e:
    print(f"Error: {e}")
    # Output: Error: Base64 decode error: Invalid byte 33, offset 7
```

---

## Type Hints

```python
from typing import List, Tuple
import numpy as np

class ByteTracker:
    def __init__(self, iou_threshold: float) -> None: ...
    def update(self, detections: np.ndarray) -> List[Tuple[int, List[float]]]: ...
    def calculate_iou_matrix(self, boxes1: np.ndarray, boxes2: np.ndarray) -> np.ndarray: ...

def haversine_distance(lat1: float, lon1: float, lat2: float, lon2: float) -> float: ...
def calculate_bearing(lat1: float, lon1: float, lat2: float, lon2: float) -> float: ...

def encode_base64(image_bytes: List[int]) -> str: ...
def decode_base64(base64_str: str) -> List[int]: ...
def batch_encode_base64(images: List[List[int]]) -> List[str]: ...
def batch_decode_base64(base64_strs: List[str]) -> List[List[int]]: ...

def resize_nearest(image: np.ndarray, target_height: int, target_width: int) -> np.ndarray: ...
def image_stats(image: np.ndarray) -> Tuple[List[float], List[float]]: ...
def normalize_image(image: np.ndarray) -> np.ndarray: ...
```

---

## Examples

### Complete Tracking Pipeline

```python
import cv2
import numpy as np
import sentinel_rust_utils as rust

# Initialize tracker
tracker = rust.ByteTracker(iou_threshold=0.5)

cap = cv2.VideoCapture('surveillance.mp4')

while True:
    ret, frame = cap.read()
    if not ret:
        break

    # 1. Run object detection (e.g., YOLOv8)
    detections = run_yolo(frame)  # Returns Nx5 array

    # 2. Update tracker (Rust-accelerated)
    tracks = tracker.update(detections)

    # 3. Visualize
    for track_id, bbox in tracks:
        x1, y1, x2, y2, score = bbox
        cv2.rectangle(frame, (int(x1), int(y1)), (int(x2), int(y2)), (0, 255, 0), 2)
        cv2.putText(frame, f"ID: {track_id}", (int(x1), int(y1)-10),
                   cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 255, 0), 2)

    cv2.imshow('Tracking', frame)
    if cv2.waitKey(1) & 0xFF == ord('q'):
        break

cap.release()
```

### Camera Distance Calculation

```python
import sentinel_rust_utils as rust

cameras = [
    ("Cam_001", 40.7128, -74.0060),  # NYC
    ("Cam_002", 40.7580, -73.9855),  # Times Square
    ("Cam_003", 40.7489, -73.9680),  # Central Park
]

print("Camera Distances:")
for i, (name1, lat1, lon1) in enumerate(cameras):
    for j, (name2, lat2, lon2) in enumerate(cameras):
        if i < j:
            dist = rust.haversine_distance(lat1, lon1, lat2, lon2)
            bearing = rust.calculate_bearing(lat1, lon1, lat2, lon2)
            print(f"  {name1} → {name2}: {dist:.0f}m @ {bearing:.1f}°")
```

---

## Building from Source

```bash
# Install Rust (if not already)
curl --proto '=https' --tlsv1.2 -sSf https://sh.rustup.rs | sh

# Install maturin
pip3 install maturin

# Build and install
cd sentinel_rust_utils
maturin build --release
pip3 install target/wheels/*.whl

# Run tests
pytest tests/test_rust_utils.py -v
```

---

## Testing

```bash
# Run full test suite (33 tests)
pytest tests/test_rust_utils.py -v

# Run specific test class
pytest tests/test_rust_utils.py::TestByteTracker -v

# Run benchmarks
python3 benchmarks/rust_vs_python.py
python3 benchmarks/image_utils_benchmark.py
```

---

## License

Part of the Sentinel surveillance system.

---

## Version History

### v0.1.0 (2025-10-15)
- Initial release
- ByteTracker with 157x speedup
- Geospatial utilities with 14.7x speedup
- Image utilities (base64, resize, stats, normalize)
- Full test suite (33 tests, 100% passing)
