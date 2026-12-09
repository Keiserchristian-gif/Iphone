# DIE NEUEN EXPERTEN · Folge 1 · „48 Stunden Berufserfahrung“

Satirisches Instagram-Reel über einen Mann, der nach zwei Tagen mit Claude eine Softwareagentur gründet und eine Woche später anderen zeigt, wie das geht.
**Kernbotschaft:** KI-Zugang ist keine Expertise. Wer schneller produziert, kann auch schneller überschätzen.

## Fertiges Reel

| | |
|---|---|
| Datei | `07_final/DIE_NEUEN_EXPERTEN_01_48_Stunden_Berufserfahrung.mp4` |
| Format | 1080×1920 (9:16), 30 fps, H.264 High, yuv420p, faststart |
| Audio | AAC-LC 256 kbit/s, 48 kHz Stereo |
| Länge | 45,0 s |
| Lautheit | −14,0 LUFS integriert, True Peak −1,4 dBTP, LRA 4,3 LU (gemessen mit ffmpeg ebur128) |

## Deliverables

| Was | Wo |
|---|---|
| Fertiges Reel (MP4) | `07_final/DIE_NEUEN_EXPERTEN_01_48_Stunden_Berufserfahrung.mp4` |
| Reel-Cover | `07_final/cover.jpg` |
| Endkarte | `07_final/endcard.png` |
| Untertitel (SRT) | `07_final/DIE_NEUEN_EXPERTEN_01_48_Stunden_Berufserfahrung.srt` |
| Master-Mix (WAV 24 bit) | `07_final/DIE_NEUEN_EXPERTEN_01_mix_master.wav` |
| Caption + 5 Hashtags | `07_final/INSTAGRAM.md` |
| Drehbuch, VO-Text, Szenenliste, Storyboard, Shotlist, Sound-, Farb- und Lichtkonzept | `01_preproduction/PREPRODUCTION.md` |
| Charakter-Referenzen | `02_character/face_A.png` (gewählt), `face_B.png` (verworfen), `character_sheet.png` (4 Ansichten) |
| Keyframes (11 + 2 verworfene Versionen) | `03_keyframes/` |
| Videoclips (11, roh aus Higgsfield) | `04_clips/S01.mp4 … S11.mp4` |
| Voiceover | `05_audio/vo_full_brooks.mp3` (Roh-Take), `05_audio/voiceover_final_edit.wav` (geschnitten, wie im Reel) |
| Musik | `05_audio/music_score.mp3` (generiert), `05_audio/stems/music_stem.flac` (geschnitten und geduckt, wie im Reel) |
| Soundeffekte | lizenziert über Epidemic Sound (Higgsfield). Die Rohdateien sind **nicht** im Repo, siehe „Lizenzen“ |
| Alle Prompts | `03_keyframes/keyframe_prompts.json` + `keyframe_requests.json`, `04_clips/video_prompts.json`, `02_character/image_prompts_character_and_fixes.json`, `05_audio/audio_prompts.json` |
| Schnitt-Pipeline | `06_post/` (siehe unten) |

## Finale Schnittliste

