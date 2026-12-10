#!/bin/bash
# Build Builds/Mac/Overwashed.app from the command line (same as the menu Overwashed > Build Mac).
# The Unity Editor must NOT have this project open (Unity refuses to open a project twice).
#
# Usage:  bash Tools/build_mac.sh
# Log:    Logs/build_mac.log

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt")"
UNITY="/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity"
LOG="$PROJECT/Logs/build_mac.log"

if [ ! -x "$UNITY" ]; then
  echo "Unity $VERSION not found at $UNITY"; exit 2
fi
if pgrep -f "Unity.app/Contents/MacOS/Unity.*-projectpath $PROJECT" >/dev/null 2>&1 \
   || { [ -f "$PROJECT/Temp/UnityLockfile" ] && lsof "$PROJECT/Temp/UnityLockfile" >/dev/null 2>&1; }; then
  echo "The Unity Editor has this project open: close it (or use Overwashed > Build Mac in the Editor)."; exit 3
fi

# a running copy of the game keeps the old .app in use: quit it first
pkill -f "Builds/Mac/Overwashed.app/Contents/MacOS/Overwashed" 2>/dev/null

mkdir -p "$PROJECT/Logs"
echo "Building with Unity $VERSION ... (log: $LOG)"
build() {
  "$UNITY" -batchmode -quit -nographics -projectPath "$PROJECT" \
    -executeMethod PrototypeSetup.BuildMac -logFile "$LOG"
}
build; code=$?
# Unity's BuildPlayerDataGenerator sometimes hangs for 300 s and the build fails with this message: just try again
if [ $code -ne 0 ] && grep -q "Stopping BuildPlayerGenerator after running" "$LOG"; then
  echo "BuildPlayerGenerator timed out, building again ..."
  build; code=$?
fi

grep -E "error CS[0-9]+|\[PrototypeSetup\] Build" "$LOG" | sort -u
if [ $code -eq 0 ] && grep -q "\[PrototypeSetup\] Build Succeeded" "$LOG"; then
  echo "OK: $PROJECT/Builds/Mac/Overwashed.app"
else
  echo "BUILD FAILED (exit $code), see $LOG"; exit 1
fi
