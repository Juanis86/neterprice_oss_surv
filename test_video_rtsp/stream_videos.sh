#!/bin/bash

# Streamer de cámaras virtuales:
# - Cada archivo local en /videos/ se publica como sample_N (loop infinito)
# - Cada URL en youtube_streams.txt se restreamea como youtube_N

set -e

VIDEO_DIR="/videos"
# Nombre correcto del contenedor MediaMTX lanzado por start_rtsp.sh
# (antes apuntaba a "mediamtx" y no existía en la red Docker, causando 404 en WHEP)
RTSP_SERVER="test-video-rtsp-server:8554"
YOUTUBE_LIST_FILE="$VIDEO_DIR/youtube_streams.txt"
YOUTUBE_FORMAT="${YOUTUBE_FORMAT:-best}"

LOCAL_PIDS=()
YOUTUBE_PIDS=()

echo "======================================"
echo "🎥 RTSP Streamer (Local + YouTube)"
echo "======================================"
echo ""

echo "⏳ Esperando a MediaMTX..."
sleep 5

if [ ! -d "$VIDEO_DIR" ]; then
    echo "❌ Directorio $VIDEO_DIR no existe"
    exit 1
fi

mapfile -d '' -t LOCAL_FILES < <(find "$VIDEO_DIR" -maxdepth 1 -type f \( -iname "*.mp4" -o -iname "*.mkv" -o -iname "*.mov" -o -iname "*.avi" \) -print0 | sort -z)
LOCAL_COUNT=${#LOCAL_FILES[@]}

if [ "$LOCAL_COUNT" -gt 0 ]; then
    echo "✅ Videos locales encontrados:"
    idx=1
    for file in "${LOCAL_FILES[@]}"; do
        size=$(du -h "$file" | awk '{print $1}')
        echo "   - sample_${idx}: $(basename "$file") ($size)"
        idx=$((idx + 1))
    done
    echo ""
else
    echo "ℹ️ No se encontraron videos locales en $VIDEO_DIR"
    echo ""
fi

if [ -f "$YOUTUBE_LIST_FILE" ]; then
    mapfile -t YOUTUBE_URLS < <(sed 's/#.*$//' "$YOUTUBE_LIST_FILE" | awk 'NF')
else
    YOUTUBE_URLS=()
fi

ensure_yt_dlp() {
    if command -v yt-dlp >/dev/null 2>&1; then
        return 0
    fi

    echo "⬇️ Descargando yt-dlp (requerido para YouTube Live)..."
    if command -v curl >/dev/null 2>&1; then
        curl -L "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp" -o /usr/local/bin/yt-dlp
    elif command -v wget >/dev/null 2>&1; then
        wget -O /usr/local/bin/yt-dlp "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp"
    else
        echo "❌ No se pudo instalar yt-dlp (falta curl o wget)."
        return 1
    fi
    chmod +x /usr/local/bin/yt-dlp
}

start_local_stream() {
    local file="$1"
    local name="$2"
    local idx="$3"

    (
        while true; do
            echo ""
            echo "▶️ sample_${idx} → $(basename "$file")"
            ffmpeg -re -stream_loop -1 \
                -i "$file" \
                -c:v libx264 \
                -preset veryfast \
                -tune zerolatency \
                -c:a aac \
                -ar 44100 \
                -ac 2 \
                -f rtsp \
                -rtsp_transport tcp \
                rtsp://$RTSP_SERVER/$name

            echo "⚠️ FFmpeg sample_${idx} finalizó. Reiniciando en 5 segundos..."
            sleep 5
        done
    ) &
    LOCAL_PIDS+=($!)
}

start_youtube_stream() {
    local url="$1"
    local name="$2"
    local idx="$3"

    (
        while true; do
            echo ""
            echo "▶️ YouTube Live #$idx"
            echo "   Origen: $url"
            echo "   Destino: rtsp://$RTSP_SERVER/$name"

            # Opciones comunes para yt-dlp
            YDL_OPTS=("-g" "-f" "${YOUTUBE_FORMAT}")
            [ -n "$YDL_COOKIES" ] && YDL_OPTS+=("--cookies" "$YDL_COOKIES")
            [ "$YDL_NO_CHECK_CERT" = "1" ] && YDL_OPTS+=("--no-check-certificates")
            [ "$YT_DLP_VERBOSE" = "1" ] && YDL_OPTS+=("-v")

            # Intento 1: formato solicitado (por defecto: best)
            stream_url_raw=$(yt-dlp "${YDL_OPTS[@]}" "$url" 2>/tmp/yt-dlp-$idx.log || true)
            stream_url=$(echo "$stream_url_raw" | head -n 1)

            # Intento 2: preferir HLS para mayor compatibilidad con ffmpeg
            if [ -z "$stream_url" ]; then
                echo "ℹ️ Fallback #1 → best[protocol^=m3u8]"
                stream_url_raw=$(yt-dlp -g -f "best[protocol^=m3u8]" ${YDL_COOKIES:+--cookies "$YDL_COOKIES"} ${YDL_NO_CHECK_CERT:+--no-check-certificates} "$url" 2>>/tmp/yt-dlp-$idx.log || true)
                stream_url=$(echo "$stream_url_raw" | head -n 1)
            fi

            # Intento 3: live-from-start por si el evento es Live-DVR
            if [ -z "$stream_url" ]; then
                echo "ℹ️ Fallback #2 → --live-from-start best"
                stream_url_raw=$(yt-dlp --live-from-start -g -f "best" ${YDL_COOKIES:+--cookies "$YDL_COOKIES"} ${YDL_NO_CHECK_CERT:+--no-check-certificates} "$url" 2>>/tmp/yt-dlp-$idx.log || true)
                stream_url=$(echo "$stream_url_raw" | head -n 1)
            fi

            if [ -z "$stream_url" ]; then
                echo "⚠️ No se pudo resolver el stream (ver /tmp/yt-dlp-$idx.log). Reintentando en 10 s..."
                [ "$YT_DLP_VERBOSE" = "1" ] && tail -n 50 /tmp/yt-dlp-$idx.log || true
                sleep 10
                continue
            fi

            ffmpeg -re -i "$stream_url" \
                -reconnect 1 -reconnect_streamed 1 -reconnect_delay_max 2 \
                -c:v libx264 \
                -preset veryfast \
                -tune zerolatency \
                -c:a aac \
                -ar 44100 \
                -ac 2 \
                -f rtsp \
                -rtsp_transport tcp \
                rtsp://$RTSP_SERVER/$name

            echo "🔁 Stream YouTube #$idx terminó. Reintentando en 5 s..."
            sleep 5
        done
    ) &
    YOUTUBE_PIDS+=($!)
}

cleanup() {
    echo ""
    echo "🛑 Deteniendo streams..."

    for pid in "${LOCAL_PIDS[@]}"; do
        kill "$pid" 2>/dev/null || true
    done

    for pid in "${YOUTUBE_PIDS[@]}"; do
        kill "$pid" 2>/dev/null || true
    done

    wait "${LOCAL_PIDS[@]}" "${YOUTUBE_PIDS[@]}" 2>/dev/null || true
}

trap 'cleanup; exit 0' INT TERM

if [ "$LOCAL_COUNT" -eq 0 ] && [ "${#YOUTUBE_URLS[@]}" -eq 0 ]; then
    echo "❌ No hay contenido para transmitir (videos locales ni URLs de YouTube)."
    exit 1
fi

if [ "$LOCAL_COUNT" -gt 0 ]; then
    idx=1
    for file in "${LOCAL_FILES[@]}"; do
        start_local_stream "$file" "sample_${idx}" "$idx"
        idx=$((idx + 1))
    done
fi

if [ "${#YOUTUBE_URLS[@]}" -gt 0 ]; then
    if ensure_yt_dlp; then
        idx=1
        for url in "${YOUTUBE_URLS[@]}"; do
            start_youtube_stream "$url" "youtube_${idx}" "$idx"
            idx=$((idx + 1))
        done
    else
        echo "⚠️ Se omitieron restreams de YouTube (yt-dlp no disponible)."
    fi
fi

echo "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
echo "Streams activos:"
if [ "$LOCAL_COUNT" -gt 0 ]; then
    idx=1
    while [ $idx -le $LOCAL_COUNT ]; do
        echo "  • rtsp://localhost:8554/sample_${idx}"
        idx=$((idx + 1))
    done
fi
if [ "${#YOUTUBE_URLS[@]}" -gt 0 ]; then
    idx=1
    for _ in "${YOUTUBE_URLS[@]}"; do
        echo "  • rtsp://localhost:8554/youtube_${idx}"
        idx=$((idx + 1))
    done
fi
echo "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
echo "Presiona Ctrl+C para detener"
echo "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"

wait
