# Übergabe: 5 cinematic FPV-Reels für Instagram

## Auftrag
Schneide aus dem Drohnen-Footage in diesem Ordner 5 verschiedene cinematic FPV-Reels für Instagram, die das Potenzial haben, viral zu gehen. Die Plattform ist ausschließlich Instagram. Du entscheidest alles selbst danach, was am besten performt.

Es gibt zwei Videos vom selben Flug:
- **DVR**: die Goggle-Aufnahme mit eingebranntem OSD (niedrige Auflösung, 4:3 oder 16:9)
- **4K**: die saubere Aufnahme der Onboard-Kamera (16:9)

Die vollständige Nischenanalyse mit Quellen und getesteten ffmpeg-Befehlen liegt im Repo `keiserchristian-gif/Iphone`, Branch `claude/friendly-franklin-qn1irr`, Datei `research/fpv-reels-nischenanalyse.md`. Lies vor allem die Kapitel 5 (Formate) und 6 (Export und ffmpeg).

## Vorgehen
1. Installiere ffmpeg, falls es fehlt (`brew install ffmpeg`). Lies beide Videos mit `ffprobe` aus (Auflösung, fps, Länge, Farbprofil, D-Log?).
2. Sichte beide Videos. Zieh Kontaktabzüge oder Einzelbilder (z. B. alle 2 s) und schau sie dir an. Finde die besten Momente: Gaps, Dives, Reveals, knappe Vorbeiflüge, Golden Hour. Lies im OSD Höhe, Akkuspannung und Flugzeit ab.
3. Synchronisiere DVR und 4K über ein markantes Ereignis (Abheben, harter Richtungswechsel) und bestimme den Offset.
4. Schneide die 5 Reels. Exportiere jedes Reel zweimal: `_sfx` nur mit Sounddesign (für Trend-Sound in der App) und `_mix` mit lizenzfreier Musik oder vollem Sounddesign. Speichere sie im Unterordner `reels/`, dazu je ein Cover-Bild (1080×1920).
5. Schau dir jedes fertige Reel stichprobenartig als Einzelbilder an (Text in der Safe Zone? Übergänge? Grading?) und bessere nach.
6. Schreib `reels/README.md` mit Caption, 3–5 Hashtags, Posting-Reihenfolge und Trial-Reel-Plan für jedes Reel.

## Die wichtigsten Regeln (aus der Analyse)
1. **Die ersten 3 Sekunden entscheiden.** Instagram misst die Skip Rate in den ersten 3 Sekunden. Der stärkste Moment kommt an den Anfang, mit Bewegung ab Frame 0 und ohne Intro oder Logo.
2. **Sends und Loops zählen am meisten.** Ein „Das muss ich jemandem schicken“-Moment. Kurze Reels so schneiden, dass das Ende nahtlos in den Anfang läuft (Wiederholungen zählen als Aufrufe).
3. **Vollflächig 9:16.** Kein 16:9 auf unscharfem Hintergrund, keine Balken, keine Rahmen. 4K mit `crop=ih*9/16:ih` auf 1215×2160 zuschneiden und auf 1080×1920 skalieren, eventuell mit animiertem Schwenk.
4. **Hook-Text** mit höchstens 7 Wörtern ab Frame 0, 2–2,5 s stehen lassen, in der Safe Zone (y ≈ 280–1250, x ≈ 70–1010). Englisch für die globale Reichweite, deutsch optional.
5. **Sounddesign ab Frame 0:** Wind, Motor, Whoosh bei Übergängen, Riser vor dem Höhepunkt, Sub-Boom im Moment, kurze Stille davor. Das Bild muss auch stumm funktionieren.
6. **OSD trägt die Spannung, 4K liefert die Qualität.** Der Übergang vom pixeligen Goggle-Bild zum gestochen scharfen 4K ist der stärkste Effekt. Echte Werte aus dem OSD (Höhe, Akku) als Text nutzen, keine erfundenen Zahlen.
7. **Look:** Grading nach Rec.709 (bei D-Log zuerst konvertieren), Teal/Orange oder Golden Hour, leichtes Grain, Vignette. Motion Blur bei schnellen Ramps (`tmix`). Speedramps auf den Beat.
8. **Länge:** 4 kurze Reels (8–40 s) und ein längeres (60–90 s). Unter 3 Minuten bleiben Reels für Nicht-Follower empfehlungsfähig.
9. **Captions:** höchstens 5 Hashtags. Die Caption wirkt wie Suchbegriffe (FPV, Drohne, Ort, cinematic).
10. **Kein Wasserzeichen** anderer Apps.

