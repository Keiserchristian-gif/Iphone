# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent B, Runde 3 (Prüfung des Baus bis `cce6337`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `cce6337`. Arbeits-App, Fotos `photos_k5e` (66), 4K `photos_k5e_4k` (21
  Ansichten, 3840×2160 nachgeprüft), Testwiese `photos_k5b_wiese`. Nichts steht nur im Container.
- **Logs `k5e` (Prüfer, grep):** Import und Bau EXIT 0, kein `error CS`, kein `warning CS`, kein Shader-Fehler, keine
  Ausnahme in den Fotoläufen. Nur „Native extension for OSXStandalone target not found“ (harmlos, wie bisher).
- **Tests (Prüfer):** EditMode in `ci` mit Stand `work` = `cce6337` (`./ci_work.sh test_r3b -runTests …`):
  **89 von 89 bestanden** (`logs/test_r3b.xml`). `repo` nicht angefasst (steht auf `66a338a`).
- **fps:** 1440×900, Hoch, 40 s, Netzteil, **Editor des Nutzers offen**: **120,0 / 68,3** (`logs/bench_k5e_open.txt`,
  vom Prüfer gelesen). Ziel 90 / 60 damit erreicht. Messung mit geschlossenem Editor und in 3840×2160 fehlt.
- **Neu in Runde 3:** eigener Gelände-Shader `FPVSim/Gelaende` (`Shaders/Gelaende.shader`, `GelaendeForward.hlsl`,
  `GelaendeLeer.shader`), Böden mit denselben Scans wie die Straßen; Klassifikation in `GroundDetail.cs`;
  Flachdach-Kies jetzt gebunden.
- **Mac:** `_host: mac`, am Netzteil. Editor des Nutzers läuft (78263). `work` auf `cce6337`. `ci` importiert mit `cce6337`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <zellbreite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 3 B:
  `tmp/r3b/a.jpg` (Ansichten klein), `c.jpg` (4K-Ausschnitte), `r.jpg` (Rückschritt-Blick), `t.jpg` (Schatten).
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese. Ein Lauf dauert rund 6 Minuten.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (nach Prüfung Runde 3, Karten-Agent B)
Behoben und bestätigt (fallen weg): R1-01 (Granitbord im 4K ohne Spalt), R1-06 (Geländegras scharf, gleicher Scan),
R1-19 (0 `warning CS`), R2-01 (21 Ansichten in 4K). Widerlegt und bestätigt: R1-10 (Schatten, siehe `t.jpg`: die
dunkle Fläche läuft über Fahrbahn und hellen Belag hinweg).

| id | Schwere | Stand (Beleg) |
|---|---|---|
| R1-02 | wichtig | Schrägböschung am Rhein, Stufen am Schloss, Geländer, Versprünge Moselseite; nicht angefasst |
| R1-03 | wichtig | Rest: Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes; nicht neu angesehen |
| R1-04 | wichtig | Platz hell und gleichmäßig wie `deutsches_eck_01/_02` (`k5e_4k/eck_spitze`). Denkmal ist ein schwarzer Block: es fehlen Pfeilerhalle, breite Treppe, gestufte Quader, Fahnenmasten, Bäume am Platzrand, Reiter in Bronze |
| R1-05 | wichtig | Bergstation: helle Pflasterflecken in Klecksform um Bäume und Wege, im 4K deutlich (`k5e_4k/seilbahn_berg`, `c.jpg`); Ufer Ehrenbreitstein nicht angefasst |
| R1-07 | wichtig | Kieskorn im 4K bestätigt (`k5e_4k/boden_oben`); Attika und Aufbauten fehlen, Dachrand endet glatt |
| R1-08 | wichtig | Schaufenster mit bunten Klötzen (`k5e/gasse_fpv`), Punkt 24 nicht begonnen |
| R1-11 | wichtig | Schachbrett weg (`k5b_wiese/wiese_hoch`); Betonbau und Tore weiter einfarbig; Linien im Rasen nicht untersucht |
| R2-02 | wichtig | Balduin-Pflaster scharf (bestätigt). Talstation: weißer Kasten mit schwarzem Glas statt silbernem Schalendach, Boden graues Pflaster statt sandfarbenem Kies, keine Stahlzäune (`k5e_4k/seilbahn_tal` neben `seilbahn_04`) |
| R2-03 | wichtig | Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg |
| R3-01 | wichtig | Parkplatz am Ufer: großer Pflasterkeil im Asphalt, im 4K sehr deutlich (`k5e_4k/parkplatz_ufer`, `c.jpg`); hochgestuft |
| R1-20 | klein | fps mit offenem Editor 120,0 / 68,3 (Ziel erreicht); Messung mit geschlossenem Editor und in 3840×2160 fehlt |
| R2-04 | klein | Rechteck widerlegt (Haltlinie). Gehweg: zweifarbige Flecken mit weichen, welligen Rändern bleiben im 4K sichtbar (`k5e_4k/boden_oben` rechts) |
| R2-05 | klein | 0,03 km Stufen über 20 mm, größte 0,233 m bei (179,8 / 632,5) |
| R3-02 | klein | `k5e_4k/boden_oben` bei etwa (1450 / 510): Kerbe und Naht, wo glatter heller Belag in Pflaster übergeht |
| R1-12 bis R1-18 | klein | offen wie in Runde 1 (R1-18 auch: Seilbahnstütze als Betonrahmen statt Stahlgitter, `seilbahn_07`) |

## Nächste Schritte (Bau-Agent), in dieser Reihenfolge
1. R1-02 (Schräge am Rhein, Stufen am Schloss, Geländer), R1-04-Rest (Denkmal mit Pfeilerhalle, Treppe, Fahnen).
2. R3-01 und R1-05 (Flecken an Bergstation und Parkplatz), R2-02 Talstation, R1-08 / Punkt 24, R1-07-Rest.
3. R2-03, R1-11-Rest, R1-03-Rest, kleine Mängel, Punkte 26 und 27.
4. Nutzer: Editor schließen, dann `./bench_work.sh <tag> 40`, einmal in 3840×2160 (R1-20).
5. Jeder Lauf mit `VIEWS4K` für alle betroffenen Ansichten.
