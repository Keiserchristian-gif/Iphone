# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent B, Runde 2 (Bau, fünfter Durchgang), 11.12.2026 – **ohne Mac** (alle Ordner offline)

## Was gilt
- **In Unity gebaut und angesehen:** Code und Daten von `b1d6679`. Fotos `photos_k3a` (62 Ansichten, 1440×900),
  Arbeits-App `Build/work/FPV Sim Koblenz.app`. Unity-Tests 86 von 86 (`logs/test_fin.xml`), Kern-Tests 71 von 71.
  fps 103,6 im Mittel / 61,5 bei den schlechtesten 1 % (Hoch, 1440×900, Editor zu, am Netzteil).
- **Nur im Container, nie in Unity gebaut (kein Foto, keine fps, C# und Shader nie kompiliert):**
  - Kaimauern (`quay.py`, `streets.py`): Pipeline gelaufen, Daten in `data/citydata` neu (Straßen, `bank_mask.png`,
    `terrain_cut.bin`, `features.json`). 15 Mauern, 8,9 km, senkrecht bis unter Wasser, hohe Mauern in zwei Stufen
    (Absatz 0,9 m breit, 0,45 m über Wasser), oben 3,4 m Band (Abdeckstein + Pflaster). Geprüft nur mit `preview.py`.
  - Unity-Seite dazu: `CityImporter` senkt Gelände nach `bank_mask.png`; `StreetImporter` Materialien `quay`
    (Bricks008, CC0) und `coping`; `BodenForward.hlsl` legt Mauern nach Mesh-uv (`_ClearCoatSmoothness` > 0,5).
  - 4K-Fototour: App-Schalter `-photos4k <ordner>` (3840×2160 über RenderTexture) und `-photoviews a,b,c`
    (`PhotoTour.cs`, Test `PhotoTourTests.cs`). `work_cycle.sh` auf dem Mac kennt den Schalter noch nicht.
  - Deutsches Eck: Pipeline ebnet den Boden unter Denkmal-Terrasse und Treppen (`flatten_denkmal`), Vorplatz ist
    heller Kies statt Bogenpflaster; `Denkmal.cs` baut Terrasse (12 m), Bastion und Treppen aus Stein (`BuildTerrace`).
  - Fahrbahnenden (`streets.py`): gerade statt Halbkreis (553), Seitenstraßen enden am Rand der Straße, auf die sie
    treffen (59). Vorher/nachher nur in `preview.py` gesehen.
  - Ansichten neu: `kaimauer_eck`, `kaimauer_mosel`, `kaimauer_rhein`, `eck_spitze`; neu gerichtet: `gasse_firmung`,
    `baum_krone`, `zebra_rhein`.
- **Erster Schritt mit Mac:** `./work_cycle.sh k4a import`, Log auf Shader-/C#-Fehler lesen, dann die vier neuen
  Ansichten und `baeume_nah`, `alte_burg`, `eck_fpv`, `festung` ansehen. Danach fps und Unity-Tests.
- **Mac:** seit 05:22 UTC nicht an der Sitzung. `repo` steht auf `67ee966`, der Editor des Nutzers lief dort um
  05:20 UTC (Prozess 78263, von dieser Sitzung gestartet). App des Nutzers `Build/FPV Sim Koblenz.app` = `3d1c2ff`.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Offene Mängel (aus der Prüfung Runde 1, Fotos `k2e`; Belege im Protokoll ab „Karten-Agent B, Runde 1“)
| id | Schwere | was | Stand |
|---|---|---|---|
| R1-01 | blocker | Gehwegplatte schwebt am Friedrich-Ebert-Ring | behoben in `b1d6679` laut zwei Bau-Agenten (`k3a/boden_bordstein`), von keinem Prüfer bestätigt |
| R1-02 | blocker | Rhein- und Moselufer: Pflasterstücke ragen aus der Böschung, keine Kaimauer, gezackte Wasserlinie | im Container gebaut (Kaimauern überall, wo das Ufer steil ist), **nicht in Unity gesehen**. Abweichung von echt: am Rhein senkrechte Mauer statt steiler Schräge, vor dem Schloss Mauer statt Stufen |
| R1-03 | wichtig | dunkle gestrichelte Linien an Flächenkanten, Kerben am Bordstein | Ursache gefunden: Eckenschattierung sieht Schürzen und Bordsteine nicht (Protokoll „Ursache R1-03“). Vorschlag dort, nicht gebaut |
| R1-04 | wichtig | Deutsches Eck: Geländehaufen am Sockel, Blöcke im Pflaster, Spitze als Schräge | im Container gebaut, **nicht in Unity gesehen**: Spitze mit Kaimauer; Haufen war die Denkmal-Terrasse im Geländemodell, jetzt eingeebnet und als Stein gebaut; Platz heller Kies. „Blöcke im Pflaster“ nicht untersucht |
| R1-05 | wichtig | Bergstation und Ufer Ehrenbreitstein: verwaschenes Luftbild als Boden, Baum im Wasser | offen |
| R1-06 | wichtig | Rasen mit grauen Flecken und 1 m weichen Rändern | offen |
| R1-07 | wichtig | Flachdächer zeigen unscharfes Luftbild | offen |
| R1-08 | wichtig | Schaufenster: Auslagen sind bunte Klötze (Punkt 24) | offen |
| R1-09 | wichtig | Baumstämme im Schatten fast schwarz, in der Sonne hellbeige | offen |
| R1-10 | wichtig | Asphalt endet als runde Zunge auf Pflaster | im Container behoben (Ursache: Halbkreis an jedem Wegende, Asphalt gewinnt beim Zuschnitt), **nicht in Unity gesehen** |
| R1-11 | wichtig | Testwiese: nicht begonnen, keine Fotoansicht (Punkt 27) | offen |
| R1-12 bis R1-20 | klein | Splitter am Bordsteinende; Gebäude 1652 offen; schlechte Fotoansichten (`gasse_firmung`, `baum_krone`, `zebra_rhein`); harte Kante im Moselwasser am Kartenrand; dunkle Streifen an Hauskanten; Laub durch ein Dach; schlichte Seilbahnstationen, Balduinbrücke, Autoräder; fps-Reserve nur 2 fps | offen |

Neu aus den echten Fotos (noch keine Mängel-Nummer): Altstadtgassen haben Pflaster von Wand zu Wand ohne
Bordstein; Seilbahn-Talstation hat ein silbernes Schalendach.

## Nächste Schritte, in dieser Reihenfolge
1. R1-02 und R1-04: Ufer und Eck nach den echten Fotos. 2. R1-03. 3. 4K-Fototour. 4. R1-06, R1-10, R1-05.
5. R1-07, R1-08 (Punkt 24), R1-09. 6. Punkt 27 Testwiese mit Fotoansicht. 7. Kleine Mängel.
