# whoop_line - Freestyle-Linien am Spielplatz P2 (Schaukel) und P1 (Wasserspielplatz) mit dem echten Flugmodell

**Stand: Version 3 (Linienbaukasten, zwei Linien v3 plus die Linien v2), automatische Prüfung `dotnet run -- test` bestanden.** Für das Video die Linien `*_v3` nehmen (schneller, kürzer, mehr Abstand der Kameralinse); v2 und v1 bleiben als frühere Fassungen im Ordner. Die CSVs werden deterministisch aus dem Flugkern
(`unity/FPVSim/Assets/FPVSim/Runtime/Core`, unverändert, Meteor75-Pro-Preset) berechnet. Technik und Quellen: `docs/film/WHOOP_TECHNIK.md`.
Version 1 (`p2_schaukel*`) bleibt als frühere Fassung im Ordner, ist aber durch v2 ersetzt.

## Dateien (`out/`)
| Datei | Inhalt |
|---|---|
| `p2_schaukel_v2.csv` | **P2, 60 Hz, 1387 Frames (23,1 s)**, Unity-Weltkoordinaten |
| `p1_wasser_v2.csv` | **P1, 60 Hz, 1318 Frames (22,0 s)**, Unity-Weltkoordinaten |
| `*_v2_ereignisse.csv` | Zeitmarken der Elemente (Sekunden und 60-Hz-Frame) für Schnitt/Musik |
| `kollision_*_v2.txt` | Mindestabstand je Sekunde (Props und Kameralinse) zu Geräten, Zaun, Stümpfen, Bäumen, Boden |
| `sauber_*_v2.txt` | Sauberkeitskennzahlen je Trick (Stickrate, Ruck, Korrekturen, Horizont, Radius-Streuung, Tempo/Höhe) |
| `kamera_*_v2.txt` | Kameravorschläge (feste Standpunkte je Element, Verfolger-Prüfung gegen die Geometrie) |
| `test_ergebnis.txt` | Ergebnis von `dotnet run -- test` (alle Kriterien beider Linien) |
| `p2_schaukel*.csv/txt`, `kollision_p2_schaukel.txt`, `kamera_p2_schaukel.txt` | Version 1 (ersetzt) |

Aufruf (im Container, ohne Unity): `cd tools/film/whoop_line && dotnet run -- test` (beide Linien fliegen, prüfen, Dateien schreiben; Exit-Code 1 bei Fehlern), `dotnet run -- v2 p2|p1` (eine Linie), `dotnet run -- lab roll|front|back|yaw|loop|split` (Trickbank neu suchen).

## Konventionen (1:1 übernehmbar)
- **Achsen:** Unity, links-händig: x rechts (Ost), y oben, z vorn (Nord). **Einheiten:** Meter, Sekunden, m/s, Grad, rpm (Motordrehzahl), Motorbefehl 0..1.
- **Ursprung:** keine Verschiebung; die Koordinaten sind die Unity-Weltkoordinaten des Spiels (Deutsches Eck). P2: Schaukelbalken-Mitte (-358.72, 8.743, -217.92), Boden dort y = 6.343 (+0,04 Import-Offset). P1: Becken-Mitte (-189.40, 4.805, -145.90), Kiesboden y = 4.86, Beckenrand-Oberkante y = 5.17. `height_agl` = y minus (Gelände + 0,04).
- **Quaternion** (`qx,qy,qz,qw`) ist direkt die Unity-`Quaternion` des Whoop-Körpers (x rechts, y oben, z vorn). Kamerakippung (Preset 18 Grad) ist **nicht** eingerechnet; `cam_x..z` ist die Linsenposition (30,5 mm vor, 22 mm über dem Schwerpunkt, im Körperrahmen gedreht).
- **Motorreihenfolge** wie Kern: 0 hinten rechts, 1 vorn rechts, 2 hinten links, 3 vorn links.
- **Takt:** 60 Hz (`t = frame/60`), intern 1 kHz, Frames per Slerp/Lerp aus dem 1-kHz-Lauf; die ersten 1,0 s Einschwingen sind abgeschnitten (Start mit ca. 5 m/s in der ersten Kehre/dem Slalom).
- **Zeitmarken** zusätzlich in der CSV-Spalte `event` (Name des laufenden Elements, `|` getrennt).

Spalten: `frame,t,x,y,z,qx,qy,qz,qw,vx,vy,vz,speed,yaw_deg,pitch_deg,roll_deg,rpm0..3,cmd0..3,stick_thr,thr_out,stick_roll,stick_pitch,stick_yaw,gyro_roll,gyro_pitch,gyro_yaw,volt,amp,cam_x,cam_y,cam_z,height_agl,event`
(Sticks -1..1, Gas 0..1; Gyro Grad/s im Betaflight-Sinn; Spannung V, Strom A der 1S-Zelle). Die `stick_*`-Spalten sind das Stickskript der Linie.

## Sauberkeit: Definition, Messung, Grenzen
Alle Kennzahlen werden aus dem 1-kHz-Lauf berechnet (`src/Sauber.cs`) und von `dotnet run -- test` geprüft:
| Kennzahl | Definition | Grenze |
|---|---|---|
| Stickrate | größte Änderung eines Sticks (Roll/Nick/Gier) je Sekunde im Trickfenster (Stick-Einheiten/s; 20/s = voller Ausschlag in 50 ms) | <= 20/s |
| Ruck | RMS und Maximum der Bahn-Ableitung der Beschleunigung (Differenzen über 50 ms) | nur berichtet |
| Korrekturen | Vorzeichenwechsel eines Sticks (> 0,15) binnen 0,25 s im Trickfenster; Flips dürfen 1 Gegenimpuls zum Abfangen der Drehung haben (gehört zur Figur) | 0 (Flips <= 1) |
| Horizont | Zeit nach Ende des Tricks bis Neigung < 45 Grad | <= 0,6 s |
| Kreis | Powerloop: Kasa-Kreisanpassung in der Schleifenebene, Radius und Streuung (Standardabweichung/Radius) | Streuung < 10 % |
| Tempo / Dauer / Takt | Mittelwert der Bahngeschwindigkeit; Dauer ohne Einschwingen; Abstand der Elementeinsätze | Tempo 4,5 - 7 m/s, Dauer 15 - 24 s, Lücke <= 4,5 s |
| Kollision | Props >= 8 cm, Kameralinse >= 15 cm zu allen Hindernissen und Boden | siehe unten |

