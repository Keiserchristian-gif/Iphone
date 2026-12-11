# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent A, Runde 6 (Prüfung von `326ed56`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `326ed56`. Arbeits-App und Fotos `photos_k8c` (70), 4K `photos_k8c_4k`
  (`seilbahn_tal_boden`, `seilbahn_tal`, `seilbahn_berg`); `photos_k8a_4k` hat zusätzlich `dach_schiefer`.
  Nichts steht nur im Container.
- **Logs `k8a` bis `k8c` (grep):** Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen.
  Die Meldungen des Imports stehen in `logs/imp_<tag>.log` (nicht `import_`). Import meldet weiter
  „Gebäudeprüfung: offen 1, Löcher 2, umgedrehte Flächen 8“ (R5-03, nicht untersucht).
- **Tests:** **89 von 89** bei `326ed56` (`logs/test_r6a.xml`, Prüfer Runde 6). Weg: `tmp/r6a_test.sh` gleicht `ci` erst
  mit `repo` ab (Packages, ProjectSettings, .meta), dann `Assets/FPVSim` aus `work` (wie `ci_work.sh`), Import mit
  `-cityData work/data/citydata` (`logs/imp_r6a.log`: „Koblenz importiert“, 0 `error CS`), dann Tests. **Nie `work/unity/FPVSim`
  mit `--delete` nach `ci` spiegeln:** `work` hat keine Packages und ProjectSettings, `ci` kompiliert dann nicht.
- **fps:** Sauber gilt weiter nur 112,8 / 67,7 bei `2976734`. Bei `326ed56` gemessen: **61,7 / 36,0**
  (`logs/bench_k8c.txt`, 1440×900, 40 s, Netzteil). **Gestört:** Währenddessen lief das Spiel des Nutzers „TRYP FPV“
  (Prozess 92169, 185 % CPU, GPU geteilt) und der Editor war offen (dort nur 1 % CPU); Auslagerung 7,8 von 9,2 GB.
  Kein Vergleich mit dem Ziel 90 / 60. Vor der nächsten Messung mit `ps -axo pid,pcpu,comm | sort -k2 -nr | head` prüfen,
  was läuft. Auch die Werte der Runde 5 (62,8 / 41,5) können so gestört gewesen sein.
- **Neu in Runde 6 (Bau):**
  - `GroundDetail.cs`: Ursache von R5-01 behoben. Kiesflächen (Hinweis Rot 30) zählen bei der Abstimmung unter Dächern
    wieder als das, was das Luftbild zeigt; „Erde neben Kies“ und „harter Boden im Grünen wird Rasen“ gelten nicht an
    Häusern. Haus = überdecktes Stück, das einen Gebäudegrundriss enthält (`Houses()`, Hinweis Blau 170 aus `streets.py`);
    freistehende Punkte der Kronenmaske (junge Bäume, Masten) sind kein Haus.
  - `streets.py`: `flatten_stations` (Gelände an beiden Stationen eben, Mulde unter dem Bahnsteig), `station_ground`
    (keine Straßenflächen auf dem Kies der Stationen; der Laden an der Bergstation, den es nur in OpenStreetMap gibt, ist
    kein Gebäude mehr), Blau 170 = Gebäudegrundriss. `ground_hint.png`, `streets.json`, `terrain_cut.bin`, Kacheln neu.
  - `SeilbahnBuilder.cs`: Stationen nach `seilbahn_04` und `_07` neu: ebenerdig ohne Sockel und Treppe; Dach als ein
    flaches Oval aus drei Schuppen, das an der Unterkante der Halle ansetzt (Öffnung 4,1 m); zur Strecke dünner Rand,
    dahinter eine Wand aus Paneelen mit Fugen bis zu einer dünnen Lippe; ebene Untersicht, zwischen den Spuren offen;
    ein Betonkern, schräge Stahlstreben, Stahlzäune mit Stäben, heller Kies in Ringen. Kabinen hängen kürzer.
    Neues Material `Seilbahn_Paneel` (Scan `Metal009`).
  - `PhotoTour.cs`: `seilbahn_tal_boden` steht jetzt baumfrei vor dem offenen Ende.
- **Mac:** `_host: mac`, am Netzteil. **Der Editor ist offen, auf Wunsch des Nutzers** (Prozess 89112, Projekt `repo`),
  außerdem spielt der Nutzer zeitweise „TRYP FPV“. Beides nicht schließen. Läufe in `work` und `ci` gehen daneben.
  `repo` nicht vorziehen, solange der Editor offen ist. `work` und `ci` auf `326ed56` (ci importiert r6a), `repo` auf `5668a3f`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 6 in
  `tmp/r6b/`: `k8c_1.jpg` (Talstation 4K und von oben), `k8c_berg.jpg` (Bergstation k7c gegen k8c, 4K),
  `k8b_1.jpg`, `rueck.jpg`; Prüfbilder des Prüfers in `tmp/r6a/` (`full.jpg`, `crop1.jpg`, `dach4k.jpg`, `rueck.jpg`).
