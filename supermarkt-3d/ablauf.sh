#!/bin/bash
# Kompletter Ablauf: Videos -> Einzelbilder -> Kamerapositionen -> Ordner fuer Brush.
#   ./ablauf.sh ~/Desktop/Drohne/2026-12-13 supermarkt_test
# Ergebnis: projekte/NAME/fuer_brush  -> in Brush laden und trainieren.
set -e
cd "$(dirname "$0")"
VIDEOS="${1:?Ordner mit den Videos angeben}"
NAME="${2:?Projektname angeben, z. B. supermarkt_test}"
PY=python3; [ -x .venv/bin/python ] && PY=.venv/bin/python
GROESSE=2000; [ -f .bildgroesse ] && GROESSE=$(cat .bildgroesse)
P="projekte/$NAME"
mkdir -p "$P"

echo "### Schritt 1: Einzelbilder aus den Videos"
"$PY" tools/video_zu_bildern.py "$VIDEOS" --ziel "$P/bilder"

echo "### Schritt 2: Kamerapositionen berechnen (kann bei vielen Bildern Stunden dauern, ruhig ueber Nacht)"
"$PY" tools/rekonstruieren.py "$P/bilder" --arbeit "$P" --max-bildgroesse "$GROESSE"

echo
echo "### Jetzt: Brush oeffnen -> Datei/Load -> Ordner $P/fuer_brush waehlen -> trainieren lassen."
echo "    Danach als .ply exportieren und z. B. in https://superspl.at/editor ansehen und aufraeumen."
