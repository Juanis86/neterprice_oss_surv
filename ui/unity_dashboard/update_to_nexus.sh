#!/bin/bash
# Script de actualización masiva: Sentinel → NEXUS

echo "🔷 Actualizando proyecto Unity a NEXUS Corp..."

cd Assets/Scripts

# Actualizar namespaces
find . -name "*.cs" -exec sed -i 's/namespace Sentinel/namespace Nexus/g' {} \;
find . -name "*.cs" -exec sed -i 's/using Sentinel/using Nexus/g' {} \;

# Actualizar textos en UI
find . -name "*.cs" -exec sed -i 's/Sentinel Dashboard/NEXUS Control Center/g' {} \;
find . -name "*.cs" -exec sed -i 's/Sentinel UI/NEXUS UI/g' {} \;
find . -name "*.cs" -exec sed -i 's/"Sentinel"/"NEXUS"/g' {} \;

echo "✅ Namespaces actualizados"
echo "✅ Textos actualizados"
echo ""
echo "Siguiente paso: Compilar Unity"
echo "  cd ui/unity_dashboard"
echo "  ./build_linux.sh"
