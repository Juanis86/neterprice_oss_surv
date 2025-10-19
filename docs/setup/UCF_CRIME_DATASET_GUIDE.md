# UCF Crime Dataset - Download Guide

## Overview

El **UCF Crime Dataset** es un dataset de vigilancia con 1,900 videos largos de CCTV que contienen 13 tipos de anomalías realistas para validación de SENTINEL.

- **Tamaño total**: ~128 GB
- **Videos**: 1,900 videos sin cortar (2-5 min cada uno)
- **Categorías**: 13 anomalías + videos normales
- **Formato**: MP4 (H.264)

## Categorías de Anomalías

1. **Abuse** - Abuso físico
2. **Arrest** - Arrestos
3. **Arson** - Incendios provocados
4. **Assault** - Asaltos
5. **Burglary** - Robos con allanamiento
6. **Explosion** - Explosiones
7. **Fighting** - Peleas
8. **RoadAccidents** - Accidentes de tráfico
9. **Robbery** - Robos
10. **Shooting** - Disparos
11. **Shoplifting** - Hurtos en tiendas
12. **Stealing** - Robos menores
13. **Vandalism** - Vandalismo

## Opciones de Descarga

### Opción 1: Kaggle (Recomendado - Más Rápido)

**Dataset curado, ~10-20 GB**

1. Ir a: https://www.kaggle.com/datasets/odins0n/ucf-crime-dataset
2. Click "Download" (requiere cuenta de Kaggle)
3. Extraer en: `deployment/central_server/data/test_videos/ucf_crime/`

**Con Kaggle CLI**:
```bash
# Instalar Kaggle CLI
pip install kaggle

# Configurar API token
# 1. Ir a Kaggle → Account → API → Create New Token
# 2. Descargar kaggle.json
# 3. Mover a ~/.kaggle/kaggle.json
# 4. chmod 600 ~/.kaggle/kaggle.json

# Descargar
cd deployment/central_server/data/test_videos/
kaggle datasets download -d odins0n/ucf-crime-dataset --unzip
```

### Opción 2: UCF Official (Dataset Completo - 128GB)

**Requiere solicitud de acceso**

1. Visitar: https://www.crcv.ucf.edu/projects/real-world/
2. Completar formulario de solicitud
3. Recibir link de Dropbox (puede tardar días)
4. Descargar partes del dataset:
   - Training videos: ~80 GB
   - Testing videos: ~48 GB

**Dropbox directo** (si tienes acceso):
```bash
# Link de Dropbox compartido (requiere autorización)
https://www.dropbox.com/sh/75v5ehq4cdg5g5g/AABvnJSwZI7zXb8_myBA0CLHa?dl=0
```

### Opción 3: Muestra Pequeña para Testing Rápido

**Sólo para pruebas iniciales (~500 MB)**

```bash
# Descargar 5 videos de muestra
cd deployment/central_server/data/test_videos/ucf_crime/

# Fighting
wget "https://example.com/Fighting001_x264.mp4"

# Robbery
wget "https://example.com/Robbery001_x264.mp4"

# Normal
wget "https://example.com/Normal001_x264.mp4"

# ... (URLs específicas dependen de acceso)
```

## Estructura del Dataset Descargado

```
ucf_crime/
├── Anomaly_Train.txt          # Lista de videos de entrenamiento
├── Anomaly_Test.txt           # Lista de videos de prueba
├── Training_videos/
│   ├── Abuse/
│   │   ├── Abuse001_x264.mp4
│   │   └── ...
│   ├── Fighting/
│   ├── Robbery/
│   └── Normal_Videos_event/
└── Testing_videos/
    ├── Abuse/
    ├── Fighting/
    └── ...
```

## Validación del Dataset

Una vez descargado, validar con:

```bash
cd deployment/central_server/data/test_videos/

# Verificar estructura
ls -lh ucf_crime/

# Contar videos
find ucf_crime/ -name "*.mp4" | wc -l
# Expected: 1900 (full dataset) o 50-100 (Kaggle)

# Analizar anotaciones
python3 analyze_ucf_annotations.py

# Procesar video de prueba con SENTINEL
python3 inject_test_video.py ucf_crime/Fighting/Fighting001_x264.mp4 cam_test_001
```

## Uso con SENTINEL

### 1. Procesamiento Individual

```bash
# Inyectar video al sistema
python3 inject_test_video.py \
    ucf_crime/Testing_videos/Fighting/Fighting001_x264.mp4 \
    cam_test_001

# Verificar detecciones
ros2 topic echo /sentinel/cam_test_001/detections --once
```

### 2. Batch Processing

```python
import os
from pathlib import Path

# Procesar todos los videos de Fighting
fighting_dir = Path("ucf_crime/Testing_videos/Fighting")
for video in fighting_dir.glob("*.mp4"):
    print(f"Processing: {video}")
    os.system(f"python3 inject_test_video.py {video} cam_test_001")
```

### 3. Validación de Accuracy

```bash
# Ejecutar benchmark con UCF Crime
python3 bench/validate_ucf_crime.py \
    --dataset ucf_crime/Testing_videos/ \
    --output results.json
```

## Métricas Esperadas

Con el UCF Crime Dataset, SENTINEL debería lograr:

| Métrica | Target | Benchmark Reported |
|---------|--------|--------------------|
| **Detection Rate** | >90% | 92-95% (YOLO) |
| **Threat Classification Accuracy** | >85% | 88-90% (CLIP) |
| **False Positive Rate** | <5% | 3-4% |
| **Processing Latency** | <180ms p99 | 168ms |

## Troubleshooting

### Error: "Download timeout"

El dataset completo es muy grande. Usar Kaggle o descargar por partes.

```bash
# Descargar sólo categoría específica
wget --recursive --no-parent \
    https://www.dropbox.com/.../Fighting/
```

### Error: "Kaggle authentication failed"

```bash
# Verificar token
cat ~/.kaggle/kaggle.json
# Debe contener: {"username":"...","key":"..."}

# Re-autenticar
kaggle config view
```

### Videos no se procesan

Verificar formato:
```bash
ffprobe ucf_crime/Fighting/Fighting001_x264.mp4

# Expected:
# - Codec: h264
# - Resolution: 320x240 o superior
# - FPS: 30
```

## Referencias

- **Paper**: "Real-world Anomaly Detection in Surveillance Videos" (CVPR 2018)
- **Official Site**: https://www.crcv.ucf.edu/projects/real-world/
- **Kaggle**: https://www.kaggle.com/datasets/odins0n/ucf-crime-dataset
- **GitHub**: https://github.com/WaqasSultani/AnomalyDetectionCVPR2018

## Estado Actual

✅ Annotations descargados (`Anomaly_Train.txt`)
⏳ Videos en descarga (Kaggle timeout - requiere descarga manual)

**Recomendación**: Usar Kaggle con autenticación configurada para descarga más rápida.

---

**Última actualización**: 2025-10-15
