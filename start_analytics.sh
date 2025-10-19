#!/bin/bash
# Script 2: Iniciar stack de analítica
# Propósito: Consumir RTSP, analizar con AI, mostrar detecciones y eventos

set -e

echo "════════════════════════════════════════════"
echo "  🤖 Sentinel - Analytics Stack"
echo "════════════════════════════════════════════"
echo ""

# Verificar que el streaming stack esté corriendo
if ! docker ps | grep -q sentinel-mediamtx; then
    echo "❌ ERROR: El streaming stack no está corriendo"
    echo ""
    echo "Primero inicia el streaming:"
    echo "   ./start_streaming.sh"
    echo ""
    exit 1
fi

# Verificar red sentinel
if ! docker network inspect sentinel &> /dev/null; then
    echo "📡 Creando red Docker 'sentinel'..."
    docker network create sentinel
fi

echo "🔧 Verificando configuración..."

# Verificar que exista el config de preprocessor
if [ ! -f "config/preprocessor.yaml" ]; then
    echo "❌ No existe config/preprocessor.yaml"
    exit 1
fi

# Mostrar config actual
CAMERA_COUNT=$(grep -c "camera_id:" config/preprocessor.yaml || echo "0")
echo "   - Cámaras configuradas: $CAMERA_COUNT"

echo ""
echo "🚀 Iniciando Analytics Stack..."
echo "   Componentes:"
echo "   • Redis Streams (comunicación inter-proceso)"
echo "   • NATS (mensajería de eventos)"
echo "   • Rust Preprocessor (keyframe detection)"
echo "   • Python Detection Engine (YOLO + ByteTracker)"
echo ""

cd deploy/compose

# Build si es necesario
if [ ! "$(docker images -q sentinel-preprocessor 2>/dev/null)" ]; then
    echo "🔨 Building Rust preprocessor..."
    docker-compose -f analytics-dev.yml build preprocessor
fi

if [ ! "$(docker images -q sentinel-detection-engine 2>/dev/null)" ]; then
    echo "🔨 Building Python detection engine..."
    docker-compose -f analytics-dev.yml build detection-engine
fi

# Iniciar servicios
docker-compose -f analytics-dev.yml up -d

echo ""
echo "✅ Analytics Stack iniciado"
echo ""
echo "📊 Servicios activos:"
docker-compose -f analytics-dev.yml ps

echo ""
echo "🔍 Monitoreando eventos (Ctrl+C para salir)..."
echo "════════════════════════════════════════════"
echo ""

# Crear script de monitoreo en tiempo real
cat > /tmp/monitor_analytics.py << 'EOF'
#!/usr/bin/env python3
import asyncio
import json
from datetime import datetime
from nats.aio.client import Client as NATS

async def run():
    nc = NATS()

    try:
        await nc.connect("nats://localhost:4222")
        print("✅ Conectado a NATS")
        print("📡 Escuchando eventos de detección...\n")

        async def message_handler(msg):
            try:
                data = json.loads(msg.data.decode())
                ts = datetime.now().strftime("%H:%M:%S")

                cam_id = data.get('camera_id', 'N/A')
                track_id = data.get('track_id', 'N/A')
                obj_class = data.get('class_name', 'N/A')
                confidence = data.get('confidence', 0)

                print(f"[{ts}] 📹 {cam_id} | ID:{track_id} | {obj_class} ({confidence:.2%})")

            except Exception as e:
                print(f"❌ Error procesando mensaje: {e}")

        # Suscribirse a eventos de detección
        await nc.subscribe("sentinel.detections.>", cb=message_handler)
        await nc.subscribe("sentinel.tracks.>", cb=message_handler)
        await nc.subscribe("sentinel.alerts.>", cb=message_handler)

        # Mantener vivo
        while True:
            await asyncio.sleep(1)

    except KeyboardInterrupt:
        print("\n\n🛑 Deteniendo monitor...")
    except Exception as e:
        print(f"❌ Error: {e}")
    finally:
        await nc.close()

if __name__ == '__main__':
    asyncio.run(run())
EOF

chmod +x /tmp/monitor_analytics.py

# Ejecutar monitor
if command -v python3 &> /dev/null; then
    # Intentar ejecutar monitor
    python3 /tmp/monitor_analytics.py 2>/dev/null || {
        echo "⚠️  No se pudo iniciar monitor automático (falta instalar nats-py)"
        echo ""
        echo "📊 Ver logs manualmente:"
        echo "   Preprocessor:      docker-compose -f analytics-dev.yml logs -f preprocessor"
        echo "   Detection Engine:  docker-compose -f analytics-dev.yml logs -f detection-engine"
        echo "   Redis:             docker exec -it sentinel-analytics-redis redis-cli"
        echo "   NATS:              curl http://localhost:8222/varz"
        echo ""
        echo "🛑 Para detener:"
        echo "   docker-compose -f analytics-dev.yml down"
    }
else
    echo "📊 Ver logs:"
    echo "   docker-compose -f analytics-dev.yml logs -f"
    echo ""
    echo "🛑 Para detener:"
    echo "   docker-compose -f analytics-dev.yml down"
fi
