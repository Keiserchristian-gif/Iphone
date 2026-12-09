"""Writes subtitles as SRT from the same cue list used for the burned-in subtitles."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from timeline import cue_times

def ts(t):
    ms = round(t * 1000); h, ms = divmod(ms, 3600000); m, ms = divmod(ms, 60000); s, ms = divmod(ms, 1000)
    return f"{h:02d}:{m:02d}:{s:02d},{ms:03d}"

out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../07_final/DIE_NEUEN_EXPERTEN_01_48_Stunden_Berufserfahrung.srt")
with open(out, "w", encoding="utf-8") as f:
    for i, (s, e, t) in enumerate(cue_times(), 1):
        f.write(f"{i}\n{ts(s)} --> {ts(e)}\n{t.replace('**', '')}\n\n")
print(out)
