"""Stimme des Nacht-Quiz: jede Zeile einzeln (Thorsten, CC0) auf festen Startzeiten, Wortzeiten per faster-whisper.
Aufruf: python3 tools/story/voice_quiz.py --name q24_HA [--hook HA] [--version q24|q13] [--length 0.93] [--measure]"""
import argparse, json, sys
from pathlib import Path
import numpy as np
import voice_story as vs
import quiz_text as qt
import align_whisper
from common import write_wav, lufs
fv, SR, WORK = vs.fv, vs.SR, vs.WORK
from piper import PiperVoice


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--name", default="q24_HA"); ap.add_argument("--version", default="q24"); ap.add_argument("--hook", default="HA")
    ap.add_argument("--length", type=float, default=0.93); ap.add_argument("--noise", type=float, default=0.45); ap.add_argument("--noisew", type=float, default=0.6)
    ap.add_argument("--pitch", type=float, default=-0.8); ap.add_argument("--target", type=float, default=-20.0)
    ap.add_argument("--raster-beats", type=int, default=20); ap.add_argument("--total", type=float, default=0)
    a = ap.parse_args()
    lines, t_end = qt.q24(a.hook, a.raster_beats) if a.version == "q24" else (qt.q13(a.hook)[0], a.total)
    voice = PiperVoice.load(str(vs.MODEL)); comp = 2 ** (a.pitch / 12.0)
    placed, tl = [], []
    for i, (lid, at, text, speak) in enumerate(lines):
        raw, srn = fv.synth_segments(voice, speak, a.length * comp, a.noise, a.noisew)
        y = vs.process_v3(raw, srn, a.pitch, a.target)
        act = np.where(np.abs(y) > 10 ** (-42 / 20))[0]; s0, s1 = int(act[0]), int(act[-1]); seg = y[s0:s1 + 1]
        words = text.split(); dur = (s1 - s0) / SR
        ws, we = vs.word_times(seg, SR, words)
        try:
            m = align_whisper.map_words(words, align_whisper.whisper_words(seg, SR, WORK / "models" / "whisper"))
            ws, we = m; ws = list(np.maximum.accumulate(np.array(ws))); ws[0] = 0.0; we = [max(e, s_ + 0.05) for s_, e in zip(ws, we)]
        except Exception as ex:
            print("whisper:", ex)
        tl.append(dict(id=lid, text=text, start=round(at, 3), end=round(at + dur, 3), words=[dict(w=w, s=round(at + s, 3), e=round(at + e, 3)) for w, s, e in zip(words, ws, we)]))
        placed.append((int(round((at - s0 / SR) * SR)), y))
        nxt = lines[i + 1][1] if i + 1 < len(lines) else t_end
        print("%-3s %5.2f - %5.2f  (%.2f s)  Abstand zur naechsten Zeile %.2f s %s" % (lid, at, at + dur, dur, nxt - (at + dur), "  <-- UEBERLAPPT" if nxt - (at + dur) < 0.1 else ""), flush=True)
    n = int((max(t_end, tl[-1]["end"] + 0.5)) * SR) + SR
    out = np.zeros(n)
    for pos, y in placed:
        pos = max(pos, 0); out[pos:pos + len(y)] += y[: n - pos]
    write_wav(WORK / ("quiz_%s_voice.wav" % a.name), out)
    meta = dict(total=round(t_end, 3), beats=tl, hook=a.hook, length=a.length, cfg=dict(kind=a.version, hook=dict(title=qt.HOOKS[a.hook]['title'])))
    (WORK / ("quiz_%s_timeline.json" % a.name)).write_text(json.dumps(meta, indent=1, ensure_ascii=False))
    (Path(__file__).resolve().parent / "assets" / "quiz" / ("%s_timeline.js" % a.name)).write_text("window.TL = " + json.dumps(meta, ensure_ascii=False) + ";\n")
    print("Sprache %.1f LUFS" % lufs(out[: int(t_end * SR)]))

main()
