#!/usr/bin/env bash
# Ablauf: Stimme -> Bilder (Ereignisse) -> Ton -> Bilder rendern -> mp4
# Aufruf: tools/story/build_story.sh [9x16|16x9]
set -euo pipefail
cd "$(dirname "$0")/../.."
FMT="${1:-9x16}"
OUT=film/out_story; WORK=$OUT/work
mkdir -p $WORK/fonts $WORK/models
# Schriften (SIL OFL) und Stimme (CC0) laden, falls noch nicht da
for w in ExtraBold Bold Regular; do
  [ -s $WORK/fonts/Montserrat-$w.ttf ] || curl -sL -o $WORK/fonts/Montserrat-$w.ttf https://raw.githubusercontent.com/JulietaUla/Montserrat/master/fonts/ttf/Montserrat-$w.ttf
done
[ -s $WORK/fonts/JetBrainsMono-Bold.ttf ] || cp /usr/share/fonts/truetype/jetbrains-mono/JetBrainsMono-Bold.ttf $WORK/fonts/
for f in onnx onnx.json; do
  [ -s $WORK/models/de_DE-thorsten-high.$f ] || curl -sL -o $WORK/models/de_DE-thorsten-high.$f https://huggingface.co/rhasspy/piper-voices/resolve/main/de/de_DE/thorsten/high/de_DE-thorsten-high.$f
done
[ -s $WORK/voice_story.wav ] || python3 tools/story/voice_story.py
node tools/story/render_story.js /dev/null --prep
python3 tools/story/audio_story.py
if [ "$FMT" = "16x9" ]; then FR=$OUT/frames_16x9; NAME=FPV_Koblenz_Story_16x9.mp4; SZ=1920x1080; else FR=$OUT/frames; NAME=FPV_Koblenz_Story.mp4; SZ=1080x1920; fi
rm -rf $FR
node tools/story/render_story.js $FR --fmt $FMT --workers 3
ffmpeg -hide_banner -loglevel error -y -framerate 30 -i $FR/f%05d.jpg -i $WORK/audio_story.wav \
  -vf "scale=in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p" -colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv \
  -c:v libx264 -preset slow -crf 21 -r 30 -movflags +faststart -c:a aac -b:a 192k -ar 48000 -shortest $OUT/$NAME
ls -la $OUT/$NAME
