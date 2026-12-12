#!/bin/zsh
# Mac-Build Nacht-Quiz. Aufruf: build_quiz.sh <q24_HA|q13_HA|q13_HB|q13_HC> [quick|full] [prep|frames|encode|all]
# Voraussetzung: tools/story per sync_story.sh nach film/story/src geholt (inkl. assets/quiz/<v>_timeline.js und <v>_audio.m4a).
set -e
V="${1:?Version angeben}"; MODE="${2:-quick}"; STAGE="${3:-all}"
R="/Volumes/Externe SSD/FPV-Sim/film"
S="$R/story"; SRC="$S/src"; WORK="$S/workq_$V"; CF="$S/clipframesq_$V"
FF="$(cat $S/ffpath)"
CH="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
case "$V" in
  q24_HA) NAME="FPV_Koblenz_Nachtquiz_Q24";;
  q24_HB) NAME="FPV_Koblenz_Nachtquiz_Q24_HB";;
  q24_HC) NAME="FPV_Koblenz_Nachtquiz_Q24_HC";;
  q13_HA) NAME="FPV_Koblenz_Nachtquiz_Q13_HA";;
  q13_HB) NAME="FPV_Koblenz_Nachtquiz_Q13_HB";;
  q13_HC) NAME="FPV_Koblenz_Nachtquiz_Q13_HC";;
  *) echo "unbekannte Version $V"; exit 2;;
esac
if [ "$MODE" = quick ]; then SC=1; FR="$S/framesq_${V}_quick"; OUT="$R/out_story/${NAME}_quick.mp4"; else SC=2; FR="$S/framesq_${V}_full"; OUT="$R/out_story/${NAME}.mp4"; fi
mkdir -p "$R/out_story" "$WORK" "$CF"
cd "$SRC"
if [ "$STAGE" = all -o "$STAGE" = prep ]; then
  node render_story.js /dev/null --prep --page quiz.html --v "$V" --work "$WORK" --cf "$CF" --chrome "$CH"
  node prep_clips.js "$WORK/usage_$V.json" "$R/shots" "$R/shots916v2|$R/shots916" "$CF" "$FF"
fi
if [ "$STAGE" = all -o "$STAGE" = frames ]; then
  rm -rf "$FR"
  node render_story.js "$FR" --page quiz.html --v "$V" --work "$WORK" --cf "$CF" --chrome "$CH" --scale $SC --workers 3
fi
if [ "$STAGE" = all -o "$STAGE" = encode ]; then
  VF="scale=1080:1920:flags=lanczos:in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p"
  COL="-colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv"
  # Export nach Briefing: 1080x1920, 30 fps, H.264 High, 12 Mbit/s VBR (max 16, Puffer 24), AAC 48 kHz Stereo 192 kbit/s
  "$FF" -hide_banner -loglevel error -y -framerate 30 -i "$FR/f%05d.jpg" -i "$SRC/assets/quiz/${V}_audio.m4a" -vf "$VF" ${=COL} -c:v libx264 -profile:v high -preset slow -b:v 12M -maxrate 16M -bufsize 24M -r 30 -movflags +faststart -c:a copy -shortest "$OUT"
  if [ "$MODE" = full ]; then
    "$FF" -hide_banner -loglevel error -y -i "$OUT" -vf "scale=540:960:flags=lanczos" -c:v libx264 -profile:v high -preset medium -b:v 1500k -c:a aac -b:a 96k -movflags +faststart "$R/out_story/${NAME}_vorschau.mp4"
    "$FF" -hide_banner -loglevel error -y -i "$OUT" -vf "fps=1/1.5,scale=216:-1,tile=8x4" -frames:v 1 -q:v 3 "$R/out_story/${NAME}_kontaktbogen.jpg"
  fi
  ls -la "$R/out_story" | grep "$NAME"
fi
