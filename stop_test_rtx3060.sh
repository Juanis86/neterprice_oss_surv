#!/bin/bash

# Stop Sentinel Test Instance - RTX 3060

echo "======================================"
echo "🛑 Deteniendo Sentinel Test RTX 3060"
echo "======================================"
echo ""

# 1. Detener procesos ROS2/Python
echo "🤖 Deteniendo Edge Inference..."
pkill -f "sentinel_node" && echo "   ✅ Edge inference detenido" || echo "   ℹ️  No había proceso corriendo"

# 2. Detener Alert Engine
echo "🚨 Deteniendo Alert Engine..."
pkill -f "alert-engine" && echo "   ✅ Alert engine detenido" || echo "   ℹ️  No había proceso corriendo"

# 3. Detener Storage Sink
echo "💾 Deteniendo Storage Sink..."
pkill -f "storage-sink" && echo "   ✅ Storage sink detenido" || echo "   ℹ️  No había proceso corriendo"

# 4. Detener contenedores Docker
echo "🐳 Deteniendo contenedores Docker..."
docker stop sentinel-nats sentinel-clickhouse test-video-rtsp-server test-video-feeder sentinel-qdrant 2>/dev/null || true
echo "   ✅ Contenedores detenidos"

# Opcional: Eliminar contenedores
read -p "¿Eliminar contenedores? (y/N): " -n 1 -r
echo
if [[ $REPLY =~ ^[Yy]$ ]]; then
    docker rm sentinel-nats sentinel-clickhouse test-video-rtsp-server test-video-feeder sentinel-qdrant 2>/dev/null || true
    echo "   ✅ Contenedores eliminados"
fi

# 5. Limpiar logs
read -p "¿Eliminar logs? (y/N): " -n 1 -r
echo
if [[ $REPLY =~ ^[Yy]$ ]]; then
    rm -f /tmp/sentinel_edge_rtx.log
    rm -f /tmp/alert_engine.log
    rm -f /tmp/storage_sink.log
    rm -f /tmp/rtsp_server.log
    echo "   ✅ Logs eliminados"
fi

echo ""
echo "======================================"
echo "✅ Sistema Detenido"
echo "======================================"
echo ""
echo "Para reiniciar: ./launch_test_rtx3060.sh"
echo ""
