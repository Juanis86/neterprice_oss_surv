#!/bin/bash
# Script para instalar PyTorch manualmente evitando timeouts de red
# Uso: ./install_pytorch_manual.sh [directorio_destino]

set -e

DEST_DIR="${1:-./pytorch_wheels}"
PYTHON_VERSION="cp311"  # Python 3.11
TORCH_VERSION="2.9.0"
TORCHVISION_VERSION="0.24.0"

# URLs directas de PyPI (verificadas)
TORCH_URL="https://files.pythonhosted.org/packages/05/cc/49566caaa218872ec9a2912456f470ff92649894a4bc2e5274aa9ef87c4a/torch-${TORCH_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl"
TORCHVISION_URL="https://files.pythonhosted.org/packages/04/dd/9a7b86d80f2234930c57f9a14f8cb7e3434efd56ffe43e798cc25f78a6e0/torchvision-${TORCHVISION_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl"

echo "========================================="
echo "PyTorch Manual Installer"
echo "========================================="
echo "Torch version: ${TORCH_VERSION}"
echo "TorchVision version: ${TORCHVISION_VERSION}"
echo "Destination: ${DEST_DIR}"
echo "========================================="

# Crear directorio destino
mkdir -p "${DEST_DIR}"
cd "${DEST_DIR}"

# Función para descargar con reintentos
download_with_retry() {
    local url="$1"
    local filename="$2"
    local max_attempts=5
    local attempt=1

    while [ $attempt -le $max_attempts ]; do
        echo ""
        echo "Intento $attempt/$max_attempts: Descargando $filename..."
        echo "URL: $url"

        if wget --continue \
                --timeout=600 \
                --tries=3 \
                --retry-connrefused \
                --waitretry=10 \
                --show-progress \
                -O "$filename" \
                "$url"; then
            echo "✓ Descarga exitosa: $filename"
            return 0
        else
            echo "✗ Intento $attempt falló"
            attempt=$((attempt + 1))

            if [ $attempt -le $max_attempts ]; then
                echo "Esperando 30 segundos antes de reintentar..."
                sleep 30
            fi
        fi
    done

    echo "ERROR: No se pudo descargar $filename después de $max_attempts intentos"
    return 1
}

# Descargar PyTorch
echo ""
echo "========================================="
echo "1/2: Descargando PyTorch (${TORCH_VERSION})"
echo "Tamaño aproximado: 900 MB"
echo "========================================="

if [ -f "torch-${TORCH_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" ]; then
    echo "✓ PyTorch ya descargado, verificando..."
    # Verificar que no esté corrupto
    if python3 -m zipfile -t "torch-${TORCH_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" 2>/dev/null; then
        echo "✓ Archivo válido, saltando descarga"
    else
        echo "✗ Archivo corrupto, re-descargando..."
        rm -f "torch-${TORCH_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl"
        download_with_retry "$TORCH_URL" "torch-${TORCH_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" || exit 1
    fi
else
    download_with_retry "$TORCH_URL" "torch-${TORCH_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" || exit 1
fi

# Descargar TorchVision
echo ""
echo "========================================="
echo "2/2: Descargando TorchVision (${TORCHVISION_VERSION})"
echo "Tamaño aproximado: 8 MB"
echo "========================================="

if [ -f "torchvision-${TORCHVISION_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" ]; then
    echo "✓ TorchVision ya descargado, verificando..."
    if python3 -m zipfile -t "torchvision-${TORCHVISION_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" 2>/dev/null; then
        echo "✓ Archivo válido, saltando descarga"
    else
        echo "✗ Archivo corrupto, re-descargando..."
        rm -f "torchvision-${TORCHVISION_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl"
        download_with_retry "$TORCHVISION_URL" "torchvision-${TORCHVISION_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" || exit 1
    fi
else
    download_with_retry "$TORCHVISION_URL" "torchvision-${TORCHVISION_VERSION}-${PYTHON_VERSION}-${PYTHON_VERSION}-manylinux_2_28_x86_64.whl" || exit 1
fi

# Resumen
echo ""
echo "========================================="
echo "✓ DESCARGA COMPLETADA"
echo "========================================="
echo "Archivos descargados en: $(pwd)"
ls -lh *.whl
echo ""
echo "Para instalar en un contenedor Docker:"
echo "  1. Copia estos archivos al contexto de build"
echo "  2. En el Dockerfile agrega:"
echo "     COPY pytorch_wheels/*.whl /tmp/"
echo "     RUN pip install --no-cache-dir /tmp/*.whl"
echo ""
echo "Para instalar localmente:"
echo "  pip install $(pwd)/*.whl"
echo "========================================="
