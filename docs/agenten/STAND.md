# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent A, Runde 5 (Bau bis `c45c3ea`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `c45c3ea`. Arbeits-App, Fotos `photos_k7c` (69), 4K `photos_k7c_4k`
  (`seilbahn_berg`, `seilbahn_tal_boden` und weitere), dazu `photos_k7a_4k` (Denkmal, Stütze, Talstation) und
  `photos_k7b_4k` (`gasse_fpv`, Läden, Schloss). Nichts steht nur im Container.
- **Logs `k7a` bis `k7c` (grep):** Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen
  (die 18 Treffer „Exception“ in `build_k7*.log` sind Dateinamen der Größenliste, gleiche Zahl wie in `build_k6c.log`).
  Import meldet weiter „Gebäudeprüfung: offen 1, Löcher 2, umgedrehte Flächen 8“ (nicht untersucht).
- **Tests:** 89 von 89 bei `2976734` (Prüfer Runde 4). Bei `c45c3ea` liefen nur die `SeilbahnTests`: **2 von 2**
  (`logs/test_r5a.xml`). Die ganze Suite bei `c45c3ea` steht aus (Prüfer).
- **fps:** Sauber (Editor zu) gilt weiter 112,8 / 67,7 bei `2976734`. Bei `c45c3ea` gemessen, **während der Editor des
  Nutzers mit rund 230 % CPU lief**: 1440×900 **62,8 / 41,5** (`logs/bench_k7c.txt`), 3840×2160 **49,8 / 36,0**
  (`logs/bench_k7c_4k.txt`, gerechnet 1852×1042 und hochskaliert). Beide Werte sind gestört (CPU-Hauptthread 13 ms statt
  rund 6 ms) und kein Vergleich mit dem Ziel 90 / 60. Die saubere Messung für `c45c3ea` fehlt; sie ist Sache des Abschlusses.
- **Neu in Runde 5 (Bau):**
  - `SeilbahnBuilder.cs`: Stationen mit tiefer Schale (hinten und seitlich heruntergezogen, über der Einfahrt nur ein Rand),
    zwei Betonpfeiler zwischen den Spuren, sechs Stahlsäulen, Sockel im Umriss des Dachs mit Geländer und Treppen, Kies liegt
    auf dem Gelände statt auf einer Platte. Stützenkopf als Fachwerk aus Rohr, Mast schlanker. Kabinen gerundet, schwarz
    und silber, Gehänge gebogen. Stahl und Schale aus dem Scan `Metal009` (neu, CC0, in `LIZENZ.txt`).
    `Covers()` + `CityImporter.BuildTrees`: keine Bäume in und an den Stationen.
  - `Denkmal.cs`: Block unter der Halle als Rechteck mit runden Ecken, Anzug, Gesims und Adler-Relief (`Loft()`);
    Pfeilerhalle mit schweren Pfeilern und hohem Gebälk, Endtürme höher. `StreetImporter.cs`: `denkmal_stufen` heller.
  - `GroundDetail.cs` + `streets.py` (`ground_hint.png` neu, Rot 30 / 50 = Kiesweg): heller Boden neben Kieswegen ist Erde
    statt Pflaster; harter Boden im Grünen ohne Straße und Haus wird Rasen (1188 Punkte).
  - `FacadeInput.hlsl`: Auslagen in gedeckten Warenfarben (`FacadeGoods`), Flaschen mit Hals.
  - `Benchmark.cs`, `Quality.cs`: Schalter `-benchmark4k`, Aufruf `./bench_work.sh <tag> 40 -benchmark4k`.
