# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent B, Runde 4 (Bau bis `2976734`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `2976734`. Arbeits-App, Fotos `photos_k6c` (69), 4K `photos_k6c_4k` (8 Ansichten),
  Testwiese `photos_k6c_wiese`. Bodenänderung auch in `photos_k6b_4k` (`parkplatz_ufer`, `seilbahn_berg`). Nichts steht
  nur im Container.
- **Logs `k6c` (grep):** Import, Wiese, Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen.
- **Tests:** in Runde 4 nicht gelaufen (Sache des Prüfers). Letzter Stand: 89 von 89 bei `cce6337`. Kern-Code unverändert.
- **fps:** 1440×900, Hoch, 40 s, Netzteil, **Editor 78263 offen**: **118,5 / 67,4** (`logs/bench_k6c_open.txt`), Ziel 90 / 60
  erreicht. Der Editor wurde nicht geschlossen: Der Bau-Agent hat ihn nicht selbst gestartet und beendet ihn deshalb
  nicht. In 3840×2160 gibt es keinen Wert: `-screen-width 3840` wird ignoriert (Ausgabe nennt 1440×900,
  `logs/bench_k6c_4k_open.txt`); dafür braucht `Benchmark.cs` einen eigenen Schalter.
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
- **Mac:** `_host: mac`, am Netzteil. **Der Editor ist zu:** Die Hauptsitzung hat ihn am 11.12. um 12:15 UTC geschlossen
  (Prozess 78263, von dieser Sitzung gestartet). Es läuft kein Unity. fps ab jetzt mit geschlossenem Editor messen
  (`./bench_work.sh <tag> 40`). Den Editor öffnet erst der Abschluss-Agent wieder (auf `repo`). `work` auf `2976734`, `repo` auf `66a338a`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 4:
  `tmp/r4b/k6a.jpg` (9 Ansichten klein), `k6a_4k.jpg`, `k6b.jpg` (Boden), `k6b_4k.jpg` (Station), `k6c.jpg`, `reg.jpg`.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese. Ein Lauf dauert rund 6 Minuten.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (nach Bau Runde 4; der Prüfer hat noch nicht geprüft)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R1-02 | wichtig | Schrägböschung am Rhein, Stufen am Schloss, Geländer, Versprünge Moselseite; nicht angefasst |
| R1-03 | wichtig | Rest: Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes; nicht angefasst |
| R1-04 | wichtig | Gebaut: Halle, Stufen, Pfeilerhalle, Treppen hell, Fahnen (`k6c_4k/denkmal_front`, `eck_spitze` neben `deutsches_eck_00/_02/_04`). Rest: Reiter aus einfachen Formen, Bastion ohne Relief, Front liegt im Schatten und bleibt dunkel |
| R1-05 | wichtig | Bergstation: Kleckse rechts der Station weg (`k6b_4k/seilbahn_berg`); im Vordergrund bleiben helle Flächen (im Luftbild dort ein heller Hof und Wege, Umriss aus dem Foto). Ufer Ehrenbreitstein nicht angefasst |
| R1-07 | wichtig | Attika und Aufbauten fehlen (braucht `buildings.py` und neue Gebäudedaten); nicht angefasst |
| R1-08 | wichtig | Schaufenster mit bunten Klötzen, Punkt 24 nicht begonnen |
| R1-11 | wichtig | Betonbau aus Beton-Scan (`k6c_wiese/wiese_hoch`); Tore sind dünne Rahmen in einer Farbe; Linien im Rasen nicht untersucht |
| R2-02 | wichtig | Talstation gebaut: Schalendach, Säulen, Geländer, Kies (`k6b_4k/seilbahn_tal_boden` neben `seilbahn_04`). Rest: Kabinen weiß statt silber und schwarz, Kiesplatte endet mit 24 cm Stufe |
| R2-03 | wichtig | Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg; nicht angefasst |
| R3-01 | wichtig | Pflasterkeil weg: Asphalt, unter den zwei Bäumen eine Raseninsel (`k6b_4k/parkplatz_ufer`); Prüfer entscheidet |
| R1-20 | klein | 118,5 / 67,4 mit offenem Editor; Messung mit geschlossenem Editor fehlt, 4K-Wert fehlt (Schalter nötig) |
| R2-04 | klein | Gehweg-Flecken mit welligen Rändern; nicht angefasst |
| R2-05 | klein | 0,03 km Stufen über 20 mm, größte 0,233 m bei (179,8 / 632,5); nicht angefasst |
| R3-02 | klein | Kerbe und Naht zwischen hellem Belag und Pflaster (`boden_oben`); nicht angefasst |
| R1-18 | klein | Stütze jetzt Gittermast (`k6a/seilbahn_berg`, `seilbahn_stuetze`); Balduinbrücke weiter einfarbig braun |
| R1-12 bis R1-17 | klein | offen wie in Runde 1 |

## Nächste Schritte (Prüfer, dann Bau-Agent)
1. Prüfer: Unity-Tests bei `2976734`; R1-04, R2-02, R3-01, R1-05 am 4K-Bild neben den echten Fotos; Rückschritte der
   Bodenregeln in Altstadt und Parks (Gras 31 auf 32 %, Asphalt 23 auf 22 %).
2. Bau: R1-02 (Schräge am Rhein, Stufen am Schloss, Geländer; `quay.py`, Rohdaten im Scratchpad prüfen).
3. Bau: R1-08 / Punkt 24, R1-07 (Attika in `buildings.py`), R2-03, R1-03, kleine Mängel, Punkte 26 und 27.
4. fps: Der Editor ist zu (Hauptsitzung, 12:15 UTC). Der Prüfer von Runde 4 misst einmal `./bench_work.sh <tag> 40`; für 4K einen
   Schalter in `Benchmark.cs` bauen (in ein 3840×2160-Ziel rechnen).
5. Jeder Lauf mit `VIEWS4K` für alle betroffenen Ansichten.