Wie die Sauberkeit erreicht wird (`dotnet run -- lab ...`): jeder Trick ist ein **offenes Stickskript mit weichen Rampen** (Rampenlänge 0,11 s je Stick-Einheit + 20 ms), das in einem Labor mit Zufalls-/Lokalsuche gegen den Kern gesucht wurde (Ziel: Drehwinkel, Höhenverlust, Radius, Ausgangslage). Das Ergebnis wird als Bahnstück aufgezeichnet und in die Linie eingesetzt; zwischen den Tricks führt das Pilotenmodell mit einer **Stick-Anstiegsbegrenzung von 18/s** (Gas 40/s). Der Trick selbst läuft offen, also **ohne Korrekturen**.

# Version 3 (Linienbaukasten)

## Neue Dateien (`out/`, `lines/`)
| Datei | Inhalt |
|---|---|
| `p2_schaukel_v3.csv` | **P2, 60 Hz, 1230 Frames (20,5 s)**, Tempo Mittel 5,9 m/s (max 10,2 nur in der Sekunde nach dem Frontflip), 9 Elemente |
| `p1_wasser_v3.csv` | **P1, 60 Hz, 1202 Frames (20,0 s)**, Tempo Mittel 5,7 m/s (max 9,7), 7 Elemente |
| `*_v3_ereignisse.csv`, `kollision_*_v3.txt`, `sauber_*_v3.txt`, `kamera_*_v3.txt` | wie bei v2 (Spalten und Konventionen oben gelten unverändert; Einschwingen 0,5 s statt 1,0 s abgeschnitten, Start bereits mit 5,7 bis 6,1 m/s) |
| `karte_*_v3.png` | Draufsicht: Hindernisse (Bäume als Kronenkreise, Geräte, Zaun), Bahn, je Element eine Farbe, Zeitmarken in Sekunden |
| `zeitleiste_*_v3.png` | Tempo, Höhe über Grund, vier Sticks und Elementbalken über der Zeit |
| `hindernisse_P1.json`, `hindernisse_P2.json` | die Hindernisgeometrie für die Bilder (Kapseln, Kästen, Ellipsoide, Koordinaten wie im Spiel) |
| `trickbank.txt` | Messtabelle der Trickbausteine (Einstiegstempo, Einbruch, Höhenverlust, Ausgangstempo, Urteil) |
| `lines/*.json`, `lines/*.fit.json` | Linienbeschreibung für den Baukasten und die gespeicherte Anpassung (Verschiebungen von Wegpunkten/Tricks) |

## Linienbaukasten: Aufruf und Format
`cd tools/film/whoop_line && dotnet build -v q && dotnet run --no-build -- build lines/<linie>.json [adapt]` baut aus der Liste der Bausteine eine zusammenhängende Linie, fliegt sie mit dem Kernflugmodell (1 kHz), prüft Kollision und Sauberkeit und schreibt CSV, Ereignisse, Kollisions-, Sauberkeits- und Kameradatei sowie die beiden Bilder (`plot_line.py`, braucht `python3` mit `matplotlib`; fehlt es, entfallen nur die Bilder). Ohne `adapt` wird die gespeicherte Anpassung `lines/<linie>.fit.json` verwendet (reproduzierbar, das macht auch `dotnet run -- test`); mit `adapt` sucht der Baukasten bis zu 14 Läufe lang: Er richtet den Powerloop-Kreis auf die Balkenmitte (+-3 cm) und schiebt bei Unterschreitung (Props < 10 cm, Linse < 22 cm) den nächsten freien Wegpunkt entlang des Abstandsgradienten (höchstens 0,5 m je Schritt).

Das JSON hat `playground` ("P1"/"P2"), `name`, optional `tskip` (abgeschnittene Einschwingzeit, s), `vmin`, `latmax` (m/s², Standard 16), `accmax` (m/s², Standard 9; für Linien mit Tricks 6 nehmen) und `steps`:
| Schritt | Bedeutung |
|---|---|
| `{"wp":"n","x":..,"z":..,"h":..,"v":..}` | Wegpunkt absolut: Ort (m), Höhe über Grund (m), Tempo (m/s); `"lock":true` verbietet die Verschiebung |
| `{"rel":[vor,links,h,v],"name":"n"}` | Wegpunkt relativ zum Ausgang des letzten Tricks (Richtung = Trickrichtung; links = (-sin, cos)) |
| `{"trick":"roll","heading":180,"x":..,"z":..,"h":..,"label":"..."}` | Trickbaustein am Ort (oder `"rel":[vor,links]`); `heading` in Grad, 0 = +x, 90 = +z; optional `tv`/`th` (Einstiegstempo/-höhe), `center":[x,z,yAbs]` richtet den Kreismittelpunkt des Powerloops aus |
| `{"block":"dive"/"postturn"/"gate"/"stall",...}` | Wegbausteine (vom Pilotenmodell geflogen, siehe Tabelle) |
| `{"event":"Name","from":wp,"to":wp}` | zusätzlich benannte Zeitmarke zwischen zwei Wegpunkten |

Trick-Schlüssel: `roll`, `front`, `back`, `yaw`, `loop`, `split`, `frontroll`, `backroll`.

