# 3D-Scanner: iPhone-Scan → bearbeitbares CAD-Bauteil (STEP)

Stand: 2026-12-01 · Status: Entwurf zur Freigabe (nach Prüfung überarbeitet)

## 1. Absicht und Warum

Reale Gegenstände sollen mit dem iPhone gescannt und als **STEP-Datei** in
3D-CAD-Programmen (z. B. Fusion 360, SolidWorks, FreeCAD) geöffnet und
**weiterbearbeitet** werden können. Ziel ist nicht ein hübsches Scan-Netz,
sondern ein Bauteil, mit dem man konstruieren kann: nachbauen, abändern,
passende Gegenstücke entwerfen.

Später sollen auch Drohnenaufnahmen (Häuser, ganze Orte) zu 3D-Modellen
werden. Das ist **nicht** Teil dieser ersten Ausbaustufe, die Architektur
soll es aber nicht verbauen.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- Geführter Scan auf dem iPhone, Übertragung an den Mac.
- Rekonstruktion in höchster Qualität auf dem Mac.
- Zwei Exportarten als STEP:
  1. **Netz-STEP**: das Scan-Netz als geschlossener Körper (immer möglich).
  2. **Feature-STEP**: erkannte Ebenen, Zylinder, Kegel, Kugeln, Tori als
     echte analytische CAD-Flächen; nicht erkannte Bereiche bleiben als
     Netzflächen im selben Körper (Hybrid).
- Interaktive Korrektur der Erkennung auf dem Mac (Flächentyp ändern,
  exakte Maße eingeben, Beziehungen wie parallel/rechtwinklig/koaxial).
- Zusätzlich STL/OBJ-Export.

**Nicht-Ziele (erste Ausbaustufe)**
- Drohnen-/Gebäude-/Geländeaufnahmen.
- Parametrische Feature-Historie im CAD. STEP überträgt **keine**
  Konstruktionshistorie. Bearbeitbar heißt: saubere analytische Flächen,
  die im CAD per Direktmodellierung (Fläche verschieben, Bohrung ändern)
  oder per Feature-Erkennung des CAD-Programms bearbeitet werden können.
- Vollautomatische saubere Flächenrückführung organischer Formen.
- Android, Windows, Cloud-Dienst.

**Anti-Ziele** (wäre ein Fehlschlag, auch wenn es technisch läuft)
- Feature-STEP, das im CAD nicht als gültiger geschlossener Körper öffnet.
- Falscher Maßstab (Modell nicht in echten Millimetern).
- Ein Werkzeug, das nur Fachleute bedienen können: der Normalfall muss
  ohne Wissen über Punktwolken funktionieren.

## 3. Rahmenbedingungen

- **Zielobjekte (Annahme, vom Auftraggeber nicht bestätigt):** technische
  Teile von etwa 5–50 cm. Glänzende, schwarze, durchsichtige oder strukturlose
  Oberflächen scannen schlecht; die iPhone-App weist darauf hin und empfiehlt
  Scan-Spray bzw. mattierendes Spray (Claude-Entscheidung).
- **Genauigkeit (vom Auftraggeber festgelegt):** „ungefähr reicht“, 1–2 mm
  Abweichung sind akzeptabel. Exakte Maßeingabe bleibt daher eine spätere
  Komfortfunktion (Stufe 5), nicht Kernablauf.
- **Referenz-CAD (vom Auftraggeber festgelegt): Fusion 360.** Abnahmetest:
  Feature-STEP öffnet in Fusion als ein gültiger geschlossener Körper; eine
  erkannte Ebene lässt sich per „Fläche verschieben“ und ein erkannter
  Zylinder (Bohrung) per Direktbearbeitung im Durchmesser ändern. Netz-STEP
  wird so weit vereinfacht, dass Fusion es flüssig öffnet (Richtwert
  ≤ 50 000 Dreiecke, Claude-Entscheidung).
- **Nutzung (vom Auftraggeber festgelegt):** nur für den Eigengebrauch.
  Lokal signierte Apps genügen, kein App Store, keine Notarisierung,
  Mac-App ohne Sandbox (vereinfacht den Python-Hilfsprozess).
- **Geräte des Auftraggebers:** iPhone Pro mit LiDAR, Mac mit Apple Silicon.
- **Arbeitsweise:** Claude schreibt den Code; Swift-Teile baut und testet der
  Auftraggeber auf Mac und iPhone und meldet Ergebnisse zurück. Die
  Python-Engine wird vollständig mit automatischen Tests entwickelt (auch
  ohne Apple-Geräte prüfbar) und kommt deshalb zuerst.
- **iPhone:** Modell mit LiDAR (Pro-Modelle), iOS 17 oder neuer
  (Voraussetzung für Apples `ObjectCaptureSession`).
- **Mac:** Apple Silicon, macOS 14 oder neuer (`PhotogrammetrySession` mit
  höchster Detailstufe gibt es nur auf dem Mac).
- **Genauigkeit:** realistisch ca. 0,5–2 mm. Kritische Maße werden in der
  Mac-App korrigiert.
- Nicht sichtbare Geometrie (Innenleben, tiefe Bohrungen) wird nicht erfasst.
- Gebaut wird mit Xcode auf dem Mac des Auftraggebers; die Python-Engine
  ist auch unter Linux entwickel- und testbar.

## 4. Ansätze (betrachtet)

| | Ansatz | Vorteil | Nachteil |
|---|---|---|---|
| 1 | Alles auf dem iPhone | offline, ein Gerät | CAD-Kernel auf iOS mühsam, nur reduzierte Rekonstruktionsqualität, schwächere Erkennung |
| 2 | iPhone + Server | beste Werkzeuge, am schnellsten gebaut | keine komfortable interaktive Korrektur |
| **3** | **iPhone + eigene Mac-App** | höchste Rekonstruktionsqualität und interaktive Korrektur am großen Bildschirm | zwei Apps |

