# Protokoll der Agenten

Jeder Agent hängt unten einen Abschnitt an (siehe AUFTRAG.md, „Das Protokoll“).

## Start
- Stand GitHub: `37f9581`. Arbeits-App und Fotos `photos_b1` sind von diesem Stand, noch ungeprüft.
- Unity-Editor des Nutzers ist auf `repo` (Stand `3d1c2ff`) geöffnet.

## Karten-Agent A, Runde 1 (Bau) – vom Nutzungslimit unterbrochen
Eingetragen von der Hauptsitzung aus `git log` und den Logs auf der SSD, weil der Agent vor seinem Eintrag
gestoppt wurde. Nichts davon ist von einem Prüfer bestätigt.

- Commits (alle gepusht, Container sauber): `8ed3045`, `e94b981`, `b1c3d44`, `53c4d4e`, `2d4d17e`.
- Boden (Punkt 29):
  - Brückendecks gehen an den Enden in die Straße über; das dunkle, ausgefranste Band an der Rampe
    Friedrich-Ebert-Ring soll weg sein (`streets.py`, Brücken-Meshes neu).
  - Das Gelände wird unter die Straßenflächen gedrückt (`terrain_cut.bin`): vorher lagen 1,7 % der Straßenfläche
    unter dem Gelände, laut Commit jetzt 0,4 %.
  - Bordsteine werden nach der Eckenschattierung gezeichnet (kein schwarzes Stufenband).
  - Asphalt: zweiter Scan Asphalt031 statt des viel dunkleren Asphalt026B, weich und gleich hell eingemischt.
  - Fußgängerstraßen und Wege: PavingStones110 statt PavingStones126A.
  - Gelände: Bodenart je Pixel mit 1,1 m; die Scans tragen 80 %, das Luftbild tönt nur noch.
  - Bäume, deren Stamm auf Fahrbahn oder Weg stand, sind an den Rand gerückt (1599) oder entfernt (172).
- Dächer (Punkt 25): Shader `FPVSim/Dach` mit Scans RoofingTiles004 (Schiefer, 2 m) und RoofingTiles014B (Ziegel,
  3,5 m), entlang der Dachfläche verlegt; Ziegel oder Schiefer je Gebäude aus dem Luftbild (29 von 2101 Ziegel).
- Neue Fotoansichten: Ziegeldach, Schiefer aus drei Metern, Bordstein in der Altstadt; `rheinufer_fpv` versetzt.
- Fototage: `k1a` (8ed3045), `k1b` (b1c3d44), `k1b_noao`, `k1c` (53c4d4e), `k1d` (2d4d17e, 62 Fotos, keine
  Ausnahme im Log). Die Arbeits-App ist vom Stand `2d4d17e`.
- fps (Hoch, 1440×900, 60 s, Editor zu, am Netzteil), Schalter `-dbgAoHalf` aus `2d4d17e`:
  - Eckenschattierung auf dem halben Bild: 103,6 im Mittel, schlechteste 1 %: 63,5 (`logs/bench_k1d_half.txt`)
  - Eckenschattierung auf dem vollen Bild: 91,8 im Mittel, schlechteste 1 %: 54,4 (`logs/bench_k1d_full.txt`)
  - Welche Einstellung die App ohne Schalter benutzt und warum der Vergleich gemacht wurde, ist nicht notiert.
- Offen bzw. nicht mehr begonnen: Ansicht der Fotos `k1d` mit Urteil, Punkte 26 (Rheinufer), 24 (Schaufenster),
  27 (Testwiese), Unity-Tests mit dem neuen Stand.
- Der Unity-Editor des Nutzers ist geschlossen. `repo` steht noch auf `3d1c2ff`.
