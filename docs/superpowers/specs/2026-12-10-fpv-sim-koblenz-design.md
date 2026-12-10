# FPV-Simulator „Koblenz Altstadt“ – Design

Stand: 2026-12-10 · Status: Entwurf, wartet auf Freigabe

## 1. Absicht und Warum

Ein FPV-Drohnen-Simulator für den Mac, der sich so realistisch fliegt wie Liftoff oder Uncrashed,
aber in einer **echten, realistisch wirkenden Stadt**: der **Koblenzer Altstadt mit dem Deutschen Eck**,
mit fahrenden Autos, einem Park und echtem Stadtgefühl. Geflogen wird mit der **eigenen Funke
(RadioMaster Pocket)** über USB, nicht mit einem Gamepad. Die Drohne ist in einer Werkstatt
konfigurierbar; als Startmodelle gibt es die Drohnen, die der Nutzer selbst besitzt: Tiny Whoop
(Vorbild: BetaFPV Meteor75 Pro 2), BetaFPV Pavo20 und seinen selbstgebauten 5-Zoll-Freestyler.

Zielgruppe zuerst: der Nutzer selbst (FPV-Pilot). Später ggf. Veröffentlichung – deshalb wird von
Anfang an so gebaut, dass Lizenzen eine Veröffentlichung nicht blockieren.

## 2. Ziele

- **Flugphysik auf Sim-Niveau:** Ein erfahrener Pilot soll mit der Pocket sagen: „fühlt sich an wie echt /
  wie Liftoff/Uncrashed“. Das ist das wichtigste Erfolgskriterium.
- **Echte Funke als Eingabe:** RadioMaster Pocket (EdgeTX, USB-Joystick-Modus) per USB-C; weitere
  EdgeTX/OpenTX-Funken über Kalibrierung + Kanalzuordnung + gespeicherte Profile.
- **Konfigurierbare Drohnen:** Werkstatt mit Rahmen, Motoren, Props, Akku, Gewicht, Kamerawinkel, FOV,
  Rates, PIDs. Drei fertige Presets nach den echten Drohnen des Nutzers (Meteor75 Pro 2, Pavo20, 5-Zoll).
- **Wiedererkennbare, realistische Stadt:** Koblenz Altstadt + Deutsches Eck, maßstabsgetreu aus amtlichen
  Geodaten, mit Rhein/Mosel-Ufer, Park (Rheinanlagen), fahrenden Autos. Maßstab des Nutzers: „Wenn ich durch
  Straßen oder am Deutschen Eck vorbei fliege, die ich in echt kenne, weiß ich, dass ich wirklich da bin.“
  Nicht alles fotorealistisch, aber nichts frei Erfundenes.
- **Erst ein fertiges, gut aussehendes Produkt ohne Kosten**, das zeigt, was möglich ist; Kaufpakete erst später.
- **Läuft flüssig auf Apple-Silicon-Macs.**

## 3. Nicht-Ziele (vorerst)

- Kein Multiplayer, keine Online-Bestenlisten.
- Keine Fußgänger im ersten Wurf (später möglich).
- Keine Windows/iOS-Version.
- Kein komplettes Koblenz – nur der gewählte Stadtteil.
- Keine Story, keine Missionen außer optionalen Gates/Lines später.

## 4. Anti-Ziele (wäre ein Fehlschlag, auch wenn es „funktioniert“)

- Die Drohne fliegt „arcadig“ oder schwammig, sodass echte Piloten sie nicht ernst nehmen.
- Die Funke hat spürbare Eingabeverzögerung oder zittert/driftet.
- Die Stadt sieht aus wie Klötze mit Einheitstextur („Google-Earth-Brei“ oder Lowpoly-Look).
- Ruckeln unter ~60 fps während des Fliegens.
- Assets oder Daten, die eine spätere Veröffentlichung rechtlich unmöglich machen.

## 5. Rahmenbedingungen

- **Plattform:** macOS auf Apple Silicon, Grafik über Metal. **Zielgerät: MacBook Air (M2 oder M3, 2023/24,
  ohne Lüfter, Basis-GPU).** Arbeitsspeicher noch offen (8 oder 16 GB). Ziel: stabil ≥ 60 fps auch nach
  thermischem Heruntertakten.
- **Budget: 0 €.** Nur kostenlose Quellen (CC0-Bibliotheken, freie Unity-Pakete, Modelle mit passender freier
  Lizenz), eigene Fotos des Nutzers und KI-Erzeugung über das Higgsfield-Konto des Nutzers (verbraucht dessen
  Credits; sparsam einsetzen; Nutzungsrechte für eine spätere Veröffentlichung vorher prüfen).
