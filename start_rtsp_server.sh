#!/bin/bash
# Script para levantar servidor RTSP con videos de prueba

set -e

echo "========================================="
echo "Iniciando servidor RTSP con videos"
echo "========================================="

cd "$(dirname "$0")/test_video_rtsp"

# Levantar stack RTSP
docker-compose up -d

echo ""
echo "✓ Servidor RTSP iniciado"
echo ""
echo "Streams disponibles:"
echo "  rtsp://localhost:8554/test_stream"
echo "  http://localhost:8889/test_stream (WebRTC)"
echo "  http://localhost:8888 (HLS)"
echo ""
echo "Para ver logs: docker-compose -f test_video_rtsp/docker-compose.yml logs -f"
echo "Para detener: docker-compose -f test_video_rtsp/docker-compose.yml down"
echo "========================================="
