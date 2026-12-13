# Digitaler Zwilling Koblenz – Bauplan

Auftrag des Nutzers (Wortlaut, 28 Abschnitte): `AUFTRAG.md` in diesem Ordner. Er gilt verbindlich für alle Agenten, die an der Karte arbeiten.

## Wiederherstellbarer Stand
- Commit `81aad6e` auf `claude/festive-bohr-rla929`: letzte vollständig geprüfte Haupt-App (13.12.2026, 15:39, 267/267 Unity-Tests).
  Zurück: `git checkout 81aad6e` (bzw. neuer Zweig davon). Ein Git-Tag ließ sich aus der Cloud-Umgebung nicht pushen.
- App dieses Stands: `Build/vorher/` auf der SSD, sobald die nächste Haupt-App gebaut wird.

## Bauabschnitte (je 2 bis 5 Agenten gleichzeitig, Mac über `maclock.sh`)
| Welle | Abschnitt | Auftrag-Abschnitte | Stand |
|---|---|---|---|
| 1 | Grafik: Kantenglättung, Fotorealismus, Grafikprofile Performance/Balanced/High/Ultra/Cinematic | 17 (Licht), 19, 20, 21, 23 | läuft (Agent grafik) |
| 1 | Häuser: Fassaden- und Dachdetails, Altstadt | 8, 9 (teilweise), 19, 20 | läuft (Agent haeuser) |
| 1 | Drohnen: Marken entfernen, Modelle nachbessern | – | läuft (Agent drohnen) |
| 1 | Seilbahn: Gondeln, Technik, Stationen, Animation, Nacht | 7 | läuft (Agent seilbahn) |
| 1 | Deutsches Eck: Landspitze, Ufermauern, Platz, Flaggen, Denkmal Runde 3 | 5 | läuft (Agent eck) |
| 2 | Rhein und Mosel: Fließwasser mit Flow Map, Ufer; Schiffe | 14, 15 | geplant |
| 2 | Festung Ehrenbreitstein und Felsmassiv | 6 | geplant |
| 2 | Vegetation: Baumarten, Kronen, Wind, Sträucher, Bodendecker | 12 (Wind), 13 | geplant |
| 3 | Dynamischer Tag-Nacht-Zyklus mit Sonnenstand Koblenz, Nachtlicht neu; Wetter | 17, 18 | geplant |
| 3 | Kirchen und historische Einzelmodelle (St. Kastor, Liebfrauen, Florins, Schloss, Alte Burg, Rathaus) | 9 | geplant |
| 3 | Brücken (Balduin-, Pfaffendorfer, Europabrücke) mit Unterseiten | 16 | geplant |
| 4 | Straßen- und Bodendetails, Stadtmobiliar nach realen Positionen, Spielplätze/Parks | 10, 11, 12 | geplant |
| 4 | Kollisionen, Materialreaktionen und -sounds, CCD | 22 | geplant |
| 4 | Umgebungsgeräusche, 3D-Audio | 24 | geplant |
| 5 | Erweiterung der Stadt (Sektoren, Streaming, Floating Origin), Horizont ohne Kartenrand | 4, 23 | geplant |
| 5 | Pipeline-Doku, Gesamt-QS nach Höhenstufen 5 cm bis 150 m, Tag/Nacht | 25, 26 | laufend in jeder Welle |

## Ehrliche Grenzen
- Datenquellen nur offen lizenziert (LVermGeo RLP Open Data dl-de/by-2.0 und dl-de/zero-2.0, OpenStreetMap ODbL, CC0-Texturen). Google Earth / Photogrammetrie-Kacheln Dritter dürfen nicht verwendet werden.
- Viele Einzelheiten (Innenräume, Gondelinnenraum, Inschriften, Fassaden jedes Hauses) sind nur so genau, wie frei nutzbare Fotos sie zeigen; Geschätztes wird je Abschnitt dokumentiert.
- Leistungsziele gelten nur, wenn gemessen (Benchmark auf dem MacBook Air M4, Editor geschlossen, Netzteil).