- **Mac:** `_host: mac`, am Netzteil. **Der Editor ist offen, auf Wunsch des Nutzers** (seit 11.12. 12:50 UTC, Prozess
  89112, Projekt `repo`). Nicht schließen: Der Nutzer sieht sich die Karte an. Läufe in `work` und `ci` gehen daneben.
  fps misst du mit offenem Editor und schreibst das dazu; die Schlussmessung macht der Abschluss. `repo` nicht vorziehen,
  solange der Editor offen ist (sonst importiert er neu). `work` und `ci` auf `c45c3ea`, `repo` auf `5668a3f`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 5:
  `tmp/r5a/vor.jpg` (vorher), `k7a_c1.jpg` (Talstation, Stütze, Denkmal in 4K-Ausschnitten), `k7b_c1.jpg` (Plateau, Laden),
  `k7c_c1.jpg` (beide Stationen), `k7c_1.jpg` (sechs kleine Ansichten gegen Rückschritte).
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese. Ein Lauf dauert rund 4 Minuten.
- **Pipeline im Container:** Rohdaten unter `scratchpad/geo`; `python3 tools/citypipeline/streets.py <geo> data/citydata`
  läuft einige Minuten und verschiebt dabei fünf Bäume um Zentimeter (danach `git checkout data/citydata/features.json`).
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (nach Bau Runde 5, Karten-Agent A; vom Prüfer noch nicht gesehen)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R1-02 | wichtig | Schrägböschung am Rhein, Stufen am Schloss, Geländer, Versprünge Moselseite; nicht angefasst |
| R1-03 | wichtig | Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes; nicht angefasst |
| R1-04 | wichtig | Gebaut: Block eckig mit Relief, Pfeilerhalle hoch und schwer, Treppen heller (`k7a_4k/denkmal_front`, `eck_spitze`, `tmp/r5a/k7a_c1.jpg`). Rest: Reiter aus einfachen Formen; Treppen im Schatten nur wenig heller als die Mauer |
| R1-05 | wichtig | Gebaut: helle Flächen mit Grasinseln an der Bergstation sind Rasen und Kiesweg (`k7c_4k/seilbahn_berg`). Rest: vier kleine graue Flecken bei den Bäumen im Vordergrund, Ursache nicht gefunden; Ufer Ehrenbreitstein offen |
| R1-07 | wichtig | Attika und Aufbauten fehlen; nicht angefasst |
| R1-08 | wichtig | Gebaut: Waren gedeckt statt bunt, Flaschen (`k7b_4k/gasse_fpv`, `tmp/r5a/k7b_c1.jpg`). Rest: Auslagen bleiben flache einfache Formen; Punkt 24 offen |
| R1-11 | wichtig | Tore dünne Rahmen in einer Farbe; Linien im Rasen nicht untersucht |
| R2-02 | wichtig | Gebaut: tiefe Schale aus Metall-Scan, Kabinen schwarz und silber, Kies auf dem Gelände (`k7c_4k/seilbahn_tal_boden`, `tmp/r5a/k7c_c1.jpg`). Rest gegen `seilbahn_04`: Sockel 1,1 m hoch mit Treppen (Test verlangt Kabinenboden 0,8 m über Grund), keine Plattenfugen und keine rote Linie in der Schale, Kies nur 6 m breit |
| R2-03 | wichtig | Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg; nicht angefasst |
| R4-01 | wichtig | Gebaut: keine Krone mehr im Dach der Talstation (`k7c_4k/seilbahn_tal_boden`); Prüfung offen |
| R4-02 | wichtig | Gebaut: Kopf als Rohr-Fachwerk, Mast schlanker (`k7a_4k/seilbahn_berg`, `tmp/r5a/k7a_c1.jpg`); Prüfung offen |
| R1-20 | klein | Schalter `-benchmark4k` da und gelaufen; sauberer Wert (Editor zu) fehlt für 1440×900 und 4K bei `c45c3ea` |
| R2-04 | klein | Gehweg-Flecken mit welligen Rändern |
| R2-05 | klein | 0,03 km Stufen über 20 mm, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`) |
| R1-18 | klein | Balduinbrücke einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

Behoben (Prüfer Runde 4): R3-01. Rückschritte nach Runde 5: in sechs kleinen Ansichten keine gesehen (`tmp/r5a/k7c_1.jpg`).

## Nächste Schritte
1. Prüfer: `k7c` neben die echten Fotos legen (Seilbahn, Denkmal, Plateau, Läden), ganze Test-Suite bei `c45c3ea`.
2. Bau: R1-02 (`quay.py`: Schräge am Rhein, Stufen am Schloss, Geländer; Punkt 26), R1-07 (Attika), R2-03, R1-03, R1-11.
3. Reste: Reiter (R1-04), graue Flecken am Plateau und Ufer Ehrenbreitstein (R1-05), Auslagen (R1-08, Punkt 24),
   Plattenfugen der Schale (R2-02), Punkt 27 (Testwiese), kleine Mängel.
4. Abschluss: Editor schließen (nur mit dem Nutzer), fps bei 1440×900 und mit `-benchmark4k` sauber messen.
