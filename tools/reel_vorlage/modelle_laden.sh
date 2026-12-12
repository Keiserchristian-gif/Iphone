#!/usr/bin/env bash
# Laedt die freie Piper-Stimme "Thorsten" (de_DE-thorsten-high, CC0) nach modelle/ und installiert die Python-Pakete.
# Das Modell liegt NICHT in der Vorlage (Groesse). Zielordner aendern: REEL_MODELLE=/pfad ./modelle_laden.sh
set -euo pipefail
BASIS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; M="${REEL_MODELLE:-$BASIS/modelle}"; mkdir -p "$M"
U=https://huggingface.co/rhasspy/piper-voices/resolve/main/de/de_DE/thorsten/high
[ -f "$M/de_DE-thorsten-high.onnx" ] || curl -L --fail -o "$M/de_DE-thorsten-high.onnx" "$U/de_DE-thorsten-high.onnx"
[ -f "$M/de_DE-thorsten-high.onnx.json" ] || curl -L --fail -o "$M/de_DE-thorsten-high.onnx.json" "$U/de_DE-thorsten-high.onnx.json"
python3 -m pip install -q piper-tts faster-whisper numpy scipy
echo "Modell in $M (Whisper-Modell 'small' wird beim ersten Lauf nach $M/whisper geladen)."
