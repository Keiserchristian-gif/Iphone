# Block 1: Deutsches Eck & Rheinanlagen (x -376..136, z -380..132)

Stand: Agent Block 1, 11.12.2026. Fotos: `photos_b1a` (Bestand), `photos_b1b` bis `photos_b1d` (Spielplätze, je mit `small/`;
4K in `photos_b1c_4k`, `photos_b1d_4k`) auf der SSD unter `/Volumes/Externe SSD/FPV-Sim/`.

## A. Bestandsaufnahme (Spiel gegen Vorlagenfotos, nur angesehen)
| Ort | Befund | Vorlage |
|---|---|---|
| Denkmalplatz | hell, weit, eben, Denkmal dunkel, Halle mit drei Öffnungen: passt. Platz körniger als im Foto (Schotterkorn). | deutsches_eck_01/_02 |
| Denkmal-Treppen/Flügel | zwei Treppenläufe und Rundbau vorhanden; Flügel (Pfeilerhallen) im Foto länger und niedriger gegliedert | deutsches_eck_00/_04 |
| Kaimauern Eck/Rhein | Quader, Absatz am Fuß, Geländer: passt; Mauer im Spiel heller als die dunklen Quader der Fotos | deutsches_eck_03, moselufer |
| Rheinanlagen | breite Pflasterwege, Rasen, Platanen: passt | rheinufer_00/_06 |
| Kastor | Sandstein, dunkle Rautenhelme: passt; rote Quaderbänder der Türme fehlen | kastor_00/_03 |
| Kastorbrunnen | **fehlte** (kein Objekt im Spiel) | kastor_01 |
| Seilbahn-Talstation | Schalendach, heller Kies, weißer Zaun: passt zu den Fotos | seilbahn_04 |
| P1, P2 | **kein Gerät, falscher Boden** (P1 grauer Kies statt Sand/Pflaster, P2 Rasen) | kein Foto, nur Luftbild/OSM |

## B. Spielplätze
Datensatz je Platz in `data/citydata/playgrounds.json` (Pipeline `tools/citypipeline/playgrounds.py` + handgelesene
`playgrounds_spec.json`), Unity `Editor/PlaygroundImporter.cs`, Modelle `Runtime/Game/PlaygroundGeo.cs`, Vorschau ohne
Unity `tools/playpreview`. Jedes Teil trägt `source` (osm | luftbild | foto | geschaetzt) und `yaw_source`.
Wiederverwendung für P3..P18: neuen OSM-Weg in `spec.ids` eintragen, Böden/Geräte in der Spec ergänzen, `playgrounds.py` laufen lassen.

Hinweis: In OSM stehen an P2 heute `swing`, `slide`, `sandpit`, `springy` (nicht Leiter/Rutsche/Balancier/Federbrett wie im Plan).
Von P1 sind in OSM nur Umriss, Sandfläche (Way 1382972891), Fahrradbügel und Laternen erfasst; Wasserdüsen oder Rinnen sind im
25-cm-Luftbild nicht erkennbar und deshalb NICHT gebaut.

## Offen
- Alle Geräte von P1 sind aus dem Luftbild gelesen (Bauart und Höhen geschätzt); ohne Vor-Ort-Foto bleibt das eine Lesart.
- P2: Untergrund unter den Bäumen als Erde geschätzt; Fallschutzsand rund um Geräte angenommen (1,1 m).
- Weitere Kunstwerke im Block (Le pouce, Venet-Bögen, Peter-Altmeier-Denkmal, Brunnen am Kastorhof) nicht gebaut: kein Foto.
