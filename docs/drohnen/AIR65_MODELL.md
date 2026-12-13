# Whoop 65 (1S): Blender-Modell (id `air65ii`, Vorbild siehe `NAMEN.md`)

Stand 13.12.2026. Ersetzt das prozedurale Modell (`DroneRig.Air65.cs`, bleibt als Rückfall, Schalter `-prozedural`) durch ein in
Blender gebautes Modell. Flugwerte, Kollider und Physik sind unverändert; nur das sichtbare Modell ist neu.

**Ehrlich vorweg:** Das ist ein Nachbau nach Produktfotos (drei Bilder des Nutzers, Bilder der Herstellerseiten), kein Scan. Maße
mit Herstellerangabe stimmen; alles andere ist aus Bildern gemessen (Kamerarekonstruktion, Maßstab über den Radstand) oder
geschätzt. Was die Fotos nicht zeigen, ist plausibel ergänzt und unten ausdrücklich genannt.

**Neutral (13.12.2026):** keine Hersteller- oder Produktnamen auf dem Modell. Akku mit eigener Grafik (gelb-grüner Verlauf,
Wabenbänder, Blitzstreifen, „1S“, „320 mAh“, „3.8V HV“, „LiHV 1.22Wh“), Endkappe ohne Schrift; Platine „FC 1S 5IN1“ und
„FC-1S V2.1“, Bestückungsrahmen statt Logo; Kameraplatine „CM65-HD 2508“ (erfunden); Motorglocke „0702“ / „25000KV“ mit
eigener Strichmarke statt Schriftzug. Wurzel des Spielmodells `Whoop65`.

## Dateien

| Was | Wo |
|---|---|
| Skripte (Blender-Python, bpy 5.3 als Modul) | `tools/drohnen/air65ii/` |
| Maße mit Herkunft | `a65dims.py` (Tabelle unten wird daraus erzeugt: `python -c "import a65dims; print(a65dims.write_table())"`) |
| Bauteile | `a65frame.py` (Rahmen), `a65parts.py` (Motoren, Propeller, Platine, Kamera, Kanzel, Antennen, Akku, Kabel, Schrauben, Stecker), `a65layout.py` (Bestückung der Platine), `a65mats.py` (PBR-Materialien) |
| Texturen (Schriften als nachgezeichnete Vektorgrafik, keine Fotos) | `make_textures.py` -> `out/textures/` |
| Master bauen | `python make_textures.py && python build_air65ii.py` -> `out/air65ii_master.blend` (High-Poly, gepackte Texturen) |
| Spielmodell | `python export.py out/air65ii_master.blend --unity <Unity>/Assets/FPVSim/Art/Drones/Air65II/Resources/Drones/air65ii` -> `out/air65ii_game.fbx`, `.glb`, `air65ii_lods.json`, `air65ii_materials.json` |
| Kontrollansichten | `python render_views.py out/air65ii_master.blend <ordner> [--views ...]`; beste Bilder in `out/views/` |
| Vergleich mit den Nutzerbildern | `compare.py` (Kamera je Bild aus der Ring-Silhouette lösen, Renders gleicher Perspektive, IoU, Overlay); Referenzbilder werden nur gelesen |

Aufrufe mit einem Python, in dem `pip install bpy shapely scipy pillow` installiert ist (im Container: venv im Scratchpad).

## Aufbau (Hierarchie im Master)

`Air65II` (Master; im Spielmodell `Whoop65`) / `Frame`, `Canopy`, `Camera` (Drehpunkt Linse, Neigung einstellbar), `FlightController`, `Battery`,
`Motor_FL/FR/RL/RR`, `Propeller_FL/FR/RL/RR` (Drehpunkt auf der Welle; Kinder `_Broken`), `Antennas`, `Wiring`, `Screws`,
`Connectors`, `FPV_Camera` (Linsenmitte), `Colliders` (nur Referenz, nicht gerendert).

* Rahmen und Kanzel: glatte Einzelformen (Drehkörper 256 Segmente, Sweeps mit gerundeten Profilen, Umrisse mit Hohlkehlen),
  per Voxel-Remesh zu einem Spritzteil verschmolzen, geglättet, auf Master-Dichte reduziert. Ringe exakt kreisrund mit
  Lippenprofil, Speichen, dreieckige Motorhalter mit drei Bohrungen, Füße, Seitenbögen, Nasen, Platinendome, Akkuschacht mit
  zwei Bändern.
