# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent B, Runde 2 (Bau, sechster Durchgang, mit Mac), 11.12.2026

## Was gilt
- **In Unity gebaut und angesehen:** alles bis `2eb9505`. Nichts steht mehr nur im Container. Fotos `photos_k4g`
  (66 Ansichten, 1440×900), 4K-Auswahl `photos_k4g_4k` (3840×2160), Testwiese `photos_k4e_wiese` (4 Ansichten, mit
  `4k/`). Arbeits-App `Build/work/FPV Sim Koblenz.app` = `2eb9505`. Ältere Läufe dieser Runde: `k4a` bis `k4f`.
- **Logs:** Import, Bau und Fotolauf `k4g` ohne `error CS` und ohne Shader-Fehler. Der Import warnt weiter
  „Gebäude 3828, offen 1, Löcher 2, umgedrehte Flächen 8 (z. B. Gebäude 1652)“.
- **fps (Hoch, 1440×900, 40 s, am Netzteil, Editor des Nutzers offen):** 99,7 im Mittel / 60,4 bei den schlechtesten
  1 % (`logs/bench_k4g_open.txt`). **Keine gültige Messung mit geschlossenem Editor:** das Schließen des Editors
  (Prozess 78263) wurde dem Bau-Agenten verweigert. Die 1 % liegen damit genau an der Grenze von 60.