## Bausteinbibliothek (gemessen, `out/trickbank.txt`; Meteor75, 1S, ebener Boden)
| Baustein | Einstieg (v / h) | Dauer | Einbruch / Höhenverlust | Ausgangs-v | Bemerkung |
|---|---|---|---|---|---|
| Rolle 360° (`roll`) | 7 m/s / 1,3 m | 1,0 s | 0 / 0,27 m | 6,4 m/s | bei 5 m/s ebenfalls 360°, Verlust 0,45 m, Ausgang 5,2 |
| Frontflip (`front`) | 7 m/s / 1,3 m | 1,0 s | 0 / 0,28 m | 6,5 m/s | unter 7 m/s unbrauchbar (306 bis 558° statt 360°) |
| Backflip (`back`) | 7 m/s / 1,3 m | 1,0 s | 0,04 / 0,07 m | 8,5 m/s | ab 6 m/s brauchbar (355°), gewinnt Tempo |
| Gier-Snap (`yaw`) | 7 m/s / 1,3 m | 1,1 s | 0,02 / 0,32 m | 6,4 m/s | 360° Gier, Bahn bleibt gerade |
| Powerloop (`loop`) | 5,6 m/s / 1,2 m | 2,4 s | 0,02 / 0 | 4,0 m/s | Radius 1,80 m (Streuung 6 %), Scheitel 3,6 m über Einstieg; v 4,5 m/s noch möglich (R 1,92 m, Einbruch 0,23 m) |
| Split-S (`split`) | 6,5 m/s / 3,6 m | 1,3 s | 2,6 / -2,6 m (Austritt ca. 1,0 m über Grund) | 3,7 m/s | Rückenlage 178°, Ausgang in Gegenrichtung, seitlicher Versatz 1,6 bis 2,2 m nach rechts |
| Kombo Frontflip + Rolle (`frontroll`) | 7 m/s / 1,5 m | 2,2 s | 0 / -0,9 m (steigt) | 6,4 m/s | Rolle 353°, Nick 361°, Abstand der Einsätze 1,2 s |
| Kombo Backflip + Rolle (`backroll`) | 7 m/s / 1,5 m | 1,9 s | 0,04 / -0,8 m (steigt) | 7,0 m/s | Rolle 360°, Nick -354°, Abstand 0,95 s |
| Dive (`dive`) | 6,5 m/s | 1,8 s auf 13,5 m | Abfangbogen bis 0,9 m, Mindesthöhe 0,85 m | 6 m/s | Bahnbogen, keine Stickskripte; Tauchwinkel bis ca. 40° |
| Durchflug (`gate`) | 6 m/s | 0,55 s | Höhe konstant 0,8 m | 6 m/s | Querversatz im Lauf <= 3 cm; Lücke der Schaukelketten 0,55 m: Props 20,7 cm, Linse 26,0 cm Abstand |
| Kehre um Pfosten (`postturn`) | 5 m/s | 1,8 s für 250° | Höhe konstant 0,9 m | 5 m/s | Radius 2,0 m (kleinerer Radius bei 5 m/s überschreitet 16 m/s²); im Test lief nur dieser Baustein ohne Hindernisbruch, wurde aber in keiner Videolinie verwendet |
| Stall (`stall`) | läuft auf 0,3 m/s aus | Wegpunkte-Zeit | Höhe 1,4 m | 0,3 | nur Bremsen und Schweben, in v3 nicht verwendet (kostet 1,2 s ohne Bewegung) |

Der Einbruch hängt im Labor nur vom Einstiegstempo ab, nicht von der Höhe; die nötige Einstiegshöhe ist Einbruch plus 0,3 m. Nicht gebaut (ehrlich): **Matty-Flip mit Gierteil** (keine belastbare Stickbeschreibung für ein 1S-Whoop gefunden, deshalb nicht erfunden), **Powerloop in Kombo mit Rolle** (der Powerloop endet bei 4 m/s, die Rolle braucht 6,5 bis 7 m/s Einstieg; dazwischen müsste die Bahn erst beschleunigen, das ist als Linie möglich, aber kein Block), **Stall mit definierter Standzeit** und **gehaltener Rückenflug** (physikalisch unmöglich, Schub zeigt nach unten).

## Linie `p2_schaukel_v3` (20,5 s, Tempo Mittel 5,9 m/s, 9 Elemente, Abstand der Einsätze im Mittel 2,3 s, max 3,6 s)
| Element | t (s) | Frame (60 Hz) | Abstand Props / Linse (kleinster Wert, nächstes Objekt) |
|---|---|---|---|
| Plattformtunnel (Rutsche, Höhe 0,55 m) | 0,29 - 0,69 | 17 - 42 | 33,9 / 39,3 cm (Rutschenpfosten) |
| Bogen um die Bäume | 1,05 - 2,17 | 63 - 130 | 76,8 / 81,9 cm (Boden) |
| Powerloop um den Schaukelbalken | 4,70 - 7,09 | 282 - 425 | 21,0 / 26,2 cm (Schaukelkette); Radius 1,79 m, Streuung 7 % |
| Rolle 360° | 8,17 - 9,13 | 490 - 548 | 126,7 / 129,7 cm (Boden) |
| Gier-Snap (Bang) | 9,76 - 10,84 | 585 - 651 | 119,4 / 122,8 cm (Boden) |
| Split-S | 12,50 - 13,56 | 750 - 813 | 68,2 / 72,8 cm (Baumstamm) |
| Frontflip | 15,09 - 15,96 | 905 - 958 | 55,2 / 58,4 cm (Boden) |
| Dive mit Abfangbogen | 16,41 - 18,21 | 985 - 1093 | 98,6 / 101,8 cm (Boden) |
| Durchflug durch die Kettenlücke | 19,04 - 19,59 | 1143 - 1175 | 20,7 / 26,0 cm (Schaukelkette) |
**Gesamtminimum:** Props 20,7 cm, Linse 26,0 cm (Kollisionsdatei `kollision_p2_schaukel_v3.txt`). Ablauf: Tunnel durch den Rutschenturm, Bogen, Powerloop um den Balken (Kreis in der Ebene x-y, Kette links und rechts frei), nach Osten Rolle, Gier-Snap, Anstieg, Split-S (Austritt nach Westen), Frontflip, Dive über die Rutschenfläche zurück auf die Schaukel, Durchflug zwischen den Ketten, Ausflug nach Westen. Ende: das letzte 0,2 s (Bahn läuft aus) nicht schneiden, Clip bei t = 20,3 s beenden.

