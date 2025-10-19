#!/usr/bin/env python3
"""
Verify 3D Auto-Detection Works Correctly
========================================

Validates that 3D maps exist and are properly structured for auto-detection.

Usage:
    python3 scripts/verify_3d_autodetect.py
"""

import os
import json
import sys
from pathlib import Path


def verify_camera_map(sentinel_id: str, maps_base_dir: str = "data/sentinel_maps") -> bool:
    """Verify map exists and is valid"""
    map_path = os.path.join(maps_base_dir, sentinel_id)

    print(f"\n{'='*60}")
    print(f"Verifying: {sentinel_id}")
    print(f"{'='*60}")

    # Check directory exists
    if not os.path.exists(map_path):
        print(f"✗ Directory not found: {map_path}")
        return False

    print(f"✓ Directory exists: {map_path}")

    # Check required files
    required_files = {
        "base_scene.ply": "3D point cloud",
        "static_scene.png": "Static background image",
        "reference_depth.npy": "Depth map",
        "map_metadata.json": "Camera metadata"
    }

    all_present = True
    total_size_mb = 0

    for filename, description in required_files.items():
        filepath = os.path.join(map_path, filename)
        if os.path.exists(filepath):
            size_mb = os.path.getsize(filepath) / (1024 * 1024)
            total_size_mb += size_mb
            print(f"✓ {filename:<25} ({description}): {size_mb:.2f} MB")
        else:
            print(f"✗ {filename:<25} MISSING")
            all_present = False

    # Read metadata
    metadata_path = os.path.join(map_path, "map_metadata.json")
    if os.path.exists(metadata_path):
        try:
            with open(metadata_path, 'r') as f:
                metadata = json.load(f)

            print(f"\n📊 Map Metadata:")
            print(f"  Camera ID:      {metadata.get('camera_id', 'N/A')}")
            print(f"  Resolution:     {metadata.get('width', 'N/A')}x{metadata.get('height', 'N/A')}")
            print(f"  Voxel size:     {metadata.get('voxel_size', 'N/A')} m")
            print(f"  Build date:     {metadata.get('build_timestamp', 'N/A')}")
            print(f"  Frames used:    {metadata.get('frames_collected', 'N/A')}")
            print(f"  Depth method:   {metadata.get('depth_method', 'N/A')}")

            # Check if metadata is reasonable
            if metadata.get('frames_collected', 0) < 10:
                print(f"  ⚠️  Warning: Only {metadata.get('frames_collected')} frames used (recommend 50+)")

        except json.JSONDecodeError:
            print(f"✗ map_metadata.json is corrupted")
            all_present = False
        except Exception as e:
            print(f"✗ Error reading metadata: {e}")
            all_present = False

    print(f"\n💾 Total map size: {total_size_mb:.2f} MB")

    if all_present:
        print(f"\n✅ Map is valid and ready for auto-detection")
    else:
        print(f"\n❌ Map is incomplete - rebuild required")

    return all_present


def check_sentinel_node_config(sentinel_id: str) -> dict:
    """Check how Sentinel node will handle this camera"""
    map_path = f"data/sentinel_maps/{sentinel_id}"
    map_exists = os.path.exists(map_path)

    config = {
        "sentinel_id": sentinel_id,
        "map_path": map_path,
        "map_exists": map_exists,
        "will_auto_detect": map_exists,
        "mode": "3D (with spatial awareness)" if map_exists else "2D (no 3D map)"
    }

    return config


