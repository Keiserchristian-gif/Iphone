# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Agent Spielplätze, 12.12.2026


## MAC-SPERRE (12.12.2026, Hauptagent; gilt für alle Agenten)
- Schwere Mac-Jobs (Unity-Batch, Build, Tests in Unity, Fototour, Benchmark, Render, große ffmpeg-Läufe) nur unter der Sperre:
  `zsh "/Volumes/Externe SSD/FPV-Sim/maclock.sh" take <name> 240` vorher, `... free <name>` nachher, bei langen Jobs `... beat <name>` alle 10 Minuten.
  Sperre pro Job halten, nicht beim Warten oder Sichten. Verwaist nach 150 Minuten ohne Lebenszeichen. `maclock.sh who` zeigt den Halter.
- Eigene Testversionen der App: Build/perf (Performance), Build/work (Drohnen), Build/spielplaetze (Spielplätze). Die Haupt-App Build/ baut nur der Hauptagent.
- Vor einem Job das Mac-Projekt `repo` per `git fetch` und `git merge --ff-only` auf den Branch-Stand ziehen (nicht vom Mac pushen).

## Spielplätze (Agent Spielplätze, 12.12.2026; Liste `docs/spielplaetze/LISTE.md`, Karte `docs/spielplaetze/karte.png`)
- 26 Plätze: P1, P2, P3, P5 bis P27 (P4 Forum ist innen, nicht gebaut), 115 Geräte (osm 25, luftbild 74, geschaetzt 16, foto 0).
  Daten `data/citydata/playgrounds.json` aus `tools/citypipeline/playgrounds.py` + `playgrounds_spec.json` (OSM-Stand 12.12.2026, DOP20 2025).
- Gerätetypen in `Runtime/Game/PlaygroundGeo.cs` (Registry `PlayItems.Types`) und `PlaygroundGeoKit.cs` (42 Typen); je Platz ein Mesh, LODGroup 400 m.
- Startpunkte „Spielplatz <Ort>“ aus `Runtime/Core/PlaygroundStarts.cs` (generiert), StartPoints DefaultsVersion 2 ergänzt alte Dateien.
- Fotoansichten `sp_<Id>_whoop` / `sp_<Id>_hoch` (PhotoTour), Hindernisse `tools/film/whoop_line/out/hindernisse_<Id>.json`.
- Testversion `Build/spielplaetze/FPV Sim Koblenz.app` (Stand a0a7885), Fotos `photos_sp3`; Unity-Tests 230/230 (`logs/test_sp3.xml`,
  mit `FPVSIM_CITYDATA=work/data/citydata`, sonst liest der Datentest die alte Kopie `FPV-Sim/data/citydata` nicht mehr, sondern ignoriert). Zyklus `tmp/sp/job_sp3.sh`.

## Karte im Menü (Agent Karte, 12.12.2026; Branch-Stand siehe PROTOKOLL.md, Abschnitt „Karte im Menü“)
- Menüseite **Karte** (oben in der Seitenleiste) und Taste **P** (Aktion `overview`, umbelegbar; M war schon Angle/Acro). Seite `Game/Menu/MenuMap.cs`, Modell
  `Core/MapModel.cs`, Tests `Tests/EditMode/KarteTests.cs`. Alles wird nur gezeichnet, solange die Seite offen ist; Bilder einmal geladen.
- Bilder und Daten: `Textures/Karte/Resources/karte_stil.png` (4096², stilisiert, Standard), `karte_luftbild.jpg` (abgedunkelt), `karte_daten.json`.
  Neu erzeugen: `tools/citypipeline/minimap.py` und `karte_data.py`; Einträge und Texte von Hand in `karte_eintraege.json`; Spielplätze kommen aus `playgrounds.json`.
- Rahmen: Ursprung EPSG:25832 (400880, 5580100), Karte x −1400..904, z −1404..900 (2304 m), Norden oben (+z). Editor-Import 4096 px: `Editor/KarteImport.cs`.
- „Dorthin starten“ geht über `StartPointManager.Resolve` und `QuadController.ResetTo` (kein neues System, der aktive Startpunkt bleibt).
- Fotoansichten `karte_*` und `karte_dort_<id>_fpv/_hoch` (PhotoTour); Mac-Zyklus `tmp/karte/job_*.sh`, Testversion `Build/karte` (Stand `e83364e`), Fotos `photos_karte_m3`, `_n3`, `_k3`, `_w3`, Startprüfung `photos_karte_d1`.
- Unity-Tests 247 von 247 (`logs/test_kc.xml`), Kern 176. fps vorher/nachher 127,2 / 128,2 (4 Läufe im Wechsel, Streuung der Läufe größer als der Unterschied). Mausrad, Ziehen, Taste P im laufenden Spiel nicht bedient.

