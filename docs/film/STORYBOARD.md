# Film: „FPV KOBLENZ“ (Storyboard, 11.12.2026)

Wunsch des Nutzers: ein cinematischer Kurzfilm, etwa 30 Sekunden, bei besseren Clips bis höchstens 60 Sekunden,
**16:9, 1920×1080** (hochskaliert ist erlaubt). Zeigt Details aus Koblenz bei Tag und Nacht und den Aufbau von null
bis zum heutigen Produkt. Mit Sprecher Claude in der Ich-Form (freie Stimme), J-Cuts, maskierenden Schnitten, B-Roll, filmischen
Soundeffekten und ruhiger Hintergrundmusik. Ziel: **45 bis 50 Sekunden**.

## Technische Vorgaben
- Ausgabe: `film/out/FPV_Koblenz.mp4` auf der SSD (`/Volumes/Externe SSD/FPV-Sim/film/`): H.264, 1920×1080, 30 fps,
  AAC 48 kHz Stereo, Lautheit etwa −14 LUFS, Spitze höchstens −1 dBTP.
- Werkzeug auf der SSD: `film/tools/venv` mit numpy, scipy, **imageio-ffmpeg** (ffmpeg-Binary:
  `film/tools/venv/bin/python -c "import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())"`) und **piper-tts**.
  Es gibt kein ffmpeg im System. Nichts ausserhalb von `film/` installieren.
- Schnittstelle zwischen den beiden Aufgaben: jeder Clip liegt in `film/shots/<id>/` als `<id>.mp4`
  (1920×1080, 30 fps, stumm, H.264 hohe Qualität, je 0,5 s Vorlauf und Nachlauf als „Handles“ für Übergänge) und
  `<id>.json` (Dauer ohne Handles, Notizen). Erst wenn die Datei `READY` im Ordner liegt, ist der Clip fertig.

## Regeln
- **Budget 0 €.** Alles ist selbst erzeugt oder frei lizenziert (CC0). Keine Higgsfield-Credits.
- **Stimme:** die freie, CC0-lizenzierte Stimme **Thorsten (Piper, de_DE-thorsten-high)**, Datei
  `film/audio/voices/de_DE-thorsten-high.onnx`. Die Stimme aus dem Referenzvideo des Nutzers (ein Instagram-Reel
  von Dritten) wird **nicht nachgebaut oder geklont**. Es wird nur ein freies Stimmprofil mit ähnlichem Charakter
  verwendet (tief, ruhig, männlich).
- **Musik und Soundeffekte** werden selbst synthetisiert (numpy), keine fremden Aufnahmen.
- Keine Firmennamen oder Logos im Bild. Die Kartenquellen stehen im Abspann.
- Vorlagenfotos (Wikimedia, CC BY/BY-SA) nie im Film, nur zum Ansehen (docs/agenten/REFERENZ.md).
- Keine Prozesse des Nutzers beenden (Unity-Editor PID 89112), nie vom Mac pushen, keine Pull Request.

## Aufbau (Clips, Zieldauer ohne Handles)

