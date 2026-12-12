---
name: fpv-freestyle-clips
description: Erstellt und prüft FPV-Freestyle-Clips (Tinywhoop-Linien mit Tricks) im Koblenz-Simulator: Linie mit dem echten Flugmodell entwerfen, Kollisionsfreiheit nachweisen, FPV- und feste Kameras rendern, schneiden. Verwenden bei Wünschen nach Freestyle-Flügen, Tricks, Whoop-Linien oder Cinematic-Clips.
---

# FPV-Freestyle-Clips im Koblenz-Simulator

Stand: 12.12.2026, aus den Erfahrungen mit den Linien `p2_schaukel` (v1, v2) und `p1_wasser_v2`. Alles Wissen steht in `docs/film/WHOOP_TECHNIK.md`, `docs/film/WHOOP_STIL_REFERENZ.md`, `tools/film/whoop_line/README.md`; hier die Kurzfassung als Arbeitsablauf.

## 1. Ablauf (immer in dieser Reihenfolge)
1. **Stilreferenz sichten**: Vorbild-Videos des Nutzers nur als Einzelbilder ansehen (Videobereich ausschneiden, aufhellen: `crop`, `eq=gamma=1.7`, 1 Bild/s). Nur Technik, Tempo, Abstände und Bildlook ableiten, nichts kopieren (kein Logo, keine Musik, keine Linienfolge).
2. **Linie entwerfen** mit dem echten Kern (`unity/FPVSim/Assets/FPVSim/Runtime/Core`, reines C#, läuft im Container mit `dotnet`): `tools/film/whoop_line` (`dotnet run -- line`, `dotnet run -- test`). Tricks als weiche Stickskripte, dazwischen Pilotenmodell mit Stick-Begrenzung. Ausgabe: CSV (Position, Quaternion, Geschwindigkeit, rpm je Frame bei 60 Hz), Ereignisdatei mit Trickname und Zeit, Kollisions- und Sauberkeitsprotokoll.
3. **Kollisionsfreiheit nachweisen**: Sweep mit Hüllen (Props 8 cm, FPV-Linse 15 cm, Kamera 0,3 bis 0,5 m) gegen die Spielgeometrie, danach im Spiel gegen die echten Collider (`ci_kino/chk.sh`). Treffer immer beheben, nie ignorieren. Baumkronen haben im Spiel keine Collider (Ellipsoid-Näherung).
4. **Rendern** (Mac, Unity im Batch, Editor geschlossen): FPV-Take (Fischauge `opt lens`, Look `opt grade`, FOV 120 bis 128, Kippung 30 bis 35 Grad, Verschluss 180 Grad) und feste Kameras mit Whoop mindestens 150 bis 160 px im Bild. Pro Paar gleiche Bahn und gleicher Seed.
5. **Schneiden** (`tools/film/cine_edit_v2.py`): Schnitte auf die Trick-Einsätze und den Beat, Zeitlupe nur auf dem stärksten Trick, Nacht und Tag ausgewogen, Marke "Simulation", Quellenzeile, nichts als gehört ausgeben.
6. **Prüfen**: Kontaktbogen UND mindestens 15 Einzelbilder in voller Größe, Frames mit kleinstem Abstand, Whoop-Sichtbarkeit (Verdeckung), Ghosting, Horizont, Lautheit −14 LUFS, True Peak höchstens −1,5 dBTP. Ehrlich melden, was nur gemessen wurde.

## 2. Wissen über die Flugphysik (Meteor75-Klasse, 1S)
- Powerloop nur ab Radius etwa 1,3 bis 1,8 m (nutzbarer Schub 2,4 bis 3 g). Radius-Streuung unter 10 % anstreben.
- Rolle im Vorwärtsflug: Gasstaffelung (hoch am Anfang, in der Mitte weg, Stoß am Ende), dann nur etwa 0,2 m Höhenverlust; ohne Staffelung etwa 1,5 m.
- Stationärer Rückenflug ist beim 1S-Whoop unmöglich; Rückenlage nur im Powerloop-Scheitel und im Split-S (bis 178 Grad erreicht).
- Bang/Snap = Gier-Snap (360 Grad netto, etwa 1,5 m hoch). Der Name "Sbang" ist nur als aggressiver Stil belegt, die Definition ist Deutung.
- Frontflip, Backflip, Dive mit Abfangbogen, Stall und Durchflüge sind im Kern machbar. Ziel: ein Element alle 1 bis 2 s, Tempo 5 bis 7 m/s (v2 erreicht nur 4,8 bis 5,0).
- Sauber heißt: Stickrate höchstens 20/s, keine Korrekturen im Trick, Horizont sofort wieder oben.

## 3. Bekannte Fallen (nicht wiederholen)
- **Vignette**: In ffmpeg dunkelt ein größerer Winkel stärker ab; "aufhellen" heißt kleineren Winkel (PI/6,5 statt PI/3,4).
- **Bewegungsunschärfe**: 8 Teilbilder reichen bei schnellen Takes nicht, es gibt Streifen-Ghosting (Fischgrät/senkrechte Streifen). Mehr Teilbilder oder 240 fps rendern und mit `tmix` mischen.
- **Feste Kameras im Platanenlaub**: Die Bäume verdecken das Whoop. Standpunkte vorher auf freie Sicht prüfen (Sichtlinie zum Whoop über das ganze Zeitfenster, Kronen-Ellipsoide als Hindernis).
- **CSV-Spalten**: Motordrehzahlen beginnen bei Spalte 0 (früher falsch zugeordnet). Koordinaten Unity: x Ost, y oben, z Nord, Meter, rpm, 60 Hz, keine Ursprungsverschiebung.
- **Handles**: Der Vorlauf kann ein Hindernis berühren (Federwippe); ab Clipzeit 0 verwenden.
- **Geometrie von P1** (Wasserspielplatz) ist nur aus dem Luftbild gelesen, im Spiel ohne Wasserfläche (dunkle Scheibe), Gerätemaße geschätzt. P2 (Peter-Altmeier-Ufer): Geräte-Ausrichtung geschätzt (yaw 90), Schaukel-Balkenmitte (−358,72 / 8,743 / −217,92), Balken 2,4 m hoch, Nord-Süd.
- **Tageszeit** ist in der Engine nur Tag oder Nacht; der Wechsel im Film ist eine Überblendung zweier Renderings derselben Kamera.
- **Mast** der Seilbahn sieht in der Totale wie ein schwarzer Balken aus (Karte).

## 4. Ablage und Namen
- Arbeitsdateien auf der SSD (`film/shots_cine`, `film/out`); in iCloud (`CLAUDE/FPV Koblenz/Film/`) nur das fertige Video mit klarem deutschen Namen, höchste Qualität, keine Vorschau- oder Nebendateien.
- Keine Firmennamen im Bild, keine Personen, kein Wasserzeichen. Lizenzen in `docs/film/LIZENZEN.md`.

## 5. Lehren aus Linien v3 (Technik-Agent, alles Simulation mit dem Flugkern, keine Messung am echten Whoop)
- **Einflugtempo:** Rolle, Flips und Gier-Snap mit etwa 7 m/s einfliegen: Höhenverlust nur 0,07 bis 0,3 m. Bei 5 m/s ist der Frontflip unbrauchbar und der Verlust liegt bei 0,45 bis 0,6 m. Ausgangstempo etwa 6,4 m/s (Backflip 8,5).
- **Anlauf:** Vor jedem Trick mindestens 6 m gerade Strecke mit konstantem Tempo. Wer noch beschleunigt oder kurvt (Kippwinkel über 50 Grad), verliert die Figur. Die Rolle schlug in diesem Fall am Boden auf. Knicke und Höhenwechsel in den letzten 6 m entfernen (Einstiegstempo P1 stieg so von 5,5 auf 6,6 m/s). Anstiege früh und flach beginnen (unter 5 Grad), steile Wegpunkte kurz vor dem Trick auf 4,4 m/s bremsen. Baukasten-Einstellung `accmax` 6.
- **Pilot hinkt nach:** Er liegt dauerhaft etwa 0,5 m hinter der Sollbahn. Trick-Orte nicht auf Zentimeter planen. Die Anpassung `adapt` richtet den Powerloop-Kreis auf plus/minus 3 cm aus.
- **Powerloop:** Radius 1,8 m bei 5,6 m/s. Der Kreis braucht 1,2 m Einstiegshöhe, der Scheitel liegt 3,6 m darüber. Ausgang nur etwa 4 m/s, deshalb keine Rolle direkt danach. Seitlichen Versatz beim Anflug vermeiden, sonst driftet der Kreis in Hindernisse.
- **Split-S:** Waagerechter Anflug in 3,6 m, Austritt in 1,0 m mit 3,7 m/s und 1,6 bis 2,2 m Versatz nach rechts. Diesen Versatz bei der Hindernissuche einplanen.
- **Flips:** Nach Front- und Backflip fängt der Pilot nicht aktiv ab, Tempospitzen bis 10 m/s. Mittelwerte trotzdem im Soll.
- **Kamera ist empfindlicher als die Props:** Linse 30,5 mm vor und 22 mm über dem Schwerpunkt. 20 bis 30 cm Linsenabstand zu Geländern und Pfosten planen, den Dive 1,0 m über dem Geländer einfliegen.
- **Schneiden:** Die letzten 0,2 s einer CSV nicht verwenden (die Bahn läuft aus).
- **Grenzen:** Stationärer Rückenflug ist unmöglich. Matty-Flip mit Gierteil ist nicht gebaut (keine belastbare Stickbeschreibung). Kehre um Pfosten und Stall liefen nur im Test.
- **Werkzeug:** `dotnet run --no-build -- build lines/<linie>.json [adapt]` baut aus einer JSON-Liste mit Bausteinen (roll, front, back, yaw, loop, split, dive, gate, postturn, stall) eine kollisionsgeprüfte Linie mit Karte und Zeitleiste. Messwerte in `tools/film/whoop_line/out/trickbank.txt`. Erste Wahl für Videos sind `p2_schaukel_v3` (20,5 s, 5,9 m/s) und `p1_wasser_v3` (20,0 s, 5,7 m/s), die Fassungen v1 und v2 sind älter.
- **Noch ungeprüft:** Die echten Unity-Collider gegen v3 (Platanenstämme im Osten von P2, Rutsche P1 Sekunde 17 bis 19). Bei P2 stehen viele Stämme an der Bahn, deshalb dort nur feste Kamerapunkte und Verfolger hinten-oben in den freien Sekunden 2 bis 4, 8 bis 11 und 15 bis 18.

## 6. Lehren aus Kamera und Render v3 (Kamera-Agent, Zahlen aus Testläufen im Spiel)
- **Bewegungsunschärfe:** Nie mit festen 8 Teilbildern. Bildverschiebung je Bild schätzen und die Teilbilder adaptiv wählen (Schritt höchstens 3 px, `opt adapt 3`). Schnelle FPV-Stürze haben 300 bis 900 px Unschärfe. Messung (19 Bilder, P1-Dive-FPV): Schrittweite max. 114 px auf 3 px, Ghosting-Kennzahl 0,47 auf 0,13, Renderzeit etwa doppelt (22 s auf 42 s). 32 feste Teilbilder bleiben bei 28 px Schritt (0,18, 23 s).
- **Technik:** Teilbilder auf der GPU im Linearlicht summieren, 1x mit MSAA statt Supersampling. Feste Kameras kosten etwa 17 bis 35 s Renderzeit je Clipsekunde.
- **Feste Kamera:** Mit dem Kameraplaner suchen (`KinoPlan.cs`, `tools/film/gen_plan_whoop3.py`: freie Kugel, 1,2 m zur Bahn, 150 bis 300 px Whoop), nicht von Hand. Tele-Zoom folgt dem Whoop (etwa 190 px); feste Brennweite nur, wenn Entfernungsverhältnis dmax/dmin höchstens 1,7.
- **Verdeckung:** Die Kronen-Ellipsoide sind zu konservativ (Modell 37 bis 49 Prozent, Bildpixel 100 Prozent). Im Testbild (Karosserieblau) nachprüfen, nicht nur nach Modell entscheiden. Kamera-in-Krone-Hinweise ernst nehmen.
- **Platanenallee (P2):** Bodenkamera (Himmel und Wolken im Hintergrund) und feste Tele-Kamera weit weg funktionieren. Gimbal-Folgekamera findet kaum freie Plätze.
- **Mitzieher:** Ergibt Wischhintergrund, das Whoop bleibt scharf, wirkt filmisch. Hintergrund nie nur Laub (Grünanteil im Planer prüfen); Laub zeigt in der Unschärfe blockige Kanten.
- **Vor jedem Render:** Pfadcheck (`chkm.sh`, Hülle 0,5 m).
- **Kennzahlen:** Die Ghosting-Zahl nur im Vergleich gleicher Szene nutzen (Asphalt zeigt 0,55 ohne Geisterbild). Verlässlich ist der Teilbildschritt in `quality.json`. Die Clip-json enthält zusätzlich Whoop-Pixelsichtbarkeit und Warnungen.
- **Stand:** 12 Clips `_v3` (P2 Split-S, Rolle, Dive, Kettenlücke, Frontflip je fest und Boden, Powerloop Boden; P1 Dive fest) liegen in `film/shots_cine/`. Noch offen: P2 Powerloop fest, P1 Dive fest2 kodieren, P1 FPV neu rendern. Die Whoop-Linien v3 des Technik-Agenten (`f76cd7d`) sind mit dem Planer noch nicht gerendert.
