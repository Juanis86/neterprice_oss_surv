#!/bin/bash
# Build Unity Dashboard for Linux (Standalone)

UNITY_PATH="$HOME/Unity/Hub/Editor/2022.3.10f1/Editor/Unity"
PROJECT_PATH="$(cd "$(dirname "$0")" && pwd)"
BUILD_PATH="$PROJECT_PATH/Builds/Linux"
LOG_FILE="$PROJECT_PATH/build.log"

echo "🔨 Building Unity Dashboard for Linux..."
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
  -buildLinux64Player "$BUILD_PATH/SentinelDashboard.x86_64" \
  -logFile "$LOG_FILE"

BUILD_EXIT_CODE=$?

echo ""
echo "========================================"
if [ $BUILD_EXIT_CODE -eq 0 ]; then
    echo "✅ Build SUCCESSFUL!"
    echo "Executable: $BUILD_PATH/SentinelDashboard.x86_64"
    echo "Size: $(du -h "$BUILD_PATH/SentinelDashboard.x86_64" 2>/dev/null | cut -f1)"
else
    echo "❌ Build FAILED (exit code: $BUILD_EXIT_CODE)"
    echo "Check log: $LOG_FILE"
    tail -50 "$LOG_FILE"
fi
echo "========================================"

exit $BUILD_EXIT_CODE
