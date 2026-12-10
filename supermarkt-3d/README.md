# Supermarkt-3D: Gelände-Modell mit der DJI Neo 2

Testprojekt: ein komplettes Supermarktgelände (Parkplätze, Gebäude, Dach, Fassaden) mit der
DJI Neo 2 abfilmen, nur mit Handy-Steuerung und einem Akku, und daraus ein scharfes 3D-Modell rechnen.

## Inhalt

[FLUGPLAN.md](FLUGPLAN.md): Checkliste, Einstellungen, die Flüge, Wetter, Recht.

## Ziel, Stufe 1
Ein **fotorealistisches 3D-Modell zum Rein- und Rauszoomen** (Gaussian Splatting), gerechnet auf dem Mac.
Später (Stufe 2): ein Mesh für Blender, z. B. als Map für einen FPV-Simulator.

## Einmalig: Mac einrichten
```
bash tools/mac_einrichten.sh
```
Installiert ffmpeg, COLMAP und Python-Pakete (über Homebrew). Danach **Brush** von
https://github.com/ArthurBrussee/brush/releases laden (macOS-Version).

## Pro Gelände
1. **Vorbereiten:** Erlaubnis holen, dipul.de prüfen → FLUGPLAN.md, Abschnitt 2.
2. **Fliegen:** pro Akkuladung eine Höhe, durchgehend Video → FLUGPLAN.md, Abschnitt 5.
3. **Videos unverändert** in einen Ordner auf dem Mac kopieren.
4. **Rechnen:**
   ```
   ./ablauf.sh ~/Desktop/Drohne/2026-12-13 supermarkt_test
   ```
   Zieht die schärfsten Bilder aus den Videos und berechnet die Kamerapositionen.
   Bei vielen Bildern dauert das Stunden, lass es am besten über Nacht laufen.
5. **Brush öffnen** → Ordner `projekte/supermarkt_test/fuer_brush` laden → trainieren lassen
   (am Anfang matschig, wird mit der Zeit scharf) → als `.ply` exportieren.
6. **Ansehen:** in Brush selbst oder im Browser auf https://superspl.at/editor (dort auch Ränder wegschneiden).

## Einzelne Werkzeuge
| Datei | Wofür |
|---|---|
| `ablauf.sh` | Schritte 4 komplett: Video → Bilder → Kamerapositionen → Brush-Ordner |
| `tools/video_zu_bildern.py` | schärfste Einzelbilder aus Videos, ohne Stillstand-Doppel |
| `tools/rekonstruieren.py` | COLMAP: Kamerapositionen, verbindet mehrere Flüge zu einem Modell |
| `tools/bilder_pruefen.py` | Schärfe- und Lückenprüfung für Fotos (Timed-Shot-Variante) |
| `tools/planer.py` | Rechner für die Timed-Shot-Variante |
