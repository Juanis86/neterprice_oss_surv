# syntax=docker/dockerfile:1.4
# Python Detection Engine Dockerfile - OPTIMIZADO sin CUDA (para build rápido)
FROM python:3.11-slim AS base

# Install system dependencies en un solo layer
RUN --mount=type=cache,target=/var/cache/apt,sharing=locked \
    --mount=type=cache,target=/var/lib/apt,sharing=locked \
    apt-get update && apt-get install -y --no-install-recommends \
    libgl1 \
    libglib2.0-0 \
    libsm6 \
    libxext6 \
    libxrender1 \
    libgomp1 \
    ca-certificates \
    && rm -rf /var/lib/apt/lists/*

# ========== STAGE: Dependencies ==========
FROM base AS deps

WORKDIR /tmp

# Copy requirements PRIMERO (instalar deps sin torch)
COPY requirements.txt .
RUN --mount=type=cache,target=/root/.cache/pip \
    pip install --default-timeout=3600 --retries 50 --no-cache-dir -r requirements.txt

# Install PyTorch CPU-only desde PyPI (mucho más rápido, sin CUDA)
# Esto permite que el build complete rápido para probar el sistema
RUN --mount=type=cache,target=/root/.cache/pip \
    pip install --no-cache-dir --index-url https://download.pytorch.org/whl/cpu \
    torch==2.5.1+cpu torchvision==0.20.1+cpu

# ========== STAGE: Runtime ==========
FROM base AS runtime

WORKDIR /app

# Copy Python packages desde stage deps
COPY --from=deps /usr/local/lib/python3.11/site-packages /usr/local/lib/python3.11/site-packages
COPY --from=deps /usr/local/bin /usr/local/bin

# Copy application code (layer que cambia frecuentemente va al final)
COPY --chown=1000:1000 *.py ./

# Download YOLOv8 model (pre-cache) como root
RUN --mount=type=cache,target=/root/.cache/torch \
    python3 -c "from ultralytics import YOLO; YOLO('yolov8n.pt')" && \
    mkdir -p /home/sentinel/.cache && \
    cp -r /root/.cache/torch /home/sentinel/.cache/ && \
    chown -R 1000:1000 /home/sentinel/.cache

# Run as non-root user
RUN useradd -m -u 1000 sentinel && chown -R sentinel:sentinel /app
USER sentinel

# Healthcheck
HEALTHCHECK --interval=30s --timeout=10s --start-period=60s --retries=3 \
    CMD python3 -c "import sys; sys.exit(0)" || exit 1

CMD ["python3", "-u", "detection_service.py"]
