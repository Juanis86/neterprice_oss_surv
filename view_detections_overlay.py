#!/usr/bin/env python3
"""
Visualizador de Videos con Overlays de Detección
Muestra videos del stream RTSP con bounding boxes de personas detectadas por YOLO
"""

import cv2
import numpy as np
from ultralytics import YOLO
import sys

def main():
    print("🎥 Visualizador de Videos con Detección de Personas")
    print("=" * 60)

    # Cargar modelo YOLO
    print("📦 Cargando modelo YOLOv8n...")
    model = YOLO('yolov8n.pt')
    print("✅ Modelo cargado\n")

    # Conectar a stream RTSP
    rtsp_url = "rtsp://localhost:8554/test_stream"
    print(f"🔌 Conectando a: {rtsp_url}")

    cap = cv2.VideoCapture(rtsp_url)

    if not cap.isOpened():
        print(f"❌ Error: No se pudo conectar a {rtsp_url}")
        print("\n💡 Asegúrate de que MediaMTX esté corriendo:")
        print("   docker ps | grep mediamtx")
        sys.exit(1)

    print("✅ Conectado al stream RTSP\n")
    print("📹 Controles:")
    print("   Q - Salir")
    print("   SPACE - Pausar/Reanudar")
    print("=" * 60)
    print()

    frame_count = 0
    total_persons = 0
    paused = False

    try:
        while True:
            if not paused:
                ret, frame = cap.read()
                if not ret:
                    print("⚠️  Fin del stream o error de lectura")
                    break

                frame_count += 1

                # Detectar personas (clase 0 en COCO)
                results = model(frame, classes=[0], verbose=False)

                # Obtener detecciones
                detections = results[0].boxes
                num_persons = len(detections)
                total_persons += num_persons

                # Dibujar bounding boxes y labels
                annotated = results[0].plot()

                # Información en pantalla
                info_bg = np.zeros((100, annotated.shape[1], 3), dtype=np.uint8)

                cv2.putText(info_bg, f"Frame: {frame_count}", (10, 25),
                           cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 0), 2)
                cv2.putText(info_bg, f"Personas Detectadas: {num_persons}", (10, 55),
                           cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 0), 2)
                cv2.putText(info_bg, f"Total Acumulado: {total_persons}", (10, 85),
                           cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 0), 2)

                # Stream info
                cv2.putText(info_bg, "RTSP: localhost:8554/test_stream",
                           (annotated.shape[1] - 400, 25),
                           cv2.FONT_HERSHEY_SIMPLEX, 0.5, (100, 100, 255), 1)
                cv2.putText(info_bg, f"Resolucion: {annotated.shape[1]}x{annotated.shape[0]}",
                           (annotated.shape[1] - 400, 50),
                           cv2.FONT_HERSHEY_SIMPLEX, 0.5, (100, 100, 255), 1)

                # Combinar info con frame
                display = np.vstack([info_bg, annotated])

                # Mostrar
                cv2.imshow('Sentinel - Deteccion de Personas (Q=Salir, SPACE=Pausa)', display)

                # Print cada 30 frames
                if frame_count % 30 == 0:
                    fps = 30.0  # Aproximado
                    print(f"Frame {frame_count:05d} | Personas: {num_persons:2d} | "
                          f"Total: {total_persons:4d} | FPS: ~{fps:.1f}")

            # Manejar teclas
            key = cv2.waitKey(1) & 0xFF

            if key == ord('q') or key == ord('Q'):
                print("\n👋 Saliendo...")
                break
            elif key == ord(' '):
                paused = not paused
                status = "PAUSADO" if paused else "REPRODUCIENDO"
                print(f"\n{'⏸️ ' if paused else '▶️ '} {status}")

    except KeyboardInterrupt:
        print("\n\n👋 Interrumpido por usuario")
    finally:
        cap.release()
        cv2.destroyAllWindows()

    print("\n" + "=" * 60)
    print(f"📊 Resumen de Sesión:")
    print(f"   Frames procesados: {frame_count}")
    print(f"   Total personas detectadas: {total_persons}")
    if frame_count > 0:
        print(f"   Promedio por frame: {total_persons/frame_count:.2f}")
    print("\n✅ Visualización completada")

if __name__ == '__main__':
    main()
