# Freestyle 5" Neon (HD): Blender-Modell, Spielmodell und Flugprofil

Stand 13.12.2026. Zusätzliche Drohne im Simulator (Vorbild und Arbeitsname siehe `NAMEN.md`); die ältere prozedurale
„Freestyle 5\" Carbon“ (`era5`) bleibt unverändert.

| | |
|---|---|
| Preset | `Presets.Era5Meps()`, id `era5meps`, Name „Freestyle 5" Neon (HD)“, **Slot 6, Taste 6** |
| Teile-Bibliothek | Klasse `era5meps`: Motoren 2207 1750KV / 1950KV / alter Motor, Props 5.1x4.5x3 / 4.9x4.2x3 / 5.1x4.3, Akkus 6S 1300/1100/1500 |
| Spielmodell | `unity/FPVSim/Assets/FPVSim/Art/Drones/Era5/Resources/Drones/era5meps/` (FBX, `era5meps_model.json`, Texturen) |
| Mastermodell, Export | `tools/drohnen/era5/export/` (BLEND mit Texturen, FBX, GLB, Physikprofil) |
| Skripte | `tools/drohnen/era5/` (`build_era5.py` baut den Master, `export_game.py` das Spielmodell, `render_views.py` die Kontrollbilder, `compare.py` den Fotovergleich, `physics_fit.py` das Flugprofil) |
| Kontrollbilder | `tools/drohnen/era5/out/views/` |

**Neutral, ohne Marken und ohne fremde Druckteile.** Seit 13.12.2026 trägt das Modell keine Hersteller- oder Produktnamen mehr:
Motorglocken „2207“ / „1750KV“ und eine eigene Strichmarke (drei schräge Balken) statt Logo und Typenschrift
(`bell_decal()`), Videosender „HD VTX“, „5.8GHz 1080p“, Kamera „1/1.3 F2.8“ und „ANTENNA“ mit Pfeil statt Hersteller-Zeichen
(`vtx_labels()`, im Spiel `vtx_labels_rgba.png`), Antennenkappen glatt. Die nicht kommerziell lizenzierten STL-Teile des
Rahmenherstellers (CC BY-NC-SA: Kufen, Kamera-Einlagen, Antennenhalter, Kabelhalter) sind aus Repo und Unity entfernt und durch
eigene Konstruktionen ersetzt (Form nach Fotos, nicht nachgezeichnet): Kufe als Rosette (`skid()`), rundes TPU-Lager in der
Käfigwange (`tpu_bearing()`), Antennenhalter mit zwei Rohrstutzen auf den hinteren Schrauben (`antenna_holder_sdf()`), Kamerakäfig
(`cage_sdf_factory()`). Knotennamen im Modell sind neutral (`Freestyle5`, `Motor2207_XX`, `HD_Camera`, `HD_VTX`,
`VTX_Antenna_X`). Ältere Stände in der Git-Geschichte enthalten die alten Aufdrucke und STL-Ableitungen noch.

## Quellen

| Quelle | Inhalt |
|---|---|
| Produktseite und Aufbauanleitung des Rahmenherstellers (Vorbild siehe `NAMEN.md`) | 225 mm, Compressed X, Arme 6 mm T700, Bodenplatte vorn 2,5 mm / hinten 2 mm T800, Top 2 mm, 20-mm-Abstandshalter 7075, Lagenfolge (die STL der Druckteile werden nicht mehr benutzt) |
| Herstellerseite des Motors (fpvware.com/sz2207-fpv-brushless-motor-for-5inch-racing-drone.html), Massbild und Testtabellen | V2-Daten und Schubtabellen 1750KV/1950KV (siehe unten) |
| Datenblatt des HD-Videosystems | Sendemodul 33,5 x 33,5 x 13 mm, Kamera 25,55 x 20 x 23,3 mm, 32 g, Antennen, Koax |
| Vier Fotos des Nutzers (Unterseite und Schrägansicht aus dem Shop, eigener Aufbau auf Holzboden, Top-Platte nah) | Umrisse, Lage der Bauteile, Passpunkte für den Vergleich; nur angesehen, nicht im Repo, nicht als Textur |
| Produktbilder des Motors (Glocke von oben, schräg) | Form der Glocke |

Die Fotos zeigen das Rahmenkit mit anderen Motoren (Shop) bzw. pinke TPU-Teile (Nutzeraufbau). Nach Vorgabe haben die
Motor-Referenzen Vorrang, gebaut sind schwarze Schutzteile und schwarze Gurte.

## Motorversion: V2

