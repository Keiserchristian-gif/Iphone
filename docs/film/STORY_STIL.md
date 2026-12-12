# Erklärvideo „FPV Koblenz: die Story“ – Stilbeschreibung

Ein Hochformat-Reel (1080 x 1920, 30 fps, rund 58 s), nachgebaut im **Stil** eines animierten Storytelling-Reels, mit
eigenem Inhalt, eigener Grafik, eigenem Maskottchen und eigener Stimme. Nichts vom fremden Reel (Texte, Slogans,
Grafiken, Namen, Maskottchen, Stimme) wurde übernommen.

## Gelernte Regeln

**Dramaturgie.** Das Vorbild erklärt eine Story-Schleife aus vier Schritten und zeigt jeden Schritt an einem Beispiel:
1. Einsatz (eine Figur, etwas steht auf dem Spiel, Druck), 2. große Frage (ein offener Punkt), 3. Finte (man erwartet A,
bekommt B), 4. neuer Haken (die Antwort öffnet die nächste Frage, die Schleife startet neu). Vorn steht ein Hook, am
Ende ein Aufruf (speichern). **Ein Satz = ein Bild.** Alle 2,5 bis 6 s wechseln Titel und Szene.

**Eigene Umsetzung.** Der Film erzählt die Entstehung des Simulators als genau diese Schleife. Das Schleifen-Bild ist
eine eigene FPV-Rennstrecke (geschlossener, unregelmäßiger Kurs) mit vier nummerierten Toren; die Drohne fliegt durch
Tor 4 zurück durch Tor 1 und schließt so die Schleife (Szene „Die Schleife startet neu“).

