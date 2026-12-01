#!/usr/bin/env bash
# Installiert die scan2cad-Engine in eine eigene virtuelle Python-Umgebung.
# Standardziel: ~/Library/Application Support/Scan2CAD (überschreibbar mit SCAN2CAD_HOME).
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ENGINE_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
SCAN2CAD_HOME="${SCAN2CAD_HOME:-$HOME/Library/Application Support/Scan2CAD}"
VENV="$SCAN2CAD_HOME/venv"

VERSION_CHECK='import sys; sys.exit(sys.version_info < (3, 11))'

python_ok() {
    command -v "$1" >/dev/null 2>&1 && "$1" -c "$VERSION_CHECK" >/dev/null 2>&1
}

PY=""
if [ -n "${PYTHON:-}" ]; then
    if python_ok "$PYTHON"; then
        PY="$PYTHON"
    fi
else
    for candidate in python3.13 python3.12 python3.11 python3; do
        if python_ok "$candidate"; then
            PY="$candidate"
            break
        fi
    done
fi

if [ -z "$PY" ]; then
    echo "Fehler: Es wurde kein Python 3.11 oder neuer gefunden." >&2
    echo "Die scan2cad-Engine benötigt Python 3.11+. Bitte installieren, z. B. mit" >&2
    echo "  brew install python@3.12" >&2
    echo "oder von https://www.python.org/downloads/ und das Skript erneut ausführen." >&2
    echo "Mit PYTHON=/Pfad/zu/python3.12 kann ein bestimmter Interpreter gewählt werden." >&2
    exit 1
fi

echo "Installiere Scan2CAD-Engine nach: $SCAN2CAD_HOME"
echo "Verwende Python: $PY"
mkdir -p "$SCAN2CAD_HOME"

if [ -x "$VENV/bin/python" ] && "$VENV/bin/python" -c "$VERSION_CHECK" >/dev/null 2>&1; then
    echo "Virtuelle Umgebung vorhanden, wird aktualisiert."
else
    echo "Lege virtuelle Umgebung an (alte oder defekte wird ersetzt) ..."
    "$PY" -m venv --clear "$VENV"
fi

echo "Installiere Engine-Paket ..."
"$VENV/bin/python" -m pip install --quiet --upgrade pip
echo "Lade Pakete herunter – das kann 5–10 Minuten dauern …"
"$VENV/bin/python" -m pip install "$ENGINE_DIR"

echo "Fertig. Installierte Version:"
"$VENV/bin/scan2cad" --version
