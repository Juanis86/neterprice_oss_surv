#!/usr/bin/env python3
"""
Test script: Webcam → YOLO Detection → Terminal output
Validates person detection using YOLOv8
"""

import cv2
import numpy as np
from ultralytics import YOLO
import sys

def main():
    print("🚀 Iniciando test de detección de personas con webcam...")

    # Load YOLO model
    print("📦 Cargando modelo YOLOv8n...")
    model = YOLO('yolov8n.pt')
    print("✅ Modelo cargado")

    # Open webcam (try /dev/video0 first, then video2, video4)
    cap = None
    for video_id in [0, 2, 4]:
        print(f"🎥 Intentando abrir /dev/video{video_id}...")
        cap = cv2.VideoCapture(video_id)
        if cap.isOpened():
            print(f"✅ Webcam abierta: /dev/video{video_id}")
            break
        cap.release()

    if not cap or not cap.isOpened():
        print("❌ No se pudo abrir ninguna webcam")
        print("   Dispositivos disponibles:")
        import os
        os.system("ls -la /dev/video* 2>/dev/null || echo 'No hay dispositivos /dev/video*'")
        sys.exit(1)

    # Set resolution
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)

    print("\n📹 Presiona 'q' para salir\n")
    print("=" * 60)

    frame_count = 0
    person_detections = 0

    try:
        while True:
            ret, frame = cap.read()
            if not ret:
                print("❌ Error leyendo frame de webcam")
                break

            frame_count += 1

            # Run YOLOv8 detection
            results = model(frame, classes=[0], verbose=False)  # class 0 = person

            # Process detections
            detections = results[0].boxes
            num_persons = len(detections)

            if num_persons > 0:
                person_detections += 1

            # Draw on frame
            annotated = results[0].plot()

            # Add info text
            cv2.putText(annotated, f"Frame: {frame_count}", (10, 30),
                       cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 0), 2)
            cv2.putText(annotated, f"Personas: {num_persons}", (10, 60),
                       cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 0), 2)

            # Print detection info every 30 frames
            if frame_count % 30 == 0:
                print(f"Frame {frame_count:04d} | Personas detectadas: {num_persons} | Total detecciones: {person_detections}")

            # Show frame
            cv2.imshow('Sentinel - Test Detección de Personas (Presiona Q para salir)', annotated)

            # Exit on 'q'
            if cv2.waitKey(1) & 0xFF == ord('q'):
                print("\n👋 Saliendo...")
                break

    except KeyboardInterrupt:
        print("\n👋 Interrumpido por usuario")
    finally:
        cap.release()
        cv2.destroyAllWindows()

    print("=" * 60)
    print(f"\n📊 Resumen:")
    print(f"   Frames procesados: {frame_count}")
    print(f"   Frames con personas: {person_detections}")
    print(f"   Tasa de detección: {person_detections/frame_count*100:.1f}%")
    print("\n✅ Test completado")

if __name__ == '__main__':
    main()
