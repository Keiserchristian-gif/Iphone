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
| 18-28 (36) | **Höhepunkt Whoop-Line** | W1 FPV 3 s, W2 Verfolger 2 s, W3 FPV 2 s, W4 Verfolger 2 s, W5 FPV 1 s | je 2 bis 3 s | harte Schnitte auf den Schlag, einmal Wand (W3>W4) | Drop mit Impact, Kick auf jeden Schlag, Clap 2/4, Hats, Offbeat-Bass, gezupftes 8tel-Arpeggio; Propellersurren der Whoop (FPV) folgt der Tonhöhe, Doppler-Vorbeiflug bei Verfolger |
| 28-30 (56) | Zeitlupe | W6 Verfolger mit **Geschwindigkeitsrampe** (1,0 > 0,3 > 0,25 > 1,5) | 2 s | harter Schnitt | Halbtakt, Sub, Propeller fällt in der Tonhöhe, "slowmo_in"/"slowmo_out" |
| 30-36 (60) | Whoop-Finale | W7 FPV 2 s, W8 Verfolger 1 s, W9 FPV 1 s, W10 Verfolger 1 s, W11 FPV 1 s | 1 bis 2 s | **Streifen** (dunkler Streifen, 10 Bilder) in die Nacht | stärkster Teil, 16tel-Hats, Fills, Crash bei 36,0 |
| 36-41 (72) | Gegenpol | N1 Altstadt bei Nacht (ruhig, langsam) | 5 s | Überblendung 14 Bilder | nur Pads, ferne Glocken, Sub-Herzschlag, Stadtatmo (J-Cut 1 s vor dem Bild) |
| 41-46 (82) | Gegenpol | N2 Gasse/Altstadt bei Nacht | 5 s | Überblendung 20 Bilder (Match-Cut über die Fahrtrichtung) | Wasseratmo leise |
| 46-56 (92) | Finale | T1 Deutsches Eck, Tag > Nacht (Überblendung bei 47,6 bis 48,6 s), Titel ab 50,0 s | 10 s | Ausblendung 0,9 s | Swell/Riser 44 bis 50, **Impact beim Titel (50,0)**, aufgelöstes Dm9, Glocken, langes Ausklingen |

Titel (ab 50,0 s, 0,9 s Einblendung): **FPV KOBLENZ**, darunter Linie, Marke **SIMULATION** (Kapitälchen in dünner Kapsel), darunter Quellenzeile "Karten: LVermGeo RLP, OpenStreetMap". Schrift Montserrat (SIL OFL). Keine Firmennamen im Bild.

## Schnitttechnik
- **Maskierende Schnitte (fünf):** Wand 10,0 s (A2>G1), Mast 14,0 s (G1>F1), Wisch 18,0 s (F1>W1), Wand 25,0 s (W3>W4), Streifen 36,0 s (W11>N1). Zwei davon sind Bewegungsschnitte (Wisch, Mast), drei Flächenschnitte.
- **Geschwindigkeitsrampe** bei W6 (Frame-Blending), Rampenform im Code `SLOWMO`.
- **Match-Cuts:** Richtung und Rotation: der Wisch 18,0 s läuft in Flugrichtung; bei W5>W6 und N1>N2 wird, soweit die Clips es hergeben, die Fahrtrichtung beibehalten (Prüfung nach Clip-Eingang, Abweichungen stehen im Bericht).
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
