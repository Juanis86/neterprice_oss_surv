#!/bin/bash
# =============================================================================
# Sentinel Dashboard - Build Script (Robusto y Profesional)
# =============================================================================
# Uso:
#   ./build.sh linux          # Build Linux standalone
#   ./build.sh webgl          # Build WebGL
#   ./build.sh windows        # Build Windows
#   ./build.sh macos          # Build macOS
#   ./build.sh all            # Build todas las plataformas
#   ./build.sh clean          # Limpiar builds
#   ./build.sh scene          # Crear escena desde cero
# =============================================================================

set -e  # Exit on error
set -u  # Exit on undefined variable

# Colores para output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
CYAN='\033[0;36m'
NC='\033[0m' # No Color

# Configuración
UNITY_PATH="${HOME}/Unity/Hub/Editor/2022.3.10f1/Editor/Unity"
PROJECT_PATH="$(cd "$(dirname "$0")" && pwd)"
BUILD_ROOT="${PROJECT_PATH}/Builds"
LOG_DIR="${PROJECT_PATH}/Logs"
LOG_FILE="${LOG_DIR}/build_$(date +%Y%m%d_%H%M%S).log"

# Función: Logging
log() {
    local level="$1"
    shift
    local message="$@"
    local timestamp="$(date '+%Y-%m-%d %H:%M:%S')"

    case "$level" in
        INFO)  echo -e "${CYAN}[INFO]${NC}  $message" ;;
        WARN)  echo -e "${YELLOW}[WARN]${NC}  $message" ;;
        ERROR) echo -e "${RED}[ERROR]${NC} $message" ;;
        SUCCESS) echo -e "${GREEN}[SUCCESS]${NC} $message" ;;
        *)     echo "$message" ;;
    esac

    echo "[$timestamp] [$level] $message" >> "$LOG_FILE"
}

# Función: Verificar Unity instalado
check_unity() {
    if [ ! -f "$UNITY_PATH" ]; then
        log ERROR "Unity not found at: $UNITY_PATH"
        log ERROR "Please set UNITY_PATH environment variable or edit this script"
        exit 1
    fi

    log INFO "Unity found: $UNITY_PATH"
    local unity_version=$("$UNITY_PATH" -version 2>&1 | head -1 || echo "Unknown")
    log INFO "Version: $unity_version"
}

# Función: Verificar que el proyecto es válido
check_project() {
    if [ ! -d "$PROJECT_PATH/Assets" ]; then
        log ERROR "Not a Unity project: $PROJECT_PATH"
        log ERROR "Assets folder not found"
        exit 1
    fi

    log INFO "Project path: $PROJECT_PATH"
}

# Función: Crear directorios necesarios
prepare_directories() {
    mkdir -p "$BUILD_ROOT"
    mkdir -p "$LOG_DIR"
    log INFO "Build directory: $BUILD_ROOT"
}

# Función: Verificar si Unity está corriendo
check_unity_running() {
    if pgrep -f "Unity.*$(basename "$PROJECT_PATH")" > /dev/null; then
        log WARN "Unity Editor is running with this project!"
        log WARN "Close Unity Editor before building from command line"
        read -p "Close Unity now and press Enter to continue (or Ctrl+C to cancel)..."

        # Esperar a que se cierre
        while pgrep -f "Unity.*$(basename "$PROJECT_PATH")" > /dev/null; do
            sleep 1
        done
        log INFO "Unity closed"
    fi
}

# Función: Build genérico
build_platform() {
    local platform="$1"
    local build_target="$2"
    local output_path="$3"

    log INFO "===================================="
    log INFO "Building: $platform"
    log INFO "===================================="

    local start_time=$(date +%s)

    "$UNITY_PATH" \
        -quit \
        -batchmode \
        -nographics \
        -silent-crashes \
        -projectPath "$PROJECT_PATH" \
        -buildTarget "$build_target" \
        -executeMethod Sentinel.UI.Editor.BuildAutomation.BuildFromCommandLine \
        -buildPath "$output_path" \
        -logFile "$LOG_FILE"

    local exit_code=$?
    local end_time=$(date +%s)
    local duration=$((end_time - start_time))

    if [ $exit_code -eq 0 ]; then
        log SUCCESS "$platform build completed in ${duration}s"

        # Mostrar tamaño si es archivo
        if [ -f "$output_path" ]; then
            local size=$(du -h "$output_path" | cut -f1)
            log INFO "Size: $size"
        elif [ -d "$output_path" ]; then
            local size=$(du -sh "$output_path" | cut -f1)
            log INFO "Size: $size"
        fi

        return 0
    else
        log ERROR "$platform build failed (exit code: $exit_code)"
        log ERROR "Check log: $LOG_FILE"
        tail -50 "$LOG_FILE" | grep -i "error\|exception" || true
        return 1
    fi
}

