#!/usr/bin/env python3
"""Berechnet aus den Einzelbildern die Kamerapositionen (COLMAP) und bereitet alles fuer Brush vor.

Ablauf:
  1. Merkmale in jedem Bild finden (COLMAP feature_extractor, auf der CPU)
  2. Bildpaare vergleichen: Nachbarbilder im selben Video + Schluesselbilder ueber alle Videos,
     damit Fluege mit verschiedenen Akkuladungen zu EINEM Modell zusammenwachsen
  3. Kamerapositionen + Punktwolke berechnen (COLMAP mapper)
  4. Bilder entzerren und verkleinern -> Ordner, den Brush direkt oeffnen kann

  python3 rekonstruieren.py bilder/ --arbeit projekt_supermarkt/

Danach: Brush oeffnen -> projekt_supermarkt/fuer_brush laden -> trainieren.
Braucht: colmap im PATH (Mac: brew install colmap)
"""
import argparse
import re
import shutil
import sqlite3
import subprocess
import sys
from collections import defaultdict
from pathlib import Path


def colmap(*args):
    cmd = ["colmap", *map(str, args)]
    print("  $ " + " ".join(cmd[:2]) + " ...", flush=True)
    r = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    if r.returncode != 0:
        print(r.stdout[-3000:])
        sys.exit(f"COLMAP-Schritt '{args[0]}' fehlgeschlagen.")
    return r.stdout


def optionsname(befehl, *kandidaten):
    """COLMAP hat Optionen zwischen Versionen umbenannt (SiftExtraction -> FeatureExtraction)."""
    hilfe = subprocess.run(["colmap", befehl, "-h"], stdout=subprocess.PIPE,
                           stderr=subprocess.STDOUT, text=True).stdout
    for k in kandidaten:
        if k in hilfe:
            return k
    return None


def bildpaare(namen, nachbarn, max_schluessel):
    """Nachbarn im selben Video (sequenziell) + alle Paare unter Schluesselbildern (videouebergreifend)."""
    nach_video = defaultdict(list)
    for n in sorted(namen):
        video = re.sub(r"_\d+\.\w+$", "", n)
        nach_video[video].append(n)
    paare = set()
    for liste in nach_video.values():
        for i, a in enumerate(liste):
            for b in liste[i + 1:i + 1 + nachbarn]:
                paare.add((a, b))
    alle = sorted(namen)
    schritt = max(1, -(-len(alle) // max_schluessel))
    schluessel = alle[::schritt]
    for i, a in enumerate(schluessel):
        for b in schluessel[i + 1:]:
            paare.add((a, b))
    return sorted(paare), len(nach_video), len(schluessel)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("bilder", type=Path)
    p.add_argument("--arbeit", type=Path, required=True, help="Arbeitsordner fuer Datenbank und Ergebnis")
    p.add_argument("--nachbarn", type=int, default=12, help="Vergleich mit so vielen Folgebildern im selben Video")
    p.add_argument("--schluesselbilder", type=int, default=150,
                   help="so viele Bilder werden jeder-mit-jedem verglichen (verbindet die Fluege)")
    p.add_argument("--max-bildgroesse", type=int, default=2000,
                   help="Kantenlaenge der Bilder fuer Brush (8 GB RAM: 1600, 16 GB+: 2000-2400)")
    a = p.parse_args()

    if not shutil.which("colmap"):
        sys.exit("colmap nicht gefunden. Mac: brew install colmap")
    namen = [f.name for f in a.bilder.iterdir() if f.suffix.lower() in {".jpg", ".jpeg", ".png"}]
    if len(namen) < 10:
        sys.exit("Zu wenige Bilder.")
    a.arbeit.mkdir(parents=True, exist_ok=True)
    db = a.arbeit / "datenbank.db"
    if db.exists():
        db.unlink()

    print(f"1/4 Merkmale finden in {len(namen)} Bildern")
    gpu_ex = optionsname("feature_extractor", "FeatureExtraction.use_gpu", "SiftExtraction.use_gpu")
    colmap("feature_extractor", "--database_path", db, "--image_path", a.bilder,
           "--ImageReader.single_camera", 1, "--ImageReader.camera_model", "OPENCV",
           *([f"--{gpu_ex}", 0] if gpu_ex else []))

    paare, videos, n_schl = bildpaare(namen, a.nachbarn, a.schluesselbilder)
    liste = a.arbeit / "bildpaare.txt"
    liste.write_text("".join(f"{x} {y}\n" for x, y in paare))
    print(f"2/4 {len(paare)} Bildpaare vergleichen ({videos} Video(s), {n_schl} Schluesselbilder)")
    gpu_ma = optionsname("matches_importer", "FeatureMatching.use_gpu", "SiftMatching.use_gpu")
    colmap("matches_importer", "--database_path", db, "--match_list_path", liste, "--match_type", "pairs",
           *([f"--{gpu_ma}", 0] if gpu_ma else []))

    print("3/4 Kamerapositionen und Punktwolke berechnen")
    sparse = a.arbeit / "sparse"
    if sparse.exists():
        shutil.rmtree(sparse)
    sparse.mkdir()
    colmap("mapper", "--database_path", db, "--image_path", a.bilder, "--output_path", sparse)

    modelle = []
    for m in sorted(sparse.iterdir()):
        info = colmap("model_analyzer", "--path", m)
        treffer = re.search(r"Registered images:\s*(\d+)", info)
        modelle.append((int(treffer.group(1)) if treffer else 0, m))
    if not modelle:
        sys.exit("Kein Modell entstanden: zu wenig Ueberlappung oder zu unscharfe Bilder.")
    modelle.sort(reverse=True)
    bestes_n, bestes = modelle[0]
    print(f"    Modelle: {[n for n, _ in modelle]} Bilder | bestes: {bestes_n} von {len(namen)}")
    if bestes_n < 0.8 * len(namen):
        print("    Achtung: Nicht alle Bilder passen in ein Modell. Meist fehlt Ueberlappung zwischen zwei Fluegen.")

    print("4/4 Bilder fuer Brush entzerren")
    ziel = a.arbeit / "fuer_brush"
    if ziel.exists():
        shutil.rmtree(ziel)
    colmap("image_undistorter", "--image_path", a.bilder, "--input_path", bestes, "--output_path", ziel,
           "--output_type", "COLMAP", "--max_image_size", a.max_bildgroesse)
    # Brush/OpenSplat erwarten sparse/0/...
    s = ziel / "sparse"
    if s.exists() and not (s / "0").exists():
        (s / "0").mkdir()
        for f in list(s.iterdir()):
            if f.is_file():
                f.rename(s / "0" / f.name)
    with sqlite3.connect(db) as c:
        n_db = c.execute("select count(*) from images").fetchone()[0]
    print(f"\nFertig. {bestes_n}/{n_db} Bilder verortet. Fuer Brush: {ziel}")


if __name__ == "__main__":
    main()
