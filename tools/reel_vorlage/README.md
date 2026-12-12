# Reel-Vorlage: animierte Erklär-Reels im Hochformat

Themenunabhängige Vorlage für 9:16-Reels (1080x1920, 30 fps, 15 bis 70 s) mit Sprecherstimme, Karaoke-Untertiteln,
Titelwechsel, Neon-Illustrationen, Maskottchen und Zeitleiste. Engine und Inhalt sind getrennt: der Inhalt eines Reels
ist **eine** Datei, `thema.json`. Kosten 0 Euro: freie Stimme (Piper "Thorsten", CC0), selbst erzeugte Musik und Effekte,
freie Schriften.

## Schnellstart: neues Reel in 6 Schritten
1. Einmalig Modelle laden: `./modelle_laden.sh` (Thorsten-Modell nach `modelle/`, pip-Pakete). Voraussetzungen: Python 3, Node 18+ mit `playwright` (oder `playwright-core` plus `CHROME=/pfad/zu/chrome`), ffmpeg.
2. Reel anlegen: `./neues_reel.sh mein_reel` (legt `reels/mein_reel/thema.json` an).
3. `thema.json` ausfüllen: Beats (Sätze), Szenen (Typ, Titel, Daten), Kapitel, Quellenzeile (siehe Dateiformat).
4. Aussprache prüfen: `python3 engine/py/aussprache_pruefen.py reels/mein_reel` (Spracherkennung meldet unsichere Wörter; Umschrift im Feld `aussprache` oder `sprech` eintragen).
5. Probelauf: `./build_reel.sh reels/mein_reel quick` (halbe Auflösung, schnell) und `out/*_kontaktblatt.jpg` ansehen.
6. Endlauf: `./build_reel.sh reels/mein_reel full`, Ergebnisse in `reels/mein_reel/out/`.

## Befehle
| Befehl | Zweck |
|---|---|
| `./neues_reel.sh <Name> [Zielordner]` | legt ein Reel aus `vorlage_leer/thema.json` an |
| `./build_reel.sh <Ordner> quick\|full [Stufe]` | baut das Reel; Stufen `voice`, `prep`, `audio`, `frames`, `encode` oder `alles` (Standard) |
| `./modelle_laden.sh` | lädt Thorsten-Modell, installiert Python-Pakete |
| `python3 engine/py/aussprache_pruefen.py <Ordner> [--nur ID,ID]` | Aussprache-Prüfung (Stimme, dann Spracherkennung) |
| `node engine/drone_check.js --build <Ordner>/build` | Maskottchen-Prüfung: ist es zu den Schlüsselwörtern am Zielelement? |
| `node engine/quiz_check.js` | Zonenprüfung für die Quiz-Engine (nur Referenz-Beispiel) |

Ausgaben in `<Ordner>/out/`: `<Name>.mp4` (Hauptdatei), `<Name>_instagram.mp4` (nur `full`, kleiner), `<Name>_vorschau.mp4`, `<Name>_kontaktblatt.jpg`. Zwischenstände in `<Ordner>/build/` (nicht ins Git).
Umgebungsvariablen: `REEL_MODELLE` (Ordner mit Modell), `REEL_FFMPEG`, `CHROME`, `REEL_CLIPS` (Ordner mit Ingame-Clips), `REEL_PYTHON`, `REEL_WORKERS`.
`quick` = Viewport 540x960 ohne Doppelauflösung, CRF 26; `full` = 1080x1920, 12 Mbit/s (max 16), AAC 192 kbit/s, Lautheit -14 LUFS, True Peak unter -1 dBTP.

## Ordner
```
tools/reel_vorlage/
  build_reel.sh  neues_reel.sh  modelle_laden.sh
  vorlage_leer/thema.json          leeres Gerüst
  presets/fpv-koblenz-v3.json      eingefrorener Look (Dokumentation der Werte)
  engine/
    reel.html                      Seite mit render(t)
    render_story.js  prep_clips.js drone_check.js  quiz_check.js
    js/        lib.js clips.js engine_1.js engine_2.js szenen_basis.js
    maskottchen/  drohne.js kugel.js
    pakete/fpv-koblenz-v3/         feste Szenen des FPV-Koblenz-Reels
    py/        reel_voice.py reel_audio.py aussprache_pruefen.py ... film_basis/ (Musik, Effekte, Stimme)
    aussprache_basis.json          Umschrift-Wörterbuch (FPV, PIDs, ...)
    assets/fonts/                  Montserrat, JetBrains Mono (OFL)
  beispiele/
    testreel/          "Warum ist der Himmel blau", 16 s, ohne Clips (wird bei jedem Selbsttest gebaut)
    fpv-koblenz/       komplettes FPV-Koblenz-Reel: thema.json, referenz.json (v3-Zeitdaten)
    nacht-quiz/        Konfiguration und Quellen-Schnappschuss der Quiz-Engine (Referenz)
  lizenzen/  STIL.md  QUALITAET.md  LIZENZEN.md
```

