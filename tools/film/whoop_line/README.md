# whoop_line – Freestyle-Linie mit dem echten Flugmodell

**STAND: ENTWURF (Zwischenstand).** Die CSV ist deterministisch aus dem Kern berechnet, die Linie wird noch iteriert
(Split-S-Ausgang und Kollisionspruefung noch nicht ueberall bestanden, siehe `out/kollision_p2_schaukel.txt`, Zeile "Gesamt").
Dieses Dokument wird bei jedem Stand aktualisiert.

## Konvention (1:1 uebernehmbar)
- Unity-Weltkoordinaten **ohne Ursprungsverschiebung** (Weltursprung = Spielursprung, x = Ost, z = Nord, y = oben, Meter; links-haendig).
- Schaukel P2: Balkenmitte (-358.72, 8.743, -217.92); Boden dort y = 6.343 (+0.04 Gelaende-Offset wie im Import).
- Quaternion (qx,qy,qz,qw) ist direkt der Unity-`Quaternion` des Whoop-Koerpers (Koerper: x rechts, y oben, z vorn). Keine Umrechnung noetig.
- Geschwindigkeit m/s (Welt), Motordrehzahl rpm, Motorbefehl 0..1, Sticks -1..1 (Gas 0..1), Gyro deg/s, Spannung V, Strom A.
- Motorreihenfolge 0 hinten rechts, 1 vorn rechts, 2 hinten links, 3 vorn links (wie Kern).
- 60 Hz, `t` ab Videobeginn (Simulation intern 1 kHz, die ersten 0,8 s Einschwingen sind abgeschnitten).
- `cam_x,cam_y,cam_z`: Kameralinse in Weltkoordinaten (Linse 30,5 mm vor, 22 mm ueber dem Schwerpunkt). Kamerakippung im Preset 18 Grad um die Koerper-x-Achse.
- `event`: Name(n) des laufenden Elements; Zeitmarken auch in `out/p2_schaukel_ereignisse.csv` (Sekunden und 60-Hz-Frame).

## Spalten
frame,t,x,y,z,qx,qy,qz,qw,vx,vy,vz,speed,yaw_deg,pitch_deg,roll_deg,rpm0..3,cmd0..3,stick_thr,thr_out,stick_roll,stick_pitch,stick_yaw,gyro_roll,gyro_pitch,gyro_yaw,volt,amp,cam_x,cam_y,cam_z,height_agl,event

## Start
`cd tools/film/whoop_line && dotnet run -- line 3` (schreibt `out/p2_schaukel.csv`, `out/p2_schaukel_ereignisse.csv`, `out/kollision_p2_schaukel.txt`).
Der Kern wird aus `unity/FPVSim/Assets/FPVSim/Runtime/Core` eingebunden (nicht veraendert).