## Reiterstandbild und Sockel, Runde 2 (Agent Denkmal, 11.12.2026; Details `docs/agenten/DENKMAL.md`, Fotos `docs/agenten/REFERENZ.md` dk_00 bis dk_22)
- Figur: Generator `Editor/DenkmalFigur*.cs` (Vorschau `tools/denkmalpreview`), zwei Detailstufen per LODGroup (Bronzegruppe 102 988 und 29 844 Dreiecke), raues Fell
  im Mantel, Schweifstränge, Gesichtsdetails; Sockel dunkel in rauen Quaderschichten, flaches Adlerrelief mit Schlangen, Schriftband, Wappenschilde.
  Steinteil 36 745 Dreiecke, Gesamt etwa 140 000 (Limit 150 000). Unity-Tests 139 von 139 grün (`logs/tests_dk7.xml`).
- Noch nicht 1 zu 1: Gesichter grob (Karikatur aus 3 m), Helmrand wirkt wie Hutkrempe, Mantel von hinten als zwei Lappen statt einer Wand,
  Reliefs erhaben statt eingetieft, keine Maske am Adlerrelief, Schrift nur als Blöcke.
- Ansichten `dk_front`, `dk_seite`, `dk_seite_links`, `dk_hinten`, `dk_kopf`, `dk_genius`, `dk_reiter_nah`, `dk_*_3m`, `dk_sockel`, `dk_halle`, `dk_treppe`, `dk_nacht`
  (`tmp/dk_run.sh <tag> <ansichten>`, `tmp/dk_photos.sh` nur Fotos, `-night`). Vergleichsseite `Vergleich_Denkmal.html` auf der SSD (nicht im Repo).
- Apps: neue Hauptapp; Vorversionen `Build/vorher/FPV Sim Koblenz (vor Denkmal).app` und `(vor Denkmal Runde 2).app`.

## Block 1 (Agent Block 1, 11.12.2026, Stand `f6e7655`; Details `docs/agenten/BLOCK1.md`)
- **Neu:** Spielplätze P1 (Wasserspielplatz, Luftbild-Lesart: Sand, Pflaster, Becken, Sandbeete, Holzkanten, Rutsche) und P2
  (OSM: Schaukel, Rutsche, Sandkasten, Federwippe, Fallschutzsand, OSM-Zaun), mit Collidern. Kastorbrunnen (Position OSM,
  Form Foto kastor_01). Daten `data/citydata/playgrounds.json`, Pipeline `tools/citypipeline/playgrounds.py` + `playgrounds_spec.json`,
  Unity `Editor/PlaygroundImporter.cs`, `Runtime/Game/PlaygroundGeo.cs`, Vorschau `tools/playpreview`. Jedes Teil hat `source`.
  Platz im Deutsche-Eck-Belag feinkörniger (`plaza`: Kachel 3,4 m, Normalmap 0,4).
- **Tests:** Unity **111 bestanden, 0 fehlgeschlagen, 1 übersprungen** (`logs/tests_b1b.xml`; übersprungen: `Data_EveryItemNamesItsSource`,
  weil `ci` keine `data/citydata` neben sich hat). Der Szenentest der Spielplätze lief und ist grün.
- **fps:** nicht sauber messbar: der Editor des Nutzers lief mit rund 200 % CPU. Unter dieser Last Vorher (App vor Block 1)
  43,9 / 28,9, Nachher 44,8 / 29,3 (`logs/bench_b1_vor.txt`, `bench_b1_nach.txt`, Hoch, 1440x900, 40 s). Gleichstand, aber
  weit unter den 117 / 68 früher. Neu messen, wenn der Editor ruht. 4K nicht gemessen.
- **App:** `Build/FPV Sim Koblenz.app` neu gebaut (Block 1); die vorige liegt als `Build/vorher/FPV Sim Koblenz (vor Block 1).app`.
  `repo` per `--ff-only` auf `f6e7655` gezogen.
