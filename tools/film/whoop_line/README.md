# whoop_line - Freestyle-Linie am Spielplatz P2 mit dem echten Flugmodell

**Stand: erste prüfbare Fassung (Linie `p2_schaukel`), Kollisionsprüfung bestanden.** Die CSV wird deterministisch aus dem
Flugkern (`unity/FPVSim/Assets/FPVSim/Runtime/Core`, unverändert, Meteor75-Pro-Preset) berechnet. Details zur Technik: `docs/film/WHOOP_TECHNIK.md`.

## Dateien (`out/`)
| Datei | Inhalt |
|---|---|
| `p2_schaukel.csv` | 60 Hz, 1275 Frames (21,2 s), Unity-Weltkoordinaten |
| `p2_schaukel_ereignisse.csv` | Zeitmarken der Elemente (Sekunden und 60-Hz-Frame) für den Schnitt/die Musik |
| `kollision_p2_schaukel.txt` | Mindestabstand je Sekunde (Props und Kameralinse) zu Geräten, Zaun, Bäumen, Boden |
| `kamera_p2_schaukel.txt` | Prüfung der Kameravorschläge gegen die Geometrie (Abstand >= 0,5 m) |

## Konventionen (1:1 übernehmbar)
- **Achsen:** Unity, links-händig: x rechts (Ost), y oben, z vorn (Nord). **Einheiten:** Meter, Sekunden, m/s, Grad, rpm (Motordrehzahl), Motorbefehl 0..1.
- **Ursprung:** keine Verschiebung. Die Koordinaten sind die Unity-Weltkoordinaten des Spiels (Weltursprung = Spielursprung, Deutsches Eck). Schaukelbalken-Mitte: (-358.72, 8.743, -217.92); Boden dort y = 6.343 (+0.04 Import-Offset). Höhe `height_agl` = y minus (Gelände + 0,04).
- **Quaternion** (`qx,qy,qz,qw`) ist direkt die Unity-`Quaternion` des Whoop-Körpers (Körper: x rechts, y oben, z vorn) und ohne Umrechnung verwendbar. Der Preset-Kamerawinkel (18 Grad) ist **nicht** eingerechnet; `cam_x..z` ist die Linsenposition (30,5 mm vor, 22 mm über dem Schwerpunkt, im Körperrahmen gedreht).
- **Motorreihenfolge** wie Kern: 0 hinten rechts, 1 vorn rechts, 2 hinten links, 3 vorn links.
- **Takt:** 60 Hz (`t = frame/60`), intern 1 kHz, Frames per Slerp/Lerp aus dem 1-kHz-Lauf. Die ersten 1,0 s Einschwingen sind abgeschnitten; Start mit ca. 6 m/s über der Federwippe.
- **Zeitmarken** zusätzlich in der CSV-Spalte `event` (Name des laufenden Elements, `|` getrennt).

Spalten: `frame,t,x,y,z,qx,qy,qz,qw,vx,vy,vz,speed,yaw_deg,pitch_deg,roll_deg,rpm0..3,cmd0..3,stick_thr,thr_out,stick_roll,stick_pitch,stick_yaw,gyro_roll,gyro_pitch,gyro_yaw,volt,amp,cam_x,cam_y,cam_z,height_agl,event`
(Sticks -1..1, Gas 0..1; Gyro deg/s im Betaflight-Sinn; Spannung V, Strom A der 1S-Zelle).

## Linie `p2_schaukel` (Zeit ab Videobeginn)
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

## Kollisionsprüfung (`src/Check.cs`)
Hülle = 4 Ringwand-Kreise (Radius 25 mm um die Motoren, Abstand 26,5 mm; deckt Props 40 mm in Ringwänden ab) und die Kameralinse. Mindestabstand Linie gesamt: **Props 10,1 cm, Linse 15,3 cm** (Rutschenpfosten, t=2,6 s) - gefordert 8 / 15 cm. Je Sekunde in `out/kollision_p2_schaukel.txt`. Zusätzlich eine **Sicherheitsvariante**, in der auch die beim Import entfernten Bäume (zwei Stämme nahe der Rutsche) als Stämme angenommen werden; auch sie besteht.