| Id | s | Inhalt | Kamera / Look |
|---|---|---|---|
| S01_wiese | 5,5 | **Null:** Testwiese im Morgenlicht, ein Tor, der Whoop steht im Gras. | Langsame Fahrt auf Tor und Drohne zu, Schärfe auf den Props. |
| S02_gelaende | 2,5 | Koblenz nur als **Gelände und Wasser**, weiss/Ton, ohne Häuser. Rhein und Mosel am Deutschen Eck. | Hohe Vogelperspektive, langsam rückwärts. |
| S03_rohbau | 2,5 | Dieselbe Kamera: **Gebäude als weisse Rohbau-Klötze**, von der Mitte nach aussen erscheinend. | gleicher Pfad wie S02 (Fortsetzung). |
| S04_fertig | 2,5 | Dieselbe Kamera: **fertige Stadt** mit Fassaden, Bäumen, Wasser (Tag). | gleicher Pfad wie S02. |
| S05_denkmal_tag | 3,5 | **Kaiser-Wilhelm-Denkmal** am Deutschen Eck, tiefer Halbkreis um den Sockel, Sonne im Gegenlicht. | Gleitflug 8 bis 15 m über dem Platz. |
| S06_gasse_tag | 3,5 | **Altstadtgasse** (Kornpfortstraße o. ä.), tiefes Gleiten zwischen Fassaden, endet an einer Wand oder einem Baumstamm, der das Bild füllt (maskierender Schnitt). | Kamera 2 m, leichte Handkamera-Bewegung. |
| S07_seilbahn | 3,0 | **Seilbahn** über dem Rhein, Gondel, dahinter die Festung Ehrenbreitstein. | Seitliche Fahrt neben der Gondel. |
| S08_whoop_spielplatz | 4,0 | **Whoop-FPV** durch den Spielplatz am Peter-Altmeier-Ufer (Schaukel, Rutsche, Zaun) in 40 bis 60 cm Höhe. | FPV-Sicht, 25° Kameraneigung, leichtes Analog-Rauschen. |
| S09_freestyler_rhein | 4,0 | **5-Zoll-Freestyler:** Sturzflug von der Festungsmauer hinab, schnell über den Rhein, unter der Pfaffendorfer Brücke durch. | FPV-Sicht, schnell, Bewegungsunschärfe. |
| S10_werkstatt | 4,0 | **B-Roll Werkstatt:** Rates-Kurve, Gaskurve mit Schwebepunkt, Import-Seite, OSD. | Bildschirm in 1080p, langsamer Zoom. |
| S11_nacht_umschalten | 3,5 | Wie S05, aber das Licht wechselt von **Tag zu Nacht** (Überblendung zweier Renderings desselben Pfads). | Gleitflug am Denkmal. |
| S12_nacht_wasser | 4,0 | **Nacht:** tief über dem Rhein, Spiegelungen von Laternen und Fenstern, Seilbahn-Gondeln leuchten. | Gleitflug 1 bis 3 m über dem Wasser. |
| S13_nacht_gasse | 3,0 | **Nacht-Gasse** mit warmem Fensterlicht, Neon-Ladenschildern und Autoscheinwerfern. | Kamera 2 m, langsam. |
| S14_finale | 4,5 | **Nacht-Totale** Deutsches Eck, die Kamera steigt auf und zieht sich zurück. Titel kommt im Schnitt. | Aufsteigender Kranflug. |

Der Pfad aus S02 bis S04 ist derselbe Kamerapfad mit drei Zuständen (Gelände, Rohbau, fertig). Die Zustände werden
im Spiel geschaltet (Materialien tauschen, Kacheln nach Abstand zeigen), nicht im Schnitt gefaked.

## Sprecher (Thorsten, ruhig, tief; Zeiten sind Richtwerte, der Schnitt passt sie an)

**Perspektive (Wunsch des Nutzers, 11.12.2026):** Der Sprecher ist **Claude**, eine KI, in der Ich-Form. Claude hat vom
Piloten den Auftrag bekommen, den FPV-Simulator vorzustellen, den es für ihn gebaut hat. Ton: ruhig, neugierig,
leicht trocken, nie Werbesprache. Es wird kein Name des Nutzers genannt (der Film kann später veröffentlicht werden).
Alles, was Claude sagt, stimmt: Claude hat den Simulator tatsächlich Schritt für Schritt gebaut, hat die Karte gegen
echte Fotos geprüft, kann nicht selbst fliegen, und der Pilot hat gesagt, dass sich das Flugverhalten gut anfühlt
und dass er den Nachtmodus liebt.

