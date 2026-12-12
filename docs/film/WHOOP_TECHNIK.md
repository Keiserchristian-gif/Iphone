# Whoop-Freestyle: Technik, Stil und Spezifikation der Linie

Gilt für Tinywhoops der Meteor75-Klasse (1S, ca. 30 g ohne, im Preset 47 g mit Akku/Kamera, Props 40 mm in Ringwänden, Schub-Gewicht ca. 3,7 statisch, unter Spannungseinbruch nutzbar ca. 2,4 - 3 g). Kennzeichnung: **[belegt]** = steht in den unten genannten Quellen oder im Repo, **[Modell]** = Wert aus unserer Simulation (`tools/film/whoop_line`), **[Deutung]** = eigene Schlussfolgerung, nicht belegt.

## 1. Begriffe: „Sbang“ und „VOCA“
- **Sbang [belegt, aber unscharf]:** Freestyle-Seiten nennen „Sbang“ einen **Freestyle-Stil** (aggressiv, kraftvoll: schnelle Beschleunigung, enge Kurven, explosive Luftfiguren); ein Forum sagt, Sbang-Piloten flögen viel **auf dem Rücken mit Gier-Spins und „Tracks“**, invertierte 360-Grad-Gierspins seien dafür Grundvoraussetzung; Figurenlisten führen „Sbang Tornado“ (schnelle Rolle in kontrollierten Sturz) und „Sbang Ultimate Combo“. **Herkunft des Namens und eine verbindliche Definition: nicht belegt.**
- **Unsere Deutung [Deutung]:** „etwas Sbang-Style“ = harte, schnelle Richtungswechsel (Gier-Snaps), Flug auf dem Rücken, Rolle/Dive-Kombinationen, kein glattes Cruisen. Umgesetzt als Gier-Snap 360 Grad, Kehre nach Norden und teilinvertierter Split-S/Powerloop.
- **VOCA [nicht belegt]:** Zu einem Tinywhoop-Piloten „VOCA“ fand die Recherche keinen frei lesbaren Text (Instagram wurde nicht abgerufen). Verwendet werden nur die **Beobachtungen des Nutzers aus seinen Bildschirmaufnahmen** (`docs/film/WHOOP_STIL_REFERENZ.md`), nichts vom Original.

## 2. Grundregeln des Whoop-Flusses [belegt/Deutung]
Whoops fliegen tief (0,3 - 1,5 m) und eng an Geräten; Pilotenratschläge (IntoFPV-Threads) betonen Gas in kurzen Stößen (Antrieb nur aus der Gas-Spitze, Akku 1S sackt ein), Tempo vor Tricks, vorausschauend die nächste Linie wählen, ruhiger Fluss statt Hektik. Kamerawinkel bei Whoops meist 20 - 30 Grad [Quellen uneinheitlich, nicht eindeutig belegt]; unsere Stilreferenz verlangt ca. 30 - 35 Grad. Akku und Rates: Freestyle-Rates mit hohen Maximalraten (Preset: 670 Grad/s Roll/Nick, Gier ca. 90 % in 106 ms [Modell]).

## 3. Figuren
Stickangaben: Mode 2, Gas 0..1, Roll/Nick/Gier -1..1; „Nick zurück“ = Nase hoch.