**Geometrie** (aus `data/citydata/playgrounds.json`, `features.json`, den Maßen in `PlaygroundGeo.cs` und der Importer-Logik in `src/World.cs` nachgebaut):
- *Belegt aus dem Repo:* Lage der Geräte (Schaukel (-358.72,-217.92), Rutsche (-378.85,-217.48), Federwippe (-385.58,-214.44), Sandkasten (-389.83,-218.18)), Zaunlinie (Höhe 1,1 m), Bank-/Mülleimerpositionen, Baumstämme (LiDAR-Positionen und -höhen), Gelände (terrain.raw).
- *Aus den Modell-Standardmaßen des Spiels:* Schaukel (Balken 2,4 m hoch, 2,58 m lang, Gestellbeine, Sitze 0,95 m Abstand, Ketten bei z0 +/- 0,275/0,675), Rutsche (Plattform 1,3 m, Pfosten, Geländer, Leiter, Rutschfläche).
- *Geschätzt:* Ausrichtung aller Geräte (alle yaw 90 Grad geschätzt, OSM liefert keine), Federwippen-/Sandkastenkörper (Quader), Bank- und Mülleimermaße und -drehung, Zaun als geschlossene Fläche, **Stammdicke** (Zufallsfaktor des Importers nicht reproduzierbar, der größere Wert 1,15 angenommen), **Kronenform** (Ellipsoid aus TreeMeshes; im Spiel nur der Stamm hat einen Kollider). Die knappe Stelle (Rutschenpfosten) hängt an der angenommenen Rutschenausrichtung: **vor der Übernahme in den Renderer mit dem tatsächlichen Collider im Editor gegenprüfen.**

## Methode
`dotnet run -- line` (ohne Argument) fliegt die Linie und schreibt alle Dateien. Das **Pilotenmodell** (`src/Pilot.cs`) ist ein geometrischer Bahnregler (Sollbahn -> Sollbeschleunigung -> Schubrichtung -> Lagefehler -> Rate-Sticks über die Umkehrung der Rates-Kurve des Kerns, Gas über eine Schub-Stick-Tabelle, 20 ms Stick-Tiefpass), der durch benannte Wegpunkte (Spline, krümmungs- und beschleunigungsbegrenztes Tempoprofil, `src/Reference.cs`) geführt wird; **Handfenster** (`Gier-Snap`, `Halbrolle`) überschreiben die Sticks mit weichen Rampen. Die aufgezeichneten Sticks (`stick_*`) sind das Stickskript der Linie. Der Flugkern selbst (QuadDynamics, FlightController, Rates, Batterie) ist unverändert; `dotnet test` in `unity/CoreTests` vor und nach: bestanden (Stand nach Pull: 137 bestanden, 0 fehlgeschlagen).

**Was der Kern kann und was nicht:** Der Powerloop gelingt nur mit R >= ca. 1,3 - 1,8 m bei 4 - 5 m/s (1S, Schub unter Spannungseinbruch ca. 2,4 - 3 g); kleinere Kreise (R < 1,5 m, wie sie schwere Quads fliegen) sind für die Meteor75-Klasse nicht darstellbar. Eine 360-Grad-Rolle in Vorwärtsflug verliert ca. 1,5 m Höhe (mittlerer Schub null), deshalb ist der Bang ein Gier-Snap (Höhe bleibt). Der Split-S wird nicht ganz auf 180 Grad invertiert.

**Iterationen:** rund 25 Simulationsläufe; erst ein Stick-Optimierer (offene Kette, verworfen: Schleife sackt 1,2 m ab), dann Pilotenmodell; Linienfassungen v1 (Rollsnap, Rewind, 23 s, scheiterte an Kette/Boden), v2, v3 (final). Iteratives Lernen (ILC) wurde getestet und verworfen (wurde chaotisch); die Endfassung läuft ohne.

