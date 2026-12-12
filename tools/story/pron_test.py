"""Aussprache-Test fuer Fachwoerter: erzeugt je Umschrift mehrere Piper-Sprachproben (Thorsten, CC0), erkennt sie mit
faster-whisper (Deutsch, Wortwahrscheinlichkeit) und zaehlt, wie oft das Zielwort richtig erkannt wird.
Aufruf: python3 tools/story/pron_test.py [--reps 4] [--only FPV,Rates] [--out work/pron.json]"""
import argparse, json, os, re, sys, tempfile, wave
from multiprocessing import Pool
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / "film" / "out_story" / "work"
os.environ.setdefault("FILM_ROOT", str(WORK / "_film"))
sys.path.insert(0, str(ROOT / "tools" / "film")); sys.path.insert(0, str(Path(__file__).resolve().parent))

# Ziel: regulaerer Ausdruck auf dem normalisierten Transkript (nur Buchstaben und Ziffern, klein)
TARGET = {"FPV": r"fpv", "Rates": r"rates", "PIDs": r"pids?|pid", "Quad": r"quad", "Whoop": r"whoop|woop|whoup",
          "Betaflight": r"betaflight", "Freestyler": r"freestyler|freestile", "Claude": r"claude|klaud",
          "KI": r"(^|\s)ki(\s|$)|\bki\b", "OpenStreetMap": r"openstreetmap|openstreetmap", "Setup": r"setup|set-up",
          "Gaskurve": r"gaskurve", "Simulator": r"simulator", "Locals": r"locals|lokals|lokal|local", "Pfaffendorfer": r"pfaffendorfer|pfaffendorf"}
# (Ziel, Etikett, [Traeger-Saetze als Segmentlisten])  -- {X} wird durch die Umschrift ersetzt
CARRIERS = {
    "FPV": ["Das wollte ein {X} Pilot von mir.", "Der {X} Pilot fliegt über die Stadt."],
    "Rates": ["{X}, und Gaskurve, wie im Konfigurator.", "Stell die {X} richtig ein."],
    "PIDs": ["Rates, {X} und Gaskurve, wie in Beetaflait.", "Die {X} sind jetzt gut eingestellt."],
    "Quad": ["Doch ein Simulator muss sich fliegen wie dein {X}.", "Und dein {X} bleibt dabei heil."],
    "Whoop": ["Mit dem {X} durch den Spielplatz.", "Der {X} ist klein und leicht."],
    "Betaflight": ["Rates, Pe I Des und Gaskurve, wie in {X}.", "Das Setup kommt aus {X}."],
    "Freestyler": ["Mit dem {X} über den Rhein.", "Der {X} ist ein Fünf-Zoll-Quad."],
    "Claude": ["Ich bin {X}, eine Ka I.", "Mein Name ist {X}."],
    "KI": ["Ich bin Klohd, eine {X}.", "Aber kann eine {X} eine Altstadt bauen?"],
    "OpenStreetMap": ["Gebäude, Gelände, Luftbild, {X}.", "Die Karte stammt von {X}."],
    "Setup": ["Dein {X} importierst du per Einfügen.", "Das {X} ist fertig."],
    "Gaskurve": ["Rates, PIDs und {X}, wie in Beetaflait.", "Die {X} ist weich."],
    "Locals": ["Nur {X} erkennen das.", "Das ist nur für {X}."],
    "Pfaffendorfer": ["Die {X} Brücke.", "Der Gleitflug zur {X} Brücke."],
    "Simulator": ["Mein Auftrag: ein {X}, in dem man Koblenz wiedererkennt.", "Der {X} läuft auf dem Mac."],
}
VARIANTS = {
    "FPV": ["Ef Pe Fau", "Eff-Pee-Vau", "Äff Pe Fau", "Ef, Pe, Fau,", "Eff Pee Wie", "Ef-Pe-Fau", "Äff-Pe-Fau", "F P V", "Ef. Pe. Fau.", "Eff Pi Vi"],
    "Rates": ["Reits", "Rejts", "Rähts", "Rehts", "Reyts", "Raits", "Rates", "Reihts", "Rayts", "Ratz", "Rätes", "Rejtes", "Raites", "Reitz", "Rates,"],
    "PIDs": ["Pe I Des", "Pee-Ei-Dee-Es", "Pi Ai Di", "Pe-I-De-Es", "Pi-Ai-Dis", "Pe Ie Des", "Pids", "Pi Ei Di Es"],
    "Quad": ["Kwod", "Kwodd", "Kwott", "Quad", "Kwad", "Kwoad", "Kwodt", "Quadd", "Kuad", "Kwat", "Quat"],
    "Whoop": ["Wuhp", "Huhp", "Wupp", "Wuup", "Whoop", "Hup", "Wuhpp", "Whup", "Wuhps", "Huup", "Whuhp", "Wup", "Wuhpe"],
    "Betaflight": ["Beetaflait", "Betaflait", "Bietaflait", "Beta-flait", "Beeta Flait", "Betaflight"],
    "Freestyler": ["Friistailer", "Frie-Stailer", "Frii Stailer", "Freestyler", "Fristailer", "Freistailer", "Friestailor", "Freestailer", "Freistyler", "Friistailor", "Fri-Stailor"],
    "Claude": ["Klohd", "Klod", "Klaud", "Kloud", "Claude", "Klohd,"],
    "KI": ["Ka I", "Ka-I", "Kah Ih", "KI", "Kaa Ii"],
    "OpenStreetMap": ["Open Striet Mäp", "Oupen Striet Mäp", "Open Street Map", "Ohpen Striet Mepp", "Open Strit Mäp", "Oupen-Striet-Mäp"],
    "Setup": ["Sett-App", "Setapp", "Set-Ap", "Setup", "Sätt-App", "Seht-App", "Sett App"],
    "Gaskurve": ["Gaskurve", "Gas-Kurve", "Gas Kurve"],
    "Simulator": ["Simulator", "Simulahtor", "Simmulator"],
    "Locals": ["Locals", "Lohkals", "Lokals", "Lokels", "Lokalz"],
    "Pfaffendorfer": ["Pfaffendorfer", "Pfaffen-dorfer", "Pfaffendorfa"],
}

