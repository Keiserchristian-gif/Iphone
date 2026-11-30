#!/bin/sh
# Nimmt alle Szenen des Trailers neu auf und schneidet sie. Braucht node (playwright), python3 (numpy) und ffmpeg.
# Aufruf:  sh aufnahme.sh <arbeitsordner> [hoch]
# Ergebnis: <arbeitsordner>/runenmark-trailer.mp4 (quer) oder runenmark-trailer-hochkant.mp4, jeweils auch als -720p
# Die Sprecherzeilen liegen fertig in sprecher/ (Texte in sprecher/texte.txt). pruefe_ton.py hört das Ergebnis per Spracherkennung ab.
set -e
W=${1:?Arbeitsordner angeben}; cd "$(dirname "$0")"; mkdir -p "$W/old"
export TRAILER_OUT="$W/out" TRAILER_OLD="$W/old"; ZIEL="$W/runenmark-trailer.mp4"
if [ "$2" = hoch ]; then export TRAILER_FORMAT=hoch; ZIEL="$W/runenmark-trailer-hochkant.mp4"; fi
# frühere Stände des Spiels für den Entstehungs-Teil aus der Projekt-Historie holen
for c in 54bc470 aa52e5b 5d3b29b; do [ -d "$W/old/$c" ] || { mkdir -p "$W/old/$c"; git archive $c prototype | tar -x -C "$W/old/$c"; }; done
node sc_seiten.js idee 5.8 & node sc_seiten.js zahlen 8 & node sc_seiten.js titel 4.4 & node sc_seiten.js ende 6 & wait
node sc_alt.js 0 & node sc_alt.js 1 & node sc_alt.js 2 & node sc_welt.js & wait
node sc_klassen.js ritter & node sc_klassen.js jaeger & node sc_klassen.js magier & node sc_klassen.js schurke & wait
for i in 0 1 2 3 4; do node sc_themen.js $i & done; node sc_beute.js & node sc_boss.js & wait
python3 schnitt.py "$ZIEL"
