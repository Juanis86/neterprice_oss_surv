#!/usr/bin/env python3
"""
Demo script to publish mock detection data to NATS
for testing Unity Dashboard without real cameras
"""

import asyncio
import json
import time
import random
from nats.aio.client import Client as NATS

async def publish_mock_detections():
    """Publish mock detection events to NATS"""

    nc = NATS()

    try:
        # Connect to NATS
        await nc.connect("nats://localhost:4222")
        print("✅ Connected to NATS at nats://localhost:4222")

        # Camera IDs for Wildtrack demo
        cameras = ["wildtrack_cam1", "wildtrack_cam2", "wildtrack_cam3"]
        detection_classes = ["person", "bicycle", "car", "motorcycle", "backpack"]

        frame_count = 0

        while True:
            # Simulate detections for each camera
            for cam_id in cameras:
                # Generate 1-5 random detections per camera
                num_detections = random.randint(1, 5)

                for det_id in range(num_detections):
                    # Create mock detection
                    detection = {
                        "site_id": "wildtrack",
                        "cam_id": cam_id,
                        "detection_id": f"{cam_id}_frame_{frame_count}_det_{det_id}",
                        "timestamp": time.time(),
                        "frame_number": frame_count,

                        # Detection data
                        "class": random.choice(detection_classes),
                        "confidence": random.uniform(0.7, 0.99),

                        # 2D bounding box (pixels)
                        "bbox": {
                            "x": random.uniform(0, 1920),
                            "y": random.uniform(0, 1080),
                            "w": random.uniform(50, 300),
                            "h": random.uniform(100, 400)
                        },

                        # 3D position (meters) - simulated
                        "position_3d": {
                            "x": random.uniform(-10, 10),
                            "y": random.uniform(-10, 10),
                            "z": 0.0
                        },

                        # Velocity (m/s)
                        "velocity": {
                            "vx": random.uniform(-2, 2),
                            "vy": random.uniform(-2, 2),
                            "vz": 0.0
                        },

                        # Track ID (persistent across frames)
                        "track_id": f"track_{random.randint(1, 20):03d}"
                    }

                    # Publish to NATS
                    subject = f"events.detection.wildtrack.{cam_id}"
                    payload = json.dumps(detection).encode()
                    await nc.publish(subject, payload)

                print(f"📹 {cam_id}: Published {num_detections} detections (frame {frame_count})")

            frame_count += 1

            # Simulate 10 FPS (100ms delay)
            await asyncio.sleep(0.1)

    except KeyboardInterrupt:
        print("\n🛑 Stopping demo...")
    except Exception as e:
        print(f"❌ Error: {e}")
    finally:
        # Close NATS connection
        await nc.close()
        print("👋 Disconnected from NATS")

if __name__ == "__main__":
    print("=" * 60)
    print("🛡️  SENTINEL - Mock Detection Publisher")
    print("=" * 60)
    print()
    print("Publishing mock detections to NATS...")
    print("- 3 cameras: wildtrack_cam1, wildtrack_cam2, wildtrack_cam3")
    print("- 10 FPS simulation")
    print("- Random detections: person, bicycle, car, etc.")
    print()
    print("Press Ctrl+C to stop")
    print()

    asyncio.run(publish_mock_detections())