### 3.1 Powerloop um ein Hindernis (Schaukelbalken)
- **Typische Folge [belegt, uneinheitlich]:** Anflug mit 40 - 60 % Gas, ca. eine Quad-Länge vor dem Hindernis Nick zurück (ca. 70 %), 70 - 80 % Gas im Steigen, im Scheitel zurück auf 30 - 50 %, ab ca. 270 Grad Gas wieder einspeisen, Ausgang kontrolliert in die Fluchtlinie. Der Kreis liegt in einer Ebene senkrecht zum Balken; das Hindernis liegt innerhalb des Kreises.
- **Whoop-Grenzen [Modell]:** Der Kreis ist durch die Schubreserve begrenzt (unten braucht man v²/R + g). Mit 4 - 5 m/s ist **R >= ca. 1,3 - 1,8 m** machbar, kleinere nicht; offene Stick-Skripte sackten bei R 1,5 m um ca. 1,2 m ab (Spirale in den Boden). Der Kreis um den Balken: Mittelpunkt 0,6 m über dem Balken (2,4 m über Boden), Unterkante 1,2 m über Boden **zwischen den beiden Sitzketten** (Lücke z0 +/- 0,275 m), Scheitel ca. 4,5 m über Boden.
- **Unsere Ausführung [Modell]:** Anflug 5 m/s in 1,3 - 1,5 m Höhe, Gas ca. 55 - 60 % am Eintritt, im Scheitel Gas 16 - 25 % (Rückenlage, kaum Schub), Ausgang Gas 55 %; Nick-Rate im Scheitel ca. 150 - 200 Grad/s; Dauer 2,3 s; Geschwindigkeit 4,1 - 4,5 m/s, Radius 1,3 - 1,7 m (kleiner als der geplante 1,8 m, weil die Bahn im Bogen nach innen schneidet). Aussehen: Whoop kippt hoch, das Bild kippt zum Himmel, Balken kommt von oben ins Bild, im Scheitel Rücken zum Boden, dann Sturz mit Balken von unten vorbei.

### 3.2 Split-S
- **Typische Folge [belegt]:** gerade/leicht steigender Anflug, Rolle um 180 Grad (Rücken zum Boden), sofort Nick zurück bis zum Auslauf in die Gegenrichtung; Gas niedrig bei der Rolle, hoch beim Zug nach unten, am Ausgang zurücknehmen. Höhenverlust ca. 2 R. Die Zahlen aus den Quellen (20 - 40 m Höhe nötig) gelten für große Quads, nicht für Whoops.
- **Unsere Ausführung [Modell]:** Start in 4,3 m Höhe bei 4,4 m/s; Rollstick 1,0 für ca. 0,3 s bei Gas 2 % (freier Fall 0,3 s), dann Nick zurück mit Regler, Gas steigt von 20 % auf ca. 55 % am Boden des Bogens; Bogenradius 1,45 m; **Schräglage erreicht 146 Grad, nicht ganz 180**; Höhenverlust 3,2 m, Ausgang in 1,1 m Höhe mit 4 - 5 m/s in Gegenrichtung. Aussehen: Horizont dreht sich, Blick nach unten, Boden kommt entgegen, Ausleiten dicht über dem Sand.

### 3.3 Bang/Snap-Elemente
- **Gier-Snap 360 Grad [Modell]:** Gierstick 1,0 für ca. 0,56 s (Rate ca. 650 Grad/s), Roll/Nick 0, Gas wie Flug; Höhe bleibt, Bild dreht schnell ein Mal um, kurz danach Kurs wieder aufnehmen. Netto 369 Grad in 0,9 s im Modell. Alternative aus den Quellen: Rolle (Rate ca. 640 Grad/s, 0,55 s), die in der Vorwärtsfahrt aber ca. 1,5 m Höhe kostet [Modell] - deshalb nicht im Tiefflug.
- **Kehre mit Gierkick [Modell]:** Rechtskurve von West nach Ost (ca. 4 m/s, Radius ca. 2,5 m) mit Gier-Impuls zu Beginn.
- **Typische Merkmale [belegt/Deutung]:** kurze Gasstöße vor der Figur, Figuren nahtlos aneinander, Wiederholung nur mit Variation.

