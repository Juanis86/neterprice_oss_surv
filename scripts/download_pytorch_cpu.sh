#!/bin/bash
# Descarga PyTorch CPU-only wheels (sin CUDA dependencies)
# Tamaño total: ~230MB en lugar de ~1.2GB
set -e

DEST_DIR="${1:-./pytorch_wheels_cpu}"
PYTHON_VERSION="cp311"

mkdir -p "$DEST_DIR"
cd "$DEST_DIR"

echo "=== Descargando PyTorch CPU-only (SIN CUDA) ==="
echo "Destino: $(pwd)"
echo ""

# PyTorch CPU-only 2.9.0 (sin CUDA)
TORCH_CPU_URL="https://download.pytorch.org/whl/cpu/torch-2.9.0%2Bcpu-${PYTHON_VERSION}-${PYTHON_VERSION}-linux_x86_64.whl"

# TorchVision CPU-only 0.24.0
TORCHVISION_CPU_URL="https://download.pytorch.org/whl/cpu/torchvision-0.24.0%2Bcpu-${PYTHON_VERSION}-${PYTHON_VERSION}-linux_x86_64.whl"

echo "1/2: Descargando torch CPU-only (~230MB)..."
wget --continue \
     --timeout=0 \
     --tries=0 \
     --retry-connrefused \
     --show-progress \
     -O torch-2.9.0+cpu-${PYTHON_VERSION}-${PYTHON_VERSION}-linux_x86_64.whl \
     "$TORCH_CPU_URL"

echo ""
echo "2/2: Descargando torchvision CPU-only (~7MB)..."
wget --continue \
     --timeout=0 \
     --tries=0 \
     --retry-connrefused \
     --show-progress \
     -O torchvision-0.24.0+cpu-${PYTHON_VERSION}-${PYTHON_VERSION}-linux_x86_64.whl \
     "$TORCHVISION_CPU_URL"

echo ""
echo "=== Descarga completada ==="
ls -lh *.whl
echo ""
echo "Uso:"
echo "  pip install --no-cache-dir /path/to/pytorch_wheels_cpu/*.whl"