- **Offen:** P1-Geräte nur Luftbild-Lesart; Wasserdüsen nicht erkennbar, nicht gebaut. Kunstwerke im Block (Le pouce, Venet) fehlen.

## Abschluss (fertig, 11.12. 16:00 MEZ; nichts davon wiederholen)
- **Tests:** Kern 71 von 71 (Container, `dotnet test`). Unity **89 von 89** in `ci` bei `44dc96e` (`logs/abs_test.xml`,
  Skript `tmp/abs_build.sh`; `ci` war schon gleich `work`, Wiese-Szene neu gebaut, Koblenz-Import von `r7b`).
- **App des Nutzers ersetzt:** `Build/FPV Sim Koblenz.app` = Stand `44dc96e`, aus `ci` gebaut („Build Finished, Result:
  Success“, `logs/abs_build.log`, 0 `error CS`). Vorher: `Build/vorher/FPV Sim Koblenz.app` (`3d1c2ff`), die noch
  ältere Kopie daneben als `FPV Sim Koblenz (aelter, 10.12.).app` (nicht gelöscht).
- **fps der fertigen App:** **117,1 / 67,7** (`logs/bench_abs.txt`, Hoch, 1440×900, 40 s, Netzteil). Der Editor des
  Nutzers war offen im Leerlauf, also nicht „Editor zu“. 4K-Wert nicht neu gemessen (Runde 7: 88,2 / 61,5).
- **Nicht getan:** Editor (89112) nicht geschlossen und nicht neu geöffnet: Er ist auf Wunsch des Nutzers offen und
  nicht von diesem Agenten gestartet. Deshalb `repo` nicht vorgezogen (steht auf `5668a3f`, der Editor zeigt Runde 4).
  Nachholen, sobald der Nutzer den Editor schließt: `git -C repo pull --ff-only`, dann öffnen wie `logs/editor_open4.log`.
- **Offen bleibt:** die Karte (neun wichtige Mängel, Tabelle unten) und Punkt 30 (Drohnen, nicht begonnen).

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `44dc96e`. Arbeits-App und Fotos `photos_k9c` (71), 4K `photos_k9c_4k`
  (`seilbahn_tal`, `seilbahn_tal_boden`, `seilbahn_berg`, `seilbahn_berg_platz`), `photos_k9b_4k` (`dach_flach`,
  `boden_oben`, `eck_spitze`, `seilbahn_berg_platz`). Nichts steht nur im Container. Tags `k7*`, `k8*` gab es schon,
  deshalb heißt diese Runde `k9a` bis `k9c`.
- **Tests:** **89 von 89 grün bei `44dc96e`** (`logs/test_r7b.xml`, Prüfer Runde 7; `ci` per `tmp/r7b_test.sh` aus
  `repo` + `work` abgeglichen und neu importiert, Import 0 `error CS`). **Nie `work/unity/FPVSim` mit `--delete` nach
  `ci` spiegeln.**
- **fps (R1-20):** bei `d193868` (Lauf `k9b`, mit Attiken und neuen Stationen) **116,1 / 66,5** (`logs/bench_k9b.txt`,
  1440×900, Hoch, 40 s, Netzteil). Es lief kein Spiel, Spotlight war fertig (höchste Last danach 12 % CPU); der Editor
  des Nutzers war offen, aber im Leerlauf (1 % CPU). Ziel 90 / 60 erfüllt. Bei 3840×2160: **88,2 / 61,5**
  (`logs/bench_k9b4k.txt`, gerechnet 1852×1042). `44dc96e` ändert nur die Stufung der Dachschuppen, nicht neu gemessen.
- **Runde 7 (Bau, kurz):** Seilbahn-Stationen neu (Schalendach, Lochblech, `SeilbahnBuilder.cs`), Attiken/Lüfter (`facade_detail.py`),
  Ansichten `seilbahn_berg_platz`, `dach_flach`; Scan `SheetMetal004` in `LIZENZ.txt`. Einzelheiten in `PROTOKOLL.md`.
- **Mac:** `_host: mac`, am Netzteil. **Der Editor ist offen, auf Wunsch des Nutzers** (Prozess 89112, Projekt `repo`);
  nicht schließen. Der Nutzer spielt zeitweise „TRYP FPV“ (dann keine fps-Messung). Nach einem Lauf indiziert Spotlight
  (`mds_stores`) ein, zwei Minuten lang: vor einer Messung mit `ps -axo pid,pcpu,comm | sort -k2 -nr | head` prüfen.
  `repo` wurde von Agent Block 1 per `--ff-only` auf `f6e7655` gezogen (Editor offen). `work` und `ci` auf `44dc96e` (Tests `abs`), `repo` auf `5668a3f`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder: `tmp/r7a/`, `tmp/r7b/`.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese.
