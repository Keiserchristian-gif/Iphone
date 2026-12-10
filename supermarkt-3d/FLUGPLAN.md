# Flugplan: Supermarkt-Gelände als 3D-Modell (DJI Neo 2, Handy-Steuerung)

Ziel: ein scharfes 3D-Modell vom ganzen Gelände: Parkplätze, Gebäude, Dach, Fassaden.
Die Zahlen gelten für ein Beispielgelände von **120 × 100 m** mit einem Markt von **60 × 40 m, 7 m hoch**.
Für das echte Gelände rechnet `tools/planer.py` sie neu (siehe unten).

---

## 1. Wie viele Fotos? (kurz: eher 700 als 50)

Ein Foto pro Winkel reicht **nicht**. Die Software findet jeden Punkt in mehreren Fotos wieder und
berechnet seine Lage im Raum aus den unterschiedlichen Blickwinkeln (Triangulation). Dafür gilt:

- Jeder Punkt muss auf **mindestens 5–10 Fotos** zu sehen sein.
- Nebeneinanderliegende Fotos müssen sich zu **70–80 % überlappen**.
- Wie scharf das Modell wird, hängt vom **Abstand** ab, nicht von der Anzahl der Fotos.
  Beim Reinzoomen sieht man nie mehr als das, was ein Pixel beim Fotografieren abgedeckt hat:

| Abstand zum Objekt | 1 Pixel zeigt | Was man erkennt |
|---|---|---|
| 30 m | ~2 cm | Parkplatzlinien, Autos, Dachaufbauten |
| 15 m | ~1 cm | Gullydeckel, Bordsteinkanten, Schilder |
| 8 m | ~0,5 cm | Fassadenfugen, Schriften, Türgriffe |

Die Neo 2 hat ein sehr weites Sichtfeld (~108° horizontal). Dadurch passt viel aufs Bild,
pro Pixel ist das Detail aber gering. Für Schärfe heißt das: **nah ran und viele Fotos**.

**Schätzung für das Beispielgelände:**

| Flug | Abstand | Detail | Fotos | Minuten |
|---|---|---|---|---|
| A: Raster 30 m, Kamera senkrecht | 30 m | 2,1 cm | ~80 | ~4 |
| B: Raster 15 m, Kamera senkrecht | 15 m | 1,0 cm | ~260 | ~10 |
| C: Runde schräg von oben (25 m hoch, 20 m Abstand) | ~25 m | 1,9 cm | ~90 | ~4 |
| D: Runde schräg nah (15 m hoch, 12 m Abstand) | ~15 m | 1,0 cm | ~140 | ~6 |
| E: Fassade auf ~4 m Höhe, 8 m Abstand | 8 m | 0,55 cm | ~180 | ~7 |
| **Summe** | | | **~750** | **~30 (3–4 Akkus)** |

Für den **ersten Testtag** reicht A + C (~170 Fotos, 1 Akku). Daran sehen wir, ob alles
funktioniert, bevor du die großen Flüge machst.

---

## 2. Was vorher geklärt sein muss

### Rechtlich (Deutschland, Neo 2 = Klasse C0, unter 250 g)
- [ ] **Erlaubnis vom Betreiber oder Eigentümer** des Geländes, am besten per E-Mail.
      Start und Landung auf dem Parkplatz sind Privatgelände, dort gilt das Hausrecht.
      Ansprechpartner: Marktleitung, oft gehört der Parkplatz aber einer Immobilienfirma.
      Mit der Erlaubnis in der Tasche gibt es auch keinen Ärger, wenn die Videoüberwachung anschlägt
      oder jemand die Polizei ruft.
- [ ] **e-ID** beim Luftfahrt-Bundesamt (LBA) registriert, Nummer an der Drohne.
- [ ] **Drohnen-Haftpflichtversicherung**, Nachweis dabei.
- [ ] **Karte auf dipul.de prüfen** (Digitale Plattform Unbemannte Luftfahrt). Gibt es Flughafen-Kontrollzonen,
      Bundesstraßen oder Bahnlinien (100 m Abstand), Wohngrundstücke direkt nebenan, Naturschutz?
- [ ] Nicht über **Wohngrundstücke** der Nachbarn fliegen, nicht über Menschen.
      Immer **Sichtkontakt** zur Drohne halten.
- [ ] **Sonntag** wählen: Supermärkte in Deutschland haben samstags geöffnet. Früh hingehen.
- [ ] Empfohlen, für C0 nicht Pflicht: kostenloser EU-Kompetenznachweis A1/A3 beim LBA.

### Technisch (beim ersten Testtag ausprobieren)
- [ ] **Reichweite mit dem Handy (WLAN):** Wie weit kommt die Neo 2 ohne Funke, bevor das Bild ruckelt?
      Laut DJI sind es mit Hindernissen 0–0,5 km, praktisch oft deutlich weniger.
      **Plan: mitlaufen.** Du stellst dich immer in die Mitte des Abschnitts, den du gerade fliegst.
- [ ] **Gibt es mit Handy-Steuerung eine Höhen- oder Distanzbegrenzung?** Prüfen, wie hoch die App dich lässt.
      Wenn 30 m nicht gehen, fliegen wir Raster A auf der maximal erlaubten Höhe.