* Kanzel: schmaler Rand um das Objektiv (1 mm statt 2 mm), Haube als offener Korb mit 0,9 mm Wand (vorher etwa 1,5 mm), großen
  Seitenfenstern und zwei Dachfenstern beiderseits eines Mittelstegs, Rückseite offen für die Kameraplatine; Rücken zum
  Antennenauge, schlankere Beine zur vorderen Schraube (2,1 x 0,95 mm), Bänder zu den Seitenschrauben (2,6 x 1,0 mm), Lasche mit
  zwei Löchern, Ohren um die vier Schrauben.
* Motoren 0702: Grundplatte (FR4) mit Lötpads, blau eloxierter Statorhalter und Deckel mit drei Speichenöffnungen, Aluglocke mit
  Aufdruck, Magnetring, Stator mit 9 Zähnen und Kupferwicklungen, Lager, Welle 1 mm, drei Schrauben von unten, drei Litzen mit
  Schrumpfschlauch zur JST-Buchse.
* Propeller GF 1219S: 3 Blätter mit Verwindung aus der Steigung, NACA-artigem Profil mit Wölbung, abgerundeter Spitze, Nabe mit
  Kopf; CW als echte Spiegelung von CCW (Props out).
* Platine (FC 1S 5in1): 1 mm, Kante olivgrün, Bauteile als 3D-Körper (ICs, SOT, Quarz, LED, Kondensatoren, Widerstände mit
  Lötkappen, Lötkegel), Unterseite mit vier ESC-Brücken, vier JST-Buchsen, Gummitüllen, Schrauben, rote Empfängerantenne.
* Kamera: Gehäuse, mehrstufiger Objektivring (aussen 7,6 mm statt 8,6 mm), gewölbtes Glas, Kameraplatine mit Goldpads, Kabel zur Platine.
* Akku 1S 320 mAh: Folienkörper mit Rundungen und Faltennormalen, eigene Grafik (siehe oben), schwarze Endkappe ohne Schrift,
  weißer Stecker mit Gegenstecker,
  Zuleitungen, blaue Zugschlaufe.

## Spielmodell (Unity)

`unity/FPVSim/Assets/FPVSim/Art/Drones/Air65II/Resources/Drones/air65ii/`: `air65ii.fbx`, `air65ii_model.json` (Materialtabelle,
Kameraknoten, LOD-Höhen, Unschärfe-Drehzahlen), Texturen. Lader: `Runtime/Game/Drones/DroneRig.Blender.cs` und
`BlenderDroneModel.cs` (allgemein für jede QuadSpec-ID mit Modellordner, auch für spätere Blender-Drohnen).
Namensregeln: `Propeller_XX` (Drehpunkt auf der Welle; Kinder `*_Whole_L*`, `*_Broken_L*`, `*_Blur`), Teile mit `_XX` wandern mit
der Ecke (Schaden: geknickter Arm), `Guard_XX` fällt bei hartem Aufprall ab, `Cracks`, `Battery`, `Camera` (Gelenk) mit
`FPV_Camera`, Meshes `*_L0/_L1/_L2` für eine LODGroup, Achsmarken `Axis_Up/Front/Right`.

Siehe Abschnitt „Zahlen“ für Dreiecke und Texturgrößen.

## Maße (belegt / gemessen aus Bild / geschätzt)