- **Pipeline im Container:** Rohdaten unter `scratchpad/geo`; `streets.py <geo> data/citydata` läuft rund 4 Minuten
  (danach `git checkout data/citydata/features.json`). `scratchpad/r6/classify.py` rechnet den Boden ohne Unity nach.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (Stand nach Prüfung Runde 7, Karten-Agent B; Prüfbilder `tmp/r7b/`)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R2-02 | wichtig | Stirn gut (Oval, Rand, Lochblech, Wand ganz; `tmp/r7b/st4.jpg`, `crop4.jpg`). Abweichungen zu `seilbahn_04`, `_01`, `_07`: Paneele graubraun statt silbergrau; Schuppen wirken von oben wie ein glattes Rohr statt gewölbter Schalen (`photos_k9c_4k/seilbahn_tal`); Betondeck und Schienenrampe der Talstation fehlen; Untersicht ohne Stahltechnik, Laufwerk ein Kasten |
| R7-01 | wichtig | Bergstation, Untersicht des Dachs in 4K (`photos_k9c_4k/seilbahn_berg_platz` bei x 950–1250, y 1290; `tmp/r7b/d4.jpg` oben links): Naht als gepunktete dunkle Linie, senkrechte Stäbe enden frei unter der Decke, dunkler gebogener Streifen |
| R1-05 | wichtig | Bergstation sauber. Rest: helle Wegfläche mit welligem Rand rechts vom Kies; Ufer Ehrenbreitstein offen |
| R1-02 | wichtig | offen: Schrägböschung Rhein, Stufen Schloss, Geländer (Mosel), Moselseite; dunkler Fleck an der Kaimauer (`photos_k9b_4k/eck_spitze` nur verkleinert gesehen) |
| R1-03 | wichtig | offen: Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes |
| R1-04 | wichtig | offen: Reiter aus einfachen Formen; Treppen neben dem Block im Schatten zu dunkel; Quader glatt |
| R1-08 | wichtig | offen: Auslagen fast leer, Regale flache Farbklötze; Punkt 24 |
| R1-11 | wichtig | offen: Tore dünne Rahmen; Linien im Rasen nicht untersucht |
| R2-03 | wichtig | offen: Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg |
| R1-07 | klein | Attika, Blechabdeckung, Treppenkopf, Lüfter im 4K-Ausschnitt sauber (`tmp/r7b/d2.jpg`). Rest: Treppenkopf ohne Tür, Innenhöfe ohne Attika, Attika heller Stein statt Fassadenfarbe |
| R5-02 | klein | offen: Stützenkopf breiter und flacher als im Vorbild |
| R5-03 | klein | offen: Import „offen 1, Löcher 2, umgedrehte Flächen 8“ (Gebäude 1652) |
| R2-04 | klein | offen: Gehweg-Flecken mit welligen Rändern |
| R2-05 | klein | offen: Stufen über 20 mm auf 0,03 km, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | offen: Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`) |
| R1-18 | klein | offen: Balduinbrücke einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

Behoben in Runde 7: R1-20 (fps 116,1 / 66,5 bei `d193868`, 4K 88,2 / 61,5; vom Prüfer nicht nachgemessen, Meldung
lag vor). R6-01 geschlossen: Kiesrand in 4K glatt, gezackt ist der Baumschatten (`tmp/r7b/kies.jpg`).
Rückschritte: 16 kleine Ansichten `k9c` ohne Befund (`tmp/r7b/rueck.jpg`). Logs `k9c`: 0 `error CS`, keine Ausnahme.

## Nächste Schritte
1. Bau: R2-02-Rest und R7-01 (Paneelfarbe silbergrau, gewölbte Schalen, Untersicht sauber mit Technik, Deck und
   Rampe der Talstation), dann R1-02 (`quay.py`, Punkt 26: Böschung, Stufen, Geländer), R2-03, R1-03, R1-11, R1-05.
2. Reste: Reiter und Treppen (R1-04), Auslagen (R1-08, Punkt 24), Punkt 27 (Testwiese), Punkt 29, kleine Mängel.
