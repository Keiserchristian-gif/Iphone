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