- **Engine:** Unity 6 (aktuelle LTS). Render-Pipeline: vom Nutzer zuerst **HDRP** gewählt; wegen des
  lüfterlosen MacBook Air schlägt Claude **URP** vor (offen, siehe Abschnitt 10).
  - Hinweis: Unity hat HDRP 2026 in den **Wartungsmodus** gesetzt (weiter gepflegt, Fehlerbehebungen,
    aber keine neuen Features). Für dieses Projekt akzeptabel; ein späterer Wechsel der Render-Pipeline
    wäre aufwendig (Materialien), daher bewusst entschieden.
- **Unity-Arbeit beim Nutzer minimal halten:** Szenen, Prefabs und HDRP-Einstellungen werden so weit wie möglich
  per Editor-Skript erzeugt; Testschritte sind Klick-für-Klick beschrieben. *(Entscheidung Claude)*
- **Entwicklungsablauf:** Claude schreibt Code und Pipeline-Skripte in einer Linux-Umgebung ohne Unity-Editor;
  der Nutzer öffnet, testet und baut auf seinem Mac. Jede Phase muss daher mit klaren Testschritten für den
  Nutzer enden.
- **Daten-Lizenzen:**
  - Geobasisdaten RLP (LVermGeo): Datenlizenz Deutschland – Namensnennung 2.0; Vermerk „©GeoBasis-DE / LVermGeoRP“.
  - OpenStreetMap: ODbL; Vermerk „© OpenStreetMap-Mitwirkende“.
  - Assets nur mit Lizenzen, die Nutzung in veröffentlichten Spielen erlauben (Unity Asset Store EULA,
    Fab Standard License o. ä.). Keine Google Photorealistic 3D Tiles (Lizenz/Qualität).
- **Markennamen:** Privat dürfen Presets „Meteor75 Pro“, „RadioMaster Pocket“ heißen. Alle Markennamen
  stehen nur in Daten (Preset-/Profilnamen), nie im Code, damit sie für eine Veröffentlichung leicht
  umbenannt werden können (z. B. „75mm 1S Whoop“).

## 6. Approaches (Wege, wie es gebaut wird)

| Weg | Vorteile | Nachteile | Entscheidung |
|---|---|---|---|
| **A) Unity + HDRP** | Funke (HID-Joystick) wird über das Input System auf dem Mac erkannt; C#-Code läuft ohne Compile-Schritt beim Nutzer; HDRP liefert realistisches Licht | mehr Handarbeit für Fotorealismus als Unreal; HDRP im Wartungsmodus | **Gewählt** |
| B) Unreal Engine 5 | bester Fotorealismus „out of the box“ | auf macOS keine generische Joystick-Erkennung → eigenes natives Plugin nötig; Editor auf Mac schwächer; jeder Code-Schritt braucht Xcode-Compile beim Nutzer | verworfen |
| C) Godot | kostenlos, schlank | Realismus für große Stadt zu schwach | verworfen |

Begründung: Funke und Physik sind das Herz eines FPV-Sims; beides ist mit Unity auf dem Mac am
verlässlichsten. Der Grafikabstand wird über hochwertige Materialien/Vegetation und HDRP-Licht verkleinert.

## 7. Entschiedene Teile des Wie

### 7.1 Eingabe (Funke)

- Unity **Input System**, Funke als generischer HID-Joystick (EdgeTX: USB-Modus „Joystick“).
- **Kalibrier-Assistent:** Sticks kreisen → Min/Max/Mitte je Kanal; dann Kanalzuordnung
  (Throttle/Yaw/Pitch/Roll + Schalter für Arm, Modus, Reset), Invertieren, Totzone.
- **Profile** als JSON pro Gerät (erkannt über Gerätename/VID/PID), automatisch geladen beim Anstecken.
- Gamepad/Tastatur nur als Notbehelf.
- Eingaben werden jeden Physikschritt gelesen; keine Glättung, die Latenz hinzufügt.

### 7.2 Flugphysik und Flugcontroller

Eigenes Modell, nicht PhysX-„Fake-Flug“. Rigidbody nur für Masse/Kollision, Kräfte selbst berechnet.

- **Motor:** Zieldrehzahl aus Throttle × KV × Akkuspannung, Verzögerung 1. Ordnung (Motor-/Prop-Trägheit), Leerlaufdrehzahl.
- **Schub/Drehmoment:** aus Prop-Kennwerten (Durchmesser, Steigung, Blattzahl) über Drehzahl²,
  mit Abnahme bei Vorwärts-/Steiggeschwindigkeit; Reaktionsmoment für Yaw.
