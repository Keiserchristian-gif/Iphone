# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Agent tagzeit, 13.12.2026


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

## Seilbahn (Agent Seilbahn, 13.12.2026; Arbeitskopie `seilbahn`, `ci_seilbahn`, Testversion `Build/seilbahn`, Skripte `tmp/seilbahn/job.sh <tag> import test photos bench`)
- 3S-Bahn: Kabine + Gehänge + Laufwerk aus Blender (`tools/seilbahn/*.py`, Ausgabe `Art/Seilbahn/seilbahn_gondel.fbx` + `seilbahn_materialien.json`), 3 LOD (Kabine 54k/6,6k/0,7k, Laufwerk 20k/4,3k/0,8k),
  Glas mit Rahmen/Dichtungen, Schiebetür, Innenraum (13 Sitze, Handlauf, Lichtring), Nummern 1–18. Unity: `SeilbahnAssets.cs` (Import), `SeilbahnModel.cs` (Materialien, LODGroup, Kollider), Details `docs/seilbahn/SEILBAHN.md`.
- `SeilbahnBuilder.cs`: Tragseile als runde Röhren (12 Seiten), Zugseil mit Litzen-Normalmap, Kapselkollider 6 cm; Stützenköpfe nur innen getragen; Stationen mit Schienen, Pfosten innen (keine frei endenden), Umlenkscheibe.
- `Gondeln.cs`: 4,5 m/s, Station 0,7 m/s, Umlauf ~640 s (Abstand ~36 s), Pendeln + Wind, Laufwerk neigt mit dem Seil, Nachtlicht innen. `PhotoTour`: Ansichten `gondel_*`, `seilbahn_fpv_*`, `*_umlenkung`, `seilbahn_stuetze_kopf`.
- Vorher (v0, `3357d10`, belastet): Route Tag 85,4/1%-Low 45,3, Nacht 69,2/43,3; Orte 67,8/37,5, Nacht 67,3/38,9 (`logs/seil_v0_*`, Fotos `photos_sv0`). Tests 267/268 (1 Fehler Era5, Drohnen).
- OFFEN: Nachher-Lauf n1 (`tmp/seilbahn/after.sh v0 n1 …`, Log `tmp/seilbahn/job_n1.log`) lief noch nicht durch (Mac schlief ein): Kompilieren, Achsen des FBX, Tests, Fotos, fps ungeprüft.

## Grafik 2 (Agent grafik, 13.12.2026; Arbeitskopie `grafik`, `ci_grafik`, Testversion `Build/grafik/<tag>`, Skripte `tmp/grafik/job.sh <tag> wip test build photos bench`)
- **Noch NICHT im Hauptzweig:** Zweig `claude/grafik-wip` (bis `0be9650`), Details `docs/performance/GRAFIK2.md`. Laufzeitcode kompilierte auf dem Mac (6aaf1ea),
  Tests/Build/Fotos/Messung der Endfassung stehen aus (Mac schlief während Job v1 ein; `tmp/grafik/run_v1.sh` startet ihn neu).
- Inhalt: Profile Performance/Balanced/High/Ultra/Cinematic (gespeicherte Nummer bleibt), TAA ab Balanced mit Bewegungsanpassung, Menü „Kantenglättung“,
  anisotrope Filterung, LOD-Überblendung, 12 lokale Reflexionssonden, Tageslicht/Farbe/Linsenschmutz/Luftperspektive, `Look.SetSun` für den Tageszyklus.
- `-dbgGrafik 0` = Bild wie vorher, `-lk<Name> <Wert>` stimmt den Look ohne Neubau. Basis v0 (High, leicht belastet): Route 110/77, Orte Nacht 90/56 fps (Mittel/1%-Low).

## Drohnen neutral (Agent drohnen, 13.12.2026; Arbeitskopie `drohnen`, Testversion `Build/drohnen`, `tmp/drohnen/job.sh <tag> test build photos bench`)
- Keine Produktnamen mehr im Spiel und auf den Modellen; Zuordnung neu -> Vorbild nur in `docs/drohnen/NAMEN.md`. ids/Dateien bleiben, alte Teilenamen in Setups werden beim Laden umbenannt.
- Freestyle 5" Neon (`era5meps`): NC-STL entfernt, eigene Kufe/Lager/Antennenhalter/Käfig, Arme, 3K-Köper, Top-Platte, steife Antennen; LOD0 248k (vorher 413k).
  Whoop 65 (`air65ii`): neutrale Akku-/Platinen-/Motoraufdrucke, schlankere Kanzel, kleinerer Objektivrand, kräftigere Ringe.