## Linie `p1_wasser_v3` (20,0 s, Tempo Mittel 5,7 m/s, 7 Elemente, Abstand im Mittel 2,8 s, max 3,7 s)
| Element | t (s) | Frame (60 Hz) | Abstand Props / Linse (kleinster Wert, nächstes Objekt) |
|---|---|---|---|
| Stumpf-Slalom | 0,81 - 2,55 | 48 - 153 | 57,4 / 62,3 cm (Boden; Baumstümpfe >= 0,3 m) |
| Rolle 360° | 3,18 - 4,07 | 191 - 244 | 106,5 / 109,7 cm (Beckenrand) |
| Gier-Snap (Bang) | 4,68 - 5,95 | 281 - 357 | 141,3 / 144,3 cm (Boden) |
| Ringsitz-Kehre und Hügel-Überflug | 7,64 - 9,71 | 458 - 583 | 98,7 / 103,0 cm (Boden) |
| Split-S über dem Becken | 11,34 - 12,41 | 681 - 745 | 75,0 / 79,0 cm (Beckenrand) |
| Backflip | 14,05 - 14,94 | 843 - 897 | 47,8 / 50,9 cm (Boden) |
| Dive an der Rutsche | 17,33 - 19,36 | 1040 - 1161 | **60,0 / 65,0 cm (Rutschengeländer)** statt 16 cm in v2 |
**Gesamtminimum:** Props 43,8 cm, Linse 46,9 cm. Der Dive läuft jetzt in 1,0 m über dem Geländer (Oberkante 2,0 m über Grund) ein und folgt der Rutschbahn mit >= 0,5 m Abstand; die Linsenreserve zur Rutsche beträgt 65 cm (Ziel: 20 bis 30 cm).

## Sauberkeit v3 (automatisch, `sauber_*_v3.txt`)
| Trick | Stickrate max | Korrekturen | Horizont zurück | Besonderheit |
|---|---|---|---|---|
| P2 Powerloop | 8/s | 0 | 0,00 s | R 1,79 m, Streuung 7 % |
| P2 Rolle | 12/s | 0 | 0,00 s | Ausgang 6,7 m/s |
| P2 Gier-Snap | 13/s | 0 | 0,00 s | Kurswechsel 2° |
| P2 Split-S | 12/s | 0 | 0,00 s | Rückenlage 175°, Höhe 3,56 -> 1,25 m |
| P2 Frontflip | 12/s | 0 | 0,06 s | Höhe 1,32 -> 0,58 m |
| P1 Rolle | 15/s | 0 | 0,00 s | Einstieg 6,6 m/s |
| P1 Gier-Snap | 17/s | 0 | 0,00 s | |
| P1 Split-S | 12/s | 0 | 0,00 s | Rückenlage 171°, Höhe 3,67 -> 1,06 m |
| P1 Backflip | 12/s | 0 | 0,04 s | Höhe 1,34 -> 0,50 m |
Grenzen wie v2 (Stickrate <= 20/s, Kreisradius-Streuung <= 10 %, Horizont binnen 0,6 s, keine Korrekturen). Die Sticks der Übergänge sind der Pilotenregler (Stickrate bis 18/s durch die Begrenzung `SlewRpy=18/s`, `SlewThr=40/s`).

## Kameravorschlag v3 (aus `kamera_*_v3.txt`)
FPV-Sicht unverändert wie bei v2 (Kamerakippung 30 bis 35 Grad, Position `cam_x..z`, Weitwinkel wie unten bei v2 beschrieben). **Feste Standpunkte** (Weltkoordinaten, y absolut, >= 0,8 m zu festen Objekten, >= 1,2 m zur Bahn im Elementfenster +-0,5 s):

**P2** (Blick auf die Mitte des Tricks):
| Element | t (s) | Kamera (x, y, z) | Blick auf |
|---|---|---|---|
| Plattformtunnel | 0,3 - 0,7 | (-382.77, 8.49, -215.15) | (-378.88, 6.79, -217.40) |
| Bogen um die Bäume | 1,1 - 2,2 | (-371.14, 8.61, -222.18) | (-375.48, 7.24, -221.01) |
| Powerloop | 4,7 - 7,1 | (-356.37, 10.84, -214.02) | (-358.62, 11.10, -217.92) |
| Rolle 360° | 8,2 - 9,1 | (-347.41, 8.66, -222.63) | (-348.57, 8.17, -218.28) |
| Gier-Snap | 9,8 - 10,8 | (-336.87, 8.53, -213.46) | (-338.04, 7.89, -217.81) |
| Split-S | 12,5 - 13,6 | (-317.53, 9.12, -217.48) | (-322.03, 9.38, -217.48) |
| Frontflip | 15,1 - 16,0 | (-334.06, 8.52, -213.96) | (-335.23, 7.61, -218.31) |
| Dive | 16,4 - 18,2 | (-347.65, 8.46, -222.29) | (-346.48, 8.51, -217.94) |
| Durchflug | 19,0 - 19,6 | (-356.46, 8.48, -214.03) | (-358.71, 7.15, -217.92) |

**P1:**
| Element | t (s) | Kamera (x, y, z) | Blick auf |
|---|---|---|---|
| Stumpf-Slalom | 0,8 - 2,6 | (-173.09, 7.01, -144.21) | (-176.28, 5.80, -147.39) |
| Rolle 360° | 3,2 - 4,1 | (-190.02, 6.81, -141.26) | (-188.85, 6.86, -145.61) |
| Gier-Snap | 4,7 - 5,9 | (-200.84, 6.41, -150.30) | (-199.68, 6.46, -145.96) |
| Ringsitz-Kehre | 7,6 - 9,7 | (-202.96, 6.98, -155.65) | (-198.46, 5.81, -155.65) |
| Split-S | 11,3 - 12,4 | (-183.99, 7.36, -146.27) | (-188.49, 7.62, -146.27) |
| Backflip | 14,0 - 14,9 | (-183.31, 7.22, -158.69) | (-187.81, 6.39, -158.69) |
| Dive | 17,3 - 19,4 | (-175.89, 7.63, -155.27) | (-173.64, 7.89, -159.17) |

