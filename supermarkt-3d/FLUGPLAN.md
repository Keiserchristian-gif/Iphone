# Flugplan: Supermarkt-Gelände als 3D-Modell (DJI Neo 2, Handy-Steuerung, 1 Akku)

Ziel: ein scharfes 3D-Modell vom ganzen Gelände: Parkplätze, Gebäude, Dach, Fassaden.

**Methode: Video.** Du fliegst die Bahnen und nimmst durchgehend Video auf. Danach zieht
`tools/video_zu_bildern.py` automatisch die schärfsten Einzelbilder heraus, etwa 2 pro Sekunde.
Du drückst pro Flug **einmal auf Aufnahme**. Die Hunderte Bilder entstehen am Rechner.

Die Zahlen gelten für ein Beispielgelände von **120 × 100 m** mit einem Markt von **60 × 40 m, 7 m hoch**.
Für das echte Gelände rechne ich sie neu.

---

## 1. Warum so viele Bilder, und warum kein Hochskalieren

- Die Software berechnet jeden Punkt aus mehreren Blickwinkeln. Jeder Punkt muss in
  **mindestens 5–10 Bildern** zu sehen sein. Am Ende kommen ~600–800 Bilder zusammen,
  aber die zieht das Skript aus dem Video, nicht du.
- **Kein KI-Hochskalieren.** Ein Upscaler erfindet Details, und zwar in jedem Bild andere.
  Die 3D-Software findet dann keine übereinstimmenden Punkte mehr, das Modell wird fleckig, und die
  „Details“ wären ausgedacht. Die 3D-Berechnung legt aber automatisch viele Bilder übereinander.
  Das Ergebnis ist dadurch schärfer als jedes einzelne Videobild.
- Wie scharf es beim Reinzoomen wird, hängt **vom Abstand** ab:

| Abstand zum Objekt | 1 Pixel zeigt (4K-Video) | Was man erkennt |
|---|---|---|
| 30 m | ~2 cm | Parkplatzlinien, Autos, Dachaufbauten |
| 15 m | ~1 cm | Gullydeckel, Bordsteinkanten, Schilder |
| 8 m | ~0,6 cm | Fassadenfugen, Schriften |

---

## 2. Was vorher geklärt sein muss

### Rechtlich (Deutschland, Neo 2 = Klasse C0, unter 250 g)
- [ ] **Erlaubnis vom Betreiber oder Eigentümer** des Geländes, am besten per E-Mail.
      Start und Landung auf dem Parkplatz sind Privatgelände, dort gilt das Hausrecht.
      Ansprechpartner: Marktleitung, oft gehört der Parkplatz aber einer Immobilienfirma.
      Mit der Erlaubnis gibt es auch keinen Ärger, wenn die Videoüberwachung anschlägt.
- [ ] **e-ID** beim Luftfahrt-Bundesamt registriert, Nummer an der Drohne.
- [ ] **Drohnen-Haftpflichtversicherung**, Nachweis dabei.
- [ ] **Karte auf dipul.de prüfen**: Flughafen-Kontrollzonen, Bundesstraßen oder Bahn (100 m Abstand),
      Wohngrundstücke direkt nebenan, Naturschutz.
- [ ] Nicht über Wohngrundstücke der Nachbarn fliegen, nicht über Menschen, immer **Sichtkontakt** halten.
- [ ] **Sonntag** wählen (samstags ist offen), früh hingehen.

### Technisch (am Testtag ausprobieren)
- [ ] **Reichweite mit dem Handy:** Wie weit kommt die Drohne, bevor das Bild ruckelt?
      **Plan: mitlaufen.** Stell dich immer in die Mitte des Abschnitts, den du gerade fliegst.
- [ ] **Höhenbegrenzung mit Handy-Steuerung?** Prüfen, wie hoch die App dich lässt.
- [ ] **Tempo messen:** Eine Parkplatzreihe mit bekannter Länge abfliegen und die Zeit stoppen.

---

## 3. Kamera-Einstellungen (DJI Fly App, Video)

- **4K, 30 fps** und die **höchste Bitrate**, die die App anbietet.
  Nicht 60 oder 100 fps: bei gleicher Datenrate hat dann jedes Einzelbild weniger Qualität.
- Farbprofil **Normal** (kein D-Log oder HLG).
- Weißabgleich **fest** (z. B. „bewölkt“), nicht Auto.
- Falls es einen Pro- oder Manuell-Modus gibt: Verschlusszeit **1/500 s oder kürzer**, ISO möglichst niedrig.
  Das ist für Video untypisch, aber wir wollen scharfe Einzelbilder, keine weichen Bewegungen.
  Ohne Pro-Modus: Automatik lassen und dafür **langsamer fliegen**.
