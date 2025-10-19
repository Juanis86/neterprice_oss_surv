# 🎥 Test Video RTSP Streamer

Sistema para transmitir videos por RTSP en loop infinito para testing de Sentinel.

## 📂 Estructura

```
test_video_rtsp/
├── videos/              # Coloca tus videos aquí (.mp4, .avi, .mkv, .mov)
├── config/
│   └── mediamtx.yml    # Configuración del servidor RTSP
├── docker-compose.yml   # Orquestación de servicios
├── stream_videos.sh     # Script de transmisión en loop
└── README.md           # Esta documentación
```

## 🚀 Uso Rápido

### 1. Agregar Videos

Coloca tus archivos de video en la carpeta `videos/`:

```bash
# Copiar videos a la carpeta
cp /ruta/a/tus/videos/*.mp4 test_video_rtsp/videos/

# O descargar videos de prueba
cd test_video_rtsp/videos
wget https://sample-videos.com/video321/mp4/720/big_buck_bunny_720p_1mb.mp4 -O video1.mp4
```

### 1.b (Opcional) Agregar YouTube Live

Puedes restreamear transmisiones en vivo de YouTube hacia RTSP. Crea el archivo `youtube_streams.txt` dentro de la carpeta `videos/` y coloca una URL por línea:

```bash
cat <<'EOF' > test_video_rtsp/videos/youtube_streams.txt
https://www.youtube.com/watch?v=XXXXXXXXXXX
https://www.youtube.com/watch?v=YYYYYYYYYYY
EOF
```

Al iniciar el sistema se generarán streams RTSP adicionales:

```
rtsp://localhost:8554/youtube_1
rtsp://localhost:8554/youtube_2
...
```

> **Nota:** el contenedor descargará automáticamente la última versión de `yt-dlp` (se necesita conexión a Internet).

### 2. Iniciar el Servidor RTSP

```bash
cd test_video_rtsp
docker compose up -d
```

### 3. Ver los Streams

Cada archivo de video se publica como `sample_N` (según orden alfabético), y cada URL de YouTube Live se restreamea como `youtube_N`. Ejemplos:

```
rtsp://localhost:8554/sample_1
rtsp://localhost:8554/sample_2
rtsp://localhost:8554/youtube_1
```

Prueba uno de ellos (por ejemplo `sample_1`) con:

```bash
# Ver con VLC
vlc rtsp://localhost:8554/sample_1

# Ver con ffplay
ffplay -rtsp_transport tcp rtsp://localhost:8554/sample_1

# Ver información del stream
ffprobe -rtsp_transport tcp rtsp://localhost:8554/sample_1
```

### 4. Conectar Sentinel

Para procesar el stream con Sentinel:

```bash
# Desde el directorio raíz de Sentinel
source /opt/ros/jazzy/setup.bash

ros2 run sentinel_edge_autonomous sentinel_node \
    --ros-args \
    -p sentinel_id:=test_cam_01 \
    -p rtsp_url:=rtsp://localhost:8554/test_stream \
    -p site_id:=test_site \
    -p nats_url:=nats://localhost:4222
```

## 🎛️ Comandos Útiles

### Ver logs en tiempo real

```bash
docker compose logs -f
```

### Detener el streaming

```bash
docker compose down
```

### Reiniciar el streaming

```bash
docker compose restart
```

### Ver streams activos

Abre en tu navegador:
- http://localhost:8888 (HLS web player)

## 📊 Puertos Expuestos

- **8554**: RTSP (protocolo principal)
- **1935**: RTMP (alternativo)
- **8888**: HLS (web streaming)
- **8889**: WebRTC
- **8890/udp**: WebRTC UDP

## 🔧 Configuración Avanzada

### Cambiar calidad del stream

Edita `stream_videos.sh` y modifica los parámetros de FFmpeg:

```bash
# Calidad alta (más CPU)
-c:v libx264 -preset slow -crf 18

# Calidad media (balanceado)
-c:v libx264 -preset medium -crf 23

# Calidad baja (menos CPU) - DEFAULT
-c:v libx264 -preset ultrafast -crf 28
```

### Transmitir múltiples streams

Duplica el servicio `video-feeder` en `docker-compose.yml`:

```yaml
video-feeder-2:
  image: linuxserver/ffmpeg:latest
  container_name: test-video-feeder-2
  environment:
    - STREAM_NAME=stream2
  volumes:
    - ./videos:/videos:ro
```

## 🐛 Troubleshooting

### No se ven videos

```bash
# Verificar que hay videos en la carpeta
ls -lh test_video_rtsp/videos/

# Verificar logs
docker compose logs video-feeder
```

### Error de conexión

```bash
# Verificar que MediaMTX está corriendo
docker ps | grep mediamtx

# Verificar puertos
netstat -tuln | grep 8554
```

### Video se congela

```bash
# Aumentar buffer en FFmpeg (edita stream_videos.sh)
ffmpeg -re -stream_loop -1 -probesize 10M -analyzeduration 10M ...
```

## 📝 Notas

- Los videos se reproducen **consecutivamente** en loop infinito
- Soporta múltiples formatos: MP4, AVI, MKV, MOV
- El orden de reproducción es alfabético
- La transcodificación usa H.264 para compatibilidad máxima
- El servidor RTSP está en la red Docker `sentinel`

## 🔗 URLs de Acceso

| Protocolo | URL | Uso |
|-----------|-----|-----|
| RTSP | `rtsp://localhost:8554/sample_1` | Primer video local |
| RTSP | `rtsp://localhost:8554/sample_2` | Segundo video local (si existe) |
| RTSP | `rtsp://localhost:8554/youtube_1` | Restream YouTube #1 (si está configurado) |
| RTSP | `rtsp://localhost:8554/youtube_2` | Restream YouTube #2 |
| HLS | `http://localhost:8888/sample_1` | Versión HLS del primer video |
| RTMP | `rtmp://localhost:1935/sample_1` | Ingesta RTMP equivalente |

## 💡 Ejemplos de Videos de Prueba

Puedes usar estos videos de dominio público:

```bash
cd test_video_rtsp/videos

# Big Buck Bunny (animación)
wget http://commondatastorage.googleapis.com/gtv-videos-bucket/sample/BigBuckBunny.mp4

# Elephant Dream (animación)
wget http://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ElephantsDream.mp4

# Sample traffic video (si necesitas tráfico vehicular)
# Buscar en: https://www.pexels.com/search/videos/traffic/
```
