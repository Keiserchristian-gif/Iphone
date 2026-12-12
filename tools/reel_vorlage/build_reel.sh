#!/usr/bin/env bash
# Reel bauen: build_reel.sh <Ordner mit thema.json> quick|full [stufe]
#   quick  = Vorschau (halbe Aufloesung der Bilder, schnell), full = 1080x1920, 30 fps, H.264 High
#   stufe  = voice | prep | audio | frames | encode | alles (Standard)
# Ausgaben in <Ordner>/out/: <Name>.mp4 (Hauptdatei), <Name>_instagram.mp4 (kleinere Datei), <Name>_vorschau.mp4, <Name>_kontaktblatt.jpg
# Umgebung: REEL_MODELLE (Ordner mit de_DE-thorsten-high.onnx und whisper/), REEL_FFMPEG (Pfad), CHROME (Pfad zu Chrome, nur Mac),
#           REEL_CLIPS (Ordner mit Ingame-Clips, nur wenn thema.json clips_quellen benutzt)
set -euo pipefail
ORD="$(cd "${1:?Ordner mit thema.json angeben}" && pwd)"; MODE="${2:-quick}"; STAGE="${3:-alles}"
BASIS="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; ENG="$BASIS/engine"; export REEL_BASIS="$BASIS"
PY="${REEL_PYTHON:-python3}"
FF="${REEL_FFMPEG:-$(command -v ffmpeg || true)}"; [ -n "$FF" ] || { echo "ffmpeg nicht gefunden (REEL_FFMPEG setzen)"; exit 2; }
[ -f "$ORD/thema.json" ] || { echo "thema.json fehlt in $ORD"; exit 2; }
NAME="$("$PY" -c "import json,re,sys;t=json.load(open('$ORD/thema.json'));print(re.sub(r'[^A-Za-z0-9]+','_',t.get('name','Reel')).strip('_'))")"
ENGINE_T="$("$PY" -c "import json;print(json.load(open('$ORD/thema.json')).get('engine','generisch'))")"
B="$ORD/build"; OUT="$ORD/out"; mkdir -p "$B" "$OUT"
CHR=(); [ -n "${CHROME:-}" ] && CHR=(--chrome "$CHROME")
if [ "$ENGINE_T" = quiz ]; then
  echo "Dieses Reel nutzt die feste Quiz-Engine (Referenz-Beispiel, nicht generisch)."
  echo "Bauen: tools/story/build_quiz.sh <q24_HA|q13_HA|...> quick|full (Mac, braucht Ingame-Clips). Siehe README, Abschnitt 'Nacht-Quiz'."
  exit 3
fi
if [ "$MODE" = quick ]; then SC=1; else SC=2; fi
run() { [ "$STAGE" = alles ] || [ "$STAGE" = "$1" ] || { [ "$1" = prep ] && [ "$STAGE" = frames ]; }; }
if run voice; then echo "== Stimme"; "$PY" "$ENG/py/reel_voice.py" "$ORD"; fi
if run prep; then echo "== Vorbereitung (Ereignisse, Szenenzeiten)"
  node "$ENG/render_story.js" /dev/null --prep --build "$B" "${CHR[@]}"
  if "$PY" -c "import json,sys;sys.exit(0 if json.load(open('$ORD/thema.json')).get('clips_quellen') else 1)"; then
    : "${REEL_CLIPS:?REEL_CLIPS (Ordner mit Clips) setzen}"
    node "$ENG/prep_clips.js" "$B/usage.json" "$REEL_CLIPS" "${REEL_CLIPS916:--}" "$B/clipframes" "$FF"
  fi
fi
if run audio; then echo "== Ton (Musik, Effekte, Ducking, -14 LUFS)"; "$PY" "$ENG/py/reel_audio.py" "$ORD"; fi
if run frames; then echo "== Bilder"; rm -rf "${B:?}/frames_$MODE"
  node "$ENG/render_story.js" "$B/frames_$MODE" --build "$B" --scale "$SC" --workers "${REEL_WORKERS:-3}" "${CHR[@]}"; fi
if run encode; then echo "== Kodieren"
  VF="scale=1080:1920:flags=lanczos:in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p"
  COL=(-colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv)
  if [ "$MODE" = quick ]; then Q=(-preset veryfast -crf 26); else Q=(-preset slow -b:v 12M -maxrate 16M -bufsize 24M); fi
  "$FF" -hide_banner -loglevel error -y -framerate 30 -i "$B/frames_$MODE/f%05d.jpg" -i "$B/audio.m4a" -vf "$VF" "${COL[@]}" -c:v libx264 -profile:v high "${Q[@]}" -r 30 -movflags +faststart -c:a copy -shortest "$OUT/${NAME}.mp4"
  if [ "$MODE" = full ]; then
    "$FF" -hide_banner -loglevel error -y -i "$OUT/${NAME}.mp4" -vf "scale=1080:1920" -c:v libx264 -profile:v high -preset slow -b:v 2300k -maxrate 3800k -bufsize 4600k -c:a copy -movflags +faststart "$OUT/${NAME}_instagram.mp4"
  fi
  "$FF" -hide_banner -loglevel error -y -i "$OUT/${NAME}.mp4" -vf "scale=360:640" -c:v libx264 -preset veryfast -crf 28 -c:a aac -b:a 96k -movflags +faststart "$OUT/${NAME}_vorschau.mp4"
  "$FF" -hide_banner -loglevel error -y -i "$OUT/${NAME}.mp4" -vf "fps=1/1.5,scale=180:-1,tile=8x3" -frames:v 1 -q:v 3 "$OUT/${NAME}_kontaktblatt.jpg"
  "$FF" -hide_banner -nostats -i "$OUT/${NAME}.mp4" -vn -af ebur128=peak=true -f null - 2>&1 | grep -A20 Summary | grep -E "I:|Peak:" | tr -s ' ' | sed 's/^/Lautheit: /'
  ls -la "$OUT"
fi