| Groesse | Wert | Herkunft | Anmerkung |
|---|---|---|---|
| wheelbase | 65.0 | belegt (Hersteller) | Radstand diagonal zwischen den Motorachsen |
| motor_xy | 22.98 | belegt (Hersteller) | Motorachse je Achse (65 / 2 / Wurzel 2) |
| ring_od | 36.4 | gemessen aus Bild | Ring aussen (Draufsicht Hersteller, 530 px bei 14,57 px/mm) |
| ring_wall | 1.15 | gemessen aus Bild | Ringwand unten (Draufsicht 13 bis 15 px; nach Nutzervergleich etwas kraeftiger) |
| ring_lip | 1.8 | gemessen aus Bild | Ringband oben in der Draufsicht (22 bis 24 px; nach Nutzervergleich etwas kraeftiger) |
| ring_h | 4.6 | gemessen aus Bild | Ringband Hoehe (Kamerarekonstruktion Nutzerbild 1, Rahmenbild schraeg; +-0,6 mm) |
| ring_z0 | 2.6 | gemessen aus Bild | Ringunterkante ueber Unterseite Motorhalter (Halter liegt tiefer als der Ring) |
| mount_holes | 6.5 | gemessen aus Bild | Lochkreis Motorhalter (3 Loecher, Draufsicht) |
| mount_center_hole | 2.8 | gemessen aus Bild | Mittelloch Motorhalter |
| mount_t | 1.2 | geschaetzt | Dicke Motorhalter |
| boss_r | 18.2 | gemessen aus Bild | Abstand Platinenbefestigung (4 Dome) von der Mitte, auf den Achsen |
| boss_d | 4.8 | gemessen aus Bild | Dom Durchmesser |
| post_d | 1.6 | gemessen aus Bild | Zapfen auf dem Dom (Schraubenaufnahme) |
| bay_w | 13.0 | gemessen aus Bild | Akkuschacht aussen (Schienen, Draufsicht 190 px) |
| bay_in | 11.0 | gemessen aus Bild | Akkuschacht innen |
| strap_y | 9.1 | gemessen aus Bild | Akkuband Mitte vor/hinter der Mitte |
| strap_w | 4.4 | gemessen aus Bild | Akkuband Breite (Draufsicht 64 px) |
| nose_tip | 29.3 | gemessen aus Bild | Spitze der Nase vorn/hinten (Draufsicht) |
| side_arc_x | 29.9 | gemessen aus Bild | Aussenkante der Seitenboegen |
| foot_h | 4.2 | gemessen aus Bild | Fuss unter dem Ring (Rahmenbild schraeg) |
| frame_mass | 2.65 | belegt (Hersteller) | Rahmen Gewicht in g (Herstellerseite Rahmen) |
| motor_od | 8.4 | gemessen aus Bild | Glocke aussen (Detailbild, Verhaeltnis zum Ring) |
| motor_h | 5.6 | gemessen aus Bild | Motor ueber dem Halter ohne Welle (Detailbild) |
| stator_d | 7.0 | belegt (Hersteller) | Stator 0702: 7 mm |
| stator_h | 2.0 | belegt (Hersteller) | Stator 0702: 2 mm hoch |
| shaft_d | 1.0 | belegt (Hersteller) | Welle |
| prop_d | 31.0 | belegt (Hersteller) | GF 1219S Durchmesser |
| prop_blades | 3 | belegt (Hersteller) | Blaetter |
| prop_chord | 9.6 | gemessen aus Bild | groesste Blatttiefe (Detailbild) |
| prop_pitch | 34.0 | geschaetzt | Steigung fuer die Blattverwindung (Bezeichnung 1219 nicht eindeutig) |
| hub_d | 4.8 | gemessen aus Bild | Nabe Durchmesser |
| hub_h | 5.2 | gemessen aus Bild | Nabe Hoehe |
| fc_size | 25.4 | gemessen aus Bild | Platine Kantenlaenge (Ecken an den Domen, 36 mm Diagonale) |
| fc_t | 1.0 | belegt (Hersteller) | Platinendicke Flugsteuerung 1S 5in1 |
| fc_z | 8.2 | gemessen aus Bild | Unterkante Platine ueber Unterseite Motorhalter (Schraubenkoepfe in Nutzerbild 1 und 2 bei z = 10 mm, Kamerarekonstruktion) |
| cam_body | 11.5 | gemessen aus Bild | Kamera Gehaeuse Kantenlaenge (schwarze Front in Nutzerbild 1, ca. 100 px bei 8,5 px/mm) |
| lens_d | 7.6 | gemessen aus Bild | Objektivring aussen (Nutzerbild 1; nach Nutzervergleich kleiner) |
| cam_tilt | 25.0 | geschaetzt | Kamerawinkel im Modell (einstellbar 15 bis 45, B) |
| cam_z | 29.0 | gemessen aus Bild | Linsenmitte ueber Unterseite Motorhalter (Nutzerbild 1 und 2, Kamerarekonstruktion) |
| cam_y | 14.2 | gemessen aus Bild | Linsenmitte vor der Rahmenmitte (Nutzerbild 1 und 2) |
| antenna_l | 31.0 | gemessen aus Bild | Videoantenne Laenge ab Kanzel (Nutzerbild 1) |
| antenna_d | 3.0 | gemessen aus Bild | Antennenhuelse unten |
| batt_l | 55.0 | gemessen aus Bild | Akku Koerper (Folie) Laenge |
| batt_cap | 7.0 | gemessen aus Bild | schwarze Endkappe |
| batt_w | 10.8 | gemessen aus Bild | Akku Breite (passt in den 11 mm Schacht) |
| batt_t | 6.2 | geschaetzt | Akku Dicke |
| batt_mass | 8.2 | geschaetzt | Akku Gewicht in g (Simulator-Preset) |