| Szene | Timecode | Clip (In-Punkt) | VO / Inhalt |
|---|---|---|---|
| S01 | 0,00–4,25 | S01 (0,0) | „Montag, 9 Uhr. Tobias öffnet zum ersten Mal Claude.“ Hook: ECU, leeres Chatfenster spiegelt sich in der Brille |
| S02 | 4,25–8,10 | S02 (0,0) | „Mittwoch, 9 Uhr. Tobias gründet eine Softwareagentur.“ Symmetrisches Gründerporträt |
| S03 | 8,10–11,35 | S03 (0,3) | „Brenner Digital. Ein Mitarbeiter. Ein Abo.“ DIN-A4-Schild an der Wohnungstür |
| S04 | 11,35–14,30 | S04 (1,0) | „Er beschreibt. Claude schreibt. Er drückt Enter.“ Schnitt auf den Anschlag |
| S05 | 14,30–19,50 | S05 (0,0, ×1,04) | „…Onlineshop. Skalierbar. Sicher. Bis Freitag.“ Daumen hoch im Kundencall |
| S06 | 19,50–24,40 | S06 (0,0) | „Mit Microservices. Was das ist, weiß er nicht. Aber es klingt nach Tagessatz.“ |
| S07 | 24,40–28,70 | S07 (0,0) | Musik bricht ab. „Freitag, 23:41 Uhr. Der Shop ist online.“ |
| S08 | 28,70–32,60 | S08 (0,0) | „Er funktioniert sogar.“ – Pause – „Bis jemand etwas kauft.“ Fehlerton |
| S09 | 32,60–34,80 | S09 (0,3) | Stille, Zwei-Finger-Tippen: „bitte mach dass es geht“ |
| S10 | 34,80–37,80 | S10 (0,0) | Lichtschalter, Musik startet neu. „Montag. Tobias hat ein neues Geschäftsmodell.“ |
| S11 | 37,80–42,05 | S11 (0,0) | „Er zeigt anderen, wie man in 48 Stunden eine Agentur gründet.“ Banner: MASTERCLASS · 997 € |
| S12 | 42,05–45,00 | Endkarte | DIE NEUEN EXPERTEN – „Dieses Video wurde mit KI produziert. Von Experten. Seit Dienstag.“ |

## Produktions-Stack

- **Charakter:** Higgsfield Soul 2 (Gesicht) → GPT Image 2 (Multi-Angle-Sheet)
- **Keyframes:** Nano Banana Pro, 9:16 2K, jeweils mit Gesicht und Sheet als Referenz (Charakter-Lock)
- **Video:** Kling 4.0 Image-to-Video, 1080p, 3–5 s pro Shot
- **Stimme:** ElevenLabs v4 (Preset „Brooks“), Pausen und Tempo (×1,06) im Schnitt angepasst
- **Musik:** ElevenLabs Music v2.5, instrumental, 46 s
- **SFX:** Epidemic Sound (lizenziert über Higgsfield)
- **Post:** Python, FFmpeg, Pillow, pyloudnorm, faster-whisper (Wort-Timing der Untertitel)

### Schnitt neu bauen

```bash
cd 06_post
python3 vo_lines.py      # VO in Zeilen schneiden, Pausen straffen (benötigt den 48-kHz-WAV des VO-Takes)
python3 mix.py           # VO + Musik (Ducking) + SFX -> stems/
python3 graphics.py ../03_keyframes/S02.png   # Untertitel, Banner, Endkarte, Cover
python3 srt.py           # SRT
python3 assemble.py      # Grade, Overlays, 2-Pass-Loudnorm, Export nach 07_final/
```
`timeline.py` steuert alles: Szenenlängen, In-Punkte, VO-Platzierung und Untertitel-Cues.
`mix.py` erwartet die SFX-Dateien in `05_audio/sfx/`.

## Credits

Freigegeben: 250 Credits. **Verbraucht: 227,4** (530,13 → 302,71).
Davon etwa 184 für Video (49 s Kling 4.0 in 1080p) und etwa 44 für Bilder, Stimme und Musik.
Nachgebessert wurden zwei Keyframes (S07: Markenlogo entfernt; S10: Symmetrie und Requisiten). Alle 11 Videoclips wurden im ersten Durchgang verwendet.

## Qualitätskontrolle (Phase G)

