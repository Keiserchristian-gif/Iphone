# Film „FPV KOBLENZ“: Quellen und Lizenzen (11.12.2026)

Budget 0 €. Alles im Film ist selbst erzeugt oder frei lizenziert. Es werden keine fremden Aufnahmen, keine
Stock-Musik und keine Sound-Bibliotheken benutzt.

| Bestandteil | Herkunft | Lizenz |
|---|---|---|
| Sprecherstimme | Modell `de_DE-thorsten-high` (Thorsten-Voice, Aufnahmen von Thorsten Müller) aus `rhasspy/piper-voices` | CC0 1.0 (gemeinfrei) |
| Sprachsynthese-Programm | `piper-tts` 1.9.x (OHF-Voice/piper1-gpl) mit espeak-ng, lokal als Werkzeug im venv | GPL-3.0-or-later (nur das Programm; der erzeugte Ton ist die Ausgabe der CC0-Stimme, das Programm wird nicht weitergegeben) |
| Schrift im Titel | Montserrat (Variable Font, `google/fonts`, `ofl/montserrat`), Datei `film/assets/fonts/Montserrat-VF.ttf`, Lizenztext `Montserrat-OFL.txt` daneben | SIL Open Font License 1.1 |
| Musik | selbst synthetisiert mit `tools/film/music.py` (numpy: Pads, FM-Glocken, Sinus-Puls, erzeugter Nachhall) | eigenes Werk, keine Samples |
| Soundeffekte | selbst synthetisiert mit `tools/film/sfx.py` (Rauschen, Filter, Sinus, FM) | eigenes Werk, keine Samples |
| Cinematic-Film: Musik | selbst synthetisiert mit `tools/film/cine_music.py` (D-Moll, 120 bpm, Sägezahn-Pads, FM-Glocken, synthetisches Schlagzeug, erzeugter Nachhall) | eigenes Werk, keine Samples |
| Cinematic-Film: Effekte | selbst synthetisiert mit `tools/film/cine_sfx.py` (Doppler-Propeller, Mast, Kabine, Riser, Impacts, Atmo) | eigenes Werk, keine Samples |
| Cinematic-Film: Schnitt, Titel | `tools/film/cine_edit.py` (ffmpeg, numpy), Titel in Montserrat (OFL, siehe oben), Bildmaterial aus der eigenen Unity-Simulation mit Karten LVermGeo RLP und OpenStreetMap | eigenes Werk, Quellenzeile im Titel |
| Bilder | Renderings des Spiels (Unity) aus Karten- und Geländedaten | Kartenquellen: LVermGeo RLP (Landesamt für Vermessung und Geobasisinformation Rheinland-Pfalz, Datenlizenz Deutschland, Namensnennung), OpenStreetMap-Mitwirkende (ODbL); Nennung im Abspann: „Karten: LVermGeo RLP, OpenStreetMap“ |
| Werkzeuge | ffmpeg (aus `imageio-ffmpeg`, BSD-2 für das Python-Paket, das Programm ist GPL), numpy, scipy (BSD), Pillow (HPND) | nur zum Erzeugen benutzt, nichts davon steckt im Film |

## Hinweise
- Die Stimme im Film ist ausschließlich Thorsten (CC0). Die Stimme aus dem Referenzvideo des Nutzers (Instagram-Reel
  von Dritten) wird weder geklont noch nachgebaut; es wurde nur ein freies Profil mit ähnlichem Charakter gewählt
  (tief, ruhig, männlich, Grundton etwa 105 bis 120 Hz).
- Vorlagenfotos (Wikimedia, CC BY/BY-SA) kommen nicht im Film vor.
- Keine Firmennamen oder Logos im Bild.

## Ergänzung: Erklärvideo „FPV Koblenz: die Story“ (`tools/story/`, 11.12.2026)
| Bestandteil | Herkunft | Lizenz |
|---|---|---|
| Sprecherstimme | `de_DE-thorsten-high` (Thorsten-Voice) aus `rhasspy/piper-voices`, per Piper (`piper-tts`) synthetisiert | CC0 1.0 |
| Schrift Titel/Untertitel | Montserrat ExtraBold, Bold, Regular (`JulietaUla/Montserrat`, Release-TTF) | SIL Open Font License 1.1 (Veröffentlichung erlaubt) |
| Schrift Zeitleiste | JetBrains Mono Bold (lokal installiert) | SIL Open Font License 1.1 |
| Musik, Effekte | selbst erzeugt (`tools/film/music.py`, `sfx.py`, `tools/story/audio_story.py`), keine Samples | eigenes Werk |
| Grafik, Maskottchen (orange FPV-Drohne), Animation | selbst als SVG/CSS/JS gezeichnet (`tools/story/*.js`) | eigenes Werk |
| Wort-Zeitpunkte | `faster-whisper` (MIT) mit Modell „small“ (OpenAI Whisper, MIT), nur lokal zum Messen der Wortgrenzen; es steckt nichts davon im Video | MIT |
| Kartenquellen (nur als Angabe im Schlussbild) | „Daten: LVermGeo RLP, OpenStreetMap“ | dl-de/by-2-0 und ODbL |
- Das fremde Reel diente nur als Stilvorlage (Dramaturgie, Aufbau, Rhythmus). Weder Texte, Grafiken, Maskottchen, Namen
  noch die Stimme wurden übernommen oder nachgebildet. Keine Firmennamen oder Logos im Bild.

## Ergänzung: Ingame-Fassung des Erklärvideos (`FPV_Koblenz_Story_Ingame.mp4`, 11.12.2026)
| Bestandteil | Herkunft | Lizenz |
|---|---|---|
| Ingame-Aufnahmen (Koblenz Tag und Nacht, Werkstatt) | eigene Renderings des Simulators (Kamera-Agent, `film/shots`, `film/shots916`), stumm; Gelände und Gebäude aus LVermGeo RLP (dl-de/by-2-0) und OpenStreetMap (ODbL) | eigenes Werk, Datenquellen siehe oben |
| Atmosphäre (Wind, Wasser, Nacht, Propeller) | selbst erzeugt (`tools/film/sfx.py`, `tools/story/atmo_loops.py`) | eigenes Werk |
| Schriften | Montserrat und JetBrains Mono liegen als TTF in `tools/story/assets/fonts/` | SIL Open Font License 1.1 |
| Sprecherstimme, Musik, Grafik | wie oben (Thorsten CC0, selbst erzeugt) | CC0 / eigenes Werk |
- Der Titel der Werkstatt-Aufnahmen wird durch den Zuschnitt nicht gezeigt. Keine Referenzfotos, keine fremden Reels als Material.
- v2: Hochformat-Clips aus `film/shots916v2` und `film/shots916` (eigene Renderings des Simulators, stumm). Farbkorrektur, Schnitt, Ton wie oben, keine weiteren Fremdquellen.