## Nicht originalgetreu, geschätzt oder nur aus einem Blickwinkel belegt

* **Unterseite der Platine** (MOSFETs, Treiber, Kondensatoren) und die Bauteile **unter der Kanzel** (MCU, IMU, ELRS-Chip):
  auf keinem Bild sichtbar, als typische 5IN1-Bestückung ergänzt. Lage der sichtbaren Oberseitenteile nach der Draufsicht des
  Herstellers, Einzelbauteile vereinfacht (keine echten Bauteilnummern).
* **Kanzel:** Form aus Nutzerbild 1 und dem Herstellerbild schräg von vorn; die Rückseite und die linke Seite sind nur teilweise
  zu sehen. Fenster und Stege sind nachempfunden, nicht vermessen; Wandstärke geschätzt (1,1 bis 1,5 mm).
* **Kameraneigung** im Modell 25 Grad (einstellbar 15 bis 45 Grad laut Hersteller), im Spiel folgt sie dem eingestellten Winkel.
* **Propeller:** Steigung (34 mm) und Profil geschätzt, die Bezeichnung 1219 ist nicht eindeutig; Planform nach Bildern.
* **Motoraufdruck** und **Akkugrafik** sind eigene, neutrale Gestaltung im Stil der Fotos, keine Nachbildung; Akkudicke geschätzt.
* **Kabelwege** unter dem Ring und Lage der JST-Buchsen: nach Nutzerbild 3 (von unten) nur grob belegt.
* **Gewicht** wird nicht aus dem Modell abgeleitet (Physik unverändert).
* Propellerstellung in den Vergleichsbildern ist beliebig (die Props drehen), das senkt die Silhouetten-IoU.
* **Kanzel:** nach dem Nutzervergleich schlanker und offener (Korb aus Stegen, schmaler Objektivrand); das Dach ist im Original
  etwas geschlossener und stärker gewölbt. Der **Akkustecker** ist vereinfacht, die Schrift auf der Kameraplatine kaum lesbar.
* **Farbe des Rahmens** im Blender-Render heller als auf den Fotos (Transmission und Subsurface unter heller Umgebung); im Spiel
  ist der Farbwert aus der Tabelle (sRGB 0,62/0,79/0,93) näher am Foto.

## Kontrolle

### Zahlen

| | Dreiecke |
|---|---|
| Master (`out/air65ii_master.blend`) | 971 852 (Rahmen etwa 420 000, Kanzel etwa 240 000) |
| LOD0 / LOD1 / LOD2 (Spiel) | 125 394 / 32 270 / 9 914 |
| LOD0 je Teil | Rahmen 22 936, je Ring etwa 4 770, Platine mit Bauteilen 22 000, Kanzel 18 000, Akku 6 000, je Motor 5 500, je Propeller 2 800 (gebrochen 2 000), Kamera 4 200 |

Texturen: Akku Albedo 4096², Akku Normal 2048², Platine Albedo 4096×2048, Platine Metall/Glätte 2048×1024, Motorglocke
Albedo und Maske je 2048×512, Kameraplatine 1024², Propeller-Unschärfe 512². Dateien: Master 23 MB, `air65ii_game.fbx` 7,1 MB,
`air65ii_game.glb` 6,9 MB, `out/` gesamt etwa 61 MB (`.blend1` ist ignoriert).

