#!/usr/bin/env python3
"""Zieht aus Drohnenvideos die besten Einzelbilder fuer die 3D-Berechnung.

Statt jedes Bild zu nehmen (zu viele, viele davon verwackelt oder doppelt), macht das Skript:
  1. Kandidaten aus dem Video holen (Standard: 6 pro Sekunde)
  2. Aus jeder Gruppe (Standard: 3 Kandidaten = 0,5 s) das schaerfste Bild behalten
  3. Bilder ueberspringen, die fast gleich wie das letzte behaltene sind (Drohne stand still)

  python3 video_zu_bildern.py DJI_0001.MP4 DJI_0002.MP4 --ziel bilder/
  python3 video_zu_bildern.py VIDEO_ORDNER --ziel bilder/ --pro-sekunde 2

Kein Hochskalieren: KI-Upscaler erfinden Details, die in jedem Bild anders aussehen.
Das verwirrt die 3D-Software. Echte Schaerfe kommt nur durch Naehe zum Objekt.

Braucht: ffmpeg im PATH, pip install pillow numpy
"""
import argparse
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

VIDEO_ENDUNGEN = {".mp4", ".mov", ".mkv"}


def schaerfe_und_mini(pfad):
    with Image.open(pfad) as im:
        g = im.convert("L")
        klein = g.copy()
        klein.thumbnail((1600, 1600))
        mini = np.asarray(g.resize((64, 36)), dtype=np.float32)
    a = np.asarray(klein, dtype=np.float32)
    lap = (-4 * a[1:-1, 1:-1] + a[:-2, 1:-1] + a[2:, 1:-1] + a[1:-1, :-2] + a[1:-1, 2:])
    return float(lap.var()), mini


def videos_finden(eingaben):
    for e in eingaben:
        if e.is_dir():
            yield from sorted(f for f in e.iterdir() if f.suffix.lower() in VIDEO_ENDUNGEN)
        else:
            yield e


def verarbeite(video, ziel, kandidaten_fps, gruppe, min_aenderung, start_nr):
    with tempfile.TemporaryDirectory() as tmp:
        print(f"{video.name}: Kandidaten extrahieren ...", flush=True)
        subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(video), "-vf", f"fps={kandidaten_fps}",
                        "-q:v", "1", str(Path(tmp) / "k_%06d.jpg")], check=True)
        kandidaten = sorted(Path(tmp).glob("k_*.jpg"))
        behalten, letzte_mini, nr = 0, None, start_nr
        verwackelt = stillstand = 0
        for i in range(0, len(kandidaten), gruppe):
            werte = [(schaerfe_und_mini(k), k) for k in kandidaten[i:i + gruppe]]
            (bester_wert, mini), bester = max(werte, key=lambda w: w[0][0])
            verwackelt += len(werte) - 1
            if letzte_mini is not None and np.abs(mini - letzte_mini).mean() < min_aenderung:
                stillstand += 1
                continue
            shutil.copy(bester, ziel / f"{video.stem}_{nr:05d}.jpg")
            letzte_mini, nr, behalten = mini, nr + 1, behalten + 1
        print(f"  {len(kandidaten)} Kandidaten -> {behalten} Bilder behalten "
              f"({stillstand} wegen Stillstand uebersprungen)")
        return nr


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("eingabe", type=Path, nargs="+", help="Videodateien oder Ordner mit Videos")
    p.add_argument("--ziel", type=Path, required=True, help="Ordner fuer die Bilder")
    p.add_argument("--pro-sekunde", type=float, default=2.0, help="behaltene Bilder pro Videosekunde")
    p.add_argument("--gruppe", type=int, default=3, help="Kandidaten pro behaltenem Bild (schaerfstes gewinnt)")
    p.add_argument("--min-aenderung", type=float, default=2.0,
                   help="Mindest-Bildaenderung gegenueber dem letzten Bild (0 = nichts ueberspringen)")
    a = p.parse_args()

    if not shutil.which("ffmpeg"):
        sys.exit("ffmpeg nicht gefunden. Installieren: https://ffmpeg.org/download.html")
    a.ziel.mkdir(parents=True, exist_ok=True)
    nr = 0
    for v in videos_finden(a.eingabe):
        nr = verarbeite(v, a.ziel, a.pro_sekunde * a.gruppe, a.gruppe, a.min_aenderung, nr)
    print(f"\nFertig: {len(list(a.ziel.glob('*.jpg')))} Bilder in {a.ziel}")


if __name__ == "__main__":
    main()
