# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent B, Runde 5 (Prüfung von `c45c3ea`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `c45c3ea`. Arbeits-App, Fotos `photos_k7c` (69), 4K `photos_k7c_4k`
  (`seilbahn_berg`, `seilbahn_tal_boden` und weitere), dazu `photos_k7a_4k` (Denkmal, Stütze, Talstation) und
  `photos_k7b_4k` (`gasse_fpv`, Läden, Schloss). Nichts steht nur im Container.
- **Logs `k7a` bis `k7c` (grep):** Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen
  (die 18 Treffer „Exception“ in `build_k7*.log` sind Dateinamen der Größenliste, gleiche Zahl wie in `build_k6c.log`).
  Import meldet weiter „Gebäudeprüfung: offen 1, Löcher 2, umgedrehte Flächen 8“ (nicht untersucht).
- **Tests:** **89 von 89** bei `c45c3ea` (Prüfer Runde 5, `logs/test_r5b.xml`; direkt in `ci` mit Import k7c, ohne
  Abgleich mit `repo`, Editor blieb offen).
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

## Mängel (Prüfer Runde 5, Karten-Agent B; Bilder `tmp/r5b/c4k_1.jpg`, `c4k_2.jpg`, `rueck.jpg`, `vgl.jpg`)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R1-02 | wichtig | Schrägböschung Rhein, Stufen Schloss, Geländer, Moselseite; dazu dunkler Fleck mit Versprung an der Kaimauer vorn links (`k7c_4k/eck_spitze`) |
| R1-03 | wichtig | Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes; nicht angefasst |
| R1-04 | wichtig | Block und Halle gut. Rest gegen `deutsches_eck_04`: Reiter aus einfachen Formen; Treppen neben dem Block im Schatten so dunkel wie die Mauer; Quader glatt statt grob (`k7c_4k/denkmal_front`) |
| R1-05 | wichtig | Bergstation: vier graue Flecken im Rasen und ausgefranste Kiesränder deutlich im 4K-Bild (`k7c_4k/seilbahn_berg`); Ufer Ehrenbreitstein offen |
| R1-07 | wichtig | Attika und Aufbauten fehlen |
| R1-08 | wichtig | Waren gedeckt, aber Auslage = wenige helle Kästen und Flaschen auf leerem braunem Boden; Regale flache Farbklötze (`k7b_4k/gasse_fpv`, `k7c_4k/laden_nah`); Punkt 24 |
| R1-11 | wichtig | Tore dünne Rahmen in einer Farbe; Linien im Rasen nicht untersucht |
| R2-02 | wichtig | Gegen `seilbahn_04`: Sockel 1,1 m mit Treppe statt ebenerdig; dicker Betonpfeiler in der Mitte statt schlanker Stützen; Schale wulstig geschlossen statt dünnem Rand mit heller gemusterter Unterseite; dunkle Schmutzstreifen auf den Stufen; Kabinen kantiger; keine Stahlzäune (`k7c_4k/seilbahn_tal_boden`) |
| R2-03 | wichtig | Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg |
| R5-01 | wichtig | Neu (Rückschritt aus `GroundDetail`): Pflaster vor den Häusern neben der Kapelle ist Rasen, Rasen stößt an die Hauswand, Weg zum Platz fehlt (`k6c` gegen `k7c` `dach_schiefer`, `tmp/r5b/vgl.jpg`) |
| R1-20 | wichtig | Saubere fps-Messung bei `c45c3ea` fehlt (gestört 62,8 / 41,5); Ziel 3 damit nicht belegt |
| R5-02 | klein | Stützenkopf als breiter Kastenträger, breiter und flacher als im Vorbild (`seilbahn_05`, `k7c_4k/seilbahn_berg`) |
| R5-03 | klein | Import: „offen 1, Löcher 2, umgedrehte Flächen 8“ (z. B. Gebäude 1652); im Bild nicht gesehen |
| R2-04 | klein | Gehweg-Flecken mit welligen Rändern |
| R2-05 | klein | 0,03 km Stufen über 20 mm, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`) |
| R1-18 | klein | Balduinbrücke einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

Behoben (Prüfer Runde 5): R4-01 (keine Krone im Dach), R4-02 (Rohr-Fachwerk). Rückschritte: 16 kleine Ansichten
(`tmp/r5b/rueck.jpg`), außer R5-01 keine. Urteile unverändert (24, 26 bis 29 ausbaufähig).

## Nächste Schritte
1. Bau: R5-01 zurücknehmen (Rasen nur, wo kein Haus angrenzt), R1-05 Flecken, R2-02 Sockel und Pfeiler.
2. Bau: R1-02 (`quay.py`: Schräge am Rhein, Stufen am Schloss, Geländer; Punkt 26), R1-07 (Attika), R2-03, R1-03, R1-11.
3. Reste: Reiter (R1-04), graue Flecken am Plateau und Ufer Ehrenbreitstein (R1-05), Auslagen (R1-08, Punkt 24),
   Plattenfugen der Schale (R2-02), Punkt 27 (Testwiese), kleine Mängel.
4. Abschluss: Editor schließen (nur mit dem Nutzer), fps bei 1440×900 und mit `-benchmark4k` sauber messen.