### Vergleich mit den Nutzerbildern (Silhouette / Ring-IoU, `compare.py`)

| Bild | Vorgänger-Stand (b7f2fcf) | Stand 12.12. | neutral, schlanke Kanzel (13.12.) |
|---|---|---|---|
| Nutzerbild 1 (Draufsicht schräg) | 0,483 / 0,373 | 0,472 / 0,347 | 0,468 / 0,338 |
| Nutzerbild 2 (Werbebild, nur Ringe) | – / 0,263 | – / 0,232 | – / 0,233 |
| Nutzerbild 3 (mit Akku) | 0,478 / 0,201 | 0,442 / 0,168 | 0,440 / 0,164 |

Ehrlich: Die Zahlen sind nicht besser geworden. Die Propeller sind jetzt klar statt rauchgrau (wie auf den Fotos) und fallen
dadurch zum Teil unter die Farbschwelle der Silhouette; die Propellerstellung ist beliebig, und der Rahmen ist im Render heller
als auf den Fotos (Median RGB 201/231/255 gegen 172/201/219), was die Ringmaske verkleinert. Die Ringlage selbst passt im Overlay
(Kamera je Bild aus der Ringsilhouette gelöst, Restfehler 1 bis 3 % der Bildbreite). Die IoU-Werte in `AIR65_MESSUNG.md` für das
alte prozedurale Modell sind mit einer anderen, normierten Methode gemessen und nicht direkt vergleichbar.

Kontrollansichten: `tools/drohnen/air65ii/out/views/` (iso, iso_hinten, vorn, hinten, links, rechts, oben, unten, explosion,
makro_motor, makro_elektronik, makro_kamera, perspektive_nutzer1 bis 3). Gegenüberstellungen und Overlays enthalten die
Referenzfotos und liegen deshalb nicht im Repo.

### Korrekturrunden (Auszug)

1. Platine: weiße, flackernde Flecken waren Z-Fighting (Gummitüllen, Kanzelohren, Schrauben, Bauteile exakt koplanar mit der
   Platinenoberfläche) und Glanzlichter des zu glatten Lötstopplacks; Teile 0,03 bis 0,3 mm eingesenkt, Fasen statt geglätteter
   Rundungen über große N-Ecke (Schattierungsverlauf), Lack und Chips matt, weniger Bestückungsdruck.
2. Kanzel als Korb mit Seiten- und Dachfenstern, Beine schlanker, Motorlitzen dünner, Propeller klar, Licht und Umgebung heller.
3. FBX-Export: `bake_space_transform` drehte die Kinder von Empties anders als die übrigen Teile (Propeller senkrecht, Kamera
   und FPV-Punkt versetzt, Akku verschoben); das waren die zwei roten Unity-Tests `Air65_FpvCameraSitsAtTheLens` und
   `Air65_LoadsTheBlenderModelWithLodsInBudget`. Die Tests waren richtig, der Export falsch; jetzt ohne Bake, Ausrichtung über die
   Achsmarken.
4. Spiel: Rahmen und Kanzel waren auf den Spielfotos fast schwarz und fleckig. Ursache SSAO: die vor dem Build geschriebenen
   `.mat` bekamen beim URP-Import die Queue 2000 statt 2600 aus der Materialtabelle. Der Lader setzt die Queue der Tabelle jetzt
   auf einer Kopie wieder ein (allgemein, gilt auch für spätere Blender-Drohnen; neuer Test). Zusätzlich empfangen die
   Air65-Materialien keine Schatten (Selbstschatten-Akne am 8-cm-Modell).

### Unity

* EditMode-Tests: 254 von 254 bestanden (Mac, Arbeitskopie `work`, `logs/air65_tests_a4.xml`).
* App-Build: `Build/work/FPV Sim Koblenz.app`, 0 Fehler.
* Spielfotos: `photos_air65_a4_tag`, `photos_air65_a4_nacht`, `photos_air65_a4_fpv` (unter `/Volumes/Externe SSD/FPV-Sim/`).
* fps auf „Hoch“ (1440×900, 40 s, Wiese): neues Modell 128,2 fps (GPU 11,04 ms), prozedural 127,7 fps (GPU 11,12 ms).
