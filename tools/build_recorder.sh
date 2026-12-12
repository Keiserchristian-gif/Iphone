#!/bin/zsh
# Builds the macOS screen recorder plugin (Objective-C, AVFoundation) into the Unity project:
#   unity/FPVSim/Assets/FPVSim/Plugins/macOS/FPVRecorder.bundle
# Run on a Mac with the Xcode command line tools. The built file is committed, Unity loads it as a native plugin.
# Apple silicon only (arm64); an Intel Mac needs "-arch x86_64" added.
set -e
HERE="${0:A:h}"
SRC="$HERE/../unity/FPVSim/Assets/FPVSim/Plugins/macOS/FPVRecorder.m"
OUT="$HERE/../unity/FPVSim/Assets/FPVSim/Plugins/macOS/FPVRecorder.bundle"
OUTDIR="${1:-$OUT}"
clang -arch arm64 -mmacosx-version-min=12.0 -fobjc-arc -Os -Wall -bundle -o "$OUTDIR" "$SRC" \
  -framework Foundation -framework AVFoundation -framework CoreMedia -framework CoreVideo -framework AppKit
strip -x "$OUTDIR"
codesign -s - -f "$OUTDIR" 2>/dev/null || true
ls -l "$OUTDIR"
