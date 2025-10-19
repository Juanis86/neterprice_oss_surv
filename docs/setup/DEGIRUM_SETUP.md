# DeGirum Cloud/Local Inference Setup

Complete guide for setting up DeGirum inference for SENTINEL.

## Table of Contents

1. [Overview](#overview)
2. [Getting DeGirum Cloud Token](#getting-degirum-cloud-token)
3. [Installation](#installation)
4. [Configuration Modes](#configuration-modes)
5. [Testing Cloud Inference](#testing-cloud-inference)
6. [Production Deployment](#production-deployment)
7. [Performance Benchmarks](#performance-benchmarks)
8. [Troubleshooting](#troubleshooting)

---

## Overview

SENTINEL uses **DeGirum PySDK** for flexible YOLO inference across three deployment modes:

| Mode | Use Case | Hardware Required | Latency |
|------|----------|-------------------|---------|
| **Cloud** | Development, testing, prototyping | None (internet only) | 200-500ms |
| **Local** | Production edge deployment | Hailo-8/Orca NPU | 10-30ms |
| **Server** | Centralized inference cluster | Remote Hailo server | 50-150ms |

The **same codebase** works across all three modes - just change one configuration variable.

---

## Getting DeGirum Cloud Token

### Step 1: Create DeGirum Account

1. Go to [https://cs.degirum.com](https://cs.degirum.com)
2. Sign up for a free account (no credit card required)
3. Verify your email address

### Step 2: Generate API Token

1. Log in to DeGirum Cloud Studio
2. Navigate to: **Management → My Tokens**
3. Click **Generate New Token**
4. Copy the token (format: `dg_xxxxxxxxxxxxxxxxxxxxxxxxxxxx`)
5. Token expires after 90 days - set a calendar reminder

### Step 3: Set Environment Variable

```bash
# Add to ~/.bashrc or ~/.zshrc for persistence
export DEGIRUM_CLOUD_TOKEN=dg_FwhiZcXVNxhcRipZmM8pSfv3frLmRZsGapqHv
```

**Important**: Never commit tokens to version control. The config uses `${DEGIRUM_CLOUD_TOKEN}` environment variable expansion.

---

## Installation

### Install DeGirum PySDK

```bash
cd /media/s4bin86/3a7e5939-5195-4f34-bc2f-cbb00b6c15393/home/s4bin86/dev/sentinel

# Install production dependencies
pip3 install -e .

# Or install just DeGirum
pip3 install degirum>=0.14.1
```

### Verify Installation

```bash
python3 -c "import degirum as dg; print(f'DeGirum {dg.__version__} installed')"
```

Expected output:
```
DeGirum 0.14.1 installed
```

---

## Configuration Modes

All configuration is in `config/degirum_config.yaml`.

### Cloud Mode (Testing)

```yaml
mode: "cloud"

cloud:
  token: "${DEGIRUM_CLOUD_TOKEN}"
  zoo_url: "degirum/public"
  server_url: "https://cs.degirum.com"
```

**When to use**: Development, testing without hardware, CI/CD pipelines

### Local Mode (Production)

```yaml
mode: "local"

local:
  zoo_path: "/app/models/degirum"
  device_type: "hailo"
  device_id: 0
```

**When to use**: Production deployment on Hailo-8 NPU devices

**Requirements**:
- Hailo-8 or Orca NPU connected via PCIe or USB
- DeGirum model zoo downloaded locally
- Hailo drivers installed

### Server Mode (Distributed)

```yaml
mode: "server"

server:
  hostname: "10.0.1.100"  # Or use mDNS: hailo-server-01.local
  port: 8778
  zoo_url: "degirum/public"
```

**When to use**: Multiple cameras sharing remote AI server

---

## Testing Cloud Inference

### Quick Test

```bash
export DEGIRUM_CLOUD_TOKEN=dg_FwhiZcXVNxhcRipZmM8pSfv3frLmRZsGapqHv

python3 scripts/test_degirum_cloud.py
```

### Expected Output

```
######################################################################
#                                                                    #
#  SENTINEL DeGirum Cloud Inference Test Suite                      #
#  Real production testing - No mocks, no simulations                #
#                                                                    #
######################################################################

======================================================================
Test 1: DeGirum Cloud Connection
======================================================================
✓ Token: dg_FwhiZcXVNxhcRipZ...
✅ Cloud connection successful

======================================================================
Test 2: Model Loading
======================================================================
Current model: yolov8n
DeGirum model: yolov8n_coco--640x640_quant
Mode: cloud
✅ Model loaded successfully

======================================================================
Test 3: Synthetic Image Inference
======================================================================
Image shape: (640, 640, 3)
Running inference...

Results:
  Detections: 0
  Latency: 287.3 ms
  Classes: []

✅ Inference successful

======================================================================
Test 4: Real Image Inference
======================================================================
Image: datasets/test_images/people.jpg
Shape: (640, 640, 3)
Running inference...
  Run 1: 312.5 ms, 2 detections
  Run 2: 298.7 ms, 2 detections
  Run 3: 291.4 ms, 2 detections

Average latency: 300.9 ms
FPS: 3.3

✅ Real image inference successful

======================================================================
FINAL RESULTS: 7/7 tests passed
======================================================================

✅ ALL TESTS PASSED - DeGirum Cloud integration working!
```

### Test Components

The test suite validates:

1. **Cloud connection** - Verifies token and API access
2. **Model loading** - Confirms YOLO model loads from zoo
3. **Synthetic inference** - Tests with random noise image
4. **Real image inference** - Multiple runs with actual test image
5. **Model switching** - Dynamic YOLOv8n → YOLOv8s → YOLOv8n
6. **Performance metrics** - Latency, FPS, inference count tracking
7. **Batch processing** - 10 sequential inferences

---

## Production Deployment

### Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    Jetson Orin NX (Central)                 │
│  ┌──────────────────────────────────────────────────────┐   │
│  │         RL Commander (PPO/DQN/A3C)                   │   │
│  │  - Monitors all cameras via Redis                    │   │
│  │  - Decides model switches (YOLOv8n/s/m/x)           │   │
│  │  - Optimizes for quality vs latency                  │   │
│  └────────────────┬─────────────────────────────────────┘   │
│                   │ Redis Commands                           │
└───────────────────┼──────────────────────────────────────────┘
                    │
        ┌───────────┴───────────┬───────────────┐
        │                       │               │
        ▼                       ▼               ▼
   ┌─────────┐           ┌─────────┐     ┌─────────┐
   │ Hailo-8 │           │ Hailo-8 │     │ Hailo-8 │
   │ NPU #0  │           │ NPU #1  │     │ NPU #2  │
   │         │           │         │     │         │
   │ Cam 0-2 │           │ Cam 3-5 │     │ Cam 6-8 │
   └─────────┘           └─────────┘     └─────────┘
   YOLOv8n (fast)        YOLOv8s         YOLOv8m (accurate)
   12ms latency          25ms            45ms
```

### Deployment Steps

#### 1. Switch to Local Mode

Edit `config/degirum_config.yaml`:

```yaml
mode: "local"
```

#### 2. Download DeGirum Model Zoo

```bash
# On each Hailo device
mkdir -p /app/models/degirum

# Download Hailo-optimized models
degirum-cli download-zoo \
  --zoo degirum/public \
  --filter "hailo" \
  --output /app/models/degirum
```

#### 3. Launch Model Switchers

```bash
# On Hailo device #0
python3 ros2_workspace/src/sentinel_edge_autonomous/sentinel_edge_autonomous/hailo_model_switcher.py \
  npu_0 cam_00,cam_01,cam_02 local

# On Hailo device #1
python3 ros2_workspace/src/sentinel_edge_autonomous/sentinel_edge_autonomous/hailo_model_switcher.py \
  npu_1 cam_03,cam_04,cam_05 local

# On Hailo device #2
python3 ros2_workspace/src/sentinel_edge_autonomous/sentinel_edge_autonomous/hailo_model_switcher.py \
  npu_2 cam_06,cam_07,cam_08 local
```

#### 4. Verify Heartbeats

```bash
# Check Redis for heartbeats
redis-cli

> GET heartbeat:npu_0
> GET heartbeat:npu_1
> GET heartbeat:npu_2
```

Expected output:
```json
{
  "npu_id": "npu_0",
  "current_model": "yolov8n",
  "switch_count": 0,
  "cameras": ["cam_00", "cam_01", "cam_02"],
  "timestamp": 1729015284.532,
  "status": "healthy",
  "avg_latency_ms": 12.3,
  "fps": 81.3
}
```

---

## Performance Benchmarks

### Cloud Inference (Testing)

| Model | Latency | FPS | Use Case |
|-------|---------|-----|----------|
| YOLOv8n | 280-320ms | 3-3.5 | Development testing |
| YOLOv8s | 350-450ms | 2-2.8 | Algorithm validation |
| YOLOv8m | 500-700ms | 1.4-2 | Accuracy benchmarking |
| YOLOv8x | 900-1200ms | 0.8-1.1 | Quality comparison |

**Network dependency**: Cloud latency varies with internet speed and server load.

### Local Inference (Production)

| Model | Latency (Hailo-8) | FPS | Power | Use Case |
|-------|-------------------|-----|-------|----------|
| YOLOv8n | 10-15ms | 66-100 | 3W | High-speed surveillance (60fps) |
| YOLOv8s | 18-28ms | 35-55 | 4W | Balanced quality/speed (30fps) |
| YOLOv8m | 35-50ms | 20-28 | 5W | High-quality detection (20fps) |
| YOLOv8x | 70-100ms | 10-14 | 5W | Maximum accuracy (10fps) |

**Hardware**: Hailo-8 @ 26 TOPS, 5W max TDP

### Model Switching Overhead

| Operation | Cloud | Local |
|-----------|-------|-------|
| Model load | 2-5s | 500-800ms |
| Memory overhead | 0MB (server-side) | 100-400MB |
| Switch frequency | Limited (cost) | Unlimited |

---

## Troubleshooting

### Error: "DEGIRUM_CLOUD_TOKEN not set"

**Symptom**:
```
❌ DEGIRUM_CLOUD_TOKEN not set

Set it with:
  export DEGIRUM_CLOUD_TOKEN=dg_FwhiZcXVNxhcRipZmM8pSfv3frLmRZsGapqHv
```

**Solution**:
```bash
export DEGIRUM_CLOUD_TOKEN=dg_FwhiZcXVNxhcRipZmM8pSfv3frLmRZsGapqHv

# Make persistent
echo 'export DEGIRUM_CLOUD_TOKEN=dg_FwhiZcXVNxhcRipZmM8pSfv3frLmRZsGapqHv' >> ~/.bashrc
source ~/.bashrc
```

### Error: "Failed to connect to DeGirum Cloud"

**Symptom**:
```
❌ Connection failed: HTTPSConnectionPool(host='cs.degirum.com', port=443)
```

**Causes**:
1. No internet connection
2. Firewall blocking HTTPS (port 443)
3. Invalid or expired token
4. DeGirum service outage

**Solution**:
```bash
# Test internet connectivity
curl -I https://cs.degirum.com

# Verify token format (should start with "dg_")
echo $DEGIRUM_CLOUD_TOKEN

# Check DeGirum status
curl https://status.degirum.com
```

### Error: "Model not found in mappings"

**Symptom**:
```
❌ Model 'yolov9e' not found in mappings.
Available: ['yolov8n', 'yolov8s', 'yolov8m', 'yolov8x', ...]
```

**Solution**: Use supported models from `config/degirum_config.yaml`:

**Cloud models**:
- yolov8n, yolov8s, yolov8m, yolov8x
- yolov8n_pose, yolov8n_seg
- yolov10n, yolov10x

**Hailo models**:
- yolov8n, yolov8s, yolov8m, yolov8x
- yolov8_pose, yolov8_seg
- yolov9_world, yolov10n, yolov10x
- yolo_nas_s

### Error: "Hailo device not found" (Local mode)

**Symptom**:
```
❌ Failed to connect to local device: No Hailo devices detected
```

**Solution**:
```bash
# Check Hailo device status
lspci | grep Hailo

# Expected: "03:00.0 Co-processor: Hailo Technologies Ltd. Hailo-8 AI Processor"

# Install Hailo drivers if missing
sudo apt install hailo-all

# Verify device permissions
ls -l /dev/hailo*

# Should be accessible by current user or add to group
sudo usermod -a -G hailo $USER
```

### Error: High latency in cloud mode

**Symptom**:
```
Average latency: 1200.5 ms  (expected: 280-320ms)
```

**Causes**:
1. Slow internet connection
2. Server overload (peak hours)
3. Large image size

**Solution**:
```bash
# Test internet speed
speedtest-cli

# Reduce image resolution in config
# Edit config/degirum_config.yaml
inference:
  input_size: [416, 416]  # Down from [640, 640]

# Use smaller model
# YOLOv8n is fastest, YOLOv8x is slowest
```

### Error: "DeGirum Engine not available"

**Symptom**:
```
❌ DeGirum Engine not available - CANNOT PROCEED
RuntimeError: DeGirum Engine required for production operation
```

**Solution**:
```bash
# Install DeGirum PySDK
pip3 install degirum>=0.14.1

# Verify installation
python3 -c "import degirum as dg; print('✅ DeGirum installed')"
```

---

## Additional Resources

- **DeGirum Documentation**: [https://docs.degirum.com/pysdk](https://docs.degirum.com/pysdk)
- **Model Zoo**: [https://cs.degirum.com/zoo](https://cs.degirum.com/zoo)
- **Cloud Studio**: [https://cs.degirum.com](https://cs.degirum.com)
- **Hailo Setup**: See `docs/HAILO_SETUP.md` (TODO)
- **SENTINEL Architecture**: See `docs/ARCHITECTURE.md`

---

## Support

For issues with DeGirum integration:

1. Check this troubleshooting guide
2. Review test output: `python3 scripts/test_degirum_cloud.py`
3. Check logs: `journalctl -u sentinel-hailo-switcher`
4. Open issue: [https://github.com/Juanis86/sentinel/issues](https://github.com/Juanis86/sentinel/issues)

For DeGirum PySDK issues:
- DeGirum Support: support@degirum.com
- DeGirum Community: [https://community.degirum.com](https://community.degirum.com)

---

**Last Updated**: 2025-10-15
**SENTINEL Version**: 1.0.0
**DeGirum PySDK**: 0.14.1+