- [ ] **Geschwindigkeit im Cine-Modus messen:** Stick ganz nach vorn halten und eine Parkplatzreihe
      mit bekannter Länge abfliegen (Zeit stoppen). Daraus berechnen wir das Intervall.
- [ ] **Timed Shot** (Intervallfoto) finden und auf **2 s** stellen. Das ist der Trick ohne Wegpunkt-App:
      Die Drohne fotografiert automatisch, du steuerst nur gleichmäßig.

---

## 3. Kamera-Einstellungen (DJI Fly App)

- Foto, **12 MP, Format 4:3** (nicht 16:9, dabei wird Bild weggeschnitten)
- **Timed Shot 2 s**
- Weißabgleich **fest** (z. B. „bewölkt“), nicht Auto. Sonst hat jedes Foto eine andere Farbe.
- Belichtung: Falls die App es erlaubt, ISO niedrig (100–200) und Verschlusszeit **1/500 s oder kürzer**.
  Sonst Auto-Belichtung, aber **AE-Lock** antippen, sobald die Szene passt.
- Kein Digitalzoom, keine Filter, keine „Nacht“-Modi.
- Gimbal-Winkel je nach Flug (siehe unten) und **während des Fluges nicht verändern**.

## 4. Wetter und Uhrzeit (Dezember!)

- Am besten **gleichmäßig bewölkt**, um die Mittagszeit. Dann gibt es keine harten Schatten.
  Die tiefe Wintersonne wirft sehr lange Schatten.
- **Trockener Boden:** Pfützen spiegeln, und Spiegelungen zerstören das Modell an der Stelle.
- **Kein Schnee auf Dach oder Parkplatz:** Gleichmäßiges Weiß hat keine Merkmale, die die Software verbinden kann.
- Wind **unter ~5 m/s**. Die Neo 2 hält bis 10,7 m/s aus, aber ruhige Luft gibt schärfere Fotos.
- **Kälte frisst Akku:** eher 10 statt 19 Minuten rechnen. Akkus in der Jackentasche warm halten
  und mit Powerbank nachladen.

---

## 5. Die Flüge

Ablauf bei jedem Flug: starten, auf Höhe gehen, Kamera ausrichten, **Timed Shot starten**,
gleichmäßig fliegen, Timed Shot stoppen, zurück.

### A: Raster 30 m (Übersicht, Gerüst des Modells)
- Höhe **30 m**, Kamera **−90°** (senkrecht nach unten).
- In parallelen Bahnen wie beim Rasenmähen über das ganze Gelände fliegen. **Bahnabstand ~25 m**,
  10 m über den Geländerand hinaus.
- Tempo ~**5–6 m/s** (oder Cine-Tempo, dann Intervall anpassen).
- Gerade Bahnen: an Parkplatzreihen oder Bordsteinen orientieren und nur den einen Stick drücken.

### B: Raster 15 m (Detail Parkplatz)
- Wie A, aber Höhe **15 m**, **Bahnabstand ~12 m**, Tempo ~**3 m/s**.
- Das sind die meisten Fotos. Kann auf zwei Tage oder zwei Akkus verteilt werden.

### C: Runde schräg von oben (Dach + Fassaden)
- Höhe **25 m**, **20 m** Abstand zur Wand, Kamera **ca. −40°**, Blick auf das Gebäude.
- Seitlich am Gebäude entlangfliegen (rechter Stick seitwärts), Kamera bleibt zur Wand gerichtet.
- **An den Ecken:** langsam um die Ecke drehen, ein paar Fotos mehr. Ecken verbinden die Seiten im Modell.
- Tempo ~**2 m/s**.

### D: Runde schräg nah
- Höhe **15 m**, **12 m** Abstand, Kamera **ca. −35°**, Tempo ~**1 m/s**.

### E: Fassade
- Höhe **~4 m**, **8 m** Abstand, Kamera **0°** (geradeaus), Tempo ~**0,7 m/s**.
- Vorsicht vor Laternen, Einkaufswagen-Häuschen und Bäumen. Hinderniserkennung an lassen.
- Die Glasfront wird im Modell nie perfekt (Spiegelung). Das ist normal.

**Optional (sehr gut für Details):** Mit dem Handy zu Fuß Fotos der Eingangsfront und von Details machen.
Die können mit verrechnet werden.

---

## 6. Nach dem Flug, noch vor Ort
- [ ] Fotos durchblättern: sind sie scharf, und fehlt keine Stelle?
- [ ] Zuhause alle Fotos in **einen Ordner pro Tag** kopieren und **nichts umbenennen oder bearbeiten**
      (die Fotos enthalten GPS und Kameradaten).
- [ ] `python3 tools/bilder_pruefen.py ORDNER`: findet unscharfe Fotos und Lücken.

## 7. Notlösung: Video statt Fotos
Falls Timed Shot nicht so funktioniert wie gedacht: Video in **4K, 30 fps** aufnehmen und dann
2 Bilder pro Sekunde herausziehen:

```
ffmpeg -i DJI_0001.MP4 -vf fps=2 -q:v 1 bilder/frame_%05d.jpg
```

Das ist schlechter als Fotos (8 statt 12 MP, stärkere Kompression, kein GPS im Bild), aber brauchbar.
