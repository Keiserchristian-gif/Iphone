# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent B, Runde 2 (Bau, fünfter Durchgang), 11.12.2026 – gebaut ohne Mac; **Mac ist seit dem Nachtrag des Hauptagenten wieder da**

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
- **Erster Schritt mit Mac:** `./work_cycle.sh k4a import`; Log auf C#- und Shader-Fehler lesen (nichts davon ist je
  kompiliert worden: `Denkmal.cs`, `PhotoTour.cs`, `CityImporter.cs`, `StreetImporter.cs`, `BodenForward.hlsl`). Dann
  ansehen: `kaimauer_*`, `eck_spitze`, `eck_fpv`, `festung`, `denkmal_nah`, `denkmal_mauer`, `baeume_nah`, `alte_burg`,
  `zebra_rhein`, `baum_krone`, `gasse_firmung`. 4K: App mit `-photos4k <ordner> -photoviews <namen>` starten und
  `work_cycle.sh` um den Schalter ergänzen. Danach fps (40 s) und Unity-Tests.
- **Prüfen ohne Unity:** `python3 tools/citypipeline/preview.py data/citydata bild.png px py pz lx ly lz hfov [agl]`
  (Geometrie, keine Texturen); `check_streets.py seams`; Pipeline: `python3 streets.py <geo> data/citydata`
  (2,5 min; Rohdaten in `scratchpad/geo`, Ergebnis ist byte-gleich wiederholbar).
- **Mac:** wieder verbunden (11.12., Hauptagent), `_host` heißt jetzt `mac`. Geprüft: SSD da, `work` auf `b1d6679`,
  `repo` auf `67ee966`, am Netzteil, der Editor des Nutzers läuft auf `repo` (Prozess 78263, von dieser Sitzung
  gestartet; vor Läufen sauber schließen, am Ende wieder öffnen). App des Nutzers `Build/FPV Sim Koblenz.app` = `3d1c2ff`.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Offene Mängel (aus der Prüfung Runde 1, Fotos `k2e`; Belege im Protokoll)
„Container“ heißt: gebaut und mit `preview.py` geprüft, aber nie in Unity gesehen. Kein Punkt gilt als erledigt.
| id | Schwere | was | Stand |
|---|---|---|---|
| R1-01 | blocker | Gehwegplatte schwebt am Friedrich-Ebert-Ring | behoben in `b1d6679` laut zwei Bau-Agenten (`k3a/boden_bordstein`), von keinem Prüfer bestätigt |
| R1-02 | blocker | Ufer: Pflasterstücke ragen aus der Böschung, keine Kaimauer, gezackte Wasserlinie | Container: Kaimauern überall, wo das Ufer steil ist. Abweichung von echt: am Rhein senkrechte Mauer statt steiler Schräge, vor dem Schloss Mauer statt Stufen |
| R1-03 | wichtig | dunkle gestrichelte Linien an Flächenkanten, Kerben am Bordstein | offen. Ursache bekannt (Eckenschattierung sieht Schürzen und Bordsteine nicht, Protokoll „Ursache R1-03“); Umbau der Zeichenreihenfolge braucht Unity und eine fps-Messung |
| R1-04 | wichtig | Deutsches Eck: Geländehaufen am Sockel, Blöcke im Pflaster, Spitze als Schräge | Container: Spitze mit Kaimauer; der Haufen war die Denkmal-Terrasse im Geländemodell, jetzt eingeebnet und in `Denkmal.cs` aus Stein gebaut; Platz heller Kies. „Blöcke im Pflaster“ nicht untersucht |
| R1-05 | wichtig | Bergstation, Ufer Ehrenbreitstein: verwaschenes Luftbild als Boden, Baum im Wasser | Container: 14 Bäume im Fluss entfernt. Boden offen |
| R1-06 | wichtig | Rasen mit grauen Flecken und 1 m weichen Rändern | offen |
| R1-07 | wichtig | Flachdächer zeigen unscharfes Luftbild | offen |
| R1-08 | wichtig | Schaufenster: Auslagen sind bunte Klötze (Punkt 24) | offen |
| R1-09 | wichtig | Baumstämme im Schatten fast schwarz, in der Sonne hellbeige | offen |
| R1-10 | wichtig | Asphalt endet als runde Zunge auf Pflaster | Container: Fahrbahnen enden gerade bzw. am Rand der Straße, auf die sie treffen |
| R1-11 | wichtig | Testwiese: nicht begonnen, keine Fotoansicht (Punkt 27) | offen |
| R1-13 | klein | Gebäude 1652 „offen, Löcher 2, umgedrehte Flächen 8“ | nachgemessen (`check_buildings.py`): die zwei Löcher sind Splitter von 2 cm × 1 m in 28 m Höhe bei (−742, −1290), die 8 Flächen 0,001 bis 0,09 m² groß. Nicht behoben |
| R1-14 | klein | schlechte Ansichten, fehlende Ansichten | Container: `gasse_firmung`, `baum_krone`, `zebra_rhein` neu gerichtet, vier Ufer-Ansichten neu. Gebäude 1652 und Testwiese ohne Ansicht |
| R1-12, R1-15 bis R1-20 | klein | Splitter am Bordsteinende; harte Kante im Moselwasser am Kartenrand; dunkle Streifen an Hauskanten; Laub durch ein Dach; schlichte Seilbahnstationen, Balduinbrücke, Autoräder; fps-Reserve nur 2 fps | offen |

Aus den echten Fotos, ohne Mängel-Nummer: Stufenanlage vor dem Schloss und Schräge mit Kiesstreifen am Rhein fehlen;
Geländer auf den Kaimauern fehlen; Seilbahn-Talstation hat ein silbernes Schalendach; Denkmal-Front ist vereinfacht
(zwei Treppenläufe neben der Bastion, kein Relief, keine Pfeilerhalle).

## Nächste Schritte, in dieser Reihenfolge
1. Mit Mac: Import `k4a`, Fehler beheben, Ufer und Eck am Foto und am 4K-Ausschnitt neben dem echten Foto prüfen.
2. fps messen (die Mauern sind 20 000 Dreiecke mehr, die Straßen 2 000 weniger). 3. R1-03. 4. R1-06, R1-05.
5. R1-07, R1-08 (Punkt 24), R1-09. 6. Punkt 27 Testwiese mit Fotoansicht. 7. Kleine Mängel.
