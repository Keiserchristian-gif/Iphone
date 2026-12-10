# Koblenz Altstadt – Stadtdaten für den FPV Sim

Erzeugt mit `tools/citypipeline/export_unity.py` aus:

- Gebäude (LoD2), Geländemodell (DGM1), Oberflächenmodell (DOM1), Luftbilder (DOP20):
  ©GeoBasis-DE / LVermGeoRP (2026), Datenlizenz Deutschland – Namensnennung – Version 2.0
  (dl-de/by-2-0, www.govdata.de/dl-de/by-2-0), www.lvermgeo.rlp.de
- Straßen, Gehwege, Plätze, Parkplätze, Brücken, Straßenmöbel (Laternen, Bänke, Ampeln, Schilder …), Seilbahn:
  © OpenStreetMap-Mitwirkende, Open Database License (ODbL)
- Fototexturen für Asphalt, Pflaster, Bordsteine, Beton, Naturstein und Schotter: ambientCG (ambientcg.com),
  CC0 1.0 (gemeinfrei), siehe unity/FPVSim/Assets/FPVSim/Textures/CC0/LIZENZ.txt
- Fassaden, Fenster, Dachüberstände, Gauben, Schornsteine, Erker, Balkone, Autos und Straßenmöbel-Modelle:
  eigene, prozedural erzeugte Inhalte (tools/citypipeline, Editor/FacadeGen.cs), frei verwendbar

Die Daten wurden verändert (Ausschnitt 2 × 2 km, Umrechnung in lokale Koordinaten, Kachelung, Baumerkennung).