Gebaut ist die **2207 V2**, keine Mischung mit V1. Gründe: Das aktuelle Produktbild zeigt das „II“ neben KV1750, die einteilige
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
| VTX-Lochbild | 25,5 mm | belegt |
| Abstandshalter-Lage | vorn ±16,5 / y −24, hinten ±13 / y −70 | geschätzt (hinten 26 mm, aus Foto) |
| Kamerakäfig | 30 mm breit (vorher 34), y 42,5..78,7, z 2,5..34,6, Kanten r 5, Dach gewölbt (r 24) | Hülle aus Foto gemessen, Form eigene Konstruktion |
| Kufen, Kameralager, Antennenhalter | Kufe Rosette 26 mm, 8,5 mm hoch; Lager 11,8 mm; Halter mit Stutzen 6,2 mm | eigene Konstruktion, Grösse nach Foto geschätzt |
| Arme | 12,8 mm an der Wurzel, 8,6 mm schmalste Stelle, Kabelbinderschlitz, zwei Taschen, Motoraufnahme rund | aus Foto gemessen ±1 mm |
| Deckplatte | ohne Gurtschlitze, hinten ein grosses und zwei seitliche Dreiecksfenster, Pad bis 1,6 mm an den Rand | aus Foto 4 gemessen ±1,5 mm |
| Antennen | steif, Schaft 3,4 x 50 mm, glatte Kappe 11,2 x 20 mm, V-förmig nach hinten oben | aus Foto 3 geschätzt |
| Motor V2 | siehe oben | belegt |
| Glockenkante über Sockel, Ringnuten, Schrifthöhe | 3,6 mm; 13,0 / 13,55 mm; 3,3 mm | aus Foto gemessen ±0,3 mm |
| Statorbleche, Windungen, Lager, innere Höhen | 20 Bleche, 3 Lagen je Zahn | geschätzt (nicht sichtbar) |
| Propeller 5145 | 129,5 mm, Steigung 4,5", 3 Blatt | belegt; Blattform, Profil, Dicke geschätzt |
| HD-Videosender | 33,5 x 33,5 x 13 mm, Kamera 25,55 x 20 x 23,3 mm | belegt; Kühlrippen, Anschlüsse aus Bildern geschätzt |
| FC/ESC-Stack | 30,5 mm, F7 + 60-A-4in1 | Beispiel-Stack, Bauteile geschätzt |
| ELRS-Empfänger | 11 x 18 mm mit T-Antenne | geschätzt |
| Akku 6S 1300 | 75 x 35 x 38 mm, 210 g | geschätzt (typische Werte) |
| Gurte | 2 x 20 mm Klett mit Metallschnalle | geschätzt |
| Kameraneigung | 25° (einstellbar) | Vorgabe |

## Mastermodell

`build_era5.py` (bpy 5.3, Cycles) baut alles aus Skripten: Platten und Arme als Konturen mit Fase, Lagenstruktur an den
Schnittkanten (eigenes Material), Carbon als 3K-Köper 2/2 im Massstab (Faserbündel 1,5 mm, Kachel 12 mm = 8 Bündel) mit
Faserrillen, Normal-, Rauheits- und Richtungskarte (je Bündelrichtung andere Glanzrichtung), Motoren
(Glocke als Distanzfeld mit 8 verzweigten Speichen, Kordelrand, Ringnuten, Decal-Schrift; 12 Statorzähne mit echter
Drahtwendel; 14 Magnete; Lager; hohle Welle mit 3D-Gewinde; Sicherungsschraube; Sockel mit M3-Augen; 3 Motorlitzen mit
Schrumpfschlauch), 4 Schrauben M3 je Motor, Propeller mit Verwindung und echtem Profil (CW und CCW gespiegelt), HD-Kamera mit
mehrstufigem Objektivring und gewölbtem Glas, Sendemodul mit Kühlrippen, USB-C, Kartenschlitz, Koax und zwei steifen Antennen im
eigenen Halter, Stack mit Bauteilen, ELRS-Empfänger, XT60, Kondensator, Akku mit Zellen, Schrumpffolie, Balancer, zwei Gurte,
Akkupad, kurzer Kabelschutz (20 mm, Arm bleibt sichtbar), Kufen, Schrauben, Muttern. 8,26 Mio. Dreiecke sichtbar, Aufbau etwa 2 min. Am Ende dreht `fix_winding()` alle geschlossenen Teile um,
deren Flächen nach innen zeigen (vorzeichenbehaftetes Volumen negativ); Unity zeichnet nur Vorderseiten, sonst wären z. B. die
Glocken durchsichtig. Die Magnete werden für das Spielmodell um 6 % zur Achse hin verkleinert, damit sie nach dem Ausdünnen
nicht durch die Glocke stechen.

