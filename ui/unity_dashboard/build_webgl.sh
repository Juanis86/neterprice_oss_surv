#!/bin/bash
# Build Unity Dashboard for WebGL

UNITY_PATH="$HOME/Unity/Hub/Editor/2022.3.10f1/Editor/Unity"
PROJECT_PATH="$(cd "$(dirname "$0")" && pwd)"
BUILD_PATH="$PROJECT_PATH/Builds/WebGL"
LOG_FILE="$PROJECT_PATH/build_webgl.log"

echo "🌐 Building Unity Dashboard for WebGL..."
echo "Project: $PROJECT_PATH"
echo "Output: $BUILD_PATH"
echo ""

# Create build directory
mkdir -p "$BUILD_PATH"

# Run Unity in batch mode
"$UNITY_PATH" \
  -quit \
  -batchmode \
  -nographics \
  -silent-crashes \
  -projectPath "$PROJECT_PATH" \
  -buildTarget WebGL \
  -executeMethod WebGLBuilder.Build \
  -logFile "$LOG_FILE"

BUILD_EXIT_CODE=$?

echo ""
echo "========================================"
if [ $BUILD_EXIT_CODE -eq 0 ]; then
    echo "✅ WebGL Build SUCCESSFUL!"
    echo "Output: $BUILD_PATH"
    echo "Serve with: python3 -m http.server 8080 -d '$BUILD_PATH'"
else
    echo "❌ Build FAILED (exit code: $BUILD_EXIT_CODE)"
    echo "Check log: $LOG_FILE"
    tail -50 "$LOG_FILE"
fi
echo "========================================"

exit $BUILD_EXIT_CODE
