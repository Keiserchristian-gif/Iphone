# Deutsches Eck: Anlage und Denkmal, Runde 3 (Agent eck)

## Daten
- `tools/eck/eck_geometrie.py <geo> data/citydata` misst aus DOP20 (2025, 0,2 m) und DGM1 (2024) und schreibt `data/citydata/eck.json`
  (Unity-Meter: x = Ost − 400880, z = Nord − 5580100, y = Höhe − 60 m; Lizenz dl-de/by-2.0, siehe QUELLEN.md).
  - `edge`: Oberkante der Kaimauer vom Mosel-Rondell um die Nase zum Rhein-Rondell. Mosel: Wandfläche liegt im Eigenschatten, das erste
    Dunkel ist die Oberkante. Rhein: die geböschte Wand ist besonnt, das Wasser beginnt `FACE` = 0,75 m außerhalb. Nase: Kreis, an beide
    Geraden tangential, Radius an die Kante angepasst (9,6 m um 8,96/38,05).
  - `rondelle`: vier Rondelle (höchster DGM-Punkt, Plattform 0,45 m über dem Belag).
  - `lower`: untere Kais in Schnitten je 1 m: `top` (Oberkante Treppe), `foot` (Treppenfuß), `ledge` (Promenadenkante), `outer` (Wasser).
    DGM: Platz 4,7–4,8 m, Promenaden 2,2 m (Rhein) / 2,05 m (Mosel), Wasserspiegel im DGM 1,3 m, im Spiel 0,75 m.
- Messwerkzeuge im Scratchpad (nicht im Repo): Überlagerung `eck.json` auf dem Luftbild.

## Unity (`Editor/EckAnlage.cs`, nach `StreetImporter.Build` in `CityImporter.Import`)
- Kai der Spitze: Böschung 0,185 m/m aus Quadern bis unter den Fluss, Algenband an der Wasserlinie (Fläche `eck_algen`), Abdeckung aus Granit
  in Einzelsteinen 0,9–1,5 m mit 8 mm Fugen (Mörtelbett dunkel), Rundpfosten alle 6 m 1 m innen, Eisengeländer (Handlauf, Mittel- und
  Fußstab, 2 Zwischenstäbe je Feld), Steigleitern alle 35 m mit Haltebügel.
- Untere Kais: eine Treppe von der Platzkante (0,6 m Granitkante) zur Promenade (Kleinpflaster `sett`), Granitkante, Böschung ins Wasser,
  Poller alle 22 m, Stirnflächen an beiden Enden.
- Rondelle: zwei Rundstufen, Trommel mit Gesims, flache Kuppel mit Knauf, vier Bronzemasken mit Ring.
- Vorplatz vor der Denkmaltreppe: Bogenpflaster (`square`), 30 cm Granitrand, abgerundete Ecken (Luftbild).
- Die alten Kaimauer- und Abdeckungsdreiecke der Straßenkacheln (OSM) werden an der Spitze und in den unteren Kais entfernt, Platzecken
  hinter die Abdeckung bzw. hinter die Treppenkante gesetzt (`ClipStreets`). Ein MeshCollider für Stein und Eisen.
- Fahnen: 16 Landesflaggen (alphabetisch von der Spitze zum Rondell) an der Moselseite 2,2 m innen, Bundesflagge an der Nase (12 m Mast).
  Atlas wird beim Import gezeichnet (Streifen genau, Wappen vereinfacht). `Runtime/Game/Fahnenwind.cs` bewegt die Tücher (nur < 700 m und
  sichtbar, keine Allokation). Masten mit Kapselcollidern.
- Leuchten am Rhein alle 12 m (`StreetProps.Kind.LampMast`), dazwischen Bänke und Abfalleimer.
- Platzbelag `plaza`: weniger weiß, mehr Großvariation und Korn.

## Denkmal Runde 3
- `Editor/Inschrift.cs`: eigenes Strichalphabet, V-Kerbe als Tiefenbild, daraus Albedo mit Alpha (Alphatest) und Normalmap; Quad 2 mm vor dem Stein.
  Fries: „NIMMER WIRD DAS REICH ZERSTÖRET / WENN IHR EINIG SEID UND TREU“, Band der Bastion: „WILHELM DEM GROSSEN“ in Umrissbuchstaben
  (Foto deutsches_eck_00; nicht „der Große“). Das Band ist eine glatte, mitgeneigte Quaderfläche zwischen zwei Wülsten.

## Prüfen
- Ansichten in `PhotoTour.cs`: `eck_h005` … `eck_h150` (5 cm bis 150 m über dem Belag), `eck_kante_5cm`, `eck_gelaender`, `eck_spitze_nah`,
  `eck_rondell`, `eck_fahnen`, `eck_vom_wasser`, `eck_mosel_unten`, `eck_rhein_unten`, `dk_inschrift`, `dk_wilhelm`, `dk_relief_nah`.
- Tests `Tests/EditMode/Unity/EckTests.cs`.
