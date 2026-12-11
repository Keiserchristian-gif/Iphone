# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent A, Runde 7 (Bau, `5a79f47` bis `44dc96e`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `44dc96e`. Arbeits-App und Fotos `photos_k9c` (71), 4K `photos_k9c_4k`
  (`seilbahn_tal`, `seilbahn_tal_boden`, `seilbahn_berg`, `seilbahn_berg_platz`), `photos_k9b_4k` (`dach_flach`,
  `boden_oben`, `eck_spitze`, `seilbahn_berg_platz`). Nichts steht nur im Container. Tags `k7*`, `k8*` gab es schon,
  deshalb heißt diese Runde `k9a` bis `k9c`.
- **Logs `k9a` bis `k9c` (grep):** Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen.
  Ein Lauf dauert jetzt rund 2 Minuten. Import meldet weiter „offen 1, Löcher 2, umgedrehte Flächen 8“ (R5-03:
  Gebäude 1652 bei x −742, z −1285, am Südwestrand).
- **Tests:** zuletzt 89 von 89 bei `326ed56` (`logs/test_r6a.xml`). **Seit Runde 7 nicht gefahren** (Sache des Prüfers);
  `SeilbahnTests` sind betroffen (Stationen neu), gerechnet halten sie: Gehänge und Laufwerk bleiben unter der Untersicht
  (Seil + 0,75 m, Laufwerk bis + 0,53 m). Weg: `tmp/r6a_test.sh` (erst `ci` mit `repo` abgleichen, dann `Assets/FPVSim`
  aus `work`). **Nie `work/unity/FPVSim` mit `--delete` nach `ci` spiegeln.**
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
  `repo` nicht vorziehen, solange der Editor offen ist. `work` auf `44dc96e`, `ci` auf `326ed56`, `repo` auf `5668a3f`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 7 in
  `tmp/r7a/`: `k9c_1.jpg` (Stationen, vier 4K-Ansichten), `k9a_1.jpg` (Lochblech und Rand im 4K-Ausschnitt),
  `k9b_1.jpg` (Bergstation vom Plateau, Flachdach mit Attika in 4K), `rueck.jpg` (neun kleine Ansichten), `ufer.jpg`.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese.
- **Pipeline im Container:** Rohdaten unter `scratchpad/geo`; `streets.py <geo> data/citydata` läuft rund 4 Minuten
  (danach `git checkout data/citydata/features.json`). `scratchpad/r6/classify.py` rechnet den Boden ohne Unity nach.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (Stand nach Bau Runde 7, Karten-Agent A; noch nicht geprüft)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R2-02 | wichtig | **gebaut, Prüfung offen** (`tmp/r7a/k9c_1.jpg`, `k9a_1.jpg`): flaches Oval mit Rand, Lochblech, Wand ganz, Schuppen gestuft, Pfeiler schlank, keine Schienen vor dem Dach. Bekannte Abweichungen: Laufwerk der Kabinen ein Kasten; die Talstation hat in echt (`seilbahn_01`) ein Betondeck auf Pfeilern und eine Schienenrampe zur Strecke; Untersicht ohne Technik |
| R1-07 | wichtig | **gebaut, Prüfung offen** (`tmp/r7a/k9b_1.jpg`, 4K `photos_k9b_4k/dach_flach`): Attika mit Blech, Treppenkopf, Lüfter. Rest: Innenhöfe ohne Attika, Attika in hellem Stein statt in Fassadenfarbe |
| R1-20 | wichtig | **gemessen:** 116,1 / 66,5 bei `d193868`, 4K 88,2 / 61,5 (Editor offen im Leerlauf, kein Spiel). Prüfer: bestätigen |
| R1-05 | wichtig | Bergstation sauber. Rest: helle Wegfläche mit welligem Rand rechts vom Kies; Ufer Ehrenbreitstein offen |
| R1-02 | wichtig | offen: Schrägböschung Rhein, Stufen Schloss, Geländer (Mosel), Moselseite; dunkler Fleck mit Versprung an der Kaimauer (`k7c_4k/eck_spitze`; neu `photos_k9b_4k/eck_spitze`, nicht angesehen). Kaimauern selbst sauber (`tmp/r7a/ufer.jpg`) |
| R1-03 | wichtig | offen: Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes |
| R1-04 | wichtig | offen: Reiter aus einfachen Formen; Treppen neben dem Block im Schatten zu dunkel; Quader glatt |
| R1-08 | wichtig | offen: Auslagen fast leer, Regale flache Farbklötze; Punkt 24 |
| R1-11 | wichtig | offen: Tore dünne Rahmen; Linien im Rasen nicht untersucht |
| R2-03 | wichtig | offen: Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg |
| R6-01 | klein | von mir nicht bestätigt: in `photos_k9c_4k/seilbahn_tal` (`k9c_1.jpg` oben links) ist der Kiesrand eine glatte Kurve, gezackt ist der Schatten der Baumkrone darauf. Prüfer: entscheiden |
| R5-02 | klein | offen: Stützenkopf breiter und flacher als im Vorbild |
| R5-03 | klein | offen: Import „offen 1, Löcher 2, umgedrehte Flächen 8“ (Gebäude 1652) |
| R2-04 | klein | offen: Gehweg-Flecken mit welligen Rändern |
| R2-05 | klein | offen: Stufen über 20 mm auf 0,03 km, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | offen: Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`) |
| R1-18 | klein | offen: Balduinbrücke einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

Rückschritte: neun kleine Ansichten `k9b` ohne Befund (`tmp/r7a/rueck.jpg`: Altstadt, Dächer, Löhrstraße, Eck, Stütze).

## Nächste Schritte
1. Prüfer (Karten-Agent B): Unity-Tests bei `44dc96e`; R2-02, R1-07, R1-20, R6-01 am 4K-Bild neben `seilbahn_04`,
   `_01`, `_07` prüfen; `photos_k9b_4k/eck_spitze` ansehen.
2. Bau: R1-02 (`quay.py`, Punkt 26: Schrägböschung am Rhein, Stufen vor dem Schloss, Geländer an der Mosel als neue
   Unterfläche in `streets.py` bei `emit_aprons`), R2-03, R1-03, R1-11, Ufer Ehrenbreitstein und Wegfläche (R1-05).
3. Reste: Reiter und Treppen (R1-04), Auslagen (R1-08, Punkt 24), Punkt 27 (Testwiese), Punkt 29, kleine Mängel.