Hierarchie nach Abschnitt 12 der Vorgabe (Wurzel `Freestyle5_Root`, Gruppen Frame, Carbon_TopPlate, Carbon_BottomPlate_Front,
Carbon_BottomPlate_Rear, Carbon_Interlock, Arm_XX, Camera_Cage, HD_Camera, HD_VTX, Motor2207_XX mit Motor_Bell_XX und
Motor_Stator_XX, Propeller_XX (Drehpunkt auf der Welle), FlightController, ESC, Receiver, Battery, Battery_Straps, Antennas,
Wiring, Motor_Protectors, Hardware, FPV_Camera_Pivot, Physics_Colliders, Center_Of_Mass).

Texturen des Masters: Carbon 2048² (Albedo, Normal, Rauheit, Maske; kachelt alle 12 mm),
Schnittkante 1024², Motor-Decal 8192 x 1442, VTX-Aufdrucke 2048², Platinen 2048², Gurte/Pad/Klett 1024², Kupfer/TPU/Korn 512².

## Spielmodell (Unity)

`export_game.py` macht daraus das Spielmodell in Metern: Wurzel `Freestyle5` mit Achsmarken, je Baugruppe vier Stufen `_L0`..`_L3`,
`Propeller_XX` als Drehpunkt mit `_Hub` (Glocke, Magnete, Welle, Mutter: dreht immer mit), `_Blades`, `_Broken`, `_Blur`
(Scheibe mit Unschärfe-Textur), feststehende Statoren `Motor2207_XX`, `FPV_Camera_Pivot` mit Linse `FPV_Camera`, Risse,
`Collider_*` (eigene einfache Formen, im Spiel unsichtbar), `Center_Of_Mass`.

| Stufe | Dreiecke (ohne gebrochene Props) | Umschalten (Bildhöhe) |
|---|---|---|
| Master | 8 261 309 | – |
| LOD0 | 247 882 (vorher 412 553) | ab 30 % |
| LOD1 | 99 074 | 10 % |
| LOD2 | 32 526 | 3 % |
| LOD3 | 9 674 | 0,4 % |

LOD0 ist auf 150 000 bis 250 000 Dreiecke begrenzt (Budget je Baugruppe in `export_game.py`: Glocke 16 000, Stator 6 000,
Rahmen 42 000, Elektronik 22 000 ...); die feinen Formen (Köper, Faserrillen, Lagen der Schnittkante, Folienfalten) tragen die
Normal-Maps, die Silhouette bleibt gleich.

Texturen im Spiel: Carbon 2048² (Albedo, Normal, Maske), Motorglocke 4096 x 1024 (Albedo mit Schrift, Maske), Rest 512..2048,
Mipmaps, Anisotropie 4, URP/Lit, GPU-Instancing an. FBX 23 MB (trianguliert), GLB 28 MB, Master-Blend 55 MB. Der Unity-Import läuft über den gemeinsamen Lader
der Blender-Drohnen (`BlenderDroneModel`, `DroneRig.Blender.cs`, `Editor/BlenderDroneAssets.cs`), der jetzt bis zu vier
LOD-Stufen, mitdrehende `_Hub`-Teile und unsichtbare `Collider*` kennt. Ein eigenes `.prefab` gibt es nicht: Das FBX ist das
Modell-Prefab, `DroneRig` setzt es zur Laufzeit zusammen (Ecken, Schaden, Propeller-Unschärfe, Kamera). Fehlt das Modell oder
ist `DroneRig.UseBlenderModels` aus, baut das Spiel die alte prozedurale ERA (Fallback).

FPV-Kamera: Linse im Modell 74,8 mm vor und 20,8 mm über dem Ursprung des Körpers (Ursprung 0,2 x Höhe über der Unterkante);
das Preset nutzt genau diese Werte. Die Neigung im Menü dreht `FPV_Camera_Pivot` um die Kameraachse.

## Flugprofil

Eigenes Profil, nicht von einer anderen Drohne übernommen. Grundlage sind die Testtabellen des Motorherstellers (25,2 V,
Propeller 5145, Gas 10..100 %):

| Gas % | 10 | 20 | 30 | 40 | 50 | 60 | 70 | 80 | 90 | 100 |
|---|---|---|---|---|---|---|---|---|---|---|
| 1750KV Schub g | 25,6 | 105,9 | 238,5 | 413,5 | 597,5 | 809,5 | 1055,4 | 1286,9 | 1478,7 | 1638,7 |
| 1950KV Schub g | 34,9 | 143,8 | 324,5 | 532,3 | 755,6 | 1024,7 | 1279,5 | 1495,0 | 1655,3 | 1778,5 |