- Offen: Unity-Tests, App-Build, Spielfotos Koblenz/Nacht/FPV/Schaden und Nachher-Benchmark (Job `n1`, wartete auf die Sperre, Mac schlief ein).

## Häuser (Agent haeuser, 13.12.2026; Arbeitskopie `haeuser`, `ci_haeuser`, Testversion `Build/haeuser/neu`, Skripte `tmp/haeuser/job.sh <tag> import test photos photosohne bench`)
- **Fassadendetails als Geometrie** (`Editor/FacadeDetailImport.cs`, `Runtime/Game/FacadeDetail.cs`): Import sucht die Wände der Kachelmeshes (uv in Metern) und setzt Teile genau
  auf die gemalten Öffnungen (`FacadeGen.Layout`): Fenstergewände mit Laibung, Bänke (Stein/Blech), Verdachungen mit Schlussstein, offene Läden, Blumenkästen,
  Türgewände (Barock: Rundbogen 24 Segmente), Stufe, Hausnummer, Klingel, Schaufensterrahmen mit Markise, Basaltsockel, Gurtgesims, Stockwerksbänder, Eckquader;
  auf Dächern Dachfenster, Antennen, Sat-Schüsseln, Klima-/Lüftungsgeräte (frei von Gauben/Schornsteinen). Daten `Generated/City/Fassadendetails.bytes` (281 000 Einträge, 9,9 MB).
- Gebaut wird nur in Zellen um die Kamera (32 m/64 m, Radius 42/80 m x LOD-Bias, 1,2 ms Budget je Frame, Sprung > 60 m baut sofort). `-noFacadeDetail` schaltet alles ab (A/B, auch Ablaufspuren).
- Shader `FacadeInput.hlsl`: in Geometrienähe hebt die Parallaxe das gemalte Relief nicht mehr an (`_FPVFacadeDetailMpp`); Ablaufspuren unter jeder Fensterbank. Material Concrete012 (ambientCG CC0).
- Ansichten `hs_*` (Nahansichten), `hz_*` (Görres-, Jesuiten-, Zentralplatz, Löhrstraße aus 0,3/1/5/20 m). Tests `FacadeDetailTests` (5).
- **Offen:** Fotos und A/B-Messung h1 liefen, als der Mac einschlief (`tmp/haeuser/job_h1.log`, danach `bench.sh h1`, Vergleichsseite `Vergleich_Haeuser.html`).
  Kein Überblenden beim Einblenden der Zellen (Pop-in bei 84 m auf Hoch), Kino „rohbau“ färbt die Details nicht um, Straßenschilder und Fachwerk fehlen.

## Deutsches Eck (Agent eck, 13.12.2026; Arbeitskopie `eck`, `ci_eck`, Testversion `Build/eck/<tag>`, Skripte `tmp/eck/job.sh <tag> wip import test build photos bench`)
- **Noch NICHT im Hauptzweig:** Zweig `claude/eck-wip` (bis `5f2d74f`), Details `docs/agenten/ECK.md`. Kompiliert nur gegen Unity-Referenz-DLLs im Container geprüft,
  Import/Tests/Build/Fotos/Messung auf dem Mac stehen aus (Mac schlief ein vor Lauf n1). Vorher-Stand: App `Build/eck/vorher`, Fotos `photos_eck_vorher`.
- Inhalt: Kaimauer der Landspitze nach DOP/DGM (`tools/eck/eck_geometrie.py` → `data/citydata/eck.json`), Abdeckplatten mit Fugen, Pfosten + Geländer, Leitern, Algenband,
  untere Kais Rhein/Mosel mit Treppen, Rondelle, Vorplatz, 16 Länderfahnen + Bundesfahne (`EckAnlage.cs`, wehend `Fahnenwind.cs`), Inschriften als Normalmap (`Inschrift.cs`), Tests `EckTests.cs`.