# Función: Build Linux
build_linux() {
    build_platform "Linux" "StandaloneLinux64" "$BUILD_ROOT/Linux/SentinelDashboard.x86_64"
}

# Función: Build Windows
build_windows() {
    build_platform "Windows" "StandaloneWindows64" "$BUILD_ROOT/Windows/SentinelDashboard.exe"
}

# Función: Build macOS
build_macos() {
    build_platform "macOS" "StandaloneOSX" "$BUILD_ROOT/macOS/SentinelDashboard.app"
}

# Función: Build WebGL
build_webgl() {
    build_platform "WebGL" "WebGL" "$BUILD_ROOT/WebGL"
}

# Función: Limpiar builds
clean_builds() {
    if [ -d "$BUILD_ROOT" ]; then
        log INFO "Cleaning builds directory: $BUILD_ROOT"
        rm -rf "$BUILD_ROOT"
        log SUCCESS "Builds cleaned"
    else
        log INFO "Nothing to clean"
    fi
}

# Función: Crear escena desde cero
create_scene() {
    log INFO "Creating complete dashboard scene..."

    "$UNITY_PATH" \
        -quit \
        -batchmode \
        -nographics \
        -projectPath "$PROJECT_PATH" \
        -executeMethod Sentinel.UI.Editor.DashboardSceneBuilder.BuildCompleteScene \
        -logFile "$LOG_FILE"

    if [ $? -eq 0 ]; then
        log SUCCESS "Scene created successfully"
    else
        log ERROR "Scene creation failed"
        log ERROR "Check log: $LOG_FILE"
        exit 1
    fi
}

# Función: Ayuda
show_help() {
    cat << EOF
${CYAN}Sentinel Dashboard - Build System${NC}

${YELLOW}Usage:${NC}
  ./build.sh <command>

${YELLOW}Commands:${NC}
  linux          Build Linux standalone
  windows        Build Windows standalone
  macos          Build macOS standalone
  webgl          Build WebGL
  all            Build all platforms
  clean          Clean build directory
  scene          Create complete scene from scratch
  help           Show this help

${YELLOW}Examples:${NC}
  ./build.sh linux          # Build for Linux
  ./build.sh all            # Build all platforms
  ./build.sh clean && ./build.sh linux   # Clean + build

${YELLOW}Environment Variables:${NC}
  UNITY_PATH     Path to Unity executable (default: ~/Unity/Hub/Editor/2022.3.10f1/Editor/Unity)

${YELLOW}Logs:${NC}
  Logs are saved in: ${LOG_DIR}/

${YELLOW}Output:${NC}
  Builds are saved in: ${BUILD_ROOT}/

EOF
}

# =============================================================================
# Main
# =============================================================================

main() {
    local command="${1:-help}"

    # Banner
    echo -e "${CYAN}"
    echo "╔══════════════════════════════════════╗"
    echo "║   Sentinel Dashboard Build System   ║"
    echo "╚══════════════════════════════════════╝"
    echo -e "${NC}"

    case "$command" in
        linux|windows|macos|webgl|all)
            check_unity
            check_project
            check_unity_running
            prepare_directories
            log INFO "Starting build: $command"
            log INFO "Log file: $LOG_FILE"
            ;;
    esac

    case "$command" in
        linux)
            build_linux
            ;;
        windows)
            build_windows
            ;;
        macos)
            build_macos
            ;;
        webgl)
            build_webgl
            ;;
        all)
            build_linux && build_windows && build_macos && build_webgl
            log SUCCESS "All platforms built successfully!"
            ;;
        clean)
            clean_builds
            ;;
        scene)
            check_unity
            check_project
            check_unity_running
            create_scene
            ;;
        help|--help|-h)
            show_help
            ;;
        *)
            log ERROR "Unknown command: $command"
            show_help
            exit 1
            ;;
    esac

    if [ "$command" != "help" ] && [ "$command" != "--help" ] && [ "$command" != "-h" ]; then
        log SUCCESS "Done! Log saved to: $LOG_FILE"
    fi
}

main "$@"