## Dateiformat `thema.json`
| Feld | Bedeutung |
|---|---|
| `name`, `titel_kurz` | Dateiname; kleiner Titel rechts in der Zeitleiste |
| `engine` | `generisch` (Standard). `quiz` ist nur das Referenz-Beispiel, siehe unten |
| `preset` | Look, derzeit `fpv-koblenz-v3` (fest in der Engine) |
| `maskottchen` | `drohne` (orange FPV-Drohne, drehende Rotoren) oder `kugel`; eigenes: `engine/maskottchen/<name>.js` mit den Globals `droneG, dBody, rotors, trail` |
| `stimme` | `length` (Tempo, größer = langsamer), `lead` (Stille vor dem ersten Satz), `gapscale` (Pausen), `pitch`, `target` (LUFS der Sprache) |
| `aussprache` | Wörterbuch `{"Wort": "Sprech-Umschrift"}`, ergänzt `aussprache_basis.json` |
| `beats` | Liste `{id, text, sprech?, pause?, at?}`; jeder Beat wird einzeln gesprochen. `text` = Untertitel, `sprech` = Text oder Liste aus Texten und Pausenzahlen, wenn die Umschrift vom Untertitel abweichen muss, `pause` = Sekunden danach, `at` = fester Start |
| `kapitel` | `[["hook","H1"],["eins","B1"],...]` = Beschriftung der Marken in der Zeitleiste und der Beat, bei dem sie beginnt |
| `szenen` | Liste `{id, typ, beat, titel:[Zeile1, Zeile2], daten, anker:[{beat, wort, off?}]}`; Szene beginnt mit ihrem Beat, endet 0,3 s nach dem Start der nächsten; `anker` = Wörter, zu denen das Maskottchen hinfliegt und Elemente aufleuchten |
| `paket`, `paket_skripte` | feste Szenen eines Pakets statt generischer Typen (`fpv-koblenz-v3`) |
| `clips_quellen` | Namen und Dauern der Ingame-Clips (`typ: clip`), Dateien liegen in `REEL_CLIPS` |
| `audio` | `riser_vor_szene`: Szene, vor der ein Riser steigt |
| `laenge_s` | Mindestlänge |
| `quelle` | kleine Quellenzeile am Ende |

Szenentypen (`engine/js/szenen_basis.js`) und ihre `daten`:
`stichwort {wort, unter}` Ring mit großem Wort; `liste {kopf, punkte[]}` Checklisten-Karte; `karten_ab {a, b, gewinner:"a"|"b"}` zwei Karten, Umdrehen, eine leuchtet; `schleife {tore}` Rennstrecke mit nummerierten Toren, Maskottchen fliegt eine Runde; `diagramm {x, y}` steigende Kurve mit Fragezeichen; `figur {punkte[]}` Silhouette im Scheinwerfer; `handy {zeilen[]}` Handy-Mockup; `ebenen {ebenen[]}` gestapelte Ebenen; `clip {quelle, grade?}` Vollbild-Clip (`quelle` = Schlüssel aus `clips_quellen`).

## Clips einbauen
Szene `{"typ":"clip","daten":{"quelle":"S01"}}`, Eintrag in `clips_quellen` (`{"S01": {"f": "unterordner/datei.mp4", "d": 6.5}}`, `f` = Pfad unter `REEL_CLIPS`, `d` = Dauer in s), Ordner per `REEL_CLIPS` angeben (Hochformat-Varianten optional `REEL_CLIPS916`). `build_reel.sh` zerlegt die Clips vor dem Rendern in Einzelbilder (`prep_clips.js`). Die Clips selbst gehören nicht in die Vorlage.

## Maskottchen wechseln
In `thema.json` `"maskottchen": "kugel"` setzen oder eine Datei `engine/maskottchen/<name>.js` nach dem Muster `drohne.js` anlegen. Danach `node engine/drone_check.js --build <Ordner>/build` aufrufen: die Prüfung misst für jedes Schlüsselwort den Abstand zwischen Maskottchen und Zielelement (Toleranz 45 px bei 540x960) und die Ankunftszeit (spätestens 0,35 s nach dem Wort).

## Nacht-Quiz (Referenz-Beispiel)
`beispiele/nacht-quiz/` enthält Konfiguration (Zeitmodell 133 BPM, Orte, Hooks, Sprechtext) und einen Schnappschuss der Quellen. Die Quiz-Engine ist fest verdrahtet und nicht verallgemeinert; sie baut mit `tools/story/build_quiz.sh` (Mac, braucht Ingame-Clips). `build_reel.sh` bricht bei `engine: quiz` mit einem Hinweis ab.

## Was nicht verallgemeinert ist
- Das FPV-Szenenpaket (`pakete/fpv-koblenz-v3`, u. a. Funke, Handy-Werkstatt, Ebenen-Stapel mit Ingame-Clips) ist fest verdrahtet; die generischen Typen sind einfacher.
- Das Nacht-Quiz (siehe oben).
- 16:9 gibt es nur über das FPV-Paket (`--fmt 16x9` in `render_story.js`); generische Szenen sind für 9:16 gelayoutet.
- Der Look ist ein einziges Preset; `presets/fpv-koblenz-v3.json` dokumentiert die Werte, ändert sie aber nicht.
- Musik: ein Stil (Pad und sparsamer Puls); Tonart/Tempo stehen in `engine/py/reel_audio.py`.
- Das Reproduzieren des FPV-Reels ist nicht bitgenau: Beats liegen bis 0,7 s anders als im v3-Lauf (Sprachsynthese), 21 gleiche Szenen.