Parameter: Pilot Kp 10, Kd 4,5, Kw 12 (1/s), Stick-Tiefpass 20 ms, Sollbahn Quermax 16 m/s2, Längsmax 9 m/s2; Powerloop R 1,8 m, Mittelpunkt 0,6 m über dem Balken, v 5 m/s; Split-S Start 4,4 m, 0,3 s freier Fall mit Rolle (Rollstick 1,0 für 0,31 s, Gas 2 %), dann Bogen R 1,45 m, 4,4 m/s; Gier-Snap Stick 1,0 für 0,56 s bei Roll/Nick 0.

## Kameravorschlag (für den Kamera-Agenten)
**FPV-Sicht (Hauptbild):** Kamerakippung 30 - 35 Grad (Preset: 18 Grad; die CSV-Quaternion enthält sie nicht, also Kamera = Körper-Quaternion * Rotation um x um -32 Grad, d.h. Blick nach oben), größtes Sichtfeld (Unity vertikal 100 - 105 Grad, entspricht diagonal ca. 140 Grad; Preset-Wert 110 Grad ist der Mindestwert), starke Randverzerrung/Fischauge falls verfügbar, Bewegungsunschärfe an (Verschlusswinkel ca. 180 Grad), matte Farben, kein Schwenk-Stabilisator, Position = `cam_x..z`.

**Verfolger-/Seitenansichten** (nur Einschübe, höchstens 1,5 - 3 s, Mindestabstand 0,5 m zu festen Objekten, geprüft in `out/kamera_p2_schaukel.txt`). Verfolger relativ zur Bahn (Bezug: Horizontalrichtung der Geschwindigkeit) sind nur auf freien Strecken sinnvoll: `hinten` (1,6 m hinter, 0,45 m über) verletzt 0,5 m in den Sekunden 1-3 (Wippe/Rutsche), 8, 10, 16; `hinten-oben` (2,4 m, 1,2 m) in 3, 10, 12, 16. Seitliche Verfolger verletzen an Bäumen und Geräten häufig und sind **nicht** zu empfehlen. Für Powerloop und Split-S feste Standpunkte (Weltkoordinaten, y absolut), geprüft, 1,0 m und mehr zu Objekten und mehr als 3 m zur Bahn:

| Standpunkt | Position (x, y, z) | Blickziel | gültig (s) | Brennweite |
|---|---|---|---|---|
| S1 Powerloop Seite Süd | (-358.72, 7.94, -223.92) | Kreismitte (-358.72, 9.34, -217.92) | 7,0 - 10,5 | ca. 24 mm (Kleinbild), Kreis füllt Bild |
| S2 Powerloop/Durchflug schräg SO | (-353.22, 7.95, -222.92) | Schaukel (-358.72, 8.0, -217.92) | 7,0 - 10,5 und 15 - 16,5 | 35 mm |
| S3 Split-S Seite Süd | (-347.50, 7.88, -223.42) | (-347.5, 9.0, -217.92), Schwenk mit der Bahn | 11,5 - 14 | 35 mm |
| S4 Tunnel von Südwest | (-381.50, 7.19, -222.50) | Plattform (-378.85, 7.0, -217.5) | 2 - 3,5 | 24 mm |
| S5 Schaukel-Durchflug schräg | (-355.22, 7.07, -221.22) | Lücke (-358.72, 7.2, -217.92) | 15 - 16,8 | 35 mm, Stamm bei 58 cm: knapp |
| S6 Totale hoch NW | (-372.00, 9.57, -214.00) | Schaukel / Mitte der Bahn | 0 - 21 | 24 mm, nur kurz |

Hinweis: Gelände y bei den Standpunkten = Boden + Höhe (Boden ca. 6,4 m). Kronen ohne Kollider im Spiel: bei S6 liegt die Kamera knapp 1,5 m von der Kronenhülle.
