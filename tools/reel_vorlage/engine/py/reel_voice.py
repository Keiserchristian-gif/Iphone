"""Stimme fuer ein Reel aus <ordner>/thema.json: jeder Beat einzeln mit der freien Piper-Stimme Thorsten (CC0),
Umschrift-Woerterbuch (aussprache), Dauern messen, Wortzeiten (faster-whisper, Rueckfall Silben-Heuristik),
Ausgabe: <ordner>/build/voice.wav, timeline.json, timeline.js (window.TL), thema.js (window.THEMA).
Aufruf: python3 reel_voice.py <ordner> [--ohne-whisper]
Es wird nur die freie Thorsten-Stimme benutzt; keine fremde Stimme wird nachgebildet."""
import argparse
import json
import re
import sys
from pathlib import Path

import reel_paths
import numpy as np
import voice as fv
import voice_story as vs
import align_whisper
from common import SR, write_wav, lufs

BASIS_AUSSPRACHE = reel_paths.ENGINE / "aussprache_basis.json"


def umschrift(text, wb):
    """Wortweise Ersetzung (Gross/Klein egal, Satzzeichen bleiben) -> Sprechtext."""
    out = []
    for tok in text.split():
        m = re.match(r"^([^\wÄÖÜäöüß]*)([\wÄÖÜäöüß-]+)(.*)$", tok)
        if m:
            pre, w, post = m.groups()
            for key in (w, w.lower()):
                hit = wb.get(key) or next((v for k, v in wb.items() if k.lower() == key.lower()), None)
                if hit:
                    w = hit
                    break
            tok = pre + w + post
        out.append(tok)
    return " ".join(out)


def segmente(beat, wb):
    sp = beat.get("sprech")
    if sp is None:
        return [umschrift(beat["text"], wb)]
    return sp if isinstance(sp, list) else [sp]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("ordner")
    ap.add_argument("--ohne-whisper", action="store_true")
    a = ap.parse_args()
    ordner = Path(a.ordner).resolve()
    th = json.loads((ordner / "thema.json").read_text())
    build = ordner / "build"
    build.mkdir(exist_ok=True)
    st = dict(length=1.08, noise=0.45, noisew=0.6, gapscale=0.85, lead=0.75, pitch=-0.8, target=-20.0)
    st.update(th.get("stimme", {}))
    wb = {}
    if BASIS_AUSSPRACHE.exists():
        wb.update(json.loads(BASIS_AUSSPRACHE.read_text()))
    wb.update(th.get("aussprache", {}))
    from piper import PiperVoice
    voice = PiperVoice.load(str(reel_paths.MODELL))
    comp = 2 ** (st["pitch"] / 12.0)
    clips = []
    for b in th["beats"]:
        raw, srn = fv.synth_segments(voice, segmente(b, wb), st["length"] * comp, st["noise"], st["noisew"])
        y = vs.process_v3(raw, srn, st["pitch"], st["target"])
        act = np.where(np.abs(y) > 10 ** (-42 / 20))[0]
        clips.append((b, y, int(act[0]), int(act[-1])))
        print(b["id"], "%.2f s" % ((int(act[-1]) - int(act[0])) / SR), flush=True)
    t = st["lead"]
    tl, placed = [], []
    for b, y, s0, s1 in clips:
        start = b["at"] if "at" in b else t
        dur = (s1 - s0) / SR
        words = b["text"].split()
        seg = y[s0:s1 + 1]
        ws, we = vs.word_times(seg, SR, words)
        m = None
        if not a.ohne_whisper:
            try:
                m = align_whisper.map_words(words, align_whisper.whisper_words(seg, SR, reel_paths.WHISPER))
            except Exception as ex:
                print("whisper nicht verfuegbar, Silben-Heuristik:", str(ex)[:80])
        if m is not None:
            ws, we = m
            ws = list(np.maximum.accumulate(np.array(ws)))
            ws[0] = 0.0
            we = [max(e, s_ + 0.05) for s_, e in zip(ws, we)]
        tl.append(dict(id=b["id"], text=b["text"], start=round(start, 3), end=round(start + dur, 3),
                       words=[dict(w=w, s=round(start + s, 3), e=round(start + e, 3)) for w, s, e in zip(words, ws, we)]))
        placed.append((int(round((start - s0 / SR) * SR)), y))
        t = start + dur + b.get("pause", 0.4) * st["gapscale"]
    total = max(t, th.get("laenge_s", 0))
    n = int(total * SR) + SR
    out = np.zeros(n)
    for pos, y in placed:
        pos = max(pos, 0)
        out[pos:pos + len(y)] += y[: n - pos]
    out = out[: int(total * SR)]
    write_wav(build / "voice.wav", out)
    meta = dict(total=round(total, 3), lead=st["lead"], beats=tl)
    (build / "timeline.json").write_text(json.dumps(meta, indent=1, ensure_ascii=False))
    (build / "timeline.js").write_text("window.TL = " + json.dumps(meta, ensure_ascii=False) + ";\n")
    (build / "thema.js").write_text("window.THEMA = " + json.dumps(th, ensure_ascii=False) + ";\n")
    print("Gesamt %.2f s, Sprache %.1f LUFS" % (total, lufs(out)))


if __name__ == "__main__":
    main()
