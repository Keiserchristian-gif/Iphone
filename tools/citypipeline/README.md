# City pipeline (Vorschau-Stand)

Erste Version der Geodaten-Pipeline, mit der die Vorschaubilder in `docs/preview/` erzeugt wurden.

- `lod2.py` – LoD2-CityGML (LVermGeo RLP) → Wand-/Dach-Meshes (lokale Koordinaten, Ursprung Deutsches Eck)
- `terrain.py` – DGM1 → Höhenraster, DOP20 → Luftbild-Mosaik
- `veg.py` – Bäume aus DOM1−DGM1 + Luftbild-Grün, Straßen und Seilbahn aus OpenStreetMap
- `preview_renderer.html` – three.js-Vorschau-Renderer (nur für Vorschaubilder; das Spiel läuft später in Unity)

Rohdaten werden nicht eingecheckt: Download von https://geobasis-rlp.de/data/ (geb3dlo, dgm1, dom1, dop20rgb)
und Overpass-API. Quellen: ©GeoBasis-DE / LVermGeoRP (dl-de/by-2-0), © OpenStreetMap-Mitwirkende (ODbL).