## Spielplätze (Agent Spielplätze, 12.12.2026; `docs/spielplaetze/LISTE.md`)
- 26 Plätze, 115 Geräte. Daten `data/citydata/playgrounds.json` aus `tools/citypipeline/playgrounds.py`; Typen `PlaygroundGeo.cs`/`PlaygroundGeoKit.cs`; Startpunkte `Core/PlaygroundStarts.cs`. Ansichten `sp_<Id>_whoop`/`_hoch`; Tests mit `FPVSIM_CITYDATA=<kopie>/data/citydata`.

## Karte im Menü (Agent Karte, 12.12.2026; Details PROTOKOLL.md)
- Seite **Karte**, Taste **P**; `Game/Menu/MenuMap.cs`, `Core/MapModel.cs`, Bilder `Textures/Karte/Resources`, Neuerzeugung `tools/citypipeline/minimap.py`, `karte_data.py`. „Dorthin starten“ über `StartPointManager.Resolve` und `QuadController.ResetTo`. Ansichten `karte_*`.

## Denkmal, Block 1, Abschluss (kurz; Details `DENKMAL.md`, `BLOCK1.md`, `PROTOKOLL.md`)
- Reiterstandbild ca. 140 000 Dreiecke, Gesichter/Mantel hinten noch grob. Block 1: Spielplätze P1/P2, Kastorbrunnen. Hauptapp `Build/` = Stand `44dc96e` (117/68 fps Hoch 1440x900, 4K 88/61); Editor des Nutzers offen lassen (Prozess 89112), dann fps „belastet“.
- Vor fps-Messung `ps -axo pid,pcpu,comm | sort -k2 -nr | head` (Spotlight). Nie `work/unity/FPVSim` mit `--delete` nach `ci` spiegeln.
- Pipeline `streets.py <geo> data/citydata` rund 4 Minuten (danach `git checkout data/citydata/features.json`), dann `bruecke_lampen.py`.
- Echte Fotos `docs/agenten/REFERENZ.md`. Reihenfolge (Nutzer): erst die Karte, dann die Drohnen.

## Tageszeit, Wetter, Umgebungsklang (Agent tagzeit, 13.12.2026; nur Container, Details `docs/agenten/TAGZEIT.md`)
- Kern (getestet, Kern 242 Tests): `Core/Sonnenstand.cs` (NOAA/Meeus, MEZ/MESZ, gegen ephem), `Tageszeit.cs` (9 Phasen, `LichtWerte`), `Wetter.cs` (8 Zustände, Übergänge, Nässe/Pfützen mit Gedächtnis), `Klang.cs` + `KlangDaten.cs` (Mischregeln, Orte).
- Unity, nur per Roslyn geprüft (0 Fehler), **nicht in Unity gelaufen**: `TageszeitSteuerung.cs` (aus; Menü „Tageszeit“; ruft `Look.SetSun` per Reflexion), `Umgebung.cs` (3D-Quellen, Hallzonen, Regler „Umgebung“), `Resources/Umgebung` (63 .ogg, 7,7 MB, `tools/umgebungsklang/synth.py`).
- Mac-Lauf: Kompilieren, `Tests/EditMode` (TagzeitTests laufen auch in `unity/CoreTests`), Menü „Tageszeit“ einschalten, Klang abhören (Lautstärken, Hall, Zonen sind geschätzt). Aus: `-noAmbient`.

## Offene Mängel (Auszug, volle Tabelle in PROTOKOLL.md)
- R2-02/R7-01 Seilbahn: Paneelfarbe, Schalenwölbung, Untersicht Bergstation, Talstation Deck/Rampe (frei endende Pfosten ersetzt, ungeprüft). R1-02 Kai (Böschung, Stufen, Geländer). R1-03 Kerbe Fahrbahnrand. R1-04 Reiter/Treppen, R1-08 Auslagen, R1-11 Tore, R2-03 Pflaster über Buckeln, R5-03 Importlöcher Gebäude 1652, R1-18 Balduinbrücke einfarbig.

## Nächste Schritte
1. Seilbahn-Reste, dann Kai (`quay.py`), R2-03, R1-03, R1-11. 2. Reiter, Auslagen, Testwiese, kleine Mängel.
3. Nacht: Laternenpfützen auf Brücken/Rampen auf Ebenenmodus umstellen; Wurzel prüfen, warum Straßen nicht im Tiefenbild stehen (betrifft alles mit SampleSceneDepth).