## 4. Stil der Referenz (Abschnitt „Stil“)
**Achtung: alles Folgende ist Schätzung des Nutzers/Koordinators aus Einzelbildern (Sekundenabstand), keine Messung** (`docs/film/WHOOP_STIL_REFERENZ.md`): Holz-Spielplatz, 0,3 - 1,5 m über Sand, 0,2 - 1 m zu Geräten, ein neues Element alle 1 - 2 s, 5 - 8 m/s (3 - 5 in Engstellen), ständiges Rollen/Gieren, Rücklagen, Snap-Richtungswechsel nach Geräten, Kamera sehr weit (>= 140 Grad diagonal geschätzt), Kippwinkel >= 30 Grad, starke Bewegungsunschärfe, matte Farben; durchgehende Aufnahme ohne Schnitt; Schluss tief, ruhiger, Aufstieg. Übernommen: nur Technik und Tempo, keine Linie, kein Bild, keine Musik. Unsere Linie hält Höhe, Elementtakt (alle 1 - 2,5 s) und Tempo (3 - 5,8 m/s, darunter an Engstellen) ungefähr, bleibt aber bei den Abständen 10 - 60 cm (15 cm Kamerahülle, 8 cm Props nie unterschritten).

## 5. Geometrie P2 (Weltkoordinaten)
Schaukel (OSM-Knoten, Ausrichtung geschätzt): Balkenmitte x -358.72, z -217.92, Balkenhöhe y 8.743 (2,4 m über Boden 6.343), Balken 2,58 m lang entlang Nord-Süd (z), Gestell-A-Böcke bei z -219.07 und -216.77, zwei Sitze 0,95 m auseinander (z -218.395, -217.445), Ketten bei z -218.595/-218.195 und -217.645/-217.245, Mittellücke z -218.195 ... -217.645, Sitzhöhe 0,52 m. Rutsche (-378.85,-217.48): Plattform 1,3 m, Pfosten bis 2,3 m, Leiter West, Rutschfläche Ost. Federwippe (-385.58,-214.44), Sandkasten (-389.83,-218.18). Zaun (Staketen, 1,1 m) im Norden bei z ca. -210,0 bis -212,4 (x -404 bis -317) und im Westen. Bänke/Mülleimer südlich bei z -222 bis -231. Bäume (LiDAR): u. a. (-374.17,-216.87,h 18.7), (-370.83,-215.86,h 16.3), (-360.61,-221.27,h 12.9), (-354.19,-221.66,h 15.7). **Geschätzt:** Ausrichtung aller Geräte, Quadermaße von Wippe/Sandkasten/Bänken, Stammdicke (Zufall im Import), Kronenform; Details und Prüfung: `tools/film/whoop_line/README.md`.

## 6. Version 2: mehr Tricks, sauberer, zweite Linie [Modell]
Gemessen mit dem Flugkern (`tools/film/whoop_line`, `dotnet run -- test`); Zahlen für Meteor75-Pro-Preset (47 g, 1S), 5 - 6 m/s Einflug, 1,3 m Höhe, außer wo anders genannt. Kennzahlen je Trick und Linie: `tools/film/whoop_line/README.md`.

| Trick | Stickfolge (Stick -1..1, Zeiten ab Fenster) | Ergebnis im Kern |
|---|---|---|
| **Powerloop** (R 1,8 m, 5 m/s) | Nick (Rückwärtsstick, Zug) 0,36 in 0,12 s, ab Mitte 0,65 bis ca. 2,0 s, danach loslassen; Gas an 5 Stützstellen 0,48 / 0,56 / 0,20 / 0,37 / 0,48 (Scheitel mit wenig Gas), Dauer 2,0 s | Kreisradius 1,80 m, Streuung 5 %, Höhenschluss 1 cm, Tempo 5,0 -> 2,5 m/s; Radius < 1,3 m geht nicht (Schub 2,4 - 3 g) |
| **Split-S** (5,5 m/s, 3,8 - 4 m) | Roll 0,90 für 0,36 s (Halbrolle), sofort danach Nick (Zug) 0,70 für 0,30 s, Gas 0,49 während der Rolle, 0,59 im Zug | 178 Grad Rückenlage relativ zum Einstieg (zur Weltsenkrechten 154 Grad wegen ca. 26 Grad Vorlage), Verlust ca. 3,0 m, Ausgang auf 1,0 m in Gegenrichtung, 3,5 m/s |
| **Rolle 360 Grad** | Roll 0,98 für 0,59 s (Rampen 0,13 s), Gas: 0,80 Beginn, kurz auf 0,21 bei 15 %, 0,50 bei 82 %, Stoß am Ende | Verlust nur 0,17 - 0,26 m (ohne Gasführung 1,5 m): mittlerer Schub einer Rolle ist null, daher "Gas runter in der Mitte, Stoß am Ende" |
| **Frontflip / Backflip** | Nick 0,96 (vorwärts) / 0,99 (rückwärts) für 0,59 s, gleiche Gasführung, 1 kurzer Gegenimpuls zum Abfangen | 360 Grad Nick, Verlust 0,25 - 0,34 m, Ausgang 3,4 - 5,3 m/s |
| **Gier-Snap (Bang)** | Gier 0,82 für 0,59 s (Rampe 0,12 s), Gas 0,30 -> 0,29 | 360 Grad Gier, Verlust 0,16 m, Schwerpunkt fliegt eine 90-Grad-Kurve |
| **Dive** | Anstieg auf 3 - 3,2 m, dann Bahn nach unten mit Abfangbogen (Pilotenmodell, kein offener Trick) | bis 0,85 m (P2) bzw. 1,15 m über der Rutschbahn (P1) |
| **Durchflug** (Plattform, Kettenlücke) | Bahnführung, 0,55 - 0,8 m, 3 - 6 m/s | 10 - 17 cm Props zum Festobjekt |

