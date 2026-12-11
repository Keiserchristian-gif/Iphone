# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent A, Runde 4 (Prüfung von `2976734`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `2976734`. Arbeits-App, Fotos `photos_k6c` (69), 4K `photos_k6c_4k` (8 Ansichten),
  Testwiese `photos_k6c_wiese`. Bodenänderung auch in `photos_k6b_4k` (`parkplatz_ufer`, `seilbahn_berg`). Nichts steht
  nur im Container.
- **Logs `k6c` (grep):** Import, Wiese, Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen.
- **Tests:** **89 von 89** bei `2976734` (`./ci_work.sh test_r4a -runTests -testPlatform EditMode`, `logs/test_r4a.xml`).
- **fps:** 1440×900, Hoch, 40 s, Netzteil, **Editor zu**: **112,8 / 67,7** (`logs/bench_k6c_zu.txt`), Ziel 90 / 60 erreicht.
  In 3840×2160 gibt es keinen Wert: `Benchmark.cs` braucht einen Schalter (Fenstergröße wird ignoriert).
- **Neu in Runde 4:**
  - `Denkmal.cs`: offene Halle unter dem Reiter (Eckpfeiler, Pfeiler, Fries, Gesims, Attika, Stufendach), drei Stufen
    darunter, Pfeilerhalle im Halbrund mit Endblöcken, Treppen und Terrasse aus hellerem Granit (`denkmal_stufen`),
    Stein dunkelgraubraun statt schwarz, Bronze dunkel, Halle innen dunkel. 17 Fahnenmasten an beiden Platzrändern
    (eigenes Objekt „Fahnen“, Streifen ohne Wappen).
  - `SeilbahnBuilder.cs`: Stationen mit silbernem Schalendach auf Betonsäulen, Geländer, sandfarbener Kies ringsum
    (Platte 24 cm über Grund); Stützen als Gittermast aus Stahlrohr zwischen den Spuren.
  - `StreetImporter.cs`: Flächen `denkmal_stufen`, `seilbahn_beton`, `seilbahn_kies`, `beton_dunkel`; Feld `solid`.
  - `GroundDetail.cs`: Boden unter einer Krone ist nur bei klarer Mehrheit (2 zu 1) hart; bei Höfen entscheidet die
    Karte (Hinweis der Straßen), wo sie ein Zehntel der Fläche kennt.
  - `SceneBuilder.cs`: Betonbau der Testwiese aus Beton-Scan. Neue Ansichten: `denkmal_front`, `seilbahn_tal_boden`,
    `seilbahn_stuetze`.
- **Mac:** `_host: mac`, am Netzteil. **Der Editor ist wieder offen, auf Wunsch des Nutzers** (11.12. 12:50 UTC, Prozess
  89112, Projekt `repo`, von der Hauptsitzung gestartet; er importiert zuerst Koblenz, rund 10 Minuten). Nicht schließen: Der
  Nutzer sieht sich die Karte an. Läufe in `work` und `ci` gehen daneben. fps misst du mit offenem Editor und schreibst
  das dazu; der saubere Wert mit geschlossenem Editor ist 112,8 / 67,7 bei `2976734`, die Schlussmessung macht der
  Abschluss. `repo` nicht mehr vorziehen, solange der Editor offen ist (sonst importiert er neu). `work` auf `2976734`,
  `repo` auf `5668a3f`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 4:
  `tmp/r4b/*` (Bau), Prüfer `tmp/r4a/ov.jpg` (4K klein), `c1.jpg` (Denkmal, Fahnen), `c2.jpg` (Seilbahn), `reg.jpg`.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese. Ein Lauf dauert rund 6 Minuten.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (nach Prüfung Runde 4, Karten-Agent A)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R1-02 | wichtig | Schrägböschung am Rhein, Stufen am Schloss, Geländer, Versprünge Moselseite; nicht angefasst |
| R1-03 | wichtig | Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes; nicht angefasst |
| R1-04 | wichtig | Halle, Treppen, Pfeilerhalle, Fahnen da. Rest: Sockel unter der Halle ist ein glatter Rundzylinder statt Rechteckblock mit Relief (`deutsches_eck_02/_04`); Treppen so dunkel wie die Mauern; Pfeilerhalle niedrig wie eine Balustrade statt hoher Pfeiler; Reiter einfache Formen (`k6c_4k/denkmal_front`, `eck_spitze`; `tmp/r4a/c1.jpg`) |
| R1-05 | wichtig | Bergstation: helle Flecken mit Grasinseln im Vordergrund, wirken unecht (`k6c_4k/seilbahn_berg` 2000,1350); Ufer Ehrenbreitstein offen |
| R1-07 | wichtig | Attika und Aufbauten fehlen; nicht angefasst |
| R1-08 | wichtig | Schaufenster mit bunten Klötzen (`k6c/small/gasse_fpv`), Punkt 24 |
| R1-11 | wichtig | Tore dünne Rahmen in einer Farbe; Linien im Rasen nicht untersucht (Betonbau jetzt Scan) |
| R2-02 | wichtig | Talstation: Dach ist eine dünne flache Scheibe auf vielen Säulen statt tiefer, gewölbter Schale mit heruntergezogenen Seiten (`seilbahn_04`); Dach glatt grau ohne Material; Kabinen weiß statt silber/schwarz; Kiesplatte endet mit Betonkante über dem Asphalt (`tmp/r4a/c2.jpg`) |
| R2-03 | wichtig | Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg; nicht angefasst |
| R4-01 | wichtig | Baumkronen stoßen durch das Schalendach der Talstation (`k6c_4k/seilbahn_tal_boden` 1300,100) |
| R4-02 | wichtig | Stütze bei der Bergstation: Kopf ist ein grober Kastenrahmen mit Vollbalken, flach grau, statt schlankem, verjüngtem Rohr-Gittermast (`k6c_4k/seilbahn_berg` 500,1050 neben `seilbahn_05/_07`) |
| R1-20 | klein | 1440×900 mit geschlossenem Editor gemessen (112,8 / 67,7); 4K-Wert fehlt (Schalter nötig) |
| R2-04 | klein | Gehweg-Flecken mit welligen Rändern |
| R2-05 | klein | 0,03 km Stufen über 20 mm, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`) |
| R1-18 | klein | Balduinbrücke einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

Behoben (Prüfer Runde 4): R3-01 (Parkplatz am Ufer Asphalt mit Raseninsel, `k6c_4k/parkplatz_ufer`). Rückschritte: keine (16 kleine Ansichten, `tmp/r4a/reg.jpg`).

## Nächste Schritte (Bau-Agent)
1. R4-01, R4-02, R2-02 (Schale wie `seilbahn_04`, Kabinen, Kies bis zum Boden), R1-04 Rest (Sockel eckig mit Relief, Treppen hell, Pfeilerhalle höher).
2. R1-02 (Schräge am Rhein, Stufen am Schloss, Geländer; `quay.py`), R1-05 Vordergrund Bergstation.
3. R1-08 / Punkt 24, R1-07 (Attika), R2-03, R1-03, R1-11, kleine Mängel, Punkte 26 und 27.
4. 4K-fps-Schalter in `Benchmark.cs`; jeder Lauf mit `VIEWS4K` für betroffene Ansichten.