| Frage | Ergebnis |
|---|---|
| Ist der Hook sofort verständlich? | Ja. Erste Silbe bei 0,3 s, nach 4 s ist die Prämisse klar: „zum ersten Mal Claude“. Das Bild (Chatfenster in der Brille) ist eher ruhig als laut. Ein stärkerer visueller Hook wäre die erste Stellschraube für Folge 2. |
| Gibt es langweilige Szenen? | Keine Einstellung länger als 5,2 s. S07/S08 sind bewusst still: Die Musik bricht ab, nur Uhr und Raumton bleiben. |
| Funktioniert die Pointe? | Zweistufig: „…bis jemand etwas kauft“ (Realität), dann die Masterclass (der wahre Kern: Wer gescheitert ist, verkauft den Kurs). Die Endkarte nimmt uns selbst aufs Korn. |
| Ist der Hauptcharakter konsistent? | Ja. Gesicht, Brille, Frisur, Pullover und Uhr bleiben in allen 11 Shots stabil. Kein Morphing in den Frame-Kontrollen. |
| Gibt es KI-Artefakte? | Kleinere: (1) Whiteboard-Wörter teils falsch geschrieben („CHENT“, „VORPER?“). Das liest sich als Teil des Gags, ist aber ein Artefakt. (2) Die Wanduhr in S07 zeigt etwa 23:58 statt 23:41; bei der Bildgröße kaum lesbar. (3) Die Spiegelung in S01 wirkt etwas flach. Hände in S04 sauber (5 Finger). |
| Stimmen Bild, Sprache und Sound überein? | Ja. Enter-Sound liegt auf dem Fingeranschlag und dem Schnitt. Der Fehlerton folgt direkt auf „kauft“. Der Lichtschalter startet Akt 3. Der VO liegt durchgehend vorne (Musik −7 dB geduckt). Die Spracherkennung des Endmixes gibt den VO-Text vollständig wieder. |
| Sind alle Texte fehlerfrei? | Untertitel, Overlays, Endkarte und Caption geprüft. „Claude“ spricht die Stimme leicht eingedeutscht aus. |
| Provokativ, aber fair? | Ja. Tobias liefert etwas, das funktioniert. Verspottet wird die Verwechslung von Tool-Zugang mit Expertise, nicht das Lernen. Die Endkarte richtet den Witz auch gegen uns. |
| Würde man es weiterschicken? | Die Masterclass-Wendung ist der „kenn ich jemanden“-Moment. Das ist die stärkste Share-Mechanik des Reels. |

## Referenz-Account

instagram.com/rjklweb war für diese Produktion nicht abrufbar und wurde **nicht** analysiert. Der Stil folgt ausschließlich den Vorgaben im Master-Prompt.

## Lizenzen

- Bilder, Videos, Stimme und Musik: generiert mit Higgsfield (Nutzung gemäß deinem Higgsfield-Plan).
- Soundeffekte: Epidemic Sound, über Higgsfield heruntergeladen und lizenziert, verwendet im Reel. Die Rohdateien und der separate SFX-Stem sind absichtlich **nicht** im Repository, weil das Repo öffentlich ist und lizenzierte Rohdateien nicht weiterverbreitet werden sollen.
- Verwendete Epidemic-Sound-IDs (zum erneuten Laden über Higgsfield `download_sound_effect`):
  `ebccf63a-3525-492f-8b93-48c83fe4fa60`, `59732d55-c687-45f0-8397-c1be1ae14e3c`, `8acc18a4-c289-4274-8975-91157a02843b`, `edd316ef-6fd9-457e-9f46-fdc185ea46e9`, `7effdcf2-320d-434c-a039-037401b6eb1e`, `d106e784-e06e-4673-ae48-a36e145a715d`, `650a1202-d654-4271-90e7-a300284c2044`, `99fa9226-a693-46d5-b06b-ba897d471fd1`, `c36576a8-64a0-4596-bca2-24986e848295`, `ccc6c7f4-bf41-451a-a49e-7ac716284623`, `550f8653-8daf-4fd0-b4d2-3401c24c60b8`, `8c1c410f-7441-42b0-9ed7-d4ac3d0ae84c`, `244a55e9-ac7a-40dd-98d1-22e104fe7155`, `d78d72a3-790e-42de-985f-1c3f516fcf69`
  (Reihenfolge = Download-Reihenfolge; Dateinamen in `mix.py`: keyboard_close, typing_slow, enter_key, clock_tick, tape_rip, low_hit, marker, roomtone_kitchen, riser, switch_click, call_connect, stairwell, drone, error_tone. Die Zuordnung ID → Dateiname ist aus der Reihenfolge rekonstruiert.)
