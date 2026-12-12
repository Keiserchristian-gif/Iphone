"""Hoerprobe-Datei fuer die Aussprache (Thorsten, CC0): je Fachwort drei nummerierte Varianten mit gesprochener Ansage.
Variante 1 und 2: die besten Umschriften der Spracherkennungs-Tests, Variante 3: die Umschrift der Fassung v2 (zum Vergleich).
Aufruf: python3 tools/story/hoerprobe.py [ausgabe.wav]"""
import os, sys, wave
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]; WORK = ROOT / "film" / "out_story" / "work"
os.environ.setdefault("FILM_ROOT", str(WORK / "_film"))
sys.path.insert(0, str(ROOT / "tools" / "film")); sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from scipy import signal
import voice as fv
from common import SR
import voice_story as vs
from piper import PiperVoice

PROBEN = [("Äff-Pe-Fau", "Das wollte ein {X} Pilot von mir.", ["Äff-Pe-Fau", "Eff Pi Vi", "Ef Pe Fau"]),
          ("Rates", "{X} und Gaskurve, wie in Beta-flait.", ["Rates,", "Rejtes,", "Reits,"]),
          ("Pi Ai Di", "Rates, {X} und Gaskurve.", ["Pi Ai Di", "Pe-I-De-Es", "Pe I Des"]),
          ("Quad", "Und dein {X} bleibt heil.", ["Quad", "Quat", "Kwod"]),
          ("Whup", "Mit dem {X} durch den Spielplatz.", ["Whup", "Wupp", "Wuhp"])]
ZAHL = ["eins", "zwei", "drei"]
TITEL = ["Teil eins, Äff-Pe-Fau.", "Teil zwei, Rates.", "Teil drei, Pi Ai Di.", "Teil vier, Quad.", "Teil fünf, Whup."]

def say(voice, text, length=1.08):
    raw, srn = fv.synth_segments(voice, [text], length * 2 ** (-0.8 / 12), 0.45, 0.6)
    return vs.process_v3(raw, srn, -0.8, -20.0)

def main():
    out = sys.argv[1] if len(sys.argv) > 1 else str(WORK / "Hoerprobe_Aussprache.wav")
    voice = PiperVoice.load(str(vs.MODEL)); parts = []
    sil = lambda s: np.zeros(int(s * SR))
    for (w, carrier, vars_), titel in zip(PROBEN, TITEL):
        parts += [say(voice, titel), sil(0.35)]
        for z, v in zip(ZAHL, vars_):
            parts += [say(voice, "Variante " + z + "."), sil(0.25), say(voice, carrier.replace("{X}", v)), sil(0.55)]
        parts.append(sil(0.4))
    y = np.concatenate(parts); y = y / max(1e-9, np.max(np.abs(y))) * 0.85
    y = signal.resample_poly(y, 1, 2)          # 24 kHz reicht fuer die Hoerprobe
    pcm = (np.clip(y, -1, 1) * 32767).astype("<i2")
    with wave.open(out, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR // 2); w.writeframes(pcm.tobytes())
    print(out, round(len(y) / (SR // 2), 1), "s")

main()
