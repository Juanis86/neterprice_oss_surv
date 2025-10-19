#!/bin/bash
# Sentinel System Startup Script
# Inicia todos los servicios necesarios para Unity Dashboard (modo online)

set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
COMPOSE_FILE="$SCRIPT_DIR/deploy/compose/sentinel-complete.yml"

echo "🚀 Iniciando Sentinel System..."
echo "================================================"

# Colores
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
RED='\033[0;31m'
NC='\033[0m'

# Verificar si un servicio está corriendo
check_service() {
    local service=$1
    if docker ps --format '{{.Names}}' | grep -q "$service"; then
        echo -e "${GREEN}✅ $service está corriendo${NC}"
        return 0
    else
        echo -e "${RED}❌ $service no está corriendo${NC}"
        return 1
    fi
}

echo ""
echo "📦 Paso 1: Verificar NATS..."
if check_service "sentinel-nats"; then
    echo "   NATS ya está corriendo"
else
    echo "   Iniciando NATS..."
    docker-compose -f "$COMPOSE_FILE" up -d nats
    sleep 5
fi

echo ""
echo "🌐 Paso 2: Iniciar UI Gateway..."
if check_service "sentinel-ui-gateway"; then
    echo "   Reiniciando UI Gateway..."
    docker stop sentinel-ui-gateway 2>/dev/null || true
    docker rm sentinel-ui-gateway 2>/dev/null || true
fi

echo "   Construyendo e iniciando UI Gateway..."
docker-compose -f "$COMPOSE_FILE" up -d --build ui-gateway

sleep 8

if curl -s http://localhost:8765/health > /dev/null 2>&1; then
    echo -e "${GREEN}✅ UI Gateway está respondiendo en :8765${NC}"
else
    echo -e "${YELLOW}⚠️  UI Gateway puede tardar unos segundos más...${NC}"
fi

echo ""
echo "================================================"
echo -e "${GREEN}✅ Sentinel System iniciado!${NC}"
echo ""
echo "📊 Servicios:"
echo "   - NATS:       nats://localhost:4222"
echo "   - UI Gateway: http://localhost:8765"
echo "   - WebSocket:  ws://localhost:8765/ws"
echo ""
echo "📋 Ver logs:"
echo "   docker logs -f sentinel-ui-gateway"
echo ""
echo "🎮 Unity Dashboard configurado en MODO ONLINE"
echo "   Presiona Play en Unity Editor"
echo ""
