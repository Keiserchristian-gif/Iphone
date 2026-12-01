# Scan2CAD für den Mac – Anleitung (Stufe 2)

Die App macht aus Fotos eines Gegenstands ein 3D-Modell und speichert es als
**STEP** (für Fusion 360 und andere CAD-Programme), **STL** (3D-Druck) oder **OBJ**.

So funktioniert es:

1. Du fotografierst einen Gegenstand rundherum (50–100 Fotos) und legst die Fotos in einen Ordner auf dem Mac.
2. Die App berechnet daraus auf deinem Mac ein 3D-Modell (Apple „Object Capture“).
3. Die **scan2cad-Engine** (ein kleines Python-Programm aus diesem Projekt) räumt das Modell auf und schreibt die STEP-/STL-/OBJ-Dateien in Millimetern.

Diese Anleitung führt Schritt für Schritt durch Installation, Start und Test.
Du musst dafür nicht programmieren können – du tippst nur ein paar Befehle ab.

---

## 1. Voraussetzungen

| Was | Wie prüfen / besorgen |
|---|---|
| Mac mit **Apple-Chip** (M1, M2, M3, M4 …) | Apple-Menü  → „Über diesen Mac“ → Zeile „Chip“ beginnt mit „Apple M…“. Macs mit Intel-Prozessor funktionieren nicht. |
| **macOS 14 (Sonoma)** oder neuer | Im selben Fenster steht die macOS-Version. |
| **Xcode 15.3** oder neuer | Kostenlos im **App Store** („Xcode“ suchen). Der Download ist groß (über 10 GB) und dauert eine Weile. Danach Xcode **einmal öffnen**, die Lizenz bestätigen und die angebotenen Zusatzkomponenten installieren lassen. Sagt der App Store, dein macOS sei zu alt: siehe „Xcode passend zur macOS-Version“ unten. |
| **Python 3.11** oder neuer | Siehe unten. |

### Xcode passend zur macOS-Version

Der App Store bietet immer nur das **neueste** Xcode an, und das braucht ein recht neues macOS.
Meldet der App Store, dass dein macOS zu alt ist, hast du zwei Möglichkeiten:

1. **macOS aktualisieren:** Apple-Menü  → **Systemeinstellungen → Allgemein →
   Softwareupdate**. Danach Xcode aus dem App Store laden.
2. **Ein älteres, passendes Xcode direkt bei Apple laden:** <https://developer.apple.com/download/all/>
   öffnen und mit deiner **Apple-ID** anmelden (kostenlos, deine normale Apple-ID reicht).
   Oben ins Suchfeld „Xcode“ tippen und die passende Version aus der Tabelle unten laden
   (Datei `Xcode_….xip`). Die Datei im Finder doppelklicken – sie entpackt sich zu „Xcode“
   (das dauert einige Minuten). Dieses „Xcode“ in den Ordner **Programme** ziehen und einmal
   öffnen wie oben beschrieben.

| Deine macOS-Version | Passendes Xcode |
|---|---|
| macOS 14.0 bis 14.4 | **Xcode 15.3** oder **15.4** |
| macOS 14.5 bis 15.5 | **Xcode 16.x** (auf macOS 14 ist **Xcode 16.2** die sichere Wahl) |
| macOS 15.6 oder neuer | **Xcode 16.x** bis **Xcode 26.3** |

Ältere Versionen als **Xcode 15.3** funktionieren nicht. macOS älter als 14 (Sonoma) geht gar
nicht, weil die App macOS 14 braucht.

### Das Terminal

Einige Schritte erledigst du im **Terminal**: ⌘ + Leertaste drücken, „Terminal“ tippen, Enter.
Befehle aus den grauen Kästen kopierst du hinein und drückst Enter. Warte jeweils, bis
wieder eine Eingabezeile mit `%` erscheint.

### Python prüfen und installieren

Im Terminal:

```sh
python3 --version
```

Steht dort `Python 3.11` oder eine höhere Zahl (3.12, 3.13 …), ist alles gut.
Sonst (ältere Version wie 3.9 oder eine Fehlermeldung) Python installieren – **eine** der beiden
Möglichkeiten:

- **Am einfachsten – Installer von python.org:** Auf <https://www.python.org/downloads/> den
  Knopf „Download Python 3.1x“ für macOS klicken, die geladene `.pkg`-Datei öffnen und
  durchklicken. Danach das Terminal-Fenster schließen, ein neues öffnen und
  `python3 --version` erneut prüfen.
- **Mit Homebrew** (nur wenn du Homebrew schon nutzt oder es von <https://brew.sh>
  installierst): Nach einer **frischen** Homebrew-Installation zeigt das Terminal am Ende
  „Next steps“ mit zwei oder drei Befehlen (`echo … >> ~/.zprofile` und `eval …`) – diese
  unbedingt kopieren und ausführen, sonst findet das Terminal `brew` nicht. Dann:
  ```sh
  brew install python@3.12
  python3.12 --version
  ```
  Wichtig: Prüfe hier mit `python3.12 --version`. `python3 --version` kann weiterhin die alte
  Version (z. B. 3.9) zeigen – das ist in Ordnung, das Installationsskript findet `python3.12`
  automatisch.

---

## 2. Projekt herunterladen

Im Terminal (lädt das Projekt in den Ordner `Iphone` in deinem Benutzerordner):

```sh
cd ~
git clone -b claude/awesome-babbage-j9kkex https://github.com/Keiserchristian-gif/Iphone.git
cd ~/Iphone
```

- Fragt der Mac beim ersten `git`-Befehl, ob die „Command Line Developer Tools“ installiert
  werden sollen: **Installieren** wählen und danach den Befehl wiederholen.
- Fragt Git nach Benutzername/Passwort (privates Repository): Alternativ auf github.com im
  Repository oben links den Branch **claude/awesome-babbage-j9kkex** auswählen, dann
  **Code → Download ZIP**, die ZIP-Datei im Finder doppelklicken und den entpackten Ordner
  nach `~/Iphone` (also in deinen Benutzerordner, Name `Iphone`) verschieben.

**Später aktualisieren** (wenn es eine neue Version gibt):

```sh
cd ~/Iphone
git pull
```

Danach Schritt 3 wiederholen.

---

## 3. Engine installieren

Im Terminal:

```sh
cd ~/Iphone
bash engine/scripts/install-mac.sh
```

Das dauert beim ersten Mal etwa **5–10 Minuten** (es werden Programmteile aus dem Internet
geladen; dabei laufen viele Zeilen durchs Fenster – das ist normal).
Am Ende muss stehen:

```
Fertig. Installierte Version:
0.1.0
```

Die Engine liegt danach in `~/Library/Application Support/Scan2CAD/venv`. Die App findet sie
dort automatisch.

**Fehler „Es wurde kein Python 3.11 oder neuer gefunden“:** Python wie in Schritt 1
installieren, neues Terminal-Fenster öffnen, Befehl wiederholen.

---

## 4. App starten

1. **Xcode öffnen.** Menü **File → Open…** (Xcode gibt es nur auf Englisch).
2. In den Ordner `Iphone` → `mac` gehen und die Datei **`Package.swift`** öffnen.
   (Alternativ im Terminal: `open -a Xcode ~/Iphone/mac/Package.swift`)
3. Warten, bis Xcode oben in der Mitte fertig ist (Meldungen wie „Resolving Packages“ oder
   „Indexing“ verschwinden).
4. Oben in der Leiste links neben der Geräteauswahl das Schema **Scan2CADApp** auswählen und
   als Ziel **My Mac** (bzw. „Mein Mac“).
5. Auf **Run ▶** klicken (oder ⌘R). Der erste Start dauert 1–2 Minuten.
6. Das Fenster **Scan2CAD** öffnet sich. Falls es hinter Xcode liegt: im Dock auf das neue
   Symbol klicken.

Beenden: im App-Fenster ⌘Q oder in Xcode auf **Stop ■**.

**Hinweise**

