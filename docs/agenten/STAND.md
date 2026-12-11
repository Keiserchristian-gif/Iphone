# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent A, Runde 3 (Bau bis `cce6337`), 11.12.2026

## Was gilt
- **Gebaut in Unity (Mac):** alles bis `cce6337`. Arbeits-App, Fotos `photos_k5e` (66), 4K `photos_k5e_4k` (21
  Ansichten), Testwiese `photos_k5b_wiese`. Nichts steht nur im Container.
- **Logs `k5e`:** Import und Bau EXIT 0, kein `error CS`, kein `warning CS`, kein Shader-Fehler; Fotoläufe ohne
  Ausnahme (grep). Beim ersten Import von `k5a` einmal „AddPassShader … GelaendeLeer not found“ (Reihenfolge des
  Imports, Shader ist im Bau, Gelände wird gezeichnet); in `k5e` nicht mehr.
- **Tests:** Unity-Tests in dieser Runde **nicht gelaufen** (macht der Prüfer; zuletzt 89 von 89 auf `66a338a`).
  Kern-Tests nicht neu gelaufen (kein Kern-Code geändert). `check_streets seams`: unverändert (R2-05).
- **fps:** 1440×900, Hoch, 40 s, Netzteil, **Editor des Nutzers offen**: **120,0 / 68,3** (`logs/bench_k5e_open.txt`;
  vorher 99,7 / 60,4). Ziel 90 / 60 damit auch mit offenem Editor erreicht. Messung mit geschlossenem Editor fehlt
  weiter: Prozess 78263 gehört dem Nutzer, Schließen wurde zweimal verweigert und nicht umgangen. In 3840×2160
  ist nicht gemessen.
- **Neu in Runde 3:** eigener Gelände-Shader `FPVSim/Gelaende` (`Shaders/Gelaende.shader`, `GelaendeForward.hlsl`,
  `GelaendeLeer.shader`): ein Durchgang, Gewichte kubisch gefiltert, harte Kante nach Scan-Relief, Böden mit
  denselben Scans, Maßen und Tönungen wie die Straßenflächen (`StreetImporter.Look`). Klassifikation in
  `GroundDetail.cs`: Mehrheit harter Böden über 10 m, Asphaltflecken ohne Straße im Grünen werden Rasen
  (28457 Punkte), Höfe und Plätze bekommen einen Boden (1215 Stücke), Kronen-Abstimmung weiter gefasst.
  Flachdach: Kies-Scan war nie gebunden (`SetTexture` vor `m.shader`), jetzt gebunden, dazu Asphalt031 bei 3,1 m.
