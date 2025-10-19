#!/bin/bash
# Script 1: Iniciar servidor RTSP con videos de prueba
# Propósito: Servir streams de video para que el stack de analítica los consuma

set -e

echo "════════════════════════════════════════════"
echo "  🎥 Sentinel - Streaming Stack"
echo "════════════════════════════════════════════"
echo ""

# Verificar red sentinel
if ! docker network inspect sentinel &> /dev/null; then
    echo "📡 Creando red Docker 'sentinel'..."
    docker network create sentinel
fi

# Iniciar stack RTSP
echo "🚀 Iniciando MediaMTX + Video Feeders..."
cd deploy/compose
docker-compose -f rtsp-dev.yml up -d

echo ""
echo "✅ Streaming Stack iniciado"
echo ""
echo "📡 Streams RTSP disponibles:"
echo "   - rtsp://localhost:8554/test_stream"
echo ""
echo "🌐 WebRTC/HLS:"
echo "   - http://localhost:8889/test_stream (WebRTC)"
echo "   - http://localhost:8888/test_stream (HLS)"
echo ""
echo "📸 Snapshots HTTP:"
echo "   - http://localhost:9090/snapshot/cam_01"
echo "   - http://localhost:9090/snapshot/cam_02"
echo "   - http://localhost:9090/snapshot/cam_03"
echo "   - http://localhost:9090/snapshot/cam_04"
echo ""
echo "📊 Para ver logs:"
echo "   docker-compose -f deploy/compose/rtsp-dev.yml logs -f"
echo ""
echo "🛑 Para detener:"
echo "   docker-compose -f deploy/compose/rtsp-dev.yml down"
echo ""