**Gewählt: Ansatz 3**, weil die interaktive Korrektur der größte Hebel für
wirklich brauchbare CAD-Bauteile ist. Die Umwandlung wird als eigenständiger
Baustein gebaut, damit sie später auch auf einem Server laufen kann.

## 5. Aufbau

```
iPhone-App (Swift/SwiftUI)          Mac-App (Swift/SwiftUI)              Engine (Python, eigenständig)
┌──────────────────────┐  Fotos   ┌──────────────────────────┐  JSON/   ┌──────────────────────────┐
│ geführter Scan        │ ───────▶ │ Import (iPhone/Ordner)   │  Dateien │ Netz säubern, Maßstab    │
│ ObjectCaptureSession  │  +Tiefe  │ PhotogrammetrySession    │ ───────▶ │ Segmentierung            │
│ Übertragung an Mac    │          │ 3D-Ansicht + Korrektur   │ ◀─────── │ Formanpassung + Snapping │
└──────────────────────┘          │ Export-Dialog            │          │ B-Rep-Aufbau, STEP/STL   │
                                   └──────────────────────────┘          └──────────────────────────┘
```

### 5.1 iPhone-App
- Geführter Scan mit `ObjectCaptureSession` (Fotos mit Tiefen- und
  Schwerkraftdaten, Rundum-Anleitung, Umdrehen des Objekts).
- Ein Scan = ein Projektordner (Bilder + Metadaten).
- Übertragung: primär direkt über das lokale Netzwerk an die gefundene
  Mac-App (Bonjour); Rückfallweg: Ordner über AirDrop/Dateien teilen.
- Optional: Vorschau-Netz auf dem iPhone zur Kontrolle, ob der Scan
  vollständig ist.

### 5.2 Mac-App
- Import vom iPhone **oder** aus einem beliebigen Fotoordner (öffnet den
  Weg für Drohnenbilder später).
- Rekonstruktion mit `PhotogrammetrySession`, Detailstufe „full“/„raw“,
  Ausgabe in echtem Maßstab (Meter → Millimeter).
- 3D-Ansicht: Netz, farbig nach erkannten Bereichen und Flächentyp.
- Korrektur: Bereich auswählen, Typ setzen/ändern, Bereiche zusammenführen
  oder teilen, Maß eingeben (z. B. Ø 8,00 mm), Beziehungen festlegen,
  Referenzmaß zum Nachskalieren. Danach rechnet die Engine neu.
- Export: Netz-STEP, Feature-STEP (Hybrid), STL, OBJ.
- Ruft die Engine als lokalen Hilfsprozess auf; Python-Laufzeit wird
  mit der App ausgeliefert.

### 5.3 Engine (Python)
Pipeline, jede Stufe einzeln aufrufbar und testbar:
1. **Netz säubern**: Ausreißer, Löcher schließen, Unterlage/Drehteller
   entfernen, vereinfachen.
2. **Segmentierung** in zusammenhängende Bereiche nach Krümmung/Normalen.
3. **Formanpassung** je Bereich: Ebene, Zylinder, Kegel, Kugel, Torus;
   Restfehler je Bereich; Bereiche über Fehlergrenze = „Freiform“.
4. **Snapping**: parallel/rechtwinklig/koaxial, Normdurchmesser,
   runde Maße (abschaltbar); Nutzerkorrekturen haben Vorrang.
5. **B-Rep-Aufbau** mit OpenCASCADE: Flächen schneiden, Kanten bilden,
   zu einem geschlossenen Körper vernähen. Freiformbereiche als
   Dreiecksflächen (später optional als NURBS).
6. **Prüfung**: gültiger, geschlossener Körper; bei Fehlschlag automatischer
   Rückfall auf Netz-STEP mit klarer Meldung.
7. **Export**: STEP AP214 in Millimetern, außerdem STL/OBJ.

Schnittstelle: Kommandozeile mit JSON-Beschreibung (Eingabenetz, Korrekturen,
Optionen) und JSON-Ergebnis (Bereiche, Typen, Parameter, Fehler, Pfade).
Damit ist sie ohne Änderung auch auf einem Server nutzbar.

## 6. Ausbaustufen

1. Engine: Netz → Netz-STEP, STL/OBJ; Testdaten.
2. Mac-App: Fotoordner → Rekonstruktion → Ansicht → Netz-STEP.
3. iPhone-App: geführter Scan + Übertragung.
4. Engine: Erkennung + Feature-STEP (Hybrid) + Prüfung.
5. Mac-App: interaktive Korrektur.
6. Später: Drohnen/Gebäude (eigenes Rekonstruktionsverfahren, eigener Entwurf).

## 7. Entscheidungen des Bauenden (Claude-Entscheidungen, korrigierbar)

- Python-Bibliotheken: Open3D/trimesh/numpy für Netze, OCP bzw. CadQuery
  (OpenCASCADE) für B-Rep und STEP.
- STEP-Variante AP214, Einheit Millimeter.
- Übertragung per Bonjour im lokalen Netz.
- Zielgröße der Objekte 5–50 cm (Annahme, siehe 3).
- Hinweis auf Scan-Spray bei problematischen Oberflächen.
- Netz-STEP-Richtwert ≤ 50 000 Dreiecke.

## 8. Dem Bauenden überlassen

Konkrete Algorithmen und Schwellwerte der Segmentierung und Formanpassung,
Paketierung der Python-Laufzeit in der Mac-App, UI-Details, Projektstruktur,
Testdatensätze.