**Rückenflug:** Ein dauerhafter Rückenflug (Passage 20 - 40 cm über/unter einem Gerät) ist für die Meteor75-Klasse **nicht darstellbar**: auf dem Rücken zeigt der Schub nach unten, nur ein Sturzflug oder eine Bogenbahn trägt. Rückenlage kommt daher nur im Powerloop-Scheitel und im Split-S vor (P1: Scheitel 4 m über dem Becken); eine echte Rückenflug-Passage wird als solche nicht behauptet. Die Quellen beschreiben Rückenflug mit Gas-Umkehr für große Quads; ihre Prozentwerte gelten nicht für 1S-Whoops (Spannungseinbruch, Schub-Gewicht).
**Sauberkeit:** Stickraten <= 18/s (Rampenlänge 0,11 s je Stick-Einheit), keine Korrekturen im Trick, Horizont sofort wieder oben, Kreisstreuung 5 %; der Trick läuft offen, die Strecken dazwischen führt der Bahnregler mit Stick-Begrenzung. **Ehrliche Grenze:** Tempo im Mittel 4,8 - 5,0 m/s (Ziel 5 - 7), Dauer 22 - 23 s (Ziel 15 - 22); die Tricks selbst werden langsamer (v 2,5 - 6 m/s), weil 1S-Schub und Kreisradius das erzwingen.
**Szene P1 (Wasserspielplatz)** [Luftbild, geschätzt]: Becken R 3 m (Steinring 0,46 m), Ringsitz, vier Sandbeete, vier Holzstämme (0,2 - 0,3 m hoch), Rutsche (yaw 45, 1,0 m), zwei Pfosten (1,6 m angenommen), 26 Stümpfe (0,3 m, Art ungesichert), Bäume nur am Rand; Koordinaten siehe `tools/film/whoop_line/README.md`.