- **Mac:** `_host: mac`, am Netzteil. Editor des Nutzers läuft (78263). `work` auf `cce6337`.
- **Werkzeug:** `tmp/r2a/sheet.swift out.jpg <spalten> <breite> a.jpg "b.png@x,y,w,h" …`. Prüfbilder Runde 3:
  `tmp/r3a/s1.jpg` bis `s7.jpg`, `c1.jpg` bis `c4.jpg`, `tongue.jpg`.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> import`; `WIESE=1` die Testwiese. Ein Lauf dauert rund 6 Minuten.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Mängel (Stand nach Bau Runde 3; der Prüfer bestätigt oder verwirft)
| id | Schwere | Stand (Beleg) |
|---|---|---|
| R1-01 | wichtig | 4K-Nachweis da: Granitbord ohne Spalt, normale Höhe aus 0,7 m Kamerahöhe (`k5d_4k/boden_bordstein`, `c4.jpg`). Aus Sicht Bau erledigt |
| R1-02 | wichtig | **offen, nicht angefasst:** Schrägböschung am Rhein, Stufen am Schloss, Geländer, Versprünge Moselseite |
| R1-03 | wichtig | **offen (Rest):** Kerbe am Fahrbahnrand, Linie in der Kehle des Mauerabsatzes; nicht neu angesehen |
| R1-04 | wichtig | **teils:** Platz gleichmäßig hell, Kieskorn im 4K sichtbar (`k5d_4k/eck_spitze`, `c4.jpg`). Offen: Pfeilerhalle, Arkaden, Fahnenmasten, Geländer, Reiter |
| R1-05 | wichtig | **teils:** Bergstation mit scharfem Rasen und Wegen, graue Flecken weg; helle Pflasterflecken um Bäume bleiben (`k5e/seilbahn_berg`, `s7.jpg`). Ufer Ehrenbreitstein nicht angefasst |
| R1-06 | wichtig | **behoben:** Geländegras mit scharfen Rändern, gleicher Scan wie kartierter Rasen (`k5d_4k/boden_rasen`, `boden_oben`, `c1.jpg`, `c4.jpg`) |
| R1-07 | wichtig | **teils:** Ursache behoben, Kieskorn im 4K sichtbar (`k5d_4k/boden_oben`, `c4.jpg`). Offen: Attika, Aufbauten |
| R1-08 | wichtig | **offen:** Schaufenster mit bunten Klötzen, Punkt 24 nicht begonnen |
| R1-10 | wichtig | **widerlegt als Geometrie:** eine durchgehende 13 m breite Asphaltfahrbahn; die „Zunge“ ist der Schatten des Hochhauses links. Der Tonsprung daneben (heller Gelände-Asphalt) ist behoben (`k5a_4k/boden_oben`, `c1.jpg`) |
| R1-11 | wichtig | **teils:** Schachbrett im Überflug weg (`k5b_wiese/wiese_hoch`). Offen: Betonbau und Tore einfarbig; feine gerade Linien im Rasen-Vordergrund nicht untersucht |
| R1-20 | wichtig | **teils:** 120,0 / 68,3 mit offenem Editor, Ziel erreicht. Messung mit geschlossenem Editor fehlt (siehe oben) |
| R2-01 | wichtig | **behoben:** 4K-Tour mit 21 Ansichten am aktuellen Stand (`photos_k5e_4k`) |
| R2-02 | wichtig | **teils:** Balduinbrücke mit scharfem Pflaster und Rasenkanten (`k5a_4k/balduin_deck`, `c1.jpg`). Talstation: Boden laut OSM Pflaster, echt sandfarbener Kies; dunkler Fleck neben dem Bau (`k5e/seilbahn_tal`, `s7.jpg`) |
| R2-03 | wichtig | **offen:** Pflaster über Geländebuckeln, Fels-Textur neben der Alten Burg |
| R2-04 | klein | **Rechteck widerlegt:** es ist die Haltlinie der Seitenstraße vor dem wartenden Wagen (`tongue.jpg`). Gehweg-Flecken gemildert (Makro 0,5) |
| R2-05 | klein | **offen:** 0,03 km Stufen über 20 mm, größte 0,233 m bei (179,8 / 632,5) |
| R1-12 bis R1-18 | klein | **offen** wie in Runde 1 |
| R1-19 | klein | **behoben:** `ppm` entfernt, 0 `warning CS` im Import |
| neu R3-01 | klein | Parkplatz am Ufer: ein heller Pflasterkeil im Asphalt bleibt (`k5e/parkplatz_ufer`, `s7.jpg`); Hof-Regel hat ihn nicht erfasst |

## Nächste Schritte (Bau-Agent), in dieser Reihenfolge
1. Nutzer: Editor schließen, dann `./bench_work.sh <tag> 40` (R1-20); einmal mit `-screen-width 3840 -screen-height 2160`.
2. R1-02 (Schräge am Rhein, Stufen am Schloss, Geländer), R1-04-Rest (Pfeilerhalle, Arkaden, Fahnen, Geländer).
3. R1-08 / Punkt 24 (Schaufenster), R1-07-Rest (Attika, Aufbauten), R2-03, R1-05 (Ufer Ehrenbreitstein).
4. R2-02 Talstation (Kiesboden, Bau), R3-01, R1-11-Rest, R1-03-Rest, R2-05, kleine Mängel, Punkte 26 und 27.
5. Jeder Lauf mit `VIEWS4K` für alle betroffenen Ansichten.
