# Rheinseilbahn Koblenz – Modell im Simulator

Die Seilbahn ist als Dreiseil-Umlaufbahn (3S) nachgebaut: je Fahrbahn zwei Tragseile und darunter das Zugseil,
18 Kabinen mit Laufwerk, Gehänge und Klemme, drei Stützen, Tal- und Bergstation mit Schienen und Umlenkscheibe.
Die Kabine und das Laufwerk entstehen in Blender (bpy) aus Skripten; Seile, Stützen und Stationen baut der
Importer in Unity (`SeilbahnBuilder.cs`) aus den Lagedaten in `data/citydata/seilbahn.json`.

## Quellen

Fakten (abgerufen 12/2026):
- seilbahn-koblenz.de, Seite „Technische Daten“: Doppelmayr-3S-Bahn, 18 Kabinen für je 35 Personen,
  Fahrgeschwindigkeit 4,5 m/s (16 km/h), höchstens 5,5 m/s, 7600 Personen/h in beiden Richtungen,
  Antrieb 956 kW (1300 PS), Kabine mit Laufwerk etwa 3,5 t, Kabine 17 mit Glasboden, Kabine 18 mit 16 grünen Klappsitzen.
- de.wikipedia.org, Artikel „Seilbahn Koblenz“: Länge 890 m, 112 m Höhenunterschied, 850 m freies Spannfeld über den
  287 m breiten Rhein, Kabinen von CWA, Gestaltung der Kabinen und Stationen Werner Sobek.
- Lage der Stationen und der drei Stützen: OpenStreetMap (ODbL), über `data/citydata/seilbahn.json`.

Fotos (nur zum Ansehen und Vergleichen, nie als Textur; Liste mit Lizenzen in `tools/referenz/bilder.json`):

| Bild | Commons-Datei | Urheber | Lizenz |
|---|---|---|---|
| seilbahn_00 | Koblenz Seilbahn Wagen mit Bodenfenster.jpg | A.Savin | CC BY-SA 3.0 |
| seilbahn_01 | Koblenz im Buga-Jahr 2011 - Rheinseilbahn 03.jpg | Holger Weinandt | CC BY-SA 3.0 de |
| seilbahn_03 | 2022-06-02 Koblenz Seilbahn Talstation 02.JPEG | Sir James | CC BY-SA 4.0 |
| seilbahn_04 | Koblenz-seilbahn04.jpg | Nikater | gemeinfrei |
| seilbahn_05/06 | Seilbahn Koblenz 4170.JPG / 4171.JPG | Karl Gruber | CC BY-SA 4.0 |
| seilbahn_07 | Rheinseilbahn Koblenz Bergstation 01 2011-06-03.jpg | Harke | CC BY-SA 3.0 |
| seilbahn_09 | Koblenz-seilbahn03.jpg | Nikater | gemeinfrei |
| seilbahn_10 | Rheinseilbahn Bahnhof Koblenz-Ehrenbreitstein 2010.jpg | Holger Weinandt | CC BY-SA 3.0 de |

Beschriftung neutral: nur die Kabinennummern 1–18, keine Marken oder Logos.

## Maße (geschätzt, wo nicht belegt)

| Teil | Wert | Herkunft |
|---|---|---|
| Kabine außen | 2,60 × 4,10 m, 2,58 m hoch, Ecken R 0,55 m | geschätzt aus Fotos 00, 03, 09 (35 Plätze) |
| Kabinenboden unter dem Seil | 5,0 m | geschätzt, Foto 07 |
| Gelenk unter dem Laufwerk | 0,62 m außen, 0,30 m unter den Tragseilen | geschätzt |
| Fenster | Brüstung 0,66 m, Kämpfer 1,02–1,10 m, Sturz 2,10 m, nach innen geneigt | Fotos 00, 03 |
| Tür | doppelte Schiebetür 1,40 m, rechts in Fahrtrichtung | Fotos 03, 10 |
| Innenraum | 13 Klappsitze zum Fenster, Edelstahl-Handlauf, zwei Haltestangen, Lichtring | geschätzt, Text seilbahn-koblenz.de |
| Tragseile | Ø 54 mm, 0,60 m Spur je Fahrbahn | Ø üblich für 3S, Spur geschätzt |
| Zugseil | Ø 48 mm, 0,45 m unter den Tragseilen, in den Stationen 0,80 m (Umlenkscheibe) | geschätzt |
| Laufwerk | 8 Rollen Ø 0,38 m in Schwingen, Klemme mit Federpaket | geschätzt |

## Bewegung

- Strecke 4,5 m/s, in den Stationen 0,7 m/s, Übergang auf 25 m: ein Umlauf dauert etwa 640 s, die Kabinen folgen
  einander gleichmäßig alle Umlauf/18 ≈ 36 s (passt zu 3800 Personen/h je Richtung ÷ 35 Personen ≈ 33 s).
- Pendeln: Pendel 3,3 m, gedämpft (0,22/s, in den Stationen 2,5/s), angeregt durch Beschleunigen/Bremsen und
  leichte Windböen. Das Laufwerk neigt sich mit dem Seil, die Kabine hängt lotrecht.
- Nachts leuchten Lichtring und Innenraum (Emission, `Gondeln.cs`).

## Detailstufen, Kollider

| Stufe | Kabine + Gehänge | Laufwerk | ab Bildhöhe |
|---|---|---|---|
| L0 | ~54 000 Dreiecke | ~19 600 | 22 % |
| L1 | ~6 600 | ~4 300 | 4,5 % |
| L2 | ~660 | ~790 | 0,12 % |

Kollider: Kabine als konvexe Hülle (`Kollision_Kabine`), Gehänge drei Quader, Laufwerk ein Quader, Seile als Kapseln
mit 6 cm Radius, Stützen und Stationen als Netzkollider. Alle 18 Kabinen teilen dieselben Netze und Materialien.

## Erzeugen

```
cd tools/seilbahn
<bpy-python> export_unity.py [--render] --out <ordner>
```
schreibt `unity/FPVSim/Assets/FPVSim/Art/Seilbahn/seilbahn_gondel.fbx` und `seilbahn_materialien.json`;
`--render` legt Kontrollbilder (Cycles) in `<ordner>/views/` ab. In Unity übernimmt `SeilbahnAssets.cs` die
Import-Einstellungen, `SeilbahnModel.cs` legt Materialien, LOD-Gruppe und Kollider an.
