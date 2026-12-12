# FPV KOBLENZ Cinematic: Schnittplan (reines Cinematic, kein Voice-over)

Format 16:9, 1920x1080, 30 fps, Ziel 56,0 s (112 Schläge). Takt **120 bpm**: ein Schlag = 0,5 s = 15 Bilder, ein Takt = 2 s = 60 Bilder.
**Jeder Schnitt liegt auf einem Schlag.** Umsetzung: `tools/film/cine_edit.py` (Schnitt), `cine_music.py` (Musik), `cine_sfx.py` (Effekte).
Clips: `film/shots_cine/<Id>/<Id>.mp4` (0,5 s Handles). Die Rollen unten werden in `CLIPMAP` am Anfang von `cine_edit.py` den echten Clip-Ids zugeordnet.

## Dramaturgie (Zeit in s, Schlag in Klammern)

| Zeit | Teil | Rolle (Clip) | Dauer | Übergang am Ende | Musik / Ton |
|---|---|---|---|---|---|
| 0-6 (0) | Kalter Einstieg | A1 Deutsches Eck Luft, Tag, langsame Annäherung | 6 s | harter Schnitt | sofort im Bild, Sub-Drohne, einzelne Glocken, Wind |
| 6-10 (12) | Stadt | A2 Altstadt Luft, Tag | 4 s | **Wand** (8 Bilder, dunkle Fläche füllt das Bild) | Pad setzt ein, langsames Glocken-Arpeggio |
| 10-14 (20) | Aufbau | G1 Gondel der Rheinseilbahn | 4 s | **Mast** (6 Bilder, schmaler dunkler Streifen wie ein Pfeiler) | Kick auf 1 und 3, Seilbahn-Atmo (J-Cut 0,8 s vorher) |
| 14-18 (28) | Aufbau | F1 Festung Ehrenbreitstein, Überflug | 4 s | **Wisch** (Peitschenschwenk mit Richtungsunschärfe, 8 Bilder) | Riser, Snare-Wirbel 8tel, 16tel, 32tel, letzter Schlag leer |
| 18-28 (36) | **Höhepunkt Whoop-Line** | W1 FPV 3 s (E1), W2 FPV 2 s (E1), W3 Verfolger 1 s (E2, Doppler), W4 FPV-Schleife 2 s (E5), Wand 26,0, W5 feste Kamera 2 s (E3) | 1 bis 3 s | harte Schnitte auf den Schlag, einmal Wand (W4>W5) | Drop mit Impact, Kick auf jeden Schlag, Clap 2/4, Hats, Offbeat-Bass, gezupftes 8tel-Arpeggio; Propellersurren folgt der Tonhöhe, Doppler-Vorbeiflug bei fester Kamera |
| 28-30 (56) | Zeitlupe | W6 FPV-Zeitlupe (E6, nativ 0,5x) mit **Geschwindigkeitsrampe** 1,0x > 2,0x (Flug 0,5x > 1,0x) | 2 s | harter Schnitt | Halbtakt, Sub, Propeller fällt in der Tonhöhe, "slowmo_in"/"slowmo_out" |
| 30-36 (60) | Whoop-Finale | W7 feste Kamera Schaukel (E4) 1,5 s, W8 FPV (E1) 2 s, W9 FPV (E1) 2,5 s | 1,5 bis 2,5 s | **Streifen** (dunkler Streifen, 10 Bilder) in die Nacht bei 36,0 | stärkster Teil, 16tel-Hats, Fills, Crash bei 36,0 |
| 36-41 (72) | Gegenpol | N1 Altstadt bei Nacht (ruhig, langsam) | 5 s | Überblendung 14 Bilder | nur Pads, ferne Glocken, Sub-Herzschlag, Stadtatmo (J-Cut 1 s vor dem Bild) |
| 41-46 (82) | Gegenpol | N2 Gasse/Altstadt bei Nacht | 5 s | Überblendung 20 Bilder (Match-Cut über die Fahrtrichtung) | Wasseratmo leise |
| 46-56 (92) | Finale | T1 Deutsches Eck, Tag > Nacht (Überblendung bei 47,6 bis 48,6 s), Titel ab 50,0 s | 10 s | Ausblendung 0,9 s | Swell/Riser 44 bis 50, **Impact beim Titel (50,0)**, aufgelöstes Dm9, Glocken, langes Ausklingen |

