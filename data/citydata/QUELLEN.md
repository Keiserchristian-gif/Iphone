# Koblenz Altstadt – Stadtdaten für den FPV Sim

Erzeugt mit `tools/citypipeline/export_unity.py` aus:

- Gebäude (LoD2), Geländemodell (DGM1), Oberflächenmodell (DOM1), Luftbilder (DOP20):
  ©GeoBasis-DE / LVermGeoRP (2026), Datenlizenz Deutschland – Namensnennung – Version 2.0
  (dl-de/by-2-0, www.govdata.de/dl-de/by-2-0), www.lvermgeo.rlp.de
- Straßen, Gehwege, Plätze, Parkplätze, Brücken, Straßenmöbel (Laternen, Bänke, Ampeln, Schilder …), Seilbahn:
  © OpenStreetMap-Mitwirkende, Open Database License (ODbL)
- Fototexturen für Asphalt, Pflaster, Bordsteine, Beton, Naturstein, Schotter, Rasen, Schieferfels und Putz:
  ambientCG (ambientcg.com), CC0 1.0 (gemeinfrei), siehe unity/FPVSim/Assets/FPVSim/Textures/CC0/LIZENZ.txt
- Laub der Bäume (unity/FPVSim/Assets/FPVSim/Art/Trees/laub_atlas*.png): Blattscans LeafSet018, LeafSet022,
  LeafSet023 und LeafSet024 von ambientCG, CC0 1.0; zu Blattbüscheln zusammengesetzt mit tools/treeatlas/build_atlas.py
- Putzdetail der Fassaden (unity/FPVSim/Assets/FPVSim/Art/Facade/putz_detail.png): PaintedPlaster017 und Plaster005
  von ambientCG, CC0 1.0; gepackt mit tools/facadedetail/build_detail.py
- Schriftzüge der Ladenschilder (unity/FPVSim/Assets/FPVSim/Art/Facade/schilder.png, tools/facadedetail/build_signs.py):
  erfundene Gewerbebezeichnungen, kein echtes Koblenzer Geschäft ist gemeint. Gesetzt mit den freien Schriften
  DejaVu (Bitstream-Vera-Lizenz), Liberation und Inter (SIL Open Font License 1.1).
- Himmel (unity/FPVSim/Assets/FPVSim/Art/Sky/himmel_sommer_4k.hdr): Panorama „Kloofendal 48d Partly Cloudy (Pure Sky)“
  von Poly Haven (polyhaven.com), CC0 1.0
- Fassaden, Fenster, Dachüberstände, Gauben, Schornsteine, Erker, Balkone, Autos und Straßenmöbel-Modelle:
  eigene, prozedural erzeugte Inhalte (tools/citypipeline, Editor/FacadeGen.cs), frei verwendbar

- Spielplätze (data/citydata/playgrounds.json, tools/citypipeline/playgrounds.py + playgrounds_spec.json): Umrisse,
  Geräte-Knoten (playground=*), Zäune und Sandflächen aus © OpenStreetMap-Mitwirkende (ODbL); weitere Geräte, Beläge und
  Hügel sind von Hand aus dem Luftbild 25 cm (DOP20, dl-de/by-2-0) gelesen, jede Position trägt ein Feld `source`
  (osm | luftbild | foto | geschaetzt). Geräte-Modelle prozedural (Runtime/Game/PlaygroundGeo.cs), Sand und Holz von
  ambientCG (Ground101 Sand, Wood060, Wood062), CC0 1.0. Sandumrisse seit 13.12.2026 aus dem Luftbild nachgezeichnet (tools/citypipeline/sandshape.py), mit Einfassung. Vorlagenfotos wurden nur angesehen, nicht übernommen.
  Seit 12.12.2026 alle 26 Plätze der Karte (Liste und Karte: docs/spielplaetze/): OpenStreetMap-Stand 12.12.2026
  (api.openstreetmap.org/api/0.6/map, Kacheln), Luftbild DOP20 2025 (©GeoBasis-DE / LVermGeoRP, dl-de/by-2-0) zum Lesen
  der Geräte und Beläge; Böden der neuen Plätze mit den vorhandenen CC0-Scans (Grass004, Ground003, Asphalt015,
  Concrete034) oder einfarbig. Keine Fotos aus dem Netz verwendet (Wikimedia Commons war nicht erreichbar).

- Umland (Gelände und Luftbild 8 × 8 km um die Stadt, umland.raw / umland.jpg): DGM1 und DOP20,
  ©GeoBasis-DE / LVermGeoRP (2026), dl-de/by-2-0, auf 16 m bzw. etwa 1 m pro Pixel verkleinert

- Karte im Menü (unity/FPVSim/Assets/FPVSim/Textures/Karte/Resources: karte_stil.png, karte_luftbild.jpg, karte_daten.json;
  tools/citypipeline/minimap.py und karte_data.py, Einträge von Hand in karte_eintraege.json): Straßen, Gebäude, Wasser, Grün,
  Brücken, Beschriftungen (Straßen-, Orts- und Platznamen) aus © OpenStreetMap-Mitwirkende (ODbL) und den Flächen dieses
  Verzeichnisses; Geländeschattierung und Luftbild-Variante aus DGM1 und DOP20, ©GeoBasis-DE / LVermGeoRP, dl-de/by-2-0
  (Luftbild abgedunkelt und entsättigt). Die Beschriftungen stammen aus dem OSM-Abzug vom 12.12.2026 (osm_full.json, liegt nicht
  im Repo, nur die abgeleitete Liste in karte_daten.json). Die Karte nennt beide Quellen in einer Zeile unten auf der Seite.
  Neu erzeugen: `minimap.py <geo> data/citydata <out> --aerial` und `karte_data.py <geo> data/citydata <out>`. Keine neue Schrift,
  keine Fotos aus dem Netz.

- Schifffahrt (schiffe.json; tools/schiffe/fahrwege.py): Fahrrinnen (seamark:type=fairway), Flussachsen (waterway=river),
  Brückenpfeiler (bridge:support), Anleger (man_made=pier, amenity=ferry_terminal), Liegestellen aus © OpenStreetMap-Mitwirkende
  (ODbL), OSM-Abzug vom 12.12.2026 (osm_full.json über api.openstreetmap.org); Ufer aus water_mask.png dieses Verzeichnisses.
  Fahrspuren, Halte und Strömung sind daraus abgeleitet und geschätzt. Neu erzeugen: `fahrwege.py <geo> data/citydata`.
  Schiffsmodelle (tools/schiffe) ganz prozedural, Namen erfunden, keine Reederei-Farben oder Logos.

Die Daten wurden verändert (Ausschnitt 2,3 × 2,3 km, Umrechnung in lokale Koordinaten, Kachelung, Baumerkennung).
