#!/bin/bash
# Script para levantar stack completo de analytics

set -e

echo "========================================="
echo "Iniciando stack de Analytics"
echo "========================================="

cd "$(dirname "$0")/deploy/compose"

# Levantar stack analytics
docker-compose -f analytics-dev.yml up -d

echo ""
echo "✓ Stack de analytics iniciado"
echo ""
echo "Servicios:"
echo "  ✓ Redis (puerto 6381)"
echo "  ✓ NATS (puerto 4222, monitor 8222)"
echo "  ✓ Rust Preprocessor (RTSP → Keyframes)"
echo "  ✓ Python Detection Engine (YOLO + ByteTracker)"
echo ""
echo "Para ver logs: docker-compose -f deploy/compose/analytics-dev.yml logs -f"
echo "Para detener: docker-compose -f deploy/compose/analytics-dev.yml down"
echo "========================================="
