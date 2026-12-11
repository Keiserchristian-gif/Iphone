# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Agent Block 1, 11.12.2026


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
- **4K-Bilder der Karte:** `photos_abs_4k/` (68 Ansichten, 3840×2160, mit der fertigen App), Wiese
  `photos_abs_wiese/4k/` (4). Logs ohne Ausnahme. Selbst nur als Übersicht gesehen (`tmp/abs/sheet1.jpg`, 16 Ansichten klein).
- **`Vergleich_Boden.html`** neu: `photos_fin` gegen `photos_k9c`, Klick öffnet 4K; 92 Bildpfade geprüft
  (`tmp/abs/make_page.py`, `tmp/abs/paths.txt`). Drohnen: nur der Hinweis „nicht begonnen“.
- **Nicht getan:** Editor (89112) nicht geschlossen und nicht neu geöffnet: Er ist auf Wunsch des Nutzers offen und
  nicht von diesem Agenten gestartet. Deshalb `repo` nicht vorgezogen (steht auf `5668a3f`, der Editor zeigt Runde 4).
  Nachholen, sobald der Nutzer den Editor schließt: `git -C repo pull --ff-only`, dann öffnen wie `logs/editor_open4.log`.
- **Offen bleibt:** die Karte (neun wichtige Mängel, Tabelle unten) und Punkt 30 (Drohnen, nicht begonnen).

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `44dc96e`. Arbeits-App und Fotos `photos_k9c` (71), 4K `photos_k9c_4k`
  (`seilbahn_tal`, `seilbahn_tal_boden`, `seilbahn_berg`, `seilbahn_berg_platz`), `photos_k9b_4k` (`dach_flach`,
  `boden_oben`, `eck_spitze`, `seilbahn_berg_platz`). Nichts steht nur im Container. Tags `k7*`, `k8*` gab es schon,
  deshalb heißt diese Runde `k9a` bis `k9c`.
- **Logs `k9a` bis `k9c` (grep):** Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen.
  Ein Lauf dauert jetzt rund 2 Minuten. Import meldet weiter „offen 1, Löcher 2, umgedrehte Flächen 8“ (R5-03:
  Gebäude 1652 bei x −742, z −1285, am Südwestrand).
- **Tests:** **89 von 89 grün bei `44dc96e`** (`logs/test_r7b.xml`, Prüfer Runde 7; `ci` per `tmp/r7b_test.sh` aus
  `repo` + `work` abgeglichen und neu importiert, Import 0 `error CS`). **Nie `work/unity/FPVSim` mit `--delete` nach
  `ci` spiegeln.**
- **fps (R1-20):** bei `d193868` (Lauf `k9b`, mit Attiken und neuen Stationen) **116,1 / 66,5** (`logs/bench_k9b.txt`,
  1440×900, Hoch, 40 s, Netzteil). Es lief kein Spiel, Spotlight war fertig (höchste Last danach 12 % CPU); der Editor
  des Nutzers war offen, aber im Leerlauf (1 % CPU). Ziel 90 / 60 erfüllt. Bei 3840×2160: **88,2 / 61,5**
  (`logs/bench_k9b4k.txt`, gerechnet 1852×1042). `44dc96e` ändert nur die Stufung der Dachschuppen, nicht neu gemessen.
- **Neu in Runde 7 (Bau):**
  - `SeilbahnBuilder.cs`, Stationen neu (R2-02): Das Dach ist ein geschlossener Körper **über** den Seilen (Untersicht
    Seil + 0,75 m, eben). Stirn = breites, flaches Oval (20,6 × 7,2 m) mit Rand ringsum, runden unteren Ecken, oben
    vorgeneigt; darin die ganze Wand aus neun Lochblech-Paneelen, ohne Schlitz und ohne Balken. Drei Schuppen, jede
    14 % niedriger und 10 % schmaler als die davor, mit freier Kante. Zwei schlanke Betonpfeiler, Schienen enden mit dem
    Dach, Seilscheibe in der Untersicht. **Talstation: Stirn zur Strecke. Bergstation: Stirn zum Plateau** (`faceLine`),
    das runde Ende zur Strecke. Grund: `seilbahn_04` zeigt die Bergstation von der Plateauseite (Hochfläche, Hügel am
    Horizont, keine Schienenrampe), `seilbahn_07` ihr rundes Ende zur Strecke, `seilbahn_01` die Talstation.
  - Neues Material: Scan `SheetMetal004` (ambientCG, CC0, Löcher) gemischt mit `Metal009`, in `LIZENZ.txt`.
  - `facade_detail.py` (R1-07): Flachdächer ab 12 m² bekommen eine **Attika** (0,3 bis 0,5 m, Blechabdeckung) an jeder
    Kante ohne Nachbardach und ohne aufgehende Wand; Nachkriegsbauten ab 60 m² ein bis zwei Lüftergehäuse, ab 120 m²
    einen Treppenkopf. Gebäude neu exportiert: Details 428 070 → 481 530 Dreiecke, Kacheln 638 545 Dreiecke.
    Befehl: `python3 tools/citypipeline/export_unity.py <geo> data/citydata --only buildings` (1,5 min), danach
    `git checkout data/citydata/features.json`.
  - `PhotoTour.cs`: neue Ansichten `seilbahn_berg_platz` (wie `seilbahn_04`) und `dach_flach`. Bei Ansichten über Grund
    (`agl`) ist auch die Höhe des Blickziels über Grund gemeint.
- **Mac:** `_host: mac`, am Netzteil. **Der Editor ist offen, auf Wunsch des Nutzers** (Prozess 89112, Projekt `repo`);
  nicht schließen. Der Nutzer spielt zeitweise „TRYP FPV“ (dann keine fps-Messung). Nach einem Lauf indiziert Spotlight
  (`mds_stores`) ein, zwei Minuten lang: vor einer Messung mit `ps -axo pid,pcpu,comm | sort -k2 -nr | head` prüfen.
  `repo` nicht vorziehen, solange der Editor offen ist. `work` und `ci` auf `44dc96e` (Tests `abs`), `repo` auf `5668a3f`.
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
