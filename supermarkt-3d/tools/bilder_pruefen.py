#!/usr/bin/env python3
"""Prueft Drohnenfotos vor dem 3D-Rechnen: Schaerfe, GPS, Zeitluecken.

Unscharfe Fotos machen das Modell matschig. Das Skript misst die Schaerfe jedes Fotos
(Varianz des Laplace-Filters auf einer verkleinerten Graustufen-Version) und markiert
Fotos, die deutlich unschaerfer sind als ihre Nachbarn derselben Mission.

  python3 bilder_pruefen.py ORDNER                 # nur Bericht (bericht.csv im Ordner)
  python3 bilder_pruefen.py ORDNER --aussortieren  # unscharfe nach ORDNER/_unscharf verschieben

Braucht: pip install pillow numpy
"""
import argparse
import csv
import shutil
import statistics
import sys
from datetime import datetime
from pathlib import Path

import numpy as np
from PIL import ExifTags, Image

ENDUNGEN = {".jpg", ".jpeg", ".png", ".dng"}


def schaerfe(pfad):
    with Image.open(pfad) as im:
        im = im.convert("L")
        im.thumbnail((1600, 1600))
        a = np.asarray(im, dtype=np.float32)
    lap = (-4 * a[1:-1, 1:-1] + a[:-2, 1:-1] + a[2:, 1:-1] + a[1:-1, :-2] + a[1:-1, 2:])
    return float(lap.var())


def exif(pfad):
    with Image.open(pfad) as im:
        ex = im.getexif()
        zeit = ex.get_ifd(ExifTags.IFD.Exif).get(ExifTags.Base.DateTimeOriginal) or ex.get(ExifTags.Base.DateTime)
        gps = ex.get_ifd(ExifTags.IFD.GPSInfo)
    try:
        zeit = datetime.strptime(str(zeit), "%Y:%m:%d %H:%M:%S") if zeit else None
    except ValueError:
        zeit = None
    return zeit, bool(gps and 2 in gps and 4 in gps)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("ordner", type=Path)
    p.add_argument("--aussortieren", action="store_true", help="unscharfe Fotos nach _unscharf verschieben")
    p.add_argument("--grenze", type=float, default=0.45,
                   help="unscharf, wenn Schaerfe < GRENZE x Median der 15 Nachbarfotos (Standard 0.45)")
    a = p.parse_args()

    fotos = sorted(f for f in a.ordner.iterdir() if f.suffix.lower() in ENDUNGEN and f.is_file())
    if not fotos:
        sys.exit(f"Keine Fotos in {a.ordner}")

    daten = []
    for i, f in enumerate(fotos, 1):
        zeit, gps = exif(f)
        daten.append(dict(datei=f.name, schaerfe=schaerfe(f), zeit=zeit, gps=gps))
        print(f"\r{i}/{len(fotos)} geprueft", end="", flush=True)
    print()

    # relativ zu den Nachbarn bewerten: Raster in 30 m ist von Natur aus "weicher" als Fassade in 8 m
    for i, d in enumerate(daten):
        nachbarn = [x["schaerfe"] for x in daten[max(0, i - 7): i + 8]]
        d["relativ"] = d["schaerfe"] / statistics.median(nachbarn)
        d["unscharf"] = d["relativ"] < a.grenze

    luecken = []
    for vor, nach in zip(daten, daten[1:]):
        if vor["zeit"] and nach["zeit"]:
            s = (nach["zeit"] - vor["zeit"]).total_seconds()
            if 5 < s < 120:  # >2 Intervalle, aber kein neuer Flug: vermutlich Foto verpasst
                luecken.append((vor["datei"], nach["datei"], s))

    bericht = a.ordner / "bericht.csv"
    with bericht.open("w", newline="", encoding="utf-8") as fh:
        w = csv.writer(fh, delimiter=";")
        w.writerow(["datei", "schaerfe", "relativ", "unscharf", "gps", "zeit"])
        for d in daten:
            w.writerow([d["datei"], f"{d['schaerfe']:.1f}", f"{d['relativ']:.2f}",
                        "JA" if d["unscharf"] else "", "ja" if d["gps"] else "NEIN", d["zeit"] or ""])

    unscharf = [d for d in daten if d["unscharf"]]
    ohne_gps = sum(not d["gps"] for d in daten)
    print(f"\nFotos: {len(daten)} | unscharf: {len(unscharf)} | ohne GPS: {ohne_gps} | Zeitluecken: {len(luecken)}")
    for d in unscharf[:30]:
        print(f"  unscharf: {d['datei']} (nur {d['relativ']:.0%} der Nachbar-Schaerfe)")
    for v, n, s in luecken[:20]:
        print(f"  Luecke {s:.0f} s zwischen {v} und {n} -> evtl. Stelle nachfliegen")
    if ohne_gps:
        print("  Hinweis: Fotos ohne GPS funktionieren, aber das Modell hat dann keinen echten Massstab.")
    print(f"Bericht: {bericht}")

    if a.aussortieren and unscharf:
        ziel = a.ordner / "_unscharf"
        ziel.mkdir(exist_ok=True)
        for d in unscharf:
            shutil.move(str(a.ordner / d["datei"]), ziel / d["datei"])
        print(f"{len(unscharf)} Fotos nach {ziel} verschoben (nicht geloescht).")


if __name__ == "__main__":
    main()
