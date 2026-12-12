"""Pfade der Reel-Vorlage. Alles relativ zum Ordner der Vorlage (BASIS), so dass sie an beliebiger Stelle laeuft.
Umgebungsvariablen: REEL_BASIS (Ordner der Vorlage), REEL_MODELLE (Ordner mit Thorsten-Modell und whisper/)."""
import os
import sys
import tempfile
from pathlib import Path

HIER = Path(__file__).resolve().parent
BASIS = Path(os.environ.get("REEL_BASIS") or HIER.parents[1])
ENGINE = BASIS / "engine"
MODELLE = Path(os.environ.get("REEL_MODELLE") or BASIS / "modelle")
MODELL = MODELLE / "de_DE-thorsten-high.onnx"
WHISPER = MODELLE / "whisper"
os.environ.setdefault("FILM_ROOT", str(Path(tempfile.gettempdir()) / "reel_film_root"))
for p in (str(HIER / "film_basis"), str(HIER)):
    if p not in sys.path:
        sys.path.insert(0, p)