**Optik.**
- Hintergrund fast schwarz (#060607) mit weichem hellem Schimmer in der Mitte (Radialverlauf), Randabdunklung und
  leichter bewegter Körnung (Rauschkachel, pro Bild verschoben, 7 % Deckkraft).
- Titel oben, zwei Zeilen, GROSSBUCHSTABEN, Montserrat ExtraBold 42 px (bei 540 px Breite, also 84 px im fertigen Bild),
  weiß mit weichem Glühen, darunter eine kurze Linie (56 px). Wechsel: alter Titel gleitet 14 px nach oben und blendet
  mit Unschärfe aus (0,25 s), neuer kommt 18 px von unten, Unschärfe 7 px auf 0 (0,5 s). Zu lange Zeilen werden auf
  470 px Breite eingepasst.
- Mitte: Illustration im Neon-Strichstil (helles Grau/Weiß, 2,4 px, Glühen per Schlagschatten). Elemente zeichnen sich
  mit stroke-dashoffset auf (pathLength = 1) oder poppen per gedämpfter Feder (Überschwingen) auf. Was nicht im Fokus
  ist, wird auf 26 bis 45 % abgedunkelt, was wichtig ist, leuchtet (Karte B, aktive Checklistenzeile, Tor).
- Maskottchen: kleine orange FPV-Drohne (#ff6a2b, vier Rotoren mit drehenden Blättern, Kamera vorn). Sie fährt auf
  eigenen Bahnen durch jede Szene (Bogenfahrten, Kreis um den Globus, Slalom, Runde durch die Tore, Wellenflug über
  die Karte), neigt sich in die Fahrtrichtung, schwebt leicht und reagiert (Pop, Salto, Nicken).
- Untertitel: eine Zeile, 3 bis 5 Wörter (höchstens 23 Zeichen, sonst zweite Zeile), Montserrat Bold 33 px, weiß.
  Das gesprochene Wort liegt in einer abgerundeten hellen Box (dunkle Schrift), die zum nächsten Wort gleitet (0,07 s);
  gesprochene Wörter weiß, kommende bei 33 % Deckkraft. Die Zeile wechselt mit dem ersten Wort der nächsten Gruppe.
- Zeitleiste ganz unten: dünne Linie, Spielkopf, Kapitelmarken in Monospace-Kleinbuchstaben (hook, 1, 2, finte,
  haken, ende), links „0:12 / 0:57“, rechts „fpv koblenz: die story“. Keine Bedienflächen einer Plattform.

**Ton.** Sprecherstimme führt (Piper „Thorsten“, CC0), ruhige selbst erzeugte Musik darunter (Pad, sparsamer Puls,
Glocken), Musik unter der Stimme um 9 dB abgesenkt (Ducking, Anstieg 0,06 s, Rückkehr 0,45 s). Effekte: Whoosh bei jedem
Titelwechsel, Pop/Tick beim Auftauchen von Elementen, helles Klingen bei der Finte (Karte B dreht sich) und bei der
Quelle/Importmoment, Funkeln beim Nachtmodus, sanfter Riser vor dem Schluss. Ziel −14 LUFS, Spitzen unter −1,5 dBTP.

## Pacing und Maße (9:16)
| Wert | Maß |
|---|---|
| Bühne (CSS-Pixel, Faktor 2) | 540 x 960 |
| Titel | y 84 (zwei Zeilen à 47 px), Linie darunter |
| Illustrationsfläche | y 215 bis 660, Mitte (270, 440) |
| Untertitel | y 716, 33 px |
| Zeitleiste | y 812, Spur x 36 bis 504, Beschriftung 11,5 px Mono |
| Freier Rand unten | 100 px (Platz für Bedienelemente der Plattform) |
| Szenen | 18 in 58 s, 2,3 bis 5,2 s lang, Titel läuft 0,32 s vor der Stimme ein |
| Szenenwechsel | 0,3 s Überblenden (Deckkraft, 3 % Zoom), Titel getrennt mit Unschärfe |
| Pause nach Satz | 0,15 bis 0,6 s (kurz im Absatz, länger beim Szenenwechsel) |
| Stimme | Piper de_DE-thorsten-high, Tempo 0,93, Tonhöhe −0,8 Halbtöne |

## Ablauf der Dateien
- `tools/story/story_text.py` Sprechtext (ein Beat pro Satz), `voice_story.py` Stimme und Wort-Zeitpunkte
  (Spracherkennung `align_whisper.py` als lokale, freie Hilfe; Rückfall auf Silben-Heuristik), erzeugt `timeline.json`.
- `tools/story/story.html` mit `lib.js`, `scenes1..4.js`, `engine.js`: `render(t)` ist deterministisch (reine Funktion
  der Zeit). `render_story.js` rendert Bild für Bild mit Playwright, `audio_story.py` mischt den Ton, `build_story.sh`
  führt alles aus (`build_story.sh 9x16` oder `16x9`). `snap.js` und `sheet.py` zum Prüfen einzelner Bilder.
- Ausgabe: `film/out_story/FPV_Koblenz_Story.mp4` (nicht im Git).

## Ingame-Fassung (Clips statt reiner Illustration)
- Die Illustrationen (Schleife, Karten A/B, Ebenen, Funke, Checkliste) bleiben als Erklärteil. Dazwischen belegen echte Ingame-Clips
  jeden Satz: Neon-Fenster (abgerundetes Rechteck, Leuchtkante, Pille mit Ortsname, Drohne läuft am Rand entlang) und zwei
  Vollbild-Momente (Tag wird Nacht, Finale) mit dunklen Verläufen unter Titel und Untertiteln.
- Technik: `prep_clips.js` schneidet jeden Clip pro Verwendung zu und schreibt JPEG-Bildfolgen (Hochformat nativ aus `film/shots916`,
  wenn READY vorhanden, sonst 16:9-Zuschnitt); `clips.js` zeigt sie in `foreignObject`-Fenstern, `render_story.js` wartet je Bild auf
  `flushDecodes()`. Mac-Build: `film/story/sync_story.sh`, dann `build_mac.sh quick|full all`. Ton: `audio_story.py` erzeugt
  `assets/audio_ingame.m4a` (Stimme, Musik mit Ducking, Effekte, Atmo, -14 LUFS).
- Ausgabe: `film/out_story/FPV_Koblenz_Story_Ingame.mp4` (nicht im Git).

## Ingame v2 (mehr Vollbild, Werkstatt-Kamerafahrt)
- Rhythmus Grafik, Vollbild, Grafik: Vollbild-Hochformat (1080x1920 nativ) bei Hook (S04), Echte Orte (S05, S06, S07 mit Peitschenschwenk-Schnitten), Fliegen (S08, S09),
  Tag und Nacht (S11, dann S13 und S12) und Finale (S14 mit Checkliste). Fenster nur noch fuer kleine Belege (Wiese in der Gedankenblase, Karte B/Gelaende, Rohbau zu fertig).
- Vollbild: dunkle Verlaeufe unter Titel und Untertiteln (`#gtop`, `#gbot`), Maskottchen klein (Skalierung 0,85) am Rand, Ortsangabe als kleine Pille ueber den Untertiteln.
- Kamera: `cam` je Segment (Push-in 1,0 bis 1,16; in der Werkstatt 1,6x Zoom mit Zug von Rate-Kurve zu Gaskurve und zum Einfuegen-Feld), `ramp()` fuer Speed-Ramps,
  `whip` fuer Peitschenschwenk (Verschiebung plus Bewegungsunschaerfe, Whoosh-Ereignis `whip`), Riser vor Tag-zu-Nacht. Schnitte liegen kurz vor dem gesprochenen Wort (Stimme fuehrt).
- Farbe (in `prep_clips.js` eingebrannt): Tag waermer, Nacht kuehler mit angehobenen Lichtern; feines Korn (1 Pixel, 4,5 %), Vignette.
- Werkstatt: Panel-Zuschnitt beginnt bei y=192 (Quellbild 1080p), dadurch ist der Titel mit dem Modellnamen auf keinem Bild sichtbar.
- Untertitel: je Wort eine eigene Box, weich ueberblendet (kein Gleiten), jedes Wort mindestens 2 Bilder aktiv.
- Hochformat-Quellen in Vorrang: `film/shots916v2` vor `film/shots916` vor 16:9-Zuschnitt (`prep_clips.js`). Mac-Build: `film/story/build_v2.sh quick|full all`
  (2-Pass x264, Hauptdatei unter 40 MB, zusaetzlich Instagram-Fassung mit ca. 2,5 Mbit/s und AAC 128k).

## v3: Aussprache und Drohnen-Markierung

**Aussprache.** Untertitel behalten die richtige Schreibweise, nur der Synthese-Text (`speak` in `tools/story/story_text.py`) bekommt Umschriften.
Gewaehlt per Spracherkennung (`tools/story/pron_test.py`, faster-whisper small, deutsch; Treffer = Zielwort im Transkript, Wahrscheinlichkeit = Wortsicherheit):
FPV "Aeff-Pe-Fau" (100 %, 0,97), Rates "Rates," (100 %, 0,81), PIDs "Pi Ai Di" (100 %, 0,95), Quad "Quad", Whoop "Whup", Freestyler "Frie-Stailer",
Betaflight "Beta-flait" (100 %, 0,83), Claude "Klod" (100 %, 0,83), KI "Ka I" (100 %, 0,94), OpenStreetMap "Oupen-Striet-Mäp" (83 %, 0,65), Setup "Setapp" (100 %, 0,75).
Die v2-Umschrift "Reits" wurde als "Reiz" erkannt (0 %), "Kwod" als "Karboot" (0 %). Stimme: Tempo 1,08, noise 0,45/0,6, Hochpass 80 Hz, Praesenz +2,5 dB (3,2 kHz) und +1,5 dB (4,2 kHz), leichter De-Esser, weniger Raum.
Messwerte stehen in `tools/story/assets/hoerproben/pron_runde*.json`; Hoerprobe: `tools/story/hoerprobe.py`.

**Drohnen-Cues.** `cues(sceneId, [{t: Wortzeit, at: [x,y], el|box: Ziel}])` in `lib.js`: Abflug 0,2 s vor dem Schluesselwort, Ankunft innerhalb 0,3-0,5 s, danach Schweben bis zum naechsten Abflug.
`tools/story/drone_check.js` misst bei jedem Cue den Abstand Drohnenmitte zur Zielbox (Toleranz 45 css-px = 90 px bei 1080x1920) und die Ankunftszeit.
v3: 47 Pruefpunkte, 0 Verstoesse; die v2-Bahn gegen dieselben Ziele (`drone_check_old.js`): 27 von 47 ausserhalb der Toleranz.
Zwei Schluesselwoerter, die weniger als ca. 0,55 s auseinander liegen, koennen nicht beide angeflogen werden (Szenenstart-Anker bei "Seine Stadt", "Aber kann KI"); Wortvergleich mit `=wort` ist exakt.

## Nacht-Quiz (Q-24 / Q-13), Quellcode in tools/story/

Eigene Seite `quiz.html` + `quiz.js` (Zeit 133 BPM, 1 Schlag = 60/133 s, ein Ort = 8 Schlaege = 3,609 s: 2,6 s Nacht mit Countdown-Balken, Zeitwisch Nacht zu Tag 2,6 bis 2,85 s auf derselben Kamerabahn, Ortsname). Danach Raster, Schlusssegment (Aufruf, Schlussbild waechst aus Kachel 1 und ist das erste Bild: Schleife).
Ablauf: `quiz_text.py` (Sprechzeilen, Umschriften) -> `voice_quiz.py --name q24_HA --hook HA [--version q13 --total 12.634]` (Piper/Thorsten, Whisper-Wortzeiten, `assets/quiz/<v>_timeline.js`) -> `node render_story.js <dir> --page quiz.html --v <v> --prep` (Events) -> `audio_quiz.py <v>` (Musik 133 BPM, Ducking 9 dB, -14 LUFS, True Peak <= -1,5 dBTP, AAC 192k nach `assets/quiz/<v>_audio.m4a`) -> auf dem Mac `build_quiz.sh <v> quick|full` (Bilder, 1080x1920, 12 Mbit/s). Pruefung: `node quiz_check.js <v>` misst Text, Zaehler, Marke "SIMULATION" und Quellenzeile in allen Bildern gegen die Sicherheitszone (Buehne x 45..450, y 135..625 = 90..900 / 270..1250 px).
Clips: `shots916v2/Q1..Q4 t/n` (Tag/Nacht-Paare, gleiche Bahn und gleicher Handkamera-Seed), vom Kamera-Agenten gerendert, nicht im Repo.
Hinweis: `speed: 0` in `clipStack` wird als 1 gewertet (`sg.speed || 1`), fuer ein Standbild `1e-9` verwenden.