## 7. Version 3: Baukasten, schnellere Linien, mehr Linsenabstand [Modell]
Alle Werte sind Ergebnisse der Simulation (`tools/film/whoop_line`, `out/trickbank.txt`, `README.md`), keine Messungen am echten Whoop.
- **Tempo und Takt:** Tricks werden mit 6,5 bis 7 m/s eingeflogen (Rolle, Flips, Gier-Snap), nur der Powerloop mit 5,6 m/s (Radius 1,8 m) und der Split-S mit 6,5 m/s aus 3,6 m Höhe. Bei 7 m/s verliert die Rolle nur 0,27 m Höhe (bei 5 m/s 0,45 m) und geht mit 6,4 m/s heraus; Frontflip unter 7 m/s liefert keine sauberen 360 Grad mehr, der Backflip gewinnt Tempo (7 m/s hinein, 8,5 m/s heraus). Linien v3: P2 20,5 s mit 5,9 m/s Mittel, P1 20,0 s mit 5,7 m/s (v2: 4,8 bis 5,0 m/s, 22 bis 23 s). Ein Element etwa alle 2,3 bis 2,8 s.
- **Vorlauf:** Vor jedem Trick mindestens 6 m gerade Strecke in konstantem Tempo; wer noch beschleunigt oder kurvt (Kippwinkel über 50 Grad), verliert die Figur (die Rolle schlägt dann am Boden auf). Der Pilot hinkt der Sollbahn dauerhaft etwa 0,5 m nach.
- **Split-S:** braucht waagerechten Anflug in 3,6 m (Anstieg vorher), endet gegenläufig in 1,0 m Höhe mit 3,7 m/s, versetzt 1,6 bis 2,2 m nach rechts; ein stationärer Rückenflug ist unmöglich (Schub zeigt nach unten), Rückenlage nur als Bogen im Scheitel von Powerloop oder Split-S.
- **Neue Bausteine:** Kombo Frontflip + Rolle (2,2 s) und Backflip + Rolle (1,9 s) im Labor nachgewiesen, ein Dive mit Abfangbogen, Durchflug durch eine 0,55-m-Lücke (Props 20,7 cm, Linse 26,0 cm), Kehre um einen Pfosten (Radius 2 m, 250 Grad in 1,8 s bei 5 m/s). Nicht gebaut: Matty-Flip mit Gierteil (keine belastbare Stickbeschreibung für ein 1S-Whoop gefunden).
- **Kamera:** Die Linse liegt 30,5 mm vor und 22 mm über dem Schwerpunkt und reagiert empfindlicher als die Props; v3 hält Linse >= 26,0 cm (P2) und >= 46,9 cm (P1) zu Festgeräten, Bäumen und Boden (v2: 15,1 und 16,0 cm).

## 8. Quellen
- https://wrekd.com/pages/the-types-of-fpv-freestyle - beschreibt „Sbang“ als aggressiven, kraftvollen Freestyle-Stil.
- https://wrekd.com/pages/a-master-list-of-fpv-tricks-and-manuevers-and-how-to-do-them - Figurenliste (Split-S-Varianten, Powerloop, Rewind, Sbang Tornado, Sbang Ultimate Combo).
- https://rotorriot.com/blogs/tutorials-guides/fpv-freestyle-tricktionary - kurze Beschreibung von Power Loop (U-Turn über/unter Objekt) und Split-S (Rolle 180 Grad, Ausgang Gegenrichtung).
- https://blog.uavmodel.com/fpv-freestyle-trick-guide-power-loop-split-s-matty-flip-mechanics-and-stick-movement-breakdown-2026/ - Stick- und Gas-Prozente für Powerloop/Split-S (für große Quads; teils widersprüchlich).
- https://blog.uavmodel.com/fpv-freestyle-trick-tutorial-2026-power-loops-split-s-and-matty-flip-progression-guide/ - Übungsfolge, Gasstoß 0,5 - 0,8 s.
- https://intofpv.com/printthread.php?tid=29656 - Forum: Sbang-Piloten fliegen viel auf dem Rücken mit Gierspins.
- https://intofpv.com/printthread.php?tid=28916 - Forum: Hilfe bei invertierten Freestyle-Figuren (Gasführung auf dem Rücken).
- https://intofpv.com/archive/index.php/thread-26738.html - Forum: Whoop-Freestyle-Erfahrungen (Flussregeln).
- https://intofpv.com/t-how-to-fly-a-whoop-without-smashing-into-anything - Forum: Tempo und Linienwahl bei Whoops.
- https://oscarliang.com/3d-inverted-flying-quadcopter - Erklärung des Rückenflugs und der Gasführung.
- Repo: `unity/FPVSim/Assets/FPVSim/Runtime/Core` (Flugmodell, Presets.cs Meteor75Pro), `data/citydata/playgrounds.json`, `features.json`, `unity/FPVSim/Assets/FPVSim/Editor/PlaygroundGeo.cs`, `docs/film/WHOOP_STIL_REFERENZ.md`.
