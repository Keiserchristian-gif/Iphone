# Supermarkt-3D: Gelände-Modell mit der DJI Neo 2

Testprojekt: ein komplettes Supermarktgelände (Parkplätze, Gebäude, Dach, Fassaden) mit der
DJI Neo 2 abfotografieren, nur mit Handy-Steuerung, und daraus ein scharfes 3D-Modell rechnen.

## Inhalt

| Datei | Wofür |
|---|---|
| [FLUGPLAN.md](FLUGPLAN.md) | Checkliste, Einstellungen, die fünf Flüge, Wetter, Recht |
| `tools/planer.py` | rechnet Fotoanzahl, Abstände, Tempo und Akkus für das echte Gelände aus |
| `tools/bilder_pruefen.py` | prüft die Fotos nach dem Flug: unscharf, Lücken, GPS |

## Ablauf

1. **Vorbereiten:** Gelände aussuchen, Maße messen (Google Maps → Rechtsklick → „Entfernung messen“),
   Erlaubnis holen, dipul.de prüfen → siehe FLUGPLAN.md, Abschnitt 2.
2. **Plan rechnen:**
   ```
   python3 tools/planer.py --gelaende 120x100 --gebaeude 60x40x7
   ```
   (Gelände Länge × Breite, Gebäude Länge × Breite × Höhe, alles in Metern)
3. **Testtag:** Flug A und C (1 Akku), Reichweite und Tempo messen.
4. **Fotos prüfen:**
   ```
   pip install pillow numpy
   python3 tools/bilder_pruefen.py "D:/Drohne/2026-12-13"
   ```
5. **3D rechnen:** auf einem PC mit Grafikkarte, z. B. RealityScan (Mesh mit Textur) oder
   Gaussian Splatting (fotorealistisch zum Reinzoomen). Wird eingerichtet, sobald klar ist, welcher Rechner da ist.
6. **Hauptflüge:** A–E komplett, ~750 Fotos.