- **Tests:** Kern-Tests 71 von 71 im Container (`dotnet test`, Stand `b88f68e`). **Unity-Tests in dieser Runde nicht
  gelaufen** (letzter Lauf 86 von 86 bei `b1d6679`); seither sind `GroundDetail`, `PhotoTour`, `SceneBuilder`,
  `StreetImporter`, `CityImporter`, `Denkmal`, `TreeTextures` geändert.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> [import|build|photos]` schreibt `photos_<tag>_4k`.
  `WIESE=1` baut dazu die Testwiese neu (`SceneBuilder.BuildFromCommandLine`) und schreibt `photos_<tag>_wiese`
  (App-Schalter `-photowiese`). Ein ganzer Lauf dauert rund 3 Minuten. Sicherung des alten Skripts:
  `tmp/work_cycle.sh.bak_k4`. Ausschnitte: `tmp/crop_k4/`.
- **Mac:** verbunden (`_host: mac`), SSD da, am Netzteil. Der Editor des Nutzers läuft weiter auf `repo`
  (Prozess 78263). `repo` und die App des Nutzers sind unberührt.
- **Prüfen ohne Unity:** `preview.py`, `check_streets.py seams`, Pipeline `python3 streets.py <geo> data/citydata`
  (2,7 min; Rohdaten in `scratchpad/geo`). **Echte Fotos:** `docs/agenten/REFERENZ.md`.
- **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Was in diesem Durchgang gebaut wurde (Ursache → Änderung)
- Streifen auf den Kaimauern: Unity packte die Mauer-uv in 16 Bit → `VertexChannelCompressionMask` ohne uv0.
- Gestrichelte Linien an Wegkanten (R1-03): die Eckenschattierung sah die Straßenflächen als Stufe über dem
  Gelände → alle Straßenflächen werden nach der Eckenschattierung gezeichnet (Queue 2501). Kostet keine fps.
- Deutsches Eck: Vorplatz heller Kies (Gravel028), Denkmal in gescanntem Quader statt gezeichneter Textur, im
  Umkreis von 130 m Pflaster statt Asphaltbändern, keine Platte mehr unter Wasser.
- Rasen: gemähte Flächen aus OpenStreetMap sind eigene Flächen mit scharfem Rand (Grass004), nur auf ebenem Boden
  (106 600 m²). Kleine grüne Flecken neben Straßen ohne kartierten Rasen werden Pflaster (`GroundDetail.Classify`).
- Rinde aus Scans (Bark003, Platane Bark009) statt erzeugter Textur.
- Flachdächer: Ton aus dem Luftbild, darauf Kies-Scan und Flecken; die Schatten des Luftbilds nur noch ab 120 m.
- Testwiese (Punkt 27): Rasen-Scan der Stadt, die Bäume der Stadt (`TreeField` über ein verstecktes Gelände),
  gezeichnete Grastextur und Kugelbäume entfernt, vier Fotoansichten `wiese_*`.

## Offene Mängel (Nummern aus der Prüfung Runde 1; Beleg = Foto, das der Bau-Agent selbst gesehen hat)
| id | Schwere | Stand |
|---|---|---|
| R1-01 | blocker | unverändert seit `b1d6679`; in dieser Runde nicht neu angesehen, von keinem Prüfer bestätigt |
| R1-02 | blocker | gebaut: Kaimauern überall am steilen Ufer, Quader sauber (`tmp/crop_k4/b_eck.jpg`, `b_mosel.jpg`, `b_spitze.jpg`). Abweichung von echt: am Rhein senkrechte Mauer statt Schräge, vor dem Schloss Mauer statt Stufen, keine Geländer; Uferlinie an der Moselseite des Ecks mit Versprüngen |
| R1-03 | wichtig | Linien an Weg-, Rasen- und Kaikante weg (`c_rhein.jpg`). Offen: gezackte Kerbe am Fahrbahnrand in `g_oben.jpg`; gestrichelte Linie in der Kehle des Mauerabsatzes |
| R1-04 | wichtig | Vorplatz, Sockel, Spitze gebaut und gesehen (`k4c/eck_spitze`, `b_eck.jpg`). „Blöcke im Pflaster“ nicht untersucht; Reiterfigur grob |
| R1-05 | wichtig | offen (Boden an Bergstation und Ufer Ehrenbreitstein nicht angefasst) |
| R1-06 | wichtig | zum Teil: kartierte Rasen scharf und ohne Falten (`k4d/boden_rasen`). Offen: Gras des Geländes hat weiter weiche Ränder und helle Flecken (`k4g/dach_ziegel` links, `g_oben.jpg` rechts); umgewandelte Flecken sind Pflaster mit weichem dunklem Fleck zur Fahrbahn; zwei helle Flecken am Rand der Rasenfläche in `g_oben.jpg` |
| R1-07 | wichtig | gebaut: Flachdächer einheitlich grau mit Flecken, keine Schattenformen mehr (`k4f/boden_oben` klein). Kieskorn aus 30 m nicht sichtbar; kein 4K-Ausschnitt nach der letzten Änderung; Attika und Dachaufbauten fehlen |
| R1-08 | wichtig | offen (Punkt 24 nicht begonnen) |
| R1-09 | wichtig | gebaut: Stämme mit Rinde, im Schatten braun-grau statt schwarz (`k4d/boden_rasen`). Tiefflug zwischen Bäumen in 4K nicht geprüft |
| R1-10 | wichtig | gebaut seit `k4a`, am Foto nicht gezielt geprüft; in `k4f/boden_oben` endet der dunkle Fahrstreifen oben weiter als runde Zunge |
| R1-11 | wichtig | gebaut: Testwiese mit Rasen-Scan und Stadtbäumen (`k4e_wiese/wiese_start` klein). `wiese_ring`, `wiese_hoch`, `wiese_boden` und 4K nicht angesehen; Betonbau und Tore weiter einfarbige Kästen |
| R1-13 | klein | offen (nachgemessen: Splitter von 2 cm × 1 m, nicht behoben) |
| R1-14 | klein | Ufer-Ansichten und `wiese_*` da; Gebäude 1652 ohne Ansicht |
| R1-16, R1-17 | klein | offen, in `k4g/dach_ziegel` zu sehen (Bruchstein zu groß und fleckig, Laub durch ein Dach) |
| R1-12, R1-15, R1-18, R1-19 | klein | offen. Neu R1-19: Warnung CS0219 `ppm` in `FacadeGen.cs:618` |
| R1-20 | klein | offen: 1 % bei 60,4 mit offenem Editor, keine Reserve |

Neu gesehen, ohne Nummer: am Peter-Altmeier-Ufer liegt Pflaster über Geländebuckeln an Hausfüßen, und „Fels“ auf
Geländestufen neben der Alten Burg (`b_mosel.jpg`). `check_streets.py seams`: Flächen ohne Gehweg 0,03 km mit
Stufe über 20 mm, größte 0,233 m bei (179,8 / 632,5).

## Nächste Schritte, in dieser Reihenfolge
1. Editor sauber schließen (darf nur, wer ihn schließen darf), fps 40 s messen, Unity-Tests laufen lassen.
2. R1-01 an `boden_bordstein` in 4K prüfen. 3. R1-06: Gras des Geländes mit scharfem Rand (Flächen statt
   Gewichte, oder die Gewichte schärfen), helle Flecken am Rasenrand klären. 4. R1-05. 5. R1-08 (Punkt 24).
6. R1-10 und Kerben am Fahrbahnrand. 7. Ufer: Stufen vor dem Schloss, Schräge am Rhein, Geländer. 8. Kleine Mängel.
