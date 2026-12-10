#!/bin/bash
# Richtet den Mac (Apple Silicon, M1-M4) fuer die 3D-Pipeline ein.
# Ausfuehren im Terminal:  bash tools/mac_einrichten.sh
set -e
cd "$(dirname "$0")/.."

echo "== Mac pruefen"
if [ "$(uname -m)" != "arm64" ]; then
  echo "Hinweis: Das ist kein Apple-Silicon-Mac. Es kann trotzdem gehen, ist aber deutlich langsamer."
fi
SPEICHER_GB=$(( $(sysctl -n hw.memsize) / 1073741824 ))
echo "Arbeitsspeicher: ${SPEICHER_GB} GB"

echo "== Homebrew"
if ! command -v brew >/dev/null; then
  echo "Homebrew fehlt. Installieren mit dem Befehl von https://brew.sh und dieses Skript danach erneut starten."
  exit 1
fi

echo "== ffmpeg, COLMAP, Python installieren (dauert beim ersten Mal ein paar Minuten)"
brew install ffmpeg colmap python

echo "== Python-Umgebung"
python3 -m venv .venv
.venv/bin/pip install --quiet --upgrade pip pillow numpy

if [ "$SPEICHER_GB" -le 8 ]; then GROESSE=1600; elif [ "$SPEICHER_GB" -le 16 ]; then GROESSE=2000; else GROESSE=2400; fi
echo "$GROESSE" > .bildgroesse

cat <<EOF

Fertig eingerichtet.

Noch von Hand:
  Brush (rechnet das 3D-Modell, nutzt die Mac-Grafik):
    https://github.com/ArthurBrussee/brush/releases  -> die macOS-Datei herunterladen.
    Beim ersten Start: Rechtsklick -> Oeffnen (der Mac fragt einmal nach).

Ablauf pro Gelaende:
  ./ablauf.sh  ORDNER_MIT_DEN_VIDEOS  NAME
EOF