| Nr | Beginnt etwa bei | Text | Läuft über |
|---|---|---|---|
| V1 | 0:00,5 | „Ich bin Claude, eine KI. Ein FPV-Pilot hat mir einen Auftrag gegeben: Bau einen Simulator, und stell ihn vor.“ | S01 |
| V2 | 0:06 | „Es begann mit einer Wiese. Dann wurde daraus Koblenz, gebaut aus amtlichen Vermessungsdaten, Haus für Haus, an seinem echten Platz.“ | S02 bis S04 |
| V3 | 0:13 | „Das Deutsche Eck, die Gassen der Altstadt, die Seilbahn zur Festung. Ich habe jede Ecke gegen echte Fotos geprüft.“ | S05 bis S07 |
| V4 | 0:21 | „Mit dem Whoop durch den Spielplatz, mit dem Freestyler über den Rhein. Ich kann nicht selbst fliegen. Der Pilot sagt: Es fühlt sich gut an.“ | S08, S09 |
| V5 | 0:29 | „Rates, PIDs und Gaskurve, eingestellt wie in Betaflight. Oder importiere dein Setup.“ | S10 |
| V6 | 0:34,5 | „Und wenn die Sonne untergeht, beginnt Koblenz zu leuchten. Das ist sein Lieblingsmodus.“ | S11, S12 |
| V7 | 0:42 | „Das ist FPV Koblenz. Gebaut von einer KI, geflogen von dir.“ | S13, S14 |

(„Per USB einlesen“ kommt bewusst nicht vor: Die USB-Auslesung ist am Mac noch nicht mit echter Hardware getestet.
Nach V4 darf der Pilot im Bild nicht zu sehen sein; es bleiben Spielbilder.)

## Schnitt
- **J-Cuts:** Der Sprecher beginnt 0,4 bis 0,8 s **vor** dem Bild, zu dem der Satz gehört (mindestens V2, V3, V5, V6).
  Dazu mindestens ein L-Cut: ein Atmo-Ton aus dem alten Bild läuft kurz in das neue.
- **Maskierende Schnitte (mindestens 3):** (1) S06 → S07: die Kamera fährt an eine Wand, die das Bild füllt, der
  nächste Clip beginnt mit einer Wand im selben Bildteil. (2) S08 → S09: Peitschenschwenk mit Richtungsunschärfe.
  (3) S04 → S05 oder S12 → S13: ein dunkler Streifen oder ein Gebäude wischt durchs Bild. Dauer jeweils 0,2 bis 0,4 s.
- **B-Roll:** S10 (Werkstatt) wird in V5 eingeschnitten, während der Sprecher von Rates und Gaskurve spricht; die
  Fahrzeuge und das Wasser aus anderen Clips dienen als Zwischenschnitte (kurz, 0,5 bis 1 s).
- **Titel:** „FPV KOBLENZ“ in der letzten Einstellung, darunter klein „Karten: LVermGeo RLP, OpenStreetMap“.
  Schrift: eine freie Schrift (zum Beispiel Inter oder Montserrat, beide SIL OFL), Lizenz vermerken.
- **Farbe:** leichte filmische Kontrastkurve, Tag warm, Nacht kühl mit warmen Lichtern. Dezente Vignette. Kein
  Übertreiben.

## Ton
- **Musik:** selbst synthetisiert, ruhig und getragen, etwa 72 Schläge pro Minute: weiche Akkordflächen (Moll mit
  großer None), langsame Glockenarpeggios, tiefer Sub-Puls, Entwicklung über 48 s, Höhepunkt im Nachtteil, langer
  Ausklang. Beim Sprecher um 6 bis 9 dB abgesenkt (Ducking).
- **Effekte (selbst erzeugt):** Whoosh bei den Schnitten, Riser vor dem Tag/Nacht-Wechsel, tiefer Impact beim Titel,
  Propellerbrummen unter den Drohnen-Clips, Wasser- und Windatmo, leises Stadtbrummen in der Nacht, Seilbahn-Rollen.
- Lautheit am Ende prüfen und im Bericht angeben.
