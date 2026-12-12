# FPV KOBLENZ Cinematic v2: Schnittplan (kein Voice-over)

Umsetzung: `tools/film/cine_edit_v2.py` (baut auf `cine_edit.py`), Musik `cine_music.py` (Abschnitte per `SEC`), Effekte `cine_sfx.py`.
Format 1920x1080, 30 fps, **64,0 s = 128 Schläge bei 120 bpm** (1 Schlag = 15 Bilder). Jeder Schnitt liegt auf einem Schlag.
Ausgabe: `film/out/FPV_Koblenz_Cinematic_v2.mp4` (H.264 High, ca. 18 Mbit/s, AAC 48 kHz), `_preview.mp4`, Kontaktbögen. Lautheit -14 LUFS, True Peak unter -1,5 dBTP.

## Ablauf (Zeit in s)
| Zeit | Teil | Clip | Übergang am Ende |
|---|---|---|---|
| 0-5 | Kalter Einstieg, Tag | A1 Deutsches Eck Luft | hart |
| 5-8 | Tag | A2 Altstadt Luft | **Wand** 8,0 |
| 8-11 | Tag | G1 Gondel Rheinseilbahn | **Mast** 11,0 |
| 11-14 | Tag | F1 Festung | **Wisch** 14,0 (Drop mit Impact) |
| 14-36 | Whoop-Freestyle (Tag) | FPV-Takes P1 (Wasserspielplatz) und P2 (Schaukel), abwechselnd mit festen Kameras | harte Schnitte auf Trick-Einsätze, Zeitlupe 26-28, **Streifen** 36,0 |
| 36-41 | Nacht | N1 Altstadt Nacht | Überblendung 41,0 |
| 41-44 | Nacht | A2N Altstadt Luft Nacht | **Wand** 44,0 |
| 44-49 | Nacht | N2 Gasse Nacht | Überblendung 49,0 |
| 49-52 | Nacht | G1N Gondel Nacht | hart |
| 52-56 | Nacht | A1N Deutsches Eck Luft Nacht (Rückgriff auf den Einstieg) | Überblendung 56,0 |
| 56-64 | Finale | T1 Deutsches Eck, Tag zu Nacht (Überblendung 57-58), Titel 58,0 (Impact), Schlusszeile ab 60,5 | Ausblendung |

Nachtanteil etwa 41 Prozent (36 bis 64 s ohne die ersten 2 s des Finales).

## Whoop-Teil (Flugzeit ft, auf Trick-Einsätze geschnitten; Vorlauf 0,5 s vor dem Einsatz, Einsatz fällt auf den zweiten Schlag)
W01 P1 FPV ft 0,0 (Slalom) | W02 P2 FPV 0,85 (Plattformtunnel) | W03 P1 FPV 2,28 (Anflug Rolle) | W04 P1 fest 3,1 (Rolle) | W05 P1 FPV 4,32 (Gier-Snap) |
W06 P1 FPV 6,86 (Ringsitz-Kehre) | W07 P1 fest 11,21 (Split-S) | W08 P2 fest 6,2 (Powerloop-Einstieg) | **W09 P2 FPV 0,5x, ft 8,0 (Powerloop, Zeitlupe 0,5x zu 1,0x)** |
W10 P2 FPV 15,65 (Anflug Frontflip) | W11 P2 fest 16,55 (Frontflip) | W12 P1 fest 14,11 (Backflip) | W13 P1 FPV 17,08 (Dive) | W14 P2 fest 19,5 (Kettenlücke) | W15 P2 FPV 22,11 (Stall).
FPV-Clips: Variante "hell" (kaum Vignette, keine schwarzen Ecken). Feste Kameras nur, wo der Whoop groß und frei ist (Kameraagent: Whoop mindestens 160 px).

## Technik
- Maskierende Schnitte: Wand 8,0, Mast 11,0, Wisch 14,0, Streifen 36,0, Wand 44,0. Überblendungen 41,0, 49,0, 56,0 und Tag/Nacht im Finale.
- J-/L-Cuts: Seilbahn-Atmo 0,8 s vor G1 und 0,9 s über den Mast, Nachtstadt 1,0 s vor 36,0, zweite Seilbahn-Atmo vor G1N.
- Farbe: Tag warm, Nacht kühl, leichte filmische Kurve, Korn; **Vignette PI/6,5** (bei ffmpeg dunkelt ein größerer Winkel stärker ab; v1 hatte PI/3,4 und zu dunkle Ecken), Whoop-Teil und Finale leicht angehoben.
- Ton: eigene Musik (D-Moll, 120 bpm, Aufbau 0-14, Drop 14-36 mit Halbtakt in der Zeitlupe, ruhige Nacht 36-54, Swell, Impact beim Titel), synthetische Effekte (Propeller mit Tonhöhenkurve, Doppler bei festen Kameras, Mast, Whooshes, Riser, Impacts), Ducking der Musik unter Effekten.
- Schlusszeile als Texteinblendung "Alles simuliert. Alles in Koblenz." (Montserrat, OFL), kein Sprecher.