Titel (ab 50,0 s, 0,9 s Einblendung): **FPV KOBLENZ**, darunter Linie, Marke **SIMULATION** (Kapitälchen in dünner Kapsel), darunter Quellenzeile "Karten: LVermGeo RLP, OpenStreetMap". Schrift Montserrat (SIL OFL). Keine Firmennamen im Bild.

## Whoop-Line: Zuordnung der echten Clips (Flugzeit ft, Linie `p2_schaukel`)
E1 FPV ft 0 bis 20 (Federwippe 0, Rutschentunnel 2,5, Gier-Snap 5,7, Powerloop 7,7-10,0, Split-S 12,5-13,7, Schaukel-Durchflug 15,6-16,5), E2/E3/E4 feste Kamera (ft 7,2-10,6 / 11,9-14,7 / 15,0-17,5), E5 FPV kurz (ft 7,45-10,45), E6 FPV der ganzen Linie in 0,5x (Clipzeit = 2 x ft).
Schnittfolge: W1 E1 ab 0,0 (6 Schläge), W2 E1 ab 4,7 (4), W3 E2 ab 0,2 (2), W4 E5 ab 0,95 (4), W5 E3 ab 0,4 (4), W6 E6 ab 30,6 mit Rampe (4), W7 E4 ab 0,5 (3), W8 E1 ab 17,0 (4), W9 E1 ab 19,0 (5).
Das Licht des Whoop-Teils wird zwischen 18 und 36 s angehoben (`LIFTS`: Gamma 1,22), die Vignette ist mit PI/3,4 bewusst leicht.

## Schnitttechnik
- **Maskierende Schnitte (fünf):** Wand 10,0 s (A2>G1), Mast 14,0 s (G1>F1), Wisch 18,0 s (F1>W1), Wand 26,0 s (W4>W5), Streifen 36,0 s (W9>N1). Zwei davon sind Bewegungsschnitte (Wisch, Mast), drei Flächenschnitte. Der Mast ist ein schmaler dunkler Balken (6 Bilder). Überblendungen: 41,0 und 46,0 s, Tag>Nacht im Finale 47,6 bis 48,6 s.
- **Geschwindigkeitsrampe** bei W6 (Frame-Blending), Rampenform im Code `SLOWMO`.
- **Match-Cuts:** Richtung und Rotation: der Wisch 18,0 s läuft in Flugrichtung; bei N1>N2 wird, soweit die Clips es hergeben, die Fahrtrichtung beibehalten (Prüfung nach Clip-Eingang, Abweichungen stehen im Bericht).
- **J-/L-Cuts (Ton vor/nach dem Bild):** Seilbahn-Atmo 0,8 s vor G1 und 0,9 s über den Mast hinaus, Propeller 0,12 s vor jedem FPV-Clip, Stadtatmo der Nacht 1,0 s vor 36,0 s, Wind des Einstiegs 0,8 s über F1 hinaus.
- **Farbe:** Tag warm, Nacht kühl (gleiche Kurven wie im Hauptfilm), sanfte filmische Kurve, Vignette, leichtes Korn (`noise=alls=5`). Der Farbwechsel folgt den Schnitten (Rampe 0,45 s bei 36,0 s, 0,6 s bei 46,0 s, 1,2 s bei der Überblendung im Finale).

## Ton
- Musik: eigene Synthese (D-Moll, Add9), 120 bpm, Abschnitte auf Takten, Aufbau zur Whoop-Line, Halbtakt in der Zeitlupe, Nachtteil ohne Schlagzeug. Keine Aufnahmen Dritter.
- Effekte: synthetisch (`cine_sfx.py` + Bank aus `sfx.py`): Whoosh, Riser, Impacts, Propeller dynamisch (Tonhöhe folgt der Rampe), Doppler-Vorbeiflug, Gondelkabine, Mast, Wind, Wasser, Stadtatmo.
- Ducking: Musik wird unter Effekt-Treffern (Impacts, Doppler) um etwa 2 bis 4 dB abgesenkt (Sidechain), Voice-over gibt es nicht.
- Lautheit: zweistufiges loudnorm auf -14 LUFS, True Peak höchstens -1,5 dBTP.
- Optionale Schlusszeile (nicht eingebaut): "Alles simuliert. Alles in Koblenz."

## Ausgabe
`film/out/FPV_Koblenz_Cinematic.mp4` (H.264 High, 18 Mbit/s VBR, AAC 48 kHz), `_preview.mp4` (960x540), Kontaktbögen (`--qa`). In iCloud liegt nur die Hauptdatei mit deutschem Namen.