- Fragt macOS, ob die App auf „Dokumente“, „Schreibtisch“ oder „Downloads“ zugreifen darf:
  **Erlauben**. Die Projekte liegen in `~/Documents/Scan2CAD` (Ordner „Dokumente/Scan2CAD“).
- Die **Einstellungen** öffnest du über das Menü **Scan2CADApp → Settings…/Einstellungen…**
  oder mit **⌘,** (Komma).
- Falls Xcode beim Bauen einen Fehler meldet: In Xcode links das Dreieck-Symbol (Issue
  Navigator) anklicken, Fehlertext kopieren und mitschicken (siehe Abschnitt 7).

---

## 5. Fotos aufnehmen – Tipps

Die Qualität des 3D-Modells hängt fast nur von den Fotos ab.

- **50–100 Fotos rundherum.** Langsam um das Objekt gehen (oder es auf einem Drehteller
  drehen) und alle 10–15 Grad ein Foto machen. Am besten **2–3 Runden in verschiedenen
  Höhen** (flach von der Seite, schräg von oben, steil von oben).
- **Viel Überlappung:** Aufeinanderfolgende Fotos sollen sich zu etwa zwei Dritteln
  überschneiden.
- **Matte Oberflächen** funktionieren am besten. Glänzende, spiegelnde, durchsichtige oder
  sehr dunkle Teile vorher matt machen (z. B. mit Scanspray, Kreidespray oder Trockenshampoo).
- **Gleichmäßiges, weiches Licht** (z. B. bewölkter Tag am Fenster, mehrere Lampen), keine
  harten Schatten, **kein Blitz**.
- **Scharfe Fotos:** nicht verwackeln, Objekt füllt einen großen Teil des Bildes, Objekt
  komplett im Bild.
- **Unterseite:** Objekt nach der ersten Runde **umdrehen** und noch eine Runde fotografieren.
  Alle Fotos in **denselben Ordner** legen. Ohne diese Runde bleibt die Unterseite offen.
- **Größe in mm – bitte lesen:** Mit **normalen Fotos** (ohne Tiefendaten) wird die Größe
  des Modells **sehr wahrscheinlich nicht stimmen** – das Teil kann deutlich zu groß oder zu
  klein herauskommen. Das ist in Stufe 2 **erwartet** und kein Fehler von dir. Die richtige
  Größe kommt später: Die iPhone-App aus **Stufe 3** nimmt Tiefendaten mit auf, und danach
  kommt ein **„Referenzmaß“**, mit dem man das Modell auf ein selbst gemessenes Maß bringt.
  Bitte im Test trotzdem die Größe messen und melden (siehe Checkliste Punkt 5).
- **Experiment (freiwillig) – Fotos mit Tiefendaten:** Fotos im iPhone-Modus **„Porträt“** im
  Format **HEIC** (Einstellungen → Kamera → Formate → „Hohe Effizienz“) enthalten
  Tiefendaten. Vielleicht trifft Object Capture damit die Größe besser – das wollen wir
  ausprobieren. Wichtig beim Senden per AirDrop: in der Teilen-Ansicht oben auf **Optionen**
  tippen und **„Alle Fotodaten“** einschalten, sonst gehen die Tiefendaten unterwegs verloren.
- **Übertragen:** Fotos z. B. per AirDrop auf den Mac schicken und alle Fotos **eines**
  Objekts in **einen eigenen Ordner** legen. Erlaubt sind HEIC, JPG, PNG und TIFF.
- **Ordner nicht in die iCloud auslagern lassen:** Lege den Fotoordner z. B. in **Downloads**
  (dort landen AirDrop-Fotos ohnehin). Ist in den iCloud-Drive-Einstellungen die Option für
  die Ordner **„Schreibtisch“ und „Dokumente“** eingeschaltet, kann macOS Dateien von dort in
  die iCloud auslagern – sie sind dann nur noch mit einem Wolken-Symbol da, und die App meldet
  „keine Fotos gefunden“. Das betrifft auch die Projekte in „Dokumente/Scan2CAD“.
  Abhilfe: unter Apple-Menü  → **Systemeinstellungen → [dein Name] → iCloud** (je nach
  macOS-Version unter „iCloud Drive“) die Option **„Mac-Speicher optimieren“** ausschalten,
  oder den Ordner im Finder mit Rechtsklick → **„Jetzt laden“** zurückholen.