- Kein Digitalzoom, keine Filter. Gimbal-Winkel **während einer Bahn nicht ändern**.

## 4. Wetter und Uhrzeit (Dezember)

- **Hell bewölkt, um die Mittagszeit.** Dann gibt es keine harten Schatten, und es ist hell genug für kurze Verschlusszeiten.
  Bei trübem, dunklem Wetter wird alles verwackelt.
- **Trocken:** Pfützen spiegeln. **Kein Schnee**: gleichmäßiges Weiß hat keine Merkmale.
- Wind unter ~5 m/s.
- **Kälte:** eher 10 als 19 Minuten pro Akku. Akku in der Jackentasche warm halten.

---

## 5. Die Flüge, aufgeteilt auf Akkuladungen

Mit einem Akku: **am selben Tag fliegen und zwischendurch laden** (Powerbank oder Ladegerät im Auto).
Am selben Tag ist besser als an verschiedenen Sonntagen, weil Licht und Schatten dann zusammenpassen.
Ein **zweiter Akku** würde viel Wartezeit sparen.

Ablauf pro Bahn: Position anfliegen, Kamera ausrichten, **Aufnahme starten**, gleichmäßig fliegen.
Die Aufnahme kann zwischen den Bahnen einfach weiterlaufen. Stillstand-Bilder sortiert das Skript aus.

### Ladung 1: Testtag, gibt schon ein komplettes Grobmodell (~8 min)
**A: Raster 30 m:**
- Höhe **30 m**, Kamera **−90°** (senkrecht nach unten).
- Parallele Bahnen wie beim Rasenmähen, **Bahnabstand ~25 m**, 10 m über den Geländerand hinaus.
  Beim Beispielgelände sind das 6 Bahnen.
- Tempo **~4 m/s**. Gerade Bahnen gelingen, wenn du dich an Parkplatzreihen orientierst
  und nur einen Stick bewegst.

**C: Runde schräg von oben:**
- Höhe **25 m**, **20 m** Abstand zur Wand, Kamera **ca. −40°** auf das Gebäude gerichtet.
- Seitwärts am Gebäude entlangfliegen, die Kamera bleibt zur Wand gerichtet.
  An den Ecken langsam herumdrehen.
- Tempo **~2 m/s**.

→ Danach rechnen wir das erste Modell und sehen, was gut ist und was fehlt.

### Ladung 2: Gebäude nah (~8 min)
**D: Runde schräg nah:** Höhe **15 m**, **12 m** Abstand, Kamera **ca. −35°**, Tempo **~1,5 m/s**.
**E: Fassade:** Höhe **~4 m**, **8 m** Abstand, Kamera **0°**, Tempo **~1 m/s**.
Vorsicht vor Laternen, Einkaufswagen-Häuschen und Bäumen. Hinderniserkennung an lassen.

### Ladung 3 und 4: Parkplatz-Detail (je ~5 min)
**B: Raster 15 m:** Höhe **15 m**, Kamera **−60°** (schräg nach vorn, nicht senkrecht),
**Bahnabstand ~12 m**, Tempo **~2,5 m/s**.
Die Drohne zeigt immer in Flugrichtung, also bei der Hin-Bahn nach Norden und bei der Rück-Bahn nach Süden.
So sieht jede Stelle aus zwei Richtungen aus. Das macht das Modell beim Drehen und Zoomen viel schöner
als reine Senkrecht-Bilder.
Erste Hälfte des Geländes mit Ladung 3, zweite Hälfte mit Ladung 4.

**Wichtig für das Zusammenfügen:** Jede neue Ladung soll ein Stück dessen **überlappen**, was vorher schon
gefilmt wurde. Zum Beispiel beginnt Ladung 4 eine Bahn vor dem Ende von Ladung 3.
Nur so kann die Software die Flüge zu einem Modell verbinden.

Glasfronten werden nie perfekt, weil sie spiegeln. Das ist normal.

---

## 6. Nach dem Flug
- [ ] Videos **unverändert** vom Handy oder der Drohne auf den Rechner kopieren (nicht über WhatsApp o. Ä.,
      das komprimiert).
- [ ] Rechnen: `./ablauf.sh VIDEO_ORDNER projektname`, danach Brush (siehe README.md).

## Alternative: Timed Shot (Intervallfotos)
Die Neo 2 kann auch selbstständig alle 2 s ein Foto machen (Timed Shot).
Auch dafür drückst du nur einmal. Die Fotos haben 12 statt 8 MP, sind weniger komprimiert und haben GPS,
aber es entstehen weniger Bilder pro Strecke. Interessant als Vergleich an einem späteren Tag;
`tools/planer.py` rechnet die Abstände dafür.