**Verfolger (Anteil der Zeit, in der die Kamera unter 50 cm an festen Objekten läge):** P1: hinten-oben 2,4 m / 1,2 m darüber 0 % (knappste Stelle 45 cm, Sek. 6), seitlich links/rechts 1,8 m 0 % (76 cm), hinten 1,6 m 1 % (Sek. 18 bis 19, Rutsche). P2 (Bäume stehen entlang der Bahn): hinten-oben 8 %, seitlich links 11 %, seitlich rechts 5 %, hinten 7 %; P2 nur als feste Standpunkte, Verfolger höchstens "hinten-oben" in den Sekunden 2 bis 4, 8 bis 11, 15 bis 18 (frei von Bäumen und Gerät). **Die echten Collider des Spiels sind für v3 noch ungeprüft:** Bahn und Kamera in Unity gegen die Collider prüfen, besonders Platanenstämme (P2 Osten) und Rutsche (P1, Sek. 17 bis 19).

## Was geschätzt ist (Geometrie) und was nicht gelungen ist
- P2: Orientierung der Geräte (Gelände Yaw 90 Grad, Rutsche, Federwippe, Sandkasten) geschätzt; Balken- und Kettenmaße aus dem Import. Baumstämme und Kronen aus `features.json`, vom Importer entfernte Bäume sind weggelassen.
- P1: Becken, Ringsitz, Hügel, Baumstämme, Stümpfe, Rutsche **aus dem Luftbild geschätzt**; Rutschengeländer-Oberkante 2,0 m über Grund (Schätzung). Die Kollisionszahlen gelten für diese Näherung, nicht für die Unity-Collider.
- Tempo: Spitze 10,2 m/s (P2) und 9,7 m/s (P1) direkt nach dem Frontflip/Backflip (Rückflip gewinnt Tempo, der Pilot fängt nicht aktiv ab); der Mittelwert liegt im Soll 5 bis 7 m/s. Dauer P2 20,5 s liegt 0,5 s über dem Ziel 20 s.
- Kombo-Bausteine sind im Labor nachgewiesen (Tabelle), in keiner Videolinie verwendet (Platz für 12 bis 14 m Anlauf fehlt neben dem Dive).

---
# Version 2 (ersetzt durch v3)

## Linie `p2_schaukel_v2` (23,1 s, Tempo Mittel 4,8 m/s, max 6,9; 10 Elemente, Abstand der Einsätze im Mittel 2,4 s, max 4,1 s)
Reihenfolge steigernd: Tunnel -> Baumbogen -> Powerloop -> Rolle -> Gier-Snap -> Split-S -> Frontflip -> Dive -> Kettenlücke -> ruhiger Stall zum Schluss.
| t (s) | Element | Kennzahlen aus der Simulation |
|---|---|---|
| 1,35 - 1,6 | **Plattformtunnel** unter der Rutschenplattform (Nord -> Süd; davor die abgeschnittene Kehre um die Federwippe) | 0,55 m hoch, engste Stelle der Linie: Props 9,9 cm / Linse 15,1 cm zum Rutschenpfosten (t=1,33 s, im Element 11,8 / 18,0 cm) |
| 2,1 - 3,2 | **Bogen um zwei Bäume** (Steigflug zur Schaukel) | Stämme >= 0,8 m, Props >= 77 cm |
| 6,2 - 8,8 | **Powerloop um den Schaukelbalken** | Radius 1,80 m, Streuung 5,1 %, Scheitel y 10,8 (2,1 m über Balken), v 5,0 -> 2,5 m/s, Stickrate 8/s, 21 cm Props zur Kette |
| 9,7 - 10,8 | **Rolle 360 Grad** | 1,3 m -> min 1,15 m (Höhenverlust 0,17 m, Ziel < 0,8 m), Stickrate 12/s |
| 11,5 - 12,4 | **Gier-Snap (Bang)** 360 Grad | Höhe 1,4 -> 1,0 m, Stickrate 18/s, Kurs danach 92 Grad gedreht (der Schwerpunkt fliegt eine Kurve, der Pilot fliegt sie weiter) |
| 14,1 - 15,2 | **Split-S** (180 Grad invertiert, Zug nach unten) | Einstieg 3,8 m, Ausgang 0,98 m in Gegenrichtung, 178 Grad Rückenlage relativ zum Einstieg, v 5,3 -> 4,1 m/s |
| 16,7 - 17,6 | **Frontflip** (Vorwärtssalto) | 1,3 m -> min 0,97 m (Verlust 0,34 m), v 5,8 -> 3,6 m/s, 1 Gegenimpuls |
| 18,6 - 19,7 | **Dive** von 3,2 m mit Abfangbogen bis 0,85 m | Props >= 96 cm zum Boden |
| 20,2 - 20,9 | **Durchflug der Kettenlücke** (zwischen den Sitzketten, Westrichtung) | 0,8 m hoch, 16,7 cm Props zur Kette |
| 22,6 - 22,9 | **Stall** (Schwebepause, v 0,3 m/s) und ruhiger Ausgang | |
Abweichungen vom Auftrag (ehrlich): Dauer 23,1 s statt 18 - 22 s; Tempo Mittel 4,8 m/s statt 5 - 7 (Spitzen 6,9; in Engstellen 3 - 5 wie gefordert); die "tiefe, enge **Rückenflug-Passage**" ist **nicht darstellbar**: stationärer Rückenflug ist beim Whoop (Schub zeigt nach unten) nicht möglich, Rückenlage gibt es nur ballistisch im Powerloop-Scheitel und im Split-S. "Enge Kehre um einen Pfosten": im Datensatz gibt es nur die Kehre um die Federwippe (zu Beginn, durch das Einschwingen weitgehend abgeschnitten) und den Baumbogen; auf P1 die Ringsitz-Kehre.