def norm(s):
    return re.sub(r"[^a-zäöüß0-9 ]", "", s.lower().replace("-", ""))

_vo = _wm = None
def init():
    global _vo, _wm
    from piper import PiperVoice
    from faster_whisper import WhisperModel
    _vo = PiperVoice.load(str(WORK / "models" / "de_DE-thorsten-high.onnx"))
    _wm = WhisperModel("small", device="cpu", compute_type="int8", cpu_threads=1, download_root=str(WORK / "models" / "whisper"))

def one(job):
    import numpy as np
    from scipy import signal
    import voice as fv
    key, var, ci, rep, length, noise, noisew = job
    text = CARRIERS[key][ci].replace("{X}", var)
    raw, sr = fv.synth_segments(_vo, [text], length, noise, noisew)
    x = signal.resample_poly(raw, 16000, sr).astype(np.float32)
    x = np.concatenate([np.zeros(4000, np.float32), x, np.zeros(4000, np.float32)])
    segs, _ = _wm.transcribe(x, language="de", word_timestamps=True, beam_size=5, vad_filter=False, condition_on_previous_text=False)
    words = [(w.word.strip(), w.probability, w.start, w.end) for s in segs for w in (s.words or [])]
    tr = " ".join(w[0] for w in words)
    n = norm(tr)
    hit = re.search(TARGET[key], n) is not None
    # Wahrscheinlichkeit der Woerter, die das Ziel bilden
    pr = [w[1] for w in words if re.search(TARGET[key], norm(w[0]))]
    return dict(key=key, var=var, ci=ci, rep=rep, hit=bool(hit), prob=(float(np.mean(pr)) if pr else 0.0), tr=tr,
                dur=len(raw) / sr, meanprob=float(np.mean([w[1] for w in words])) if words else 0.0)

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--reps", type=int, default=4); ap.add_argument("--only", default="")
    ap.add_argument("--length", type=float, default=1.08); ap.add_argument("--noise", type=float, default=0.45); ap.add_argument("--noisew", type=float, default=0.6)
    ap.add_argument("--out", default=str(WORK / "pron.json")); ap.add_argument("--procs", type=int, default=4)
    a = ap.parse_args()
    keys = [k for k in VARIANTS if not a.only or k in a.only.split(",")]
    jobs = [(k, v, ci, r, a.length, a.noise, a.noisew) for k in keys for v in VARIANTS[k] for ci in range(len(CARRIERS[k])) for r in range(a.reps)]
    print(len(jobs), "Proben", flush=True)
    with Pool(a.procs, initializer=init) as p:
        res = p.map(one, jobs, chunksize=4)
    Path(a.out).write_text(json.dumps(res, ensure_ascii=False, indent=0))
    from collections import defaultdict
    agg = defaultdict(list)
    for r in res: agg[(r["key"], r["var"])].append(r)
    for k in keys:
        print("==", k)
        rows = sorted(((sum(r["hit"] for r in v) / len(v), sum(r["prob"] for r in v) / len(v), var) for (kk, var), v in agg.items() if kk == k), reverse=True)
        for hr, pr, var in rows:
            ex = [r["tr"] for r in agg[(k, var)] if not r["hit"]][:1]
            print("  %-22s Treffer %3.0f %%  Wahrsch. %.2f  %s" % (var, 100 * hr, pr, ("z.B.: " + ex[0]) if ex else ""))
