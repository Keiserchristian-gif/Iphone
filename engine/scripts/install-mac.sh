#!/usr/bin/env bash
# Installiert die scan2cad-Engine in eine eigene virtuelle Python-Umgebung.
# Standardziel: ~/Library/Application Support/Scan2CAD (überschreibbar mit SCAN2CAD_HOME).
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ENGINE_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
SCAN2CAD_HOME="${SCAN2CAD_HOME:-$HOME/Library/Application Support/Scan2CAD}"
VENV="$SCAN2CAD_HOME/venv"

if ! command -v python3 >/dev/null 2>&1; then
    echo "Fehler: python3 wurde nicht gefunden. Bitte Python 3 installieren (z. B. brew install python)." >&2
    exit 1
fi

echo "Installiere Scan2CAD-Engine nach: $SCAN2CAD_HOME"
mkdir -p "$SCAN2CAD_HOME"

if [ ! -x "$VENV/bin/python" ]; then
    echo "Lege virtuelle Umgebung an ..."
    python3 -m venv "$VENV"
else
    echo "Virtuelle Umgebung vorhanden, wird aktualisiert."
fi

echo "Installiere Engine-Paket ..."
"$VENV/bin/python" -m pip install --quiet --upgrade pip
"$VENV/bin/python" -m pip install --quiet "$ENGINE_DIR"

echo "Fertig. Installierte Version:"
"$VENV/bin/scan2cad" --version
