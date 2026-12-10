# Supermarkt-3D: Gelände-Modell mit der DJI Neo 2

Testprojekt: ein komplettes Supermarktgelände (Parkplätze, Gebäude, Dach, Fassaden) mit der
DJI Neo 2 abfilmen, nur mit Handy-Steuerung und einem Akku, und daraus ein scharfes 3D-Modell rechnen.

## Inhalt

| Datei | Wofür |
|---|---|
| [FLUGPLAN.md](FLUGPLAN.md) | Checkliste, Einstellungen, die fünf Flüge, Wetter, Recht |
| `tools/video_zu_bildern.py` | zieht aus den Flugvideos automatisch die schärfsten Einzelbilder |
| `tools/planer.py` | rechnet Fotoanzahl, Abstände und Tempo (für die Timed-Shot-Variante) |
| `tools/bilder_pruefen.py` | prüft die Fotos nach dem Flug: unscharf, Lücken, GPS |

## Ablauf

1. **Vorbereiten:** Gelände aussuchen, Maße messen (Google Maps → Rechtsklick → „Entfernung messen“),
   Erlaubnis holen, dipul.de prüfen → siehe FLUGPLAN.md, Abschnitt 2.
2. **Plan anpassen:** Maße des echten Geländes → Höhen, Bahnabstände, Tempo (siehe FLUGPLAN.md).
3. **Testtag:** Flug A und C als Video (1 Akkuladung), Reichweite und Tempo messen.
4. **Bilder aus dem Video ziehen** (braucht ffmpeg):
   ```
   pip install pillow numpy
   python3 tools/video_zu_bildern.py "D:/Drohne/2026-12-13" --ziel "D:/Drohne/bilder"
   ```
5. **3D rechnen:** auf einem PC mit Grafikkarte, z. B. RealityScan (Mesh mit Textur) oder
   Gaussian Splatting (fotorealistisch zum Reinzoomen). Wird eingerichtet, sobald klar ist, welcher Rechner da ist.
6. **Hauptflüge:** A–E komplett (3–4 Akkuladungen), ~600–800 Bilder aus dem Video.
