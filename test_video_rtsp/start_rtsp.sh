#!/bin/bash

# Script para iniciar el servidor RTSP de videos de prueba

set -e

echo "======================================"
echo "🎥 Iniciando Servidor RTSP de Prueba"
echo "======================================"
echo ""

# Directorio base
DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
cd "$DIR"

# Verificar red sentinel
if ! docker network inspect sentinel &> /dev/null; then
    echo "📡 Creando red Docker 'sentinel'..."
    docker network create sentinel
fi

# Detener contenedores existentes si existen
echo "🧹 Limpiando contenedores existentes..."
docker stop test-video-rtsp-server 2>/dev/null || true
docker rm test-video-rtsp-server 2>/dev/null || true
docker stop test-video-feeder 2>/dev/null || true
docker rm test-video-feeder 2>/dev/null || true

VIDEO_DIR="$DIR/videos"
YOUTUBE_LIST="$VIDEO_DIR/youtube_streams.txt"

# Detectar videos locales
mapfile -d '' -t LOCAL_VIDEO_FILES < <(find "$VIDEO_DIR" -maxdepth 1 -type f \( -iname "*.mp4" -o -iname "*.mkv" -o -iname "*.mov" -o -iname "*.avi" \) -print0 | sort -z)
LOCAL_VIDEO_COUNT=${#LOCAL_VIDEO_FILES[@]}

# Detectar streams de YouTube configurados
if [ -f "$YOUTUBE_LIST" ]; then
    mapfile -t YOUTUBE_URLS < <(sed 's/#.*$//' "$YOUTUBE_LIST" | awk 'NF')
else
    YOUTUBE_URLS=()
fi

if [ "$LOCAL_VIDEO_COUNT" -eq 0 ] && [ "${#YOUTUBE_URLS[@]}" -eq 0 ]; then
    echo "❌ No se encontraron videos locales ni lista de YouTube."
    echo ""
    echo "Opciones:"
    echo "  • Copia archivos de video a: test_video_rtsp/videos/"
    echo "  • O añade URLs de YouTube Live en: test_video_rtsp/videos/youtube_streams.txt"
    echo ""
    exit 1
fi

if [ "$LOCAL_VIDEO_COUNT" -gt 0 ]; then
    echo "✅ Videos locales encontrados:"
    for file in "${LOCAL_VIDEO_FILES[@]}"; do
        name=$(basename "$file")
        size=$(du -h "$file" | awk '{print $1}')
        echo "   - $name ($size)"
    done
    echo ""
else
    echo "ℹ️ No se transmitirán videos locales."
    echo ""
fi

if [ "${#YOUTUBE_URLS[@]}" -gt 0 ]; then
    echo "✅ Fuentes YouTube Live configuradas:"
    idx=1
    for url in "${YOUTUBE_URLS[@]}"; do
        echo "   - Stream #$idx → $url"
        idx=$((idx + 1))
    done
    echo ""
fi

# Iniciar MediaMTX
echo "🚀 Iniciando MediaMTX (servidor RTSP)..."
docker run -d \
    --name test-video-rtsp-server \
    --network sentinel \
    -p 8554:8554 \
    -p 1935:1935 \
    -p 8888:8888 \
    -p 8889:8889 \
    -p 8890:8890/udp \
    bluenviron/mediamtx:latest

sleep 3
echo "✅ MediaMTX iniciado en puerto 8554"
echo ""

# Preparar opciones de cookies y variables para yt-dlp
COOKIE_MOUNT=""
YDL_ENV_OPTS=( )

if [ -n "$YDL_COOKIES" ] && [ -f "$YDL_COOKIES" ]; then
    # Montar cookies al contenedor y exponer ruta interna fija
    COOKIE_MOUNT="-v $YDL_COOKIES:/cookies.txt:ro"
    YDL_ENV_OPTS+=("-e" "YDL_COOKIES=/cookies.txt")
elif [ -n "$YDL_COOKIES" ]; then
    # Pasar tal cual (la ruta debe existir dentro del contenedor)
    YDL_ENV_OPTS+=("-e" "YDL_COOKIES=$YDL_COOKIES")
fi

# Verbose y flags opcionales
[ -n "$YT_DLP_VERBOSE" ] && YDL_ENV_OPTS+=("-e" "YT_DLP_VERBOSE=$YT_DLP_VERBOSE")
[ -n "$YDL_NO_CHECK_CERT" ] && YDL_ENV_OPTS+=("-e" "YDL_NO_CHECK_CERT=$YDL_NO_CHECK_CERT")
[ -n "$YOUTUBE_FORMAT" ] && YDL_ENV_OPTS+=("-e" "YOUTUBE_FORMAT=$YOUTUBE_FORMAT")

# Iniciar video feeder
echo "🎬 Iniciando transmisión de videos..."
docker run -d \
    --name test-video-feeder \
    --network sentinel \
    -v "$DIR/videos:/videos:ro" \
    -v "$DIR/stream_videos.sh:/stream_videos.sh:ro" \
    ${COOKIE_MOUNT} \
    "${YDL_ENV_OPTS[@]}" \
    --entrypoint /bin/bash \
    linuxserver/ffmpeg:latest \
    /stream_videos.sh

sleep 5

echo ""
echo "======================================"
echo "✅ Servidor RTSP Activo"
echo "======================================"
echo ""
echo "📡 Streams RTSP disponibles:"
if [ "$LOCAL_VIDEO_COUNT" -gt 0 ]; then
    idx=1
    while [ $idx -le $LOCAL_VIDEO_COUNT ]; do
        echo "   rtsp://localhost:8554/sample_${idx}"
        idx=$((idx + 1))
    done
fi
if [ "${#YOUTUBE_URLS[@]}" -gt 0 ]; then
    idx=1
    for _ in "${YOUTUBE_URLS[@]}"; do
        echo "   rtsp://localhost:8554/youtube_${idx}"
        idx=$((idx + 1))
    done
fi
echo ""
echo "🔍 Probar un stream (ejemplo sample_1):"
echo "   ffplay -rtsp_transport tcp rtsp://localhost:8554/sample_1"
echo "   vlc rtsp://localhost:8554/sample_1"
echo ""
echo "📊 Ver logs:"
echo "   docker logs -f test-video-feeder"
echo ""
echo "🛑 Detener:"
echo "   docker stop test-video-rtsp-server test-video-feeder"
echo "   docker rm test-video-rtsp-server test-video-feeder"
echo ""
echo "======================================"