- **Boden im Container nachrechnen (ohne Unity):** `scratchpad/r6/classify.py <citydata> <out.npz> fix` rechnet
  `GroundDetail.Classify` in numpy nach, `crop.py` und `project.py` zeichnen daraus Karte und Kamerasicht. Der Ordner
  kann nach einem Neustart fehlen.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese. Ein Lauf dauert rund 8 Minuten.
- **Pipeline im Container:** Rohdaten unter `scratchpad/geo`; `python3 tools/citypipeline/streets.py <geo> data/citydata`
  läuft rund 4 Minuten (danach `git checkout data/citydata/features.json`). Viele Kacheln ändern sich dabei nur in
  der Reihenfolge der Punkte (geprüft: gleiche Werte, höchstens 8 mm).
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (Stand nach Prüfung Runde 6, Karten-Agent A)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R2-02 | wichtig | Stationen ebenerdig, Zäune, Kies gut. Weicht weiter ab von `seilbahn_04`/`_07` (`tmp/r6a/crop1.jpg`, `full.jpg`): Dach ein hoher Halbzylinder aus drei Röhren statt flaches, breites Oval mit überstehender Lippe; Paneelwand glatt grau ohne Lochmuster; schwarze Balken und Schlitz in der Wand, Laufschienen ragen heraus; Betonkern kräftig |
| R1-05 | wichtig | Bergstation sauber (graue Flecken weg, Kiesrand glatt, `crop1.jpg` unten rechts). Rest: helle Wegfläche mit welligem Rand rechts vom Kies; Ufer Ehrenbreitstein offen |
| R1-02 | wichtig | offen: Schrägböschung Rhein, Stufen Schloss, Geländer, Moselseite; dunkler Fleck mit Versprung an der Kaimauer (`k7c_4k/eck_spitze`) |
| R1-03 | wichtig | offen: Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes |
| R1-04 | wichtig | offen: Reiter aus einfachen Formen; Treppen neben dem Block im Schatten zu dunkel; Quader glatt |
| R1-07 | wichtig | offen: Attika und Aufbauten fehlen |
| R1-08 | wichtig | offen: Auslagen fast leer, Regale flache Farbklötze; Punkt 24 |
| R1-11 | wichtig | offen: Tore dünne Rahmen; Linien im Rasen nicht untersucht |
| R2-03 | wichtig | offen: Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg |
| R1-20 | wichtig | offen: saubere fps-Messung fehlt (gestört 61,7 / 36,0 bei `326ed56`); während der Prüfung lief wieder TRYP FPV (338 % CPU) |
| R6-01 | klein | Talstation: Grenze Kies/Pflaster am Weg zum Ufer wellig-gezackt (`photos_k8c_4k/seilbahn_tal`, `crop1.jpg` unten links) |
| R5-02 | klein | offen: Stützenkopf breiter und flacher als im Vorbild |
| R5-03 | klein | offen: Import „offen 1, Löcher 2, umgedrehte Flächen 8“ |
| R2-04 | klein | offen: Gehweg-Flecken mit welligen Rändern |
| R2-05 | klein | offen: Stufen über 20 mm auf 0,03 km, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | offen: Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`) |
| R1-18 | klein | offen: Balduinbrücke einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

Behoben und geprüft: **R5-01** (Pflaster vor den Häusern und Weg zum Platz, 4K `photos_k8a_4k/dach_schiefer`,
`tmp/r6a/dach4k.jpg`; Bodencode seit `8e2d4a3` dort unverändert). Rückschritte: 16 kleine Ansichten k8c ohne Befund
(`tmp/r6a/rueck.jpg`).

## Nächste Schritte
1. Bau: R2-02 (Oval flach und breit mit Lippe, Lochmuster der Paneele, Wand ohne Balken und Schlitz), R1-02 (`quay.py`,
   Punkt 26), R1-07 (Attika), R2-03, R1-03, R1-11, Ufer Ehrenbreitstein und Wegfläche (R1-05).
2. Reste: Reiter und Treppen (R1-04), Auslagen (R1-08, Punkt 24), Punkt 27 (Testwiese), Punkt 29, kleine Mängel, R6-01.
3. Abschluss: fps bei 1440×900 und mit `-benchmark4k` messen, wenn weder das Spiel noch der Editor läuft (nur mit
   dem Nutzer). Liegt der saubere Wert unter 90 / 60, die Ursache seit `2976734` suchen.