## Linie `p1_wasser_v2` Wasserspielplatz, Deutsches Eck (22,0 s, Tempo Mittel 5,0 m/s, max 7,1; 7 Elemente, mittlerer Abstand 2,8 s, max 4,2 s)
Anderer Charakter: flach über dem Becken, durch Stümpfe, ein Rückenflug-Bogen über dem Wasser, zum Schluss ein Dive an der Rutsche.
| t (s) | Element | Kennzahlen |
|---|---|---|
| 0,5 - 2,4 | **Stumpf-Slalom** (Ostgruppe, 0,55 m über Boden, Stümpfe 0,3 m hoch, Weg zwischen den Stümpfen) | Props >= 58 cm zu Stümpfen und Boden |
| 3,3 - 4,1 | **Rolle 360 Grad** über dem Becken (Spiegelung) | 1,4 m -> min 0,78 m über Grund, ca. 0,5 m über dem Kiesboden; Props 37,9 cm zum Findling; Stickrate 18/s |
| 4,8 - 6,1 | **Gier-Snap (Bang)** westlich des Beckens | Stickrate 12/s, Kurs danach 90 Grad gedreht |
| 7,4 - 9,8 | **Ringsitz-Kehre und Hügel-Ueberflug** (enge Linkskurve um den Ringsitz, dann über zwei Sandbeete, Steigflug) | 1,0 m hoch, Props >= 93 cm |
| 11,6 - 12,8 | **Split-S über dem Becken**: Rückenlage-Scheitel 0,63 m neben der Beckenmitte, 4 m über dem Wasser | 178 Grad relativ zum Einstieg, Ausgang 1,6 m Höhe (Ziel war 1,0, Pilot trifft die Aufzeichnung nicht exakt), v 5,3 -> 3,0 m/s |
| 14,5 - 15,4 | **Backflip** über der Mulde zwischen Beet und Holzstamm | 1,4 -> min 1,04 m, Stickrate 12/s |
| 17,6 - 19,8 | **Dive an der Rutsche**: Anflug 3,1 m über den Holzstämmen, über die Plattform (2,5 m), entlang der Rutschbahn ab auf 1,15 m, danach tief aus dem Platz | engste Stelle: Props 16,0 cm / Linse 16,0 cm zum Rutschengeländer (t=19,05 s) |
Abweichungen (ehrlich): Dauer 22,0 s statt 15 - 20 s. Die Linse hat 16,0 cm statt der gewünschten 20 - 30 cm zum Rutschengeländer. Die "Lupe" über dem Wasser: im Datensatz gibt es keine Wasserfläche, die Spiegelung hängt am Wasserstand im Renderer (Kiesboden y 4,86, Beckenrand y 5,17, Wasserstand dazwischen nehmen); die Bahn über dem Becken liegt bei y >= 5,38.

## Kollisionsprüfung (`src/Check.cs`, Hindernisse in `src/World.cs`)
Hülle = 4 Ringwand-Kreise (Radius 25 mm um die Motoren, Abstand 26,5 mm; deckt Props 40 mm in Ringwänden ab) plus die Kameralinse. Gefordert: Props >= 8 cm, Linse >= 15 cm zu **allen** Festobjekten, Bäumen (Stamm = Kollider im Spiel, Krone zusätzlich als Ellipsoid, konservativ) und dem Boden. Je Sekunde in `out/kollision_*_v2.txt`.

| Linie | Props min | Linse min | engste Stelle |
|---|---|---|---|
| `p2_schaukel_v2` | 9,9 cm | 15,1 cm | Rutschenpfosten im Plattformtunnel, t=1,33 s |
| `p1_wasser_v2` | 16,0 cm | 16,0 cm | Rutschengeländer beim Dive, t=19,05 s |

**Geometrie P2 (aus `playgrounds.json`, `features.json`, den Maßen von `PlaygroundGeo.cs`, der Importer-Logik):**
- *Belegt aus dem Repo:* Lage der Geräte (Schaukel (-358.72,-217.92), Rutsche (-378.85,-217.48), Federwippe (-385.58,-214.44), Sandkasten (-389.83,-218.18)), Zaunlinie (1,1 m), Bank-/Mülleimerpositionen, Baumstämme (LiDAR), Gelände (terrain.raw).
- *Aus den Modell-Standardmaßen des Spiels:* Schaukel (Balken 2,4 m, 2,58 m lang, Sitze 0,95 m Abstand, Ketten), Rutsche (Plattform 1,3 m, Pfosten bis 2,3 m, Geländer, Leiter).
- *Geschätzt:* **Ausrichtung aller Geräte (alle yaw 90 Grad, OSM liefert keine; `PROTOKOLL.md` und `kino_shots_cine.txt` enthalten keine abweichenden Werte)**, Quadermaße von Wippe/Sandkasten/Bänken, Stammdicke (Zufallsfaktor des Importers nicht reproduzierbar, 1,15 angenommen), Kronenform. Die knappe Stelle (Rutschenpfosten) hängt an der angenommenen Rutschenausrichtung: **vor Übernahme mit dem tatsächlichen Collider im Editor gegenprüfen** (die Whoop-Linie E des Kamera-Agenten hatte dort 16 cm gemessen).

**Geometrie P1 (alle Lagen `source: luftbild`, `yaw_source: luftbild`, also aus dem Luftbild gelesen und unsicher):** Becken Mitte (-189.4,-145.9) Radius 3,0 m, Steinring 0,46 m hoch (y 4,75 .. 5,17), Kiesboden y 4,86, sechs Findlinge (Lage nach PlaygroundGeo, Radius 0,3 m + 5 cm); Ringsitz (-203.3,-147.5) R 1,75 m, 0,42 m hoch; vier Sandbeete (-195.5,-152.8) R 2,6, (-190.0,-155.9) R 1,6, (-182.5,-153.4) R 2,2, (-197.7,-160.0) R 2,1 (0,22 m); vier Holzstämme (Mittelachse 0,2 - 0,3 m über Grund, Ø 0,22 - 0,28 m, Pfosten alle 2 m); Rutsche (-172.4,-158.0) **yaw 45 Grad**, Plattform 1,0 m (angenommen), Geländer und Pfosten bis 2,0 m; zwei Holzpfosten (-173.75,-153.5), (-172.25,-160.25) Höhe 1,6 m (angenommen), Radius 0,1 m; **26 Stümpfe** 0,3 m hoch, R 0,16 m (Lage dunkle Flecken im Luftbild, **Art ungesichert**); Bäume aus `features.json` (nach Importer-Regel entfernt, wenn näher als Geräteradius + 0,7 m); der Platz hat keinen Zaun. Straßenmöbel des Importers (`props`) und Wege/Ufermauer außerhalb sind **nicht** modelliert (nördlich/östlich der Linie liegt nur Boden und Wiese).