## Die 5 Reels
1. **„Goggles vs. Reality“** (14–18 s, DVR + 4K synchron): Start im OSD-Bild mit Text „What I see in my goggles“. Anflug in 1,5×, Riser. Bei ca. 3 s beim Vorbeiflug Übergang (Flash/`circleopen`/`hblur`, Whoosh + Boom) zur selben Stelle in 4K, Höhepunkt in 0,5×, dann 2×. Text „…and this is what the camera recorded“. Am Ende zurück ins OSD für den Loop.
2. **„One take. No CGI.“** (25–40 s, 4K): Der längste saubere, nahe Flugabschnitt, wie ungeschnitten. Echtzeit 1,0–1,2×, nur Sounddesign treibt. An der knappsten Stelle 0,6× mit Stille davor, dann Reveal in die Weite. Am Ende kurz ein kleines OSD-Bild in der Ecke als Beweis.
3. **Beat-Sync-Speedramp-Montage** (10–15 s, nur 4K, Loop): 6–10 beste Momente, jeder Schnitt auf den Beat (z. B. 140 BPM, ein Beat ≈ 0,43 s). Start mit dem stärksten Moment in Slow-Mo und Text „POV: you fly FPV“. Clips starten in 2× und landen auf dem Beat in 1×. Drop mit bestem Reveal in 0,5×. Das Ende passt zum ersten Bild. Gedacht für einen Trend-Sound in der App.
4. **„Wait for the dive“** (8–12 s, 4K + OSD-Höhe): Ruhiges Anschweben, Text „Wait for the dive“, Riser. Die Höhenzahl aus dem OSD groß eingeblendet, läuft runter. 0,3 s Stille. Dive in 1,5× mit Motion Blur, dann 0,5× im Moment, Boom. Pull-out zurück Richtung erstem Bild.
5. **Pilot-Story** (60–90 s, Split-Screen): Oben DVR (1080×810 bei 4:3, 1080×608 bei 16:9), unten 4K (Rest der Höhe), synchron, Trennlinie. Hook mit echtem Akkuwert („Battery: 3.5V. One more try.“). Kontext, Steigerung über 2–3 Gaps, OSD-Warnungen markieren. Höhepunkt 5–8 s Vollbild-4K in Slow-Mo. Landung. Zum Schluss „Where should I fly next?“.

**Posting-Reihenfolge:** 3 → 1 → 4 → 2 → 5, jeweils 2–4 Tage Abstand. Reel 1 und 4 zuerst als Trial Reel (nur Nicht-Follower) mit zwei Hook-Varianten testen, nach 24 h den Gewinner posten.

## Export-Specs
```bash
ffmpeg -i schnitt.mov \
  -vf "fps=30,scale=1080:1920:flags=lanczos,setsar=1,format=yuv420p" \
  -af "loudnorm=I=-14:TP=-1.5:LRA=11,aresample=48000" \
  -c:v libx264 -profile:v high -level:v 4.2 -preset slow -crf 17 \
  -maxrate 25M -bufsize 50M -g 60 -bf 2 \
  -c:a aac -b:a 256k -ar 48000 -movflags +faststart reel_final.mp4
```
H.264 High, 1080×1920, konstant 30 fps, yuv420p, AAC 48 kHz, ca. −14 LUFS. In der Instagram-App „In höchster Qualität hochladen“ einschalten.
