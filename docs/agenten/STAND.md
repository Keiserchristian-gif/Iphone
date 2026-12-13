# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Agent Fein, 13.12.2026


## MAC-SPERRE (12.12.2026, Hauptagent; gilt für alle Agenten)
- Schwere Mac-Jobs (Unity-Batch, Build, Tests in Unity, Fototour, Benchmark, Render, große ffmpeg-Läufe) nur unter der Sperre:
  `zsh "/Volumes/Externe SSD/FPV-Sim/maclock.sh" take <name> 240` vorher, `... free <name>` nachher, bei langen Jobs `... beat <name>` alle 10 Minuten.
  Sperre pro Job halten, nicht beim Warten oder Sichten. Verwaist nach 150 Minuten ohne Lebenszeichen. `maclock.sh who` zeigt den Halter.
- Eigene Testversionen der App: Build/perf (Performance), Build/work (Drohnen), Build/spielplaetze (Spielplätze), Build/fein (Feinschliff). Die Haupt-App Build/ baut nur der Hauptagent.
- Vor einem Job das Mac-Projekt `repo` per `git fetch` und `git merge --ff-only` auf den Branch-Stand ziehen (nicht vom Mac pushen).

## Feinschliff (Agent Fein, 13.12.2026; Arbeitskopie `fein`, Testversion `Build/fein`, Skripte `tmp/fein/job.sh <tag> build|test|bench2|photos`)
- **Ruckler:** `Osd.OnGUI` (3,7 kB/Frame) und `FlightController` (0,7 kB/Frame) allokieren weniger (Text nur bei Wertänderung, 10 Hz; Puffer wiederverwendet).
  Rest: Osd 2,6 kB je OnGUI-Aufruf (IMGUI-Textlayout intern), QuadController 0,6 kB. `Runtime/Game/ShaderWarmup.cs`: beim Kartenladen alle Materialvarianten
  (+ Nacht an/aus) mit Deckbild, `-noWarmup` schaltet ab. Benchmarkflags `-benchmarkGcProbe`, `-benchmarkToggleNight`. Messung Hoch, belastet (anderer Agent): `logs/fein_b0_*` vorher, `fein_n1_*` nachher.
- **Karte:** Legende und Listen umbrechen statt zu kürzen (`MenuMap.cs`); gedrehte Pfeile/Routen in Gruppen waren versetzt, `MapPage.RotAround` rechnet den Pivot um (GUIToScreenPoint, Menügröße).
- **Sand:** Textur Ground101 (ambientCG CC0, `LIZENZ.txt`), Farbe (0,84/0,80/0,74), Einfassung aus Holzbalken/Randsteinen (`PlayMesh.AddEdge`, `PlayRing` braucht `[Serializable]`),
  16 Sandflächen nach Luftbild nachgezeichnet (`tools/citypipeline/sandshape.py`; `playgrounds.py` mit `edge`/`rings` ungetestet, OSM-Rohdaten fehlen im Container).
- **Nacht:** Scheinwerferkegel je Auto (`Shaders/Scheinwerfer.shader`, ein `RenderMeshInstanced` in `Traffic.LateUpdate`, nur Nacht, `-dbgBeams 0` aus) und
  Europabrücke: 22 Brückenmasten `Kind.LampBridge` (`tools/citypipeline/bruecke_lampen.py`, nach `streets.py` ausführen; `-dbgBridge n` Helligkeit).
  Wichtig: Straßen und Brückendecks stehen NICHT im Tiefenbild; Licht rechnet Strahl gegen Fahrbahnebene, Tiefe nur als Verdeckung. Alte Laternenpfützen
  (Tiefe) wirken nur auf ebenem Gelände (Straße liegt 8 cm über Terrain), auf anderen Brücken nicht.
- Tests: Unity 251 von 253; 2 Fehler sind Air65 (`BlenderDroneTests`, nicht von Fein). Kern 177.
- Fotos auf der SSD: `photos_p0` (vorher), `photos_d5`, `photos_d10` (nacht_*), Karte `photos_d4`, `photos_m2` (Menügröße 0,6).

## Spielplätze (Agent Spielplätze, 12.12.2026; `docs/spielplaetze/LISTE.md`)
- 26 Plätze, 115 Geräte. Daten `data/citydata/playgrounds.json` aus `tools/citypipeline/playgrounds.py`; Typen `PlaygroundGeo.cs`/`PlaygroundGeoKit.cs`; Startpunkte `Core/PlaygroundStarts.cs`.
- Ansichten `sp_<Id>_whoop`/`_hoch`; Tests mit `FPVSIM_CITYDATA=<kopie>/data/citydata`.

## Karte im Menü (Agent Karte, 12.12.2026; Details PROTOKOLL.md)
- Seite **Karte**, Taste **P**; `Game/Menu/MenuMap.cs`, `Core/MapModel.cs`, Bilder `Textures/Karte/Resources`, Neuerzeugung `tools/citypipeline/minimap.py`, `karte_data.py`.
- „Dorthin starten“ über `StartPointManager.Resolve` und `QuadController.ResetTo`. Ansichten `karte_*`.

## Denkmal, Block 1, Abschluss (kurz; Details `DENKMAL.md`, `BLOCK1.md`, `PROTOKOLL.md`)
- Reiterstandbild ca. 140 000 Dreiecke, Gesichter/Mantel hinten noch grob. Block 1: Spielplätze P1/P2, Kastorbrunnen.
- Hauptapp `Build/` = Stand `44dc96e` (117/68 fps Hoch 1440x900, 4K 88/61); Editor des Nutzers offen lassen (Prozess 89112), dann fps „belastet“.
- Vor fps-Messung `ps -axo pid,pcpu,comm | sort -k2 -nr | head` (Spotlight). Nie `work/unity/FPVSim` mit `--delete` nach `ci` spiegeln.
- Pipeline `streets.py <geo> data/citydata` rund 4 Minuten (danach `git checkout data/citydata/features.json`), dann `bruecke_lampen.py`.
- Echte Fotos `docs/agenten/REFERENZ.md`. Reihenfolge (Nutzer): erst die Karte, dann die Drohnen.

## Offene Mängel (Auszug, volle Tabelle in PROTOKOLL.md)
- R2-02/R7-01 Seilbahn: Paneelfarbe, Schalenwölbung, Untersicht Bergstation, Talstation Deck/Rampe. R1-02 Kai (Böschung, Stufen, Geländer). R1-03 Kerbe Fahrbahnrand.
- R1-04 Reiter/Treppen, R1-08 Auslagen, R1-11 Tore, R2-03 Pflaster über Buckeln, R5-03 Importlöcher Gebäude 1652, R1-18 Balduinbrücke einfarbig.

## Nächste Schritte
1. Seilbahn-Reste, dann Kai (`quay.py`), R2-03, R1-03, R1-11. 2. Reiter, Auslagen, Testwiese, kleine Mängel.
3. Nacht: Laternenpfützen auf Brücken/Rampen auf Ebenenmodus umstellen; Wurzel prüfen, warum Straßen nicht im Tiefenbild stehen (betrifft alles mit SampleSceneDepth).