def main():
    print("="*60)
    print("3D MAPPING AUTO-DETECTION VERIFICATION")
    print("="*60)

    # Get all camera IDs from data/sentinel_maps/
    maps_dir = "data/sentinel_maps"

    if not os.path.exists(maps_dir):
        print(f"\n❌ Maps directory not found: {maps_dir}")
        print(f"   No 3D maps have been built yet.")
        print(f"\n💡 To build a map, run:")
        print(f"   python3 scripts/demo_3d_mapping_complete.py \\")
        print(f"       --source <rtsp_url_or_video_file> \\")
        print(f"       --camera <camera_id> \\")
        print(f"       --frames 100")
        sys.exit(1)

    camera_ids = [d for d in os.listdir(maps_dir)
                  if os.path.isdir(os.path.join(maps_dir, d))]

    if not camera_ids:
        print(f"\n❌ No camera maps found in {maps_dir}")
        print(f"\n💡 Build your first map:")
        print(f"   python3 scripts/demo_3d_mapping_complete.py \\")
        print(f"       --source test_video.mp4 \\")
        print(f"       --camera cam_test_001 \\")
        print(f"       --frames 50")
        sys.exit(1)

    print(f"\n🔍 Found {len(camera_ids)} camera map(s):")
    for cam_id in camera_ids:
        print(f"  - {cam_id}")

    # Verify each map
    results = {}
    for cam_id in camera_ids:
        results[cam_id] = verify_camera_map(cam_id)

    # Show auto-detection behavior
    print(f"\n{'='*60}")
    print("AUTO-DETECTION BEHAVIOR")
    print(f"{'='*60}")

    for cam_id in camera_ids:
        config = check_sentinel_node_config(cam_id)
        print(f"\n📹 Camera: {cam_id}")
        print(f"   Map path:     {config['map_path']}")
        print(f"   Map exists:   {'✓ Yes' if config['map_exists'] else '✗ No'}")
        print(f"   Will detect:  {'✓ Yes' if config['will_auto_detect'] else '✗ No'}")
        print(f"   Runtime mode: {config['mode']}")

        if config['will_auto_detect']:
            print(f"\n   Expected logs when starting:")
            print(f"   [INFO] Sentinel ID: {cam_id}")
            print(f"   [INFO] ✓ Auto-detected 3D map: {config['map_path']}")
            print(f"   [INFO] ✓ 3D map loaded for ThreatDecisionEngine")
            print(f"   [INFO] ✓ ContextEngine initialized (with 3D spatial awareness)")
        else:
            print(f"\n   Expected logs when starting:")
            print(f"   [INFO] Sentinel ID: {cam_id}")
            print(f"   [WARN] ⚠️  3D map not found at {config['map_path']}")
            print(f"   [INFO]    System will work in 2D mode (no 3D spatial awareness)")

    # Summary
    print(f"\n{'='*60}")
    print("SUMMARY")
    print(f"{'='*60}")

    valid_count = sum(1 for v in results.values() if v)
    total_count = len(results)

    for cam_id, is_valid in results.items():
        status = "✅ READY FOR AUTO-DETECTION" if is_valid else "❌ INVALID (REBUILD REQUIRED)"
        print(f"{cam_id:<30} {status}")

    print(f"\n{valid_count}/{total_count} maps ready for auto-detection")

    if valid_count == total_count:
        print(f"\n🎉 All maps are valid! Auto-detection will work correctly.")
        print(f"\n🚀 To start Sentinel with auto-detection:")
        print(f"   ros2 run sentinel_edge_autonomous sentinel_node \\")
        print(f"       --ros-args -p sentinel_id:={camera_ids[0]}")
        print(f"\n   (Map will be automatically loaded from {maps_dir}/{camera_ids[0]}/)")
        sys.exit(0)
    elif valid_count > 0:
        print(f"\n⚠️  Some maps are valid, but others need to be rebuilt:")
        invalid_cams = [cam for cam, valid in results.items() if not valid]
        for cam in invalid_cams:
            print(f"\n   Rebuild {cam}:")
            print(f"   python3 scripts/demo_3d_mapping_complete.py \\")
            print(f"       --source <rtsp_url_or_video> \\")
            print(f"       --camera {cam} \\")
            print(f"       --frames 100")
        sys.exit(1)
    else:
        print(f"\n❌ All maps are invalid. Please rebuild:")
        for cam in camera_ids:
            print(f"\n   python3 scripts/demo_3d_mapping_complete.py \\")
            print(f"       --source <rtsp_url_or_video> \\")
            print(f"       --camera {cam} \\")
            print(f"       --frames 100")
        sys.exit(1)


if __name__ == '__main__':
    main()
