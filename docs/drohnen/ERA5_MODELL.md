# ERA 5 O4 MEPS: Blender-Modell, Spielmodell und Flugprofil

Stand 13.12.2026. Zusätzliche Drohne im Simulator, die bestehende „ERA 5“ (`era5`, prozedural) bleibt unverändert.

| | |
|---|---|
| Preset | `Presets.Era5Meps()`, id `era5meps`, Name „ERA 5 O4 MEPS (5" Freestyle)“, **Slot 6, Taste 6** |
| Teile-Bibliothek | Klasse `era5meps`: Motoren SZ2207 1750KV / 1950KV / alter ERA-Motor, Props SZ5145 / SZ4942 / 5.1x4.3, Akkus 6S 1300/1100/1500 |
| Spielmodell | `unity/FPVSim/Assets/FPVSim/Art/Drones/Era5/Resources/Drones/era5meps/` (FBX, `era5meps_model.json`, Texturen) |
| Mastermodell, Export | `tools/drohnen/era5/export/` (BLEND mit Texturen, FBX, GLB, Physikprofil) |
| Skripte | `tools/drohnen/era5/` (`build_era5.py` baut den Master, `export_game.py` das Spielmodell, `render_views.py` die Kontrollbilder, `compare.py` den Fotovergleich, `physics_fit.py` das Flugprofil) |
| Kontrollbilder | `tools/drohnen/era5/out/views/` |

**Markenzeichen vor einer Veröffentlichung entfernen.** Auf Wunsch des Nutzers trägt das Modell nachgebildete Original-Aufdrucke
als selbst gezeichnete Vektor-Decals: MEPS-Schriftzug, „SZ2207“, „II KV1750“ und Prüfzeichen auf den Motorglocken
(`motor_bell_decal.png`, im Spiel `motor_bell_albedo.png`), dji-Zeichen, „O4 AIR UNIT PRO“, Kamera- und Antennenaufdrucke
(`o4_labels.png`, im Spiel `o4_labels_rgba.png`). Es sind keine Logodateien der Hersteller, sondern nachgesetzte Schrift und
Formen. Ein „SPACE“-Schriftzug ist nicht aufgebracht: Auf den Produktbildern der V2 ist er auf der Glocke nicht zu sehen. Vor jeder
Veröffentlichung oder Weitergabe des Simulators müssen diese Decals durch neutrale ersetzt werden (`bell_decal()` und
`o4_labels()` in `tools/drohnen/era5/make_textures.py` ohne Text erzeugen, dann Master und Spielmodell neu bauen) und der
Anzeigename ohne Marken gewählt werden. Gleiches gilt für
die STL-Teile von itsFPV (Lizenz CC BY-NC-SA 4.0, nicht kommerziell, siehe `tools/drohnen/era5/stl/LIZENZ.md`).

## Quellen

| Quelle | Inhalt |
|---|---|
| itsfpv.de, Produktseite ERA 5 Frame Kit O4, Downloads und Aufbauanleitung `ERA_Assembly_Guide.pdf` | 225 mm, Compressed X, Arme 6 mm T700, Bodenplatte vorn 2,5 mm / hinten 2 mm T800, Top 2 mm, 20-mm-Abstandshalter 7075, Lagenfolge, STL der Druckteile |
| MEPS SZ2207 (mepsking.shop leitet auf fpvware.com/sz2207-fpv-brushless-motor-for-5inch-racing-drone.html um), Massbild und Testtabellen | V2-Daten und Schubtabellen 1750KV/1950KV (siehe unten) |
| dji.com O4 Air Unit (Pro) Spezifikationen | Sendemodul 33,5 x 33,5 x 13 mm, Kamera 25,55 x 20 x 23,3 mm, 32 g, Antennen, Koax |
| Vier Fotos des Nutzers (Unterseite und Schrägansicht aus dem Shop, eigener Aufbau auf Holzboden, Top-Platte nah) | Umrisse, Lage der Bauteile, Passpunkte für den Vergleich; nur angesehen, nicht im Repo, nicht als Textur |
| MEPS-Produktbilder (Glocke von oben, Schräg mit Schrift) | Form der Glocke, Schriftlage |

Die Fotos zeigen das Rahmenkit mit T-Motoren (Shop) bzw. andere Motoren und pinke TPU-Teile (Nutzeraufbau). Nach Vorgabe haben
die MEPS-Referenzen Vorrang, gebaut sind schwarze Schutzteile und schwarze Gurte.

## Motorversion: V2

Gebaut ist die **SZ2207 V2**, keine Mischung mit V1. Gründe: Das aktuelle Produktbild zeigt das „II“ neben KV1750, die einteilige
Glocke („Uni-Bell“) mit acht verzweigten Speichen und den verstärkten Sockel; nur für V2 gibt es auf der Herstellerseite ein
vollständiges Massbild und die Schubtabellen. Die V1-Werte der Nutzervorgabe (31,5 mm, 34 g, 20 AWG, 72 mΩ) sind deshalb nicht
verwendet. V2: Glocke 28,93 mm, Gesamthöhe 32 mm, Sockel bis Glockenoberkante 19,8 mm, Welle M5 mit 7 mm Gewinde, Lochkreis 16 mm,
12N14P, 24 AWG, 160 mm Kabel, 35 g; 1750KV 71 mΩ, Spitze 34,7 A; 1950KV 64 mΩ, Spitze 41,7 A.

## Masse (Modell in mm, X rechts, Y vorn, Z oben, z = 0 Unterseite der vorderen Bodenplatte)

| Mass | Wert | Herkunft |
|---|---|---|
| Motorabstand diagonal | 224,2 mm (Achsen ±77 / ±81,5) | belegt 225 mm; Aufteilung auf X/Y aus Foto gemessen |
| Armdicke | 6 mm | belegt |
| Bodenplatte vorn / hinten / Top | 2,5 / 2 / 2 mm | belegt |
| Abstandshalter | 20 mm, M3 | belegt |
| Lagen z | Boden vorn 0..2,5, Arme 2,5..8,5, Boden hinten 8,5..10,5, Top 30,5..32,5 | belegt (Reihenfolge Aufbauanleitung) |
| Umrisse Platten und Arme | Kontur, Fenster, Fasen | aus Foto gemessen, ±1,5 mm |
| Armlänge Motorachse bis Armende | 92 mm | aus Foto gemessen (Massstab Lochbild 16 mm) |
| Stack-Löcher | 30,5 mm | belegt |
| O4-Lochbild | 25,5 mm | belegt |
| Abstandshalter-Lage | vorn ±16,5 / y −24, hinten ±13 / y −70 | geschätzt; hinten an den Lochabstand des Original-Antennenhalters (26 mm, STL) angepasst |
| Kamerakäfig | y 42,5..78,7, z 2,5..33,7 | aus Foto gemessen, Form vereinfacht (siehe Grenzen) |
| Kufen, Kameraeinlagen, Antennenhalter | Originalgeometrie | belegt (STL des Herstellers) |
| Motor V2 | siehe oben | belegt |
| Glockenkante über Sockel, Ringnuten, Schrifthöhe | 3,6 mm; 13,0 / 13,55 mm; 3,3 mm | aus Foto gemessen ±0,3 mm |
| Statorbleche, Windungen, Lager, innere Höhen | 20 Bleche, 3 Lagen je Zahn | geschätzt (nicht sichtbar) |
| Propeller SZ5145 | 129,5 mm, Steigung 4,5", 3 Blatt | belegt; Blattform, Profil, Dicke geschätzt |
| O4 Air Unit Pro | 33,5 x 33,5 x 13 mm, Kamera 25,55 x 20 x 23,3 mm, Antennen 110 mm | belegt; Kühlrippen, Anschlüsse aus Bildern geschätzt |
| FC/ESC-Stack | 30,5 mm, F7 + 60-A-4in1 | Beispiel-Stack, Bauteile geschätzt |
| ELRS-Empfänger | 11 x 18 mm mit T-Antenne | geschätzt |
| Akku 6S 1300 | 75 x 35 x 38 mm, 210 g | geschätzt (typische Werte) |
| Gurte | 2 x 20 mm Klett mit Metallschnalle | geschätzt |
| Kameraneigung | 25° (einstellbar) | Vorgabe |

## Mastermodell

`build_era5.py` (bpy 5.3, Cycles) baut alles aus Skripten: Platten und Arme als Konturen mit Fase, Lagenstruktur an den
Schnittkanten (eigenes Material), Carbon-Köperbindung als prozedurale 2K-Kachel mit Normal- und Rauheitskarte, Motoren
(Glocke als Distanzfeld mit 8 verzweigten Speichen, Kordelrand, Ringnuten, Decal-Schrift; 12 Statorzähne mit echter
Drahtwendel; 14 Magnete; Lager; hohle Welle mit 3D-Gewinde; Sicherungsschraube; Sockel mit M3-Augen; 3 Motorlitzen mit
Schrumpfschlauch), 4 Schrauben M3 je Motor, Propeller mit Verwindung und echtem Profil (CW und CCW gespiegelt), O4-Kamera mit
mehrstufigem Objektivring und gewölbtem Glas, Sendemodul mit Kühlrippen, USB-C, Kartenschlitz, Koax und zwei Antennen im
Original-Halter, Stack mit Bauteilen, ELRS-Empfänger, XT60, Kondensator, Akku mit Zellen, Schrumpffolie, Balancer, zwei Gurte,
Akkupad, Kabelschutz, Kufen, Schrauben, Muttern. 8,37 Mio. Dreiecke sichtbar, Aufbau etwa 2 min. Am Ende dreht `fix_winding()` alle geschlossenen Teile um,
deren Flächen nach innen zeigen (vorzeichenbehaftetes Volumen negativ); Unity zeichnet nur Vorderseiten, sonst wären z. B. die
Glocken durchsichtig. Die Magnete werden für das Spielmodell um 6 % zur Achse hin verkleinert, damit sie nach dem Ausdünnen
nicht durch die Glocke stechen.

Hierarchie nach Abschnitt 12 der Vorgabe (Wurzel `ERA_5_O4_MEPS_Root`, Gruppen Frame, Carbon_TopPlate, Carbon_BottomPlate_Front,
Carbon_BottomPlate_Rear, Carbon_Interlock, Arm_XX, Camera_Cage, DJI_O4_Camera, DJI_O4_AirUnit, MEPS_SZ2207_XX mit Motor_Bell_XX und
Motor_Stator_XX, Propeller_XX (Drehpunkt auf der Welle), FlightController, ESC, Receiver, Battery, Battery_Straps, Antennas,
Wiring, Motor_Protectors, Hardware, FPV_Camera_Pivot, Physics_Colliders, Center_Of_Mass).

Texturen des Masters: Carbon 2048² (Albedo, Normal, Rauheit, kachelt etwa 30 mm, damit wirkt es wie 8K auf der Platte),
Schnittkante 1024², Motor-Decal 8192 x 1442, O4-Aufdrucke 2048², Platinen 2048², Gurte/Pad/Klett 1024², Kupfer/TPU/Korn 512².

## Spielmodell (Unity)

`export_game.py` macht daraus das Spielmodell in Metern: Wurzel `ERA_5_O4_MEPS` mit Achsmarken, je Baugruppe vier Stufen `_L0`..`_L3`,
`Propeller_XX` als Drehpunkt mit `_Hub` (Glocke, Magnete, Welle, Mutter: dreht immer mit), `_Blades`, `_Broken`, `_Blur`
(Scheibe mit Unschärfe-Textur), feststehende Statoren `MEPS_SZ2207_XX`, `FPV_Camera_Pivot` mit Linse `FPV_Camera`, Risse,
`Collider_*` (eigene einfache Formen, im Spiel unsichtbar), `Center_Of_Mass`.

| Stufe | Dreiecke (ohne gebrochene Props) | Umschalten (Bildhöhe) |
|---|---|---|
| Master | 8 367 407 | – |
| LOD0 | 412 553 | ab 30 % |
| LOD1 | 120 576 | 10 % |
| LOD2 | 32 745 | 3 % |
| LOD3 | 9 480 | 0,4 % |

Texturen im Spiel: Carbon 2048² (Albedo, Normal, Maske), Motorglocke 4096 x 1024 (Albedo mit Schrift, Maske), Rest 512..2048,
Mipmaps, Anisotropie 4, URP/Lit, GPU-Instancing an. FBX 33 MB (trianguliert), GLB 36 MB, Master-Blend 57 MB. Der Unity-Import läuft über den gemeinsamen Lader
der Blender-Drohnen (`BlenderDroneModel`, `DroneRig.Blender.cs`, `Editor/BlenderDroneAssets.cs`), der jetzt bis zu vier
LOD-Stufen, mitdrehende `_Hub`-Teile und unsichtbare `Collider*` kennt. Ein eigenes `.prefab` gibt es nicht: Das FBX ist das
Modell-Prefab, `DroneRig` setzt es zur Laufzeit zusammen (Ecken, Schaden, Propeller-Unschärfe, Kamera). Fehlt das Modell oder
ist `DroneRig.UseBlenderModels` aus, baut das Spiel die alte prozedurale ERA (Fallback).

FPV-Kamera: Linse im Modell 74,8 mm vor und 20,8 mm über dem Ursprung des Körpers (Ursprung 0,2 x Höhe über der Unterkante);
das Preset nutzt genau diese Werte. Die Neigung im Menü dreht `FPV_Camera_Pivot` um die Kameraachse.

## Flugprofil

Eigenes Profil, nicht von T-Motor oder einer anderen Drohne übernommen. Grundlage sind die MEPS-Testtabellen (25,2 V,
Propeller SZ5145, Gas 10..100 %):

| Gas % | 10 | 20 | 30 | 40 | 50 | 60 | 70 | 80 | 90 | 100 |
|---|---|---|---|---|---|---|---|---|---|---|
| 1750KV Schub g | 25,6 | 105,9 | 238,5 | 413,5 | 597,5 | 809,5 | 1055,4 | 1286,9 | 1478,7 | 1638,7 |
| 1950KV Schub g | 34,9 | 143,8 | 324,5 | 532,3 | 755,6 | 1024,7 | 1279,5 | 1495,0 | 1655,3 | 1778,5 |

(alle Zwischenwerte, Drehzahlen und Ströme in `export/physics_era5meps.json`; zusätzlich SZ4942: 1480 g bei 31 480 U/min, 33,3 A.)

`physics_fit.py` passt das Motormodell des Simulators (`QuadDynamics.SteadyThrust`: Spannung, wirksamer Widerstand,
Leerlaufstrom, Strombegrenzung; Schub kT·ω², Moment kQ·ω²) an die Tabellen an. Der Tabellenstrom ist Akkustrom, also
Phasenstrom mal Tastgrad. Ergebnis:

| | ct | cp | R wirksam | I0 | Imax | grösster Fehler ab 30 % Gas |
|---|---|---|---|---|---|---|
| 1750KV | 0,1829 | 0,1025 | 0,1655 Ω | 1,35 A | 35,4 A | Schub 7 %, Drehzahl 7,7 % |
| 1950KV | (Prop gleich) | | 0,1107 Ω | 2,0 A | 41,9 A | Schub 11,4 %, Drehzahl 8 % |

Der wirksame Widerstand ist grösser als der Datenblattwert (71 / 64 mΩ), weil er ESC, Kabel und Akku-Innenwiderstand der Messung
mit abbildet. Unter 30 % Gas liegt der Fehler höher (kleine Absolutwerte).

Massenbilanz (Summe 590,9 g, ohne Akku 380,9 g): Motoren 4 x 35 g und O4 Air Unit Pro 32 g belegt; Rahmen 128 g, Käfig und
TPU 14 g, Props 18,4 g, Stack 20 g, Empfänger 1,5 g, Kabel/XT60/Kondensator 18 g, Gurte und Pad 9 g, Akku 210 g geschätzt.
Daraus: Schwerpunkt (0 / −6,4 / 27,9) mm, Trägheit Nick 1,91e-3, Gier 2,77e-3, Roll 1,34e-3 kg m², Rotor 5,7e-6 kg m².
Schwebegas 19,1 % (thrMid/thrHover 19), Schub/Gewicht etwa 11. Raten Actual 7/67/0, PIDs wie Betaflight 4.5 Standard für 5".
Luftwiderstand, Propwash, Spannungseinbruch, Bremsen und Kollision rechnet der vorhandene Simulator für alle Drohnen gleich.

Tests: `unity/CoreTests` (`dotnet test`, Era5MepsTests: Slot, Schub gegen Tabelle 1750KV ±8 % und 1950KV ±12 %, Schwebegas,
Gewicht, Diagonale, Schweben mit Spannungseinbruch, alte ERA unverändert) und Unity-EditMode `Tests/EditMode/Unity/Era5MepsModelTests.cs`
(Dateien, vier LOD-Stufen, Dreiecksbudget, Massstab, Unterkante, mitdrehende Glocken, Linse, Schaden, Fallback).

## Fotovergleich

`compare.py pnp` bestimmt die Kamera je Nutzerfoto aus 6 bis 9 von Hand abgelesenen Passpunkten (Motorwellen, Glocken,
Schrauben der Top-Platte, Linse, Plattenspitze), `render` rendert das Modell mit dieser Kamera, `iou` vergleicht die Silhouetten.
Die Fotos 1, 3, 4 zeigen das Kit mit anderen Motoren, ohne Akku und Propeller; dafür wird das Modell ohne Propeller, Akku und
Kabel gerendert. Ergebnis (Bilder `out/views/perspektive_nutzerN.jpg`, `overlay_nutzerN.jpg` mit dem Foto-Umriss in Rot):

| Foto | Passpunkt-Rest | Silhouetten-IoU |
|---|---|---|
| 1 Unterseite | 17,7 px | 0,69 |
| 2 Nutzeraufbau | 36,6 px | 0,50 |
| 3 Schräg vorn oben | 11,4 px | 0,66 |
| 4 Top-Platte nah | 11,4 px | 0,55 |

Ein Vorher-Wert für das alte prozedurale Modell mit derselben Kamera wurde nicht gemessen (das alte Modell existiert nur in
Unity, die Kameras dieses Vergleichs nur in Blender). Die IoU-Werte sind durch die anderen Motoren, die fehlenden Propeller
(Foto 2), die grobe Hintergrundtrennung im Holzbodenfoto und die Antennen verzerrt; sie zeigen grosse Abweichungen, nicht
Millimeter.

## Prüfung auf dem Mac

Eigene Arbeitskopie `era5`, Unity 6.3 im Batch-Modus, Testbau `Build/era5/FPV Sim Koblenz.app` (gut 1 GB), Fotos über
`-photowiese -photoviews drohne_erameps_*` (Tag, Nacht und dieselben Blicke mit `-prozedural` als Vergleich zur alten ERA),
Bilder in `photos_era5_rN/small`. Unity-EditMode-Tests: 267 von 267 grün (Runden r2 und r3; r3 mit dem triangulierten FBX, keine verworfenen Vielecke mehr). Die erste Runde zeigte durchsichtige
Glocken (Dreiecksrichtung, siehe oben); seit r2 sind Glocken, Schrift und Statoren deckend. Leistung bei Qualität 2,
1440 x 900, 60 s Wiese, Slot 6: neues Modell 127 / 114 FPS, alte prozedurale ERA 128 / 110 FPS (je zwei Läufe), GPU je etwa
11 ms. Das Modell kostet also keine messbare Bildrate. Das FPV-Bild zeigt links und rechts die Propellerspitzen wie bei einer
echten O4 mit Hochneigung; der Käfig verdeckt nichts.

## Grenzen und nicht Originalgetreues

- **Kamerakäfig:** kantiger als das Original. Der echte Käfig ist ein hoher, rundlicher Spritzguss mit Seitenwangen und
  TPU-Einlagen; im Modell ein abgerundeter Kasten mit den Original-TPU-Einlagen. Gut sichtbar im Vergleich mit Foto 3.
- **Top-Platte:** im Original ohne Gurtschlitze, hinten mit grossen Dreiecksfenstern und einem Pad bis an den Rand; im Modell
  vier Gurtschlitze, ein X-Fenster hinten und ein kleineres Pad (Foto 4).
- **Antennen:** die O4-Antennen sind flexible Stäbe mit Kappe; im Foto des Kits sind kürzere, steife Antennen montiert.
- **Plattenumrisse** und Armlänge sind aus Fotos nachgezeichnet (±1,5 mm), keine Herstellerzeichnung gefunden.
- **Motoren:** Aussenform und Schrift nach Produktfotos und Massbild; Innenleben (Bleche, Windungszahl, Lager) geschätzt.
- **Elektronik:** Stack, Empfänger und Bauteile sind ein plausibler Beispielaufbau, keine bestimmten Produkte.
- **Propeller:** Blattform, Profil und Dicke geschätzt; Durchmesser und Steigung belegt.
- **Physik:** Schwerpunkt wird berechnet und im Modell markiert, aber der Simulator rechnet mit dem Schwerpunkt in der
  Körpermitte (`Body.centerOfMass = 0` für alle Drohnen). Die Propellerdrehrichtung ist „props in“ wie bei allen Drohnen des Spiels.
- **Rahmengewicht** ist geschätzt (keine Herstellerangabe für die O4-Ausführung).