- **Akku:** Zellzahl, Kapazität, Innenwiderstand → Spannungseinbruch unter Last, Entladung über die Flugzeit.
- **Aerodynamik:** linearer + quadratischer Luftwiderstand je Achse, **Prop-Wash** (Schubverlust/Unruhe beim
  Sinken in den eigenen Abwind), **Bodeneffekt**.
- **Flugcontroller:** Betaflight-artige Rates (RC Rate, Super Rate, Expo) und Actual Rates; PID-Regler auf
  Drehraten mit D-Term-Filter; Airmode; Quad-X-Mixer; Modi Acro und Angle; Throttle-Mitte/Expo.
- **Taktung:** Physik + Flugcontroller in Unterschritten mit mind. 500 Hz (z. B. FixedUpdate 250 Hz ×
  Unterschritte), unabhängig von der Bildrate.
- **Crashes:** Whoop prallt dank Ducts ab; 5-Zoll: harte Treffer → Prop-Schaden/Absturz; Reset per Schalter.

### 7.3 Drohnen und Werkstatt

- Parameter: Rahmen (Größe, Gewicht, Ducts ja/nein), Motoren (Statorgröße, KV), Props (Durchmesser,
  Steigung, Blätter), Akku (Zellen, mAh, Gewicht), Gesamtgewicht, Kamera-Uptilt, FOV, Rates, PIDs.
- Presets als Daten (ScriptableObject/JSON):
  - **Meteor75 Pro 2 (Whoop):** 75 mm, Ducts. Werte aus BetaFPV-Datenblatt + Betaflight-Dump des Nutzers.
  - **Pavo20:** 2"-Cinewhoop mit Ducts. Werte aus Datenblatt + Dump des Nutzers.
  - **5-Zoll-Freestyler (Eigenbau des Nutzers):** Teileliste + Betaflight-Dump vom Nutzer; bis dahin
    Platzhalter 6S, 2207 ~1850 KV, 5,1"-Dreiblattprops, ca. 650 g mit Akku.
  - Optional später: DJI Neo 2 (GPS-stabilisiertes Flugverhalten, eigener Flugmodus).
- **Abstimmung an echten Daten:** Der Nutzer liefert auf Anfrage Betaflight-`diff all` und Blackbox-Logs
  seiner Drohnen; Rates/PIDs werden übernommen, Physik gegen die Logs abgeglichen.
- Eigene Setups speicherbar.

### 7.4 Kamera und Darstellung

- FPV-Kamera mit einstellbarem Uptilt und FOV; Bildlook „Digital HD“ oder „Analog“ (Rauschen, Bildstörung bei Abschattung optional später).
- OSD: Akkuspannung, Flugzeit, Throttle, Modus.
- Zusätzlich Third-Person-/Sichtflug-Kamera.

### 7.5 Karte: Koblenz Altstadt + Deutsches Eck

- **Gebiet:** Deutsches Eck mit Basilika St. Kastor und Seilbahn-Talstation, Altstadt (u. a. Florinsmarkt,
  Liebfrauenkirche, Jesuitenplatz), Rheinufer mit Rheinanlagen bis zum Kurfürstlichen Schloss, Moselufer am Eck.
  Gegenüberliegendes Ufer (Ehrenbreitstein, Festung) zunächst als detailärmere Kulisse **mit einfacher
  Kollision** (man crasht, statt durchzufliegen); die Seilbahn ist komplett sichtbar. Voll ausgebaut als
  spätere Erweiterung. *(Entscheidung Claude)*
- **Datenquellen:**
  - LoD2-Gebäudemodelle RLP (CityGML) → Gebäudeform + Dachform.
  - DGM1 (1-m-Geländemodell) → Gelände, Uferböschungen.
  - Orthofotos (DOP, mind. 40 cm, ggf. 20 cm) → Vorlage für Bodenflächen/Plätze.
  - OpenStreetMap (Overpass) → Straßen mit Fahrspuren, Ampeln, Wege, Parks, Einzelbäume, Laternen.
- **Pipeline:** Skripte (Python, ggf. Blender im Hintergrundmodus) laden die Daten, rechnen sie in ein lokales
  Koordinatensystem um (UTM 32N/EPSG:25832, Ursprung nahe Deutsches Eck), erzeugen Gebäude-Meshes,
  Gelände und Platzierungslisten (Bäume, Laternen, Straßen) und legen sie für den Unity-Import ab.
  Rohdaten werden nicht ins Repo eingecheckt, sondern per Skript geladen. Die Pipeline läuft in Claudes
  Linux-Umgebung; erzeugte Meshes/Texturen kommen per Git LFS ins Repo, der Nutzer muss kein Python/Blender
  installieren. *(Entscheidung Claude)*