(alle Zwischenwerte, Drehzahlen und Ströme in `export/physics_era5meps.json`; zusätzlich 4942: 1480 g bei 31 480 U/min, 33,3 A.)

`physics_fit.py` passt das Motormodell des Simulators (`QuadDynamics.SteadyThrust`: Spannung, wirksamer Widerstand,
Leerlaufstrom, Strombegrenzung; Schub kT·ω², Moment kQ·ω²) an die Tabellen an. Der Tabellenstrom ist Akkustrom, also
Phasenstrom mal Tastgrad. Ergebnis:

| | ct | cp | R wirksam | I0 | Imax | grösster Fehler ab 30 % Gas |
|---|---|---|---|---|---|---|
| 1750KV | 0,1829 | 0,1025 | 0,1655 Ω | 1,35 A | 35,4 A | Schub 7 %, Drehzahl 7,7 % |
| 1950KV | (Prop gleich) | | 0,1107 Ω | 2,0 A | 41,9 A | Schub 11,4 %, Drehzahl 8 % |

Der wirksame Widerstand ist grösser als der Datenblattwert (71 / 64 mΩ), weil er ESC, Kabel und Akku-Innenwiderstand der Messung
mit abbildet. Unter 30 % Gas liegt der Fehler höher (kleine Absolutwerte).

Massenbilanz (Summe 590,9 g, ohne Akku 380,9 g): Motoren 4 x 35 g und HD-Videosender 32 g belegt; Rahmen 128 g, Käfig und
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

| Foto | Passpunkt-Rest | Silhouetten-IoU vorher | nach Neugestaltung (13.12.) |
|---|---|---|---|
| 1 Unterseite | 17,7 px | 0,69 | 0,70 |
| 2 Nutzeraufbau | 36,6 px | 0,50 | 0,48 |
| 3 Schräg vorn oben | 11,4 px | 0,66 | 0,63 |
| 4 Top-Platte nah | 11,4 px | 0,55 | 0,59 |

Foto 4 (Deckplatte, Fenster, Pad, Antennenhalter) passt besser; in Foto 3 sinkt der Wert, weil die neuen steifen Antennen und der
schmalere Käfig andere Flächen belegen als die Kit-Teile im Foto; Foto 2 hat pinke Teile und andere Antennen.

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
echten HD-Kamera mit Hochneigung; der Käfig verdeckt nichts.

Runde 13.12. (neutral, neue Druckteile, LOD0 248k): Vorher-Messung mit der App `Build/era5` (Stand 81aad6e), Hoch, 1440 x 900,
70 s Benchmarkroute, belastet (andere Agenten aktiv): Slot 6 Tag 122,5 / 119,3 fps (1 %-Low 76,7 / 77,8), Nacht 118,9 / 112,9
(75,2 / 71,7); Slot 5 (Whoop 65) Tag 110,3 / 105,9 (75,0 / 71,6), Nacht 105,2 / 97,2 (70,7 / 66,6). Nachher-Messung, Unity-Tests,
App-Build und Spielfotos (Koblenz, Nacht, FPV, Schaden) dieser Runde stehen noch aus (Job `tmp/drohnen/job.sh n1`).

## Grenzen und nicht Originalgetreues

- **Kamerakäfig, Kufen, Lager, Antennenhalter:** eigene Formen nach Fotos, keine Herstellergeometrie; Details (Wandstärken,
  Bohrungen, Rippen innen) weichen vom Original ab. Der Käfig ist schlanker und runder als vorher, aber noch etwas niedriger
  gewölbt als im Foto 3.
- **Antennen:** steife Stäbe mit glatter Kappe wie im Foto des Kits; Länge und Winkel geschätzt.
- **Plattenumrisse** und Armlänge sind aus Fotos nachgezeichnet (±1,5 mm), keine Herstellerzeichnung gefunden.
- **Motoren:** Aussenform und Schrift nach Produktfotos und Massbild; Innenleben (Bleche, Windungszahl, Lager) geschätzt.
- **Elektronik:** Stack, Empfänger und Bauteile sind ein plausibler Beispielaufbau, keine bestimmten Produkte.
- **Propeller:** Blattform, Profil und Dicke geschätzt; Durchmesser und Steigung belegt.
- **Physik:** Schwerpunkt wird berechnet und im Modell markiert, aber der Simulator rechnet mit dem Schwerpunkt in der
  Körpermitte (`Body.centerOfMass = 0` für alle Drohnen). Die Propellerdrehrichtung ist „props in“ wie bei allen Drohnen des Spiels.
- **Rahmengewicht** ist geschätzt (keine Herstellerangabe für diese Ausführung).