## Methode (v2)
1. **Trickbank** (`src/TrickLab.cs`): jeder Trick wird in einem freien Geradeausflug gegen den Kern gesucht (Zufalls- und Lokalsuche, 400 - 4000 Läufe je Trick), Zielgrößen: Drehwinkel (360 / 180 Grad), Höhenverlust, Kreisradius, Ausgangshöhe und -neigung. Parameter (Stickausschläge, Zeiten, Gaspunkte) stehen in `src/Lines2.cs` (`Tricks`). Der Kern wurde nicht geändert.
2. **Einsetzen** (`src/Builder.cs`): die aufgezeichnete Bahn wird in die Wegpunkt-Sollbahn gesetzt (Einstiegspunkt, Kursrichtung, Streckenstück vor/nach dem Trick); `Reference.cs` baut Spline und Tempoprofil, `Pilot.cs` fliegt die Strecken zwischen den Tricks (geometrischer Bahnregler), die Tricks selbst laufen als Handfenster mit den gesuchten Sticks.
3. **Ausrichtung des Powerloops** auf den Balken (`Test.AlignP2`): bis zu 6 Läufe, die den angepassten Kreis auf den Balken + 0,6 m schieben (Mittelpunktfehler < 3 cm).
4. **Prüfen** (`Check`, `Sauber`, `Test`).

**Erkenntnisse zum Kern:** Eine 360-Grad-Rolle in Vorwärtsflug hat mittleren Schub null; mit Gas-Staffelung (hoch zu Beginn, abschalten in der Mitte, Stoß am Ende) sinkt der Höhenverlust auf 0,17 m bei 6 m/s (v1: 1,5 m). Höhere Maximalraten (RATEMAX 900/1100) brachten keinen großen Gewinn. Der Powerloop braucht R >= ca. 1,3 - 1,8 m bei 4 - 5 m/s. Der Split-S kommt auf 178 Grad Rückenlage relativ zum Einstieg (zur Weltsenkrechten wegen der Vorlage von ca. 26 Grad nur 154 Grad). **Stationärer Rückenflug ist physikalisch nicht möglich** (Schub zeigt nach unten): "Rückenflug-Passage" gibt es nur als Bogen (Powerloop-Scheitel, Split-S).

## Kameravorschlag (für den Kamera-Agenten)
**FPV-Sicht (Hauptbild, beide Linien):** Kamerakippung 30 - 35 Grad (Kamera = Körper-Quaternion * Rotation um x um -32 Grad, Blick nach oben; Preset-Wert 18 Grad ist zu flach für die 5 - 7 m/s), größtes Sichtfeld (Unity vertikal 100 - 105 Grad; Preset 110 Grad ist der Mindestwert), starke Randverzerrung/Fischauge falls verfügbar, Bewegungsunschärfe an (ca. 180 Grad Verschlusswinkel), matte Farben, kein Schwenk-Stabilisator, Position = `cam_x..z`.

**Verfolger** (nur kurze Einschübe 1,5 - 3 s, Mindestabstand 0,5 m zu festen Objekten; Anteil der Zeit, in der die relativ zur Flugrichtung versetzte Kamera unter 50 cm läge, aus `out/kamera_*_v2.txt`):
| Verfolger | P2 | P1 |
|---|---|---|
| hinten 1,6 m / 0,45 m über | 5 % (Rutsche, Sek. 0-2, 6, 9, 20) | 3 % (nur Sek. 19, Rutsche) |
| hinten-oben 2,4 m / 1,2 m über | 4 % | 2 % (Sek. 19, Rutsche) |
| hinten-hoch 3,0 m / 2,0 m über | 6 % (Baumkrone um 7 s) | **0 %** |
| seitlich rechts 1,8 m | 0 % (knappe Stelle 50 cm Schaukelbein) | **0 %** |
| seitlich links 1,8 m | 14 % (Bäume) | **0 %** |
Empfehlung: P1 jeder Verfolger außer in Sekunde 19 (Rutsche; dort "hinten-hoch" 3,0 m / 2,0 m: 58 cm); P2 nur "hinten-oben" auf freien Strecken, Schaukelbereich (Sek. 6 - 10) und Tunnel feste Standpunkte, seitlich links nicht.

**Feste Standpunkte** je Element (automatisch gewählt: >= 0,8 m zu festen Objekten und Boden, >= 1,2 m zur Bahn im Fenster +-0,5 s; Weltkoordinaten, y absolut):

