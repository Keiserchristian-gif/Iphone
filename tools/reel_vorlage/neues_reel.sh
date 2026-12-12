#!/usr/bin/env bash
# Neues Reel anlegen: neues_reel.sh <Name> [Zielordner (Standard: ./reels)]
# Legt <Zielordner>/<Name>/thema.json aus vorlage_leer/ an. Danach: thema.json ausfuellen, build_reel.sh <Ordner> quick.
set -euo pipefail
NAME="${1:?Name angeben, z. B. mein_reel}"; BASIS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ZIEL="${2:-$PWD/reels}/$NAME"
[ ! -e "$ZIEL" ] || { echo "$ZIEL existiert schon"; exit 2; }
mkdir -p "$ZIEL"; cp "$BASIS/vorlage_leer/thema.json" "$ZIEL/thema.json"
sed -i.bak "s/\"name\": \"NEUES REEL\"/\"name\": \"$NAME\"/" "$ZIEL/thema.json" && rm -f "$ZIEL/thema.json.bak"
echo "Angelegt: $ZIEL/thema.json"
echo "Naechste Schritte: thema.json bearbeiten, dann  $BASIS/build_reel.sh \"$ZIEL\" quick"