- **Optik:**
  - **Wiedererkennbarkeit ohne Geld – Fassaden aus Fotos des Nutzers:** Entlang der wichtigsten Flugrouten
    (Deutsches Eck, Rheinufer, ausgewählte Altstadtgassen/Plätze) fotografiert der Nutzer die Fassaden
    frontal (iPhone, vom Boden). Die Fotos werden entzerrt, bereinigt (Autos/Personen entfernen, ggf. per
    Higgsfield) und als Texturen auf die LoD2-Wände gelegt. Claude liefert dafür eine Foto-Anleitung und
    eine Liste der Gebäude je Route.
  - Übrige Gebäude: passende Fassaden-Materialien (Putz, Fenster, Ladenzeilen) in den echten Farben,
    abgeleitet aus Orthofoto/Dachfarben und Referenzbildern; regelbasiert nach Gebäudetyp/Höhe.
  - Wahrzeichen (Deutsches-Eck-Denkmal, St. Kastor, Seilbahn, Schloss): Grundform aus LoD2 + Fotos des
    Nutzers; kleinere Objekte per Fotogrammetrie (kostenlose RealityScan-App auf dem iPhone) oder
    Bild-zu-3D (Higgsfield). Fotoflüge mit der DJI Neo 2 nur nach Prüfung der Drohnenregeln vor Ort
    (u. a. Wohngebiete, Menschenansammlungen, Bundeswasserstraßen Rhein/Mosel) – Bodenfotos sind der Standard.
  - Stadtmöbel (Bänke, Poller, Schilder, Geländer) und Autos: kostenlose Modelle mit passender Lizenz
    oder Higgsfield-Bild-zu-3D.
  - Vegetation/Bodenmaterialien zuerst aus kostenlosen CC0-Bibliotheken (Poly Haven, ambientCG);
    kostenpflichtige Pakete (Megascans auf Fab sind inzwischen kostenpflichtig, Asset Store) nur gezielt. *(Entscheidung Claude)*
  - Wasser für Rhein/Mosel, Tag/Nacht-Zyklus, Straßenbeleuchtung nachts.
- **Whoop-tauglich:** einige begehbare/durchfliegbare Orte (Passagen, Arkaden, offene Parkdecks, Seilbahngondeln).

### 7.6 Verkehr

- Spurgraph aus OSM-Straßen; Autos fahren kinematisch auf Splines mit Abstandsregelung (Folgemodell),
  halten an Ampeln (OSM-Ampelknoten), einfache Vorfahrt an Kreuzungen.
- Automodelle aus Asset-Store; Dichte einstellbar.
- Drohne kann mit Autos kollidieren.

### 7.7 Credits / Rechtliches

- Credits-Bildschirm mit Quellenvermerken (LVermGeo, OSM, Asset-Lizenzen).

## 8. Phasen

1. **Flugkern:** leere Wiese, Pocket angeschlossen und kalibriert, Physik + Flugcontroller, FPV-Kamera, OSD,
   Reset. *Abnahme: Der Nutzer fliegt mit der Pocket und sagt, es fühlt sich richtig an.*
2. **Werkstatt + Presets:** Whoop und 5-Zoll, eigene Setups.
3. **Stadt-Rohbau:** Geodaten-Pipeline, maßstabsgetreues Koblenz Altstadt als Rohmodell in Unity.
4. **Verkehr:** Autos auf dem Straßennetz.
5. **Look:** Fassaden, Wahrzeichen, Vegetation, Wasser, Licht, Tag/Nacht.
6. **Feinschliff:** Sound, DVR-Replay, optionale Gates/Lines, Credits.

## 9. Dem Builder überlassen

- Genaue Ordner-/Projektstruktur, Namensgebung, Testaufbau.
- Konkrete Physikformeln und Startwerte innerhalb des Modells oben.
- Wahl einzelner Assets (sofern Lizenz passt).
- Werkzeuge der Geodaten-Pipeline (Python-Bibliotheken, Blender-Einsatz).
- Grafik-Qualitätsstufen für verschiedene Mac-Leistungsklassen.

## 10. Offen

- Render-Pipeline: URP (Claudes Vorschlag wegen MacBook Air) oder HDRP (ursprüngliche Wahl).
- Arbeitsspeicher des Macs (8 oder 16 GB) → Größe des gleichzeitig geladenen Stadtgebiets.
- Welche Straßen/Routen dem Nutzer am wichtigsten sind (bestimmt, wo Foto-Fassaden zuerst hinkommen).