**P2:**
| Element | t (s) | Kamera (x, y, z) | Blick auf | Abstand Objekt / Bahn |
|---|---|---|---|---|
| Plattformtunnel | 1.3 - 1.6 | (-383.40, 8.47, -216.40) | (-379.06, 6.88, -217.57) | 220 cm (Boden) / 4.4 m |
| Bogen um die Baeume | 2.1 - 3.2 | (-371.51, 8.62, -222.32) | (-375.85, 7.20, -221.16) | 209 cm (Baumkrone) / 4.1 m |
| Powerloop um den Schaukelbalken | 6.2 - 8.8 | (-357.67, 10.86, -213.57) | (-358.84, 11.12, -217.92) | 307 cm (Baumkrone) / 4.3 m |
| Rolle 360 Grad | 9.7 - 10.8 | (-352.00, 8.52, -213.76) | (-352.00, 7.84, -218.26) | 220 cm (Boden) / 4.4 m |
| Gier-Snap (Bang) | 11.5 - 12.4 | (-343.30, 8.53, -213.47) | (-343.30, 7.68, -217.97) | 220 cm (Boden) / 4.6 m |
| Split-S | 14.1 - 15.2 | (-327.28, 9.46, -215.83) | (-330.47, 9.72, -219.01) | 287 cm (Baumkrone) / 4.5 m |
| Frontflip | 16.6 - 17.6 | (-340.95, 8.61, -215.82) | (-342.11, 7.72, -220.16) | 220 cm (Boden) / 4.4 m |
| Dive mit Abfangbogen | 18.6 - 19.7 | (-352.18, 8.53, -214.29) | (-351.02, 8.01, -218.64) | 220 cm (Boden) / 4.1 m |
| Durchflug Kettenluecke | 20.2 - 20.9 | (-356.55, 8.48, -214.07) | (-358.80, 7.19, -217.97) | 220 cm (Boden) / 4.1 m |
| Stall (Hover-Pause) | 22.6 - 22.8 | (-360.63, 8.46, -214.61) | (-364.98, 7.79, -215.77) | 220 cm (Boden) / 4.2 m |

**P1:**
| Element | t (s) | Kamera (x, y, z) | Blick auf | Abstand Objekt / Bahn |
|---|---|---|---|---|
| Stumpf-Slalom | 0.5 - 2.4 | (-173.25, 7.00, -144.08) | (-176.43, 5.55, -147.26) | 220 cm (Boden) / 4.7 m |
| Rolle 360 Grad | 3.3 - 4.1 | (-185.74, 7.15, -141.76) | (-187.99, 6.30, -145.66) | 220 cm (Boden) / 4.3 m |
| Gier-Snap (Bang) | 4.8 - 6.1 | (-194.50, 6.94, -141.73) | (-196.75, 6.15, -145.62) | 220 cm (Boden) / 4.3 m |
| Ringsitz-Kehre und Huegel-Ueberflug | 7.4 - 9.7 | (-202.99, 6.98, -155.63) | (-198.49, 5.75, -155.63) | 213 cm (Baumstumpf) / 4.2 m |
| Split-S ueber dem Becken | 11.6 - 12.7 | (-183.77, 7.60, -144.57) | (-188.12, 7.86, -145.74) | 260 cm (Baumstumpf) / 4.3 m |
| Backflip | 14.5 - 15.4 | (-183.09, 7.17, -157.33) | (-187.59, 6.51, -157.33) | 220 cm (Boden) / 4.5 m |
| Dive an der Rutsche | 17.6 - 19.8 | (-175.74, 7.29, -155.13) | (-173.49, 7.55, -159.03) | 233 cm (Boden) / 4.4 m |

Brennweite: Totale 24 - 35 mm Kleinbild (FOV 60 - 75 Grad), mitschwenken; die Standpunkte sind für das Fenster des jeweiligen Elements gedacht (nicht für die ganze Linie).

---
## Anhang: Version 1 (ersetzt)
### Linie `p2_schaukel` (v1) (Zeit ab Videobeginn)
| t (s) | Element | Daten (aus der Simulation) |
|---|---|---|
| 0 - 1,4 | Federwippe umfliegen (West/Nord) | 0,7 m hoch, 29 cm Abstand zur Wippe |
| 2,5 - 2,8 | **Durchflug unter der Rutschenplattform** (Nord nach Süd) | 0,55 m hoch, knapp 10 cm (Props) / 15 cm (Linse) zum Pfosten: engste Stelle |
| 3 - 5 | Bogen um zwei Bäume, nach Osten | 0,6 - 1,5 m hoch, Stämme >= 0,8 m |
| 5,7 - 6,6 | **Bang: Gier-Snap 360 Grad** im Anflug | netto 369 Grad in 0,9 s, 1,5 m hoch |
| 7,7 - 10,0 | **Powerloop um den Schaukelbalken** | Kreis in der Ebene durch die Balkenmitte, Radius 1,3 - 1,7 m (Plan 1,8), Scheitel y=10,84 (2,1 m über dem Balken, 4,5 m über Boden), 4,1 - 4,5 m/s, Querabweichung < 9 cm, 14 cm zur Kette |
| 10 - 12,5 | Hop nach Osten auf 4,4 m | |
| 12,5 - 13,7 | **Split-S**: Halbrolle (Schräglage 146 Grad, nicht ganz 180) und Zug nach unten | Start 4,3 m, Ausgang 1,1 m Richtung Westen, 3,4 - 5,1 m/s |
| 15,6 - 16,5 | **Durchflug durch die Mittellücke der Schaukel** (zwischen den Ketten) nach Westen | 0,8 m hoch, Querabweichung < 4 cm, 20 cm zu den Ketten |
| 16,9 - 18,9 | Kehre nach Norden (Rechtskurve, Gier-Snap-Stil) | |
| 19,6 - 21,2 | Ausgang tief nach Osten, steigend (Richtung Denkmal/Rheinufer) | 0,7 - 2 m |

Geschwindigkeit 3,0 - 5,8 m/s (Mittel 4,6). Das ist langsamer als die 5 - 8 m/s der Stilreferenz (dort Schätzung aus Einzelbildern); die Whoop-Physik ist es nicht, die Schleife und die Rolle sind enger bei ca. 4,5 m/s. Höhen 0,6 - 1,5 m außer Powerloop, Hop und Split-S (die Figuren brauchen Höhe). Länge 21 s (Ziel 15 - 20 s): der Schnitt kann vorn oder hinten kürzen.

**Abweichungen von Stilreferenz und Auftrag (ehrlich):** Invertierte Passagen nur im Powerloop-Scheitel und im Split-S; Durchgänge durch Öffnungen gibt P2 nur als Plattformtunnel und Kettenlücke; Spiegelung über Wasser entfällt (P2 hat kein Wasser); nach der Referenz wäre mehr Roll-/Gierwechsel möglich, das Pilotenmodell fliegt aber ruhiger. Der Powerloop ist ein geschlossener Kreis um die Schaukel, kein Zusatzflug.