---

## 6. Bedienung in Kürze

1. Links unten **Neues Projekt…** → Namen eingeben → **Ordner wählen…** (Fotoordner) →
   Detailstufe **„Hoch“** → **Anlegen**.
   Bitte für diese Stufe **„Hoch“** nehmen: „Maximal“ kann riesige Modelle erzeugen, die
   sich nur sehr langsam in der Vorschau anzeigen und exportieren lassen.
2. Rechts **3D-Modell berechnen**. Fortschritt und Laufzeit werden angezeigt;
   **Abbrechen** stoppt die Berechnung (ein schon vorhandenes Modell bleibt dabei erhalten).
3. Danach erscheint die **3D-Vorschau**: mit der Maus ziehen = drehen, scrollen = zoomen.
4. **Exportieren…** → Formate ankreuzen (Standard: STEP) → **Exportieren**.
5. Unter „Exportierte Dateien“ stehen die Dateien mit **Im Finder zeigen**, dazu Anzahl der
   Dreiecke, ob das Modell geschlossen ist, und die Maße in mm. Gelbe Kästen sind Warnungen,
   rote Kästen Fehler.

Alle Dateien eines Projekts liegen in `~/Documents/Scan2CAD/<Projektname>/`
(3D-Modell in `model/`, Exporte in `export/`).

---

## 7. Test-Checkliste

Bitte der Reihe nach durchgehen und zu jedem Punkt kurz notieren: **ok** oder **Problem**
(mit Beschreibung).

1. **Engine testen**
   Einstellungen öffnen (⌘,) → **Engine testen**.
   Erwartet: grüner Kasten „Engine gefunden – Version **0.1.0**“.

2. **Projekt anlegen**
   **Neues Projekt…** → Fotoordner wählen. Erwartet: grüner Kasten „N Fotos gefunden“.
   Zusätzlich einmal einen Ordner mit **weniger als 20 Fotos** wählen. Erwartet: **gelbe
   Warnung** „Nur … Fotos gefunden …“. Dann das Projekt mit dem richtigen Ordner anlegen.

3. **3D-Modell berechnen**
   **3D-Modell berechnen** klicken. Erwartet: Fortschrittsbalken mit Prozent und Laufzeit.
   Nach kurzer Zeit **Abbrechen** klicken. Erwartet: Berechnung stoppt, Anzeige wieder
   „Noch kein 3D-Modell berechnet“.
   Dann erneut starten und bis zum Ende laufen lassen. **Laufzeit notieren** (steht danach als
   „Berechnet in …“ da).

4. **Vorschau**
   Erwartet: Das Modell ist zu sehen und lässt sich mit der Maus drehen und zoomen.

5. **STEP exportieren und in Fusion 360 prüfen**
   **Exportieren…** → nur **STEP** angekreuzt → **Exportieren**. Erwartet: Liste mit der
   `.step`-Datei, Dreiecke, „Geschlossen: ja/nein“, Maße in mm.
   **Im Finder zeigen** → Datei in **Fusion 360** öffnen (Datei → Öffnen → „Von meinem
   Computer öffnen…“).
   Prüfen:
   - Im Browser links unter „Körper“ steht **genau ein Körper**.
   - Mit **Prüfen → Messen** eine gut messbare Strecke messen (z. B. die längste Kante) und
     dieselbe Strecke am **echten Teil** messen (Lineal oder Messschieber).
     **Bitte beide Werte notieren** – echte Größe und Größe in Fusion, jeweils in mm – und
     dazuschreiben, **wie fotografiert wurde** (normale Fotos oder Porträt-HEIC; bei AirDrop
     „Alle Fotodaten“ an oder aus). Mit normalen Fotos ist eine falsche Größe erwartet
     (siehe Abschnitt 5) – die beiden Zahlen helfen uns trotzdem sehr.

