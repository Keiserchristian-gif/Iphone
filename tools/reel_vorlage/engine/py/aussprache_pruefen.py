"""Aussprache-Pruefung per Spracherkennung (faster-whisper, lokal): synthetisiert jeden Beat aus <ordner>/thema.json
mit Thorsten (CC0), erkennt ihn wieder und vergleicht mit dem Anzeigetext. Meldet je Beat fehlende/falsche Woerter.
Fachwoerter (aus 'aussprache' und aussprache_basis.json) werden einzeln hervorgehoben.
Aufruf: python3 aussprache_pruefen.py <ordner> [--nur ID,ID] [--out datei.json]
Hinweis: Erkennung ist unscharf (z. B. Zahlen, Eigennamen); sie ersetzt das Anhoeren nicht, findet aber grobe Fehler."""
import argparse
import difflib
import json
import re
import sys
from pathlib import Path

import reel_paths
import numpy as np
import voice as fv
import voice_story as vs
import align_whisper
import reel_voice
from common import SR


def norm(s):
    return re.sub(r"[^a-zäöüß0-9]", "", s.lower().replace("ß", "ss"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("ordner")
    ap.add_argument("--nur", default="")
    ap.add_argument("--out", default="")
    a = ap.parse_args()
    ordner = Path(a.ordner).resolve()
    th = json.loads((ordner / "thema.json").read_text())
    st = dict(length=1.08, noise=0.45, noisew=0.6, pitch=-0.8, target=-20.0)
    st.update(th.get("stimme", {}))
    wb = json.loads(reel_voice.BASIS_AUSSPRACHE.read_text()) if reel_voice.BASIS_AUSSPRACHE.exists() else {}
    wb.update(th.get("aussprache", {}))
    fach = {k.lower() for k in wb}
    nur = {x for x in a.nur.split(",") if x}
    from piper import PiperVoice
    voice = PiperVoice.load(str(reel_paths.MODELL))
    comp = 2 ** (st["pitch"] / 12.0)
    bericht, schlecht = [], 0
    for b in th["beats"]:
        if nur and b["id"] not in nur:
            continue
        raw, srn = fv.synth_segments(voice, reel_voice.segmente(b, wb), st["length"] * comp, st["noise"], st["noisew"])
        y = vs.process_v3(raw, srn, st["pitch"], st["target"])
        ww = align_whisper.whisper_words(y, SR, reel_paths.WHISPER)
        erkannt = [norm(w[0]) for w in ww]
        soll = [w for w in b["text"].split()]
        fehl = []
        for w in soll:
            n = norm(w)
            if not n:
                continue
            gut = max((difflib.SequenceMatcher(None, n, e).ratio() for e in erkannt), default=0)
            if gut < 0.7:
                fehl.append((w, round(gut, 2), n in fach or w.lower().strip(".,!?:;") in fach))
        schlecht += len(fehl)
        bericht.append(dict(id=b["id"], soll=b["text"], erkannt=" ".join(w[0] for w in ww), unsicher=fehl))
        print(("OK   " if not fehl else "PRUEFEN") + " %s: %s" % (b["id"], "; ".join("%s(%.2f%s)" % (w, g, ",Fachwort" if f else "") for w, g, f in fehl)), flush=True)
    if a.out:
        Path(a.out).write_text(json.dumps(bericht, ensure_ascii=False, indent=1))
    print("Unsichere Woerter gesamt:", schlecht)
    return 0


if __name__ == "__main__":
    sys.exit(main())
