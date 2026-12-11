# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent B, Runde 6 (Bau bis `326ed56`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `326ed56`. Arbeits-App und Fotos `photos_k8c` (70), 4K `photos_k8c_4k`
  (`seilbahn_tal_boden`, `seilbahn_tal`, `seilbahn_berg`); `photos_k8a_4k` hat zusätzlich `dach_schiefer`.
  Nichts steht nur im Container.
- **Logs `k8a` bis `k8c` (grep):** Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen.
  Die Meldungen des Imports stehen in `logs/imp_<tag>.log` (nicht `import_`). Import meldet weiter
  „Gebäudeprüfung: offen 1, Löcher 2, umgedrehte Flächen 8“ (R5-03, nicht untersucht).
- **Tests:** zuletzt **89 von 89** bei `c45c3ea`. **Seit Runde 6 nicht gelaufen.** Der Prüfer muss sie fahren, vor allem
  `SeilbahnTests` (Kabinenboden > Gelände + 0,8 m, Kabinen frei von der Station): Die Stationen sind neu gebaut,
  `CabinDrop` ist 5,0 statt 6,6 m, das Gelände unter dem Bahnsteig ist 0,6 m abgesenkt (damit der Test ohne Änderung hält).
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
  `repo` nicht vorziehen, solange der Editor offen ist. `work` auf `326ed56`, `ci` auf `c45c3ea`, `repo` auf `5668a3f`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 6 in
  `tmp/r6b/`: `k8c_1.jpg` (Talstation 4K und von oben), `k8c_berg.jpg` (Bergstation k7c gegen k8c, 4K),
  `k8b_1.jpg` (vier Ansichten klein, darin `dach_schiefer`), `rueck.jpg` (vier Ansichten k7c gegen k8b).
- **Boden im Container nachrechnen (ohne Unity):** `scratchpad/r6/classify.py <citydata> <out.npz> fix` rechnet
  `GroundDetail.Classify` in numpy nach, `crop.py` und `project.py` zeichnen daraus Karte und Kamerasicht. Der Ordner
  kann nach einem Neustart fehlen.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese. Ein Lauf dauert rund 8 Minuten.
- **Pipeline im Container:** Rohdaten unter `scratchpad/geo`; `python3 tools/citypipeline/streets.py <geo> data/citydata`
  läuft rund 4 Minuten (danach `git checkout data/citydata/features.json`). Viele Kacheln ändern sich dabei nur in
  der Reihenfolge der Punkte (geprüft: gleiche Werte, höchstens 8 mm).
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (Stand nach Bau Runde 6; noch nicht geprüft)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R5-01 | wichtig | **Behoben laut Bau:** Pflaster vor den Häusern und Weg zum Platz wieder da (`photos_k8b/small/dach_schiefer.jpg`, `tmp/r6b/k8b_1.jpg`); vier weitere Ansichten ohne Rückschritt (`rueck.jpg`) |
| R1-05 | wichtig | Bergstation **behoben laut Bau:** keine grauen Flecken im Rasen, Kiesrand glatt (`tmp/r6b/k8c_berg.jpg`). Rest: rechts neben dem Kies eine helle Wegfläche mit welligem Rand; Ufer Ehrenbreitstein offen |
| R2-02 | wichtig | **Weitgehend behoben laut Bau** gegen `seilbahn_04` (`tmp/r6b/k8c_1.jpg`): ebenerdig, dünner Rand, Paneelwand mit Fugen, Zäune, keine Schmutzstreifen. Rest: Oval höher als im Vorbild (rund 7 m auf 23 m Breite, echt flacher und unten eingezogen); in der Wand ein Schlitz für Seil und Gehänge, davor ragen Laufschienen heraus; Betonkern bleibt kräftig |
| R1-02 | wichtig | offen: Schrägböschung Rhein, Stufen Schloss, Geländer, Moselseite; dunkler Fleck mit Versprung an der Kaimauer (`k7c_4k/eck_spitze`) |
| R1-03 | wichtig | offen: Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes |
| R1-04 | wichtig | offen: Reiter aus einfachen Formen; Treppen neben dem Block im Schatten zu dunkel; Quader glatt |
| R1-07 | wichtig | offen: Attika und Aufbauten fehlen |
| R1-08 | wichtig | offen: Auslagen fast leer, Regale flache Farbklötze; Punkt 24 |
| R1-11 | wichtig | offen: Tore dünne Rahmen; Linien im Rasen nicht untersucht |
| R2-03 | wichtig | offen: Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg |
| R1-20 | wichtig | offen: saubere fps-Messung fehlt (gestört 61,7 / 36,0 bei `326ed56`, Spiel des Nutzers lief) |
| R5-02 | klein | offen: Stützenkopf breiter und flacher als im Vorbild |
| R5-03 | klein | offen: Import „offen 1, Löcher 2, umgedrehte Flächen 8“ |
| R2-04 | klein | offen: Gehweg-Flecken mit welligen Rändern |
| R2-05 | klein | offen: Stufen über 20 mm auf 0,03 km, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | offen: Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`) |
| R1-18 | klein | offen: Balduinbrücke einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

Neu gesehen (klein, noch ohne Nummer): An der Talstation ist die Grenze zwischen Kies und Pflaster am Weg zum Ufer
gezackt (`photos_k8c/small/seilbahn_tal.jpg`, unten Mitte).

## Nächste Schritte
1. Prüfer: Tests bei `326ed56` (vor allem `SeilbahnTests`), 4K-Vergleich der Stationen, Rückschritte am Boden in
   weiteren Ansichten (die Bodenregel ändert rund 24 000 von 4,2 Mio. Punkten).
2. Bau: R1-02 (`quay.py`: Schräge am Rhein, Stufen am Schloss, Geländer; Punkt 26), R1-07 (Attika), R2-03, R1-03, R1-11.
3. Reste: Reiter und Treppen (R1-04), Ufer Ehrenbreitstein (R1-05), Auslagen (R1-08, Punkt 24), Oval flacher und
   Schlitz der Station (R2-02), Punkt 27 (Testwiese), Punkt 29, kleine Mängel.
4. Abschluss: fps bei 1440×900 und mit `-benchmark4k` messen, wenn weder das Spiel noch der Editor läuft (nur mit
   dem Nutzer). Liegt der saubere Wert unter 90 / 60, die Ursache seit `2976734` suchen.