6. **Zurückmelden** – bitte schicken:
   - **Screenshots** von jedem Schritt (⌘⇧4 für einen Ausschnitt, ⌘⇧5 für mehr Optionen;
     die Bilder landen auf dem Schreibtisch).
   - **Fehlermeldungen wörtlich** (der Text in den roten und gelben Kästen lässt sich
     markieren und mit ⌘C kopieren), auch Fehler aus Xcode oder dem Terminal.
   - **Berechnungszeit**, Anzahl der Fotos und gewählte Detailstufe.
   - **Mac-Modell** (Chip und Arbeitsspeicher, steht unter „Über diesen Mac“).
   - Ergebnis aus Fusion 360: Anzahl Körper, Größe in Fusion und echte Größe des Teils,
     dazu wie fotografiert wurde.
   - Gern auch ein paar der Fotos und die exportierte STEP-Datei.

---

## Bekannte Grenzen

- **STEP ist ein Netzkörper:** Die Datei besteht aus vielen kleinen Dreiecken, nicht aus
  echten Flächen, Zylindern oder Bohrungen. In Fusion 360 kann man damit messen und das Teil
  als Referenz verwenden, aber Bohrungen oder Flächen nicht direkt bearbeiten. Die
  **Formerkennung** (echte CAD-Flächen) kommt in **Stufe 4**.
- **Unterseite offen, wenn nicht fotografiert:** Fehlt die Runde mit umgedrehtem Objekt,
  ist das Modell unten offen. Die App zeigt dann „Geschlossen: nein“ und eine gelbe Warnung;
  das STEP enthält eine offene Fläche statt eines Volumenkörpers.
- **Größe:** Mit normalen Fotos (ohne Tiefendaten) stimmt die Größe sehr wahrscheinlich
  nicht – das ist in dieser Stufe erwartet (siehe Abschnitt 5). Die iPhone-App mit
  Tiefendaten kommt in **Stufe 3**, ein **Referenzmaß** zum Nachskalieren danach.
- Das Netz wird auf etwa **50 000 Dreiecke** vereinfacht, damit CAD-Programme es flüssig
  öffnen. Sehr feine Details können dabei verloren gehen.
- Glänzende, durchsichtige oder sehr dünne Teile werden oft unvollständig.
- Die App läuft nur auf deinem eigenen Mac und wird über Xcode gestartet (kein App Store).

---

## Fehlerbehebung

| Meldung / Problem | Lösung |
|---|---|
| „Die scan2cad-Engine wurde nicht gefunden …“ | Schritt 3 wiederholen. Danach in den Einstellungen **Engine testen**. Hilft das nicht, unter „Pfad zur Engine“ eintragen: `~/Library/Application Support/Scan2CAD/venv/bin/scan2cad` |
| „Dieser Mac unterstützt Object Capture nicht.“ | Der Mac hat keinen Apple-Chip oder zu wenig Grafikleistung. |
| „Im Ordner … wurden keine Fotos gefunden.“ | Es wurde der falsche Ordner gewählt, oder die Fotos liegen in einem Unterordner. Den Ordner wählen, in dem die Fotos direkt liegen. Zeigen die Fotos im Finder ein **Wolken-Symbol**, sind sie in die iCloud ausgelagert: Ordner z. B. nach **Downloads** verschieben oder zurückholen (siehe Abschnitt 5, „Ordner nicht in die iCloud auslagern lassen“). |
| Rekonstruktion schlägt fehl | Mehr Fotos, mehr Überlappung, besseres Licht (siehe Abschnitt 5). Fehlertext bitte mitschicken. |
| Schema „Scan2CADApp“ fehlt in Xcode | Warten, bis Xcode fertig geladen hat. Sonst Menü **File → Packages → Reset Package Caches** und Xcode neu starten. |
| Fenster erscheint nicht | Im Dock auf das Symbol klicken oder in Xcode erneut **Run ▶**. |
