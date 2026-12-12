# Performance-Messung (Perf-Agent, 12.12.2026)

Gerät: MacBook Air M4 (Mac16,12), 16 GB, ohne Lüfter, am Netzteil. Grafik Hoch, 1440x900, V-Sync im Benchmark aus.
Werkzeug: `Benchmark.cs` (`-benchmark`, neu: `-benchmarkSpots` 15 Orte je 5 s, `-benchmarkLoop` Dauerlauf mit Minutenzeilen,
`-benchmarkHide`, `-benchmarkVsync`, Testschalter `-dbgScale/-dbgShadowRes/-dbgCascades/-dbgShadowDist/-dbgSoft/-dbgPools/-dbgMirrorOld`,
`-adaptive 0|1`). Skripte auf der SSD: `tmp/perf/bench.sh` (protokolliert die Last alle 15 s), `tmp/perf/build.sh` (baut nach `Build/perf/<name>.app`),
`tmp/perf/series1.sh`. Rohdaten: `logs/perf_*.txt`, `logs/perf_*.load`, `logs/perf_series1.out`.

## Vorher: Haupt-App (`Build/FPV Sim Koblenz.app`, 07:37), Route 70 s
| Lauf | Last | fps Mittel | 1%-Low | CPU ms | GPU ms* |
|---|---|---|---|---|---|
| Tag | Editor im Leerlauf, Steam 1 Kern | 110,6 | 65,4 | 6,44 | 12,45 |
| Nacht | wie oben, ab Sekunde 45 fremder Unity-Batch (270 %) | 67,7 | 39,6 | 13,59 | 16,37 |

## Vorher: Orte, Testversion v2 (`Build/perf/v2.app`, 85b305e), ruhiger Mac (nur der Messlauf, 82-88 % CPU frei vor dem Start)
fps Mittel / 1%-Low, Anteil Frames über 16,7 ms (diese fallen mit V-Sync an 60 Hz auf 30 fps)
| Ort | Tag | >16,7 ms | Nacht | >16,7 ms | Render-Thread Tag ms | Batches | Schattenwerfer |
|---|---|---|---|---|---|---|---|
| Gesamt | 81,4 / 48,8 | 10,4 % | 79,2 / 47,4 | 10,0 % | 7,4 | 2800 | 6200 |
| Deutsches Eck (Denkmal, FPV) | 73,1 / 62,5 | 0,5 % | 79,4 / 66,5 | 0 % | 10,2 | 3790 | 10 050 |
| Eck-Spitze aus 30 m | 65,2 / 50,3 | 31 % | 62,5 / 50,5 | 36 % | 8,6 | 3620 | 8600 |
| Gasse Kornpfortstraße | 68,7 / 48,5 | 14 % | 79,8 / 58,5 | 1,8 % | 10,5 | 3750 | 6740 |
| Altstadt aus 35 m | 72,1 / 59,4 | 1,7 % | 78,3 / 65,3 | 0 % | 8,7 | 3350 | 5980 |
| Kreuzung mit Autos | 96,9 / 79,4 | 0 % | 107,7 / 88,4 | 0 % | 6,4 | 2330 | 4510 |
| Rheinufer FPV | 65,3 / 51,4 | 30 % | 60,9 / 45,6 | 34 % | 7,8 | 3270 | 7350 |
| Spielplatz P1 | 62,4 / 47,6 | 32 % | 61,8 / 47,6 | 31 % | 9,0 | 3480 | 9200 |
| Spielplatz P2 | 65,3 / 50,7 | 30 % | 72,0 / 57,0 | 10 % | 8,9 | 3550 | 6900 |
| Europabrücke | 133,8 / 107,6 | 0 % | 100,2 / 84,3 | 0 % | 3,9 | 1170 | 2950 |
| Blick über die Karte nach Westen | 70,1 / 54,6 | 27 % | 61,0 / 46,8 | 37 % | 6,5 | 3040 | 2880 |
| Festung-Blick | 73,1 / 57,1 | 22 % | 65,7 / 53,8 | 31 % | 7,2 | 2890 | 9310 |

\* `gpuFrameTime` von Metal zählt überlappende Bilder mit: Es liegt etwa 1,4-mal über der echten Bildzeit und ist nur relativ brauchbar.

## Befunde
- **V-Sync an 60 Hz** ist standardmäßig an (`MenuPrefs.VSync`). Jedes Bild über 16,7 ms wartet auf den nächsten Takt, und die Anzeige fällt auf 30 bis 40 fps.
  An den schweren Orten betrifft das 22 bis 37 % der Bilder: Das ist das „fällt oft auf 30/40“.
- Schwer sind **weite Blicke** (GPU: Umland, Stadt und Wasser zugleich) und die **dichte Stadt** (CPU-Render-Thread 9 bis 10,5 ms bei 3800 Batches
  und bis zu 10 000 Schattenwerfern mit 4 Kaskaden).
- **Die Nacht kostet im ruhigen Zustand kaum mehr als der Tag** (79,2 gegenüber 81,4 fps). Die früher gemessenen 70 ms GPU-Zeit am Rheinufer kamen von
  fremder Last (ffmpeg und Unity-Batch). Neue Spiegelung (14 Schritte mit Verfeinerung) gegen alte (30 Schritte): 79,2 gegenüber 80,6 fps, also im Rauschen.
- **GC:** etwa 55 Läufe in 98 s, aber unter den langsamsten Frames ist nur einer mit GC. Kein Hauptgrund für Ruckler.
- **Fremdlast verfälscht stark:** Mit ffmpeg (200 %) und einem Unity-Batch fiel derselbe Ortslauf am Tag von 81 auf 42 fps. Steam lief den ganzen Tag mit rund 100 % auf einem Kern.
- **Sprünge:** Der langsamste Frame (34 bis 39 ms) tritt beim ersten Ort direkt nach dem Laden auf (Shader und Daten zum ersten Mal).

## A/B je Ort (v4, Tag, Hoch, 15 Orte, A B B A im selben Lauf, damit die Erwärmung beide gleich trifft; ruhiger Mac unter der Sperre)
Hintereinander gefahrene Einzelläufe taugen nicht: Die Air wird warm, und derselbe Lauf sank über 20 Minuten von 106 auf 91 fps.
| B gegen A (A = Hoch wie bisher) | fps | Anteil über 16,7 ms A → B |
|---|---|---|
| ohne MSAA (statt 4x) | **+15,0 %** | 5,9 → 0,2 % |
| 2 statt 4 Schattenkaskaden | **+12,2 %** | 5,8 → 0,2 % |
| ohne SSAO | +6,8 % | 6,0 → 2,3 % |
| 3 statt 4 Schattenkaskaden | +5,3 % | 6,5 → 3,6 % |
| ohne Nachbearbeitung | +5,1 % | 6,3 → 0,6 % |
| Schattenkarte 2048 statt 4096 | +3,5 % | 5,2 → 2,5 % |
| Soft Shadows mittel statt hoch | 0,0 % | 6,0 → 5,6 % |
| ohne Dunst-Pass | +0,1 % | 6,2 → 5,7 % |
| Nacht: ohne Lichtpfützen (Einzellauf) | +2 % | im Rauschen |
| Nacht: alte gegen neue Wasserspiegelung (Einzellauf) | ±2 % | im Rauschen |

Gewählt für Hoch: 2x MSAA statt 4x, 3 Kaskaden (erste Kaskade 18 m statt 16 m), Bäume werfen Schatten bis 150 m statt 260 m.
SSAO, Nachbearbeitung, Dunst und Schattenauflösung bleiben (sie prägen den Look, oder der Gewinn ist klein).

## Offen (Mac ging um 13:46 während der A/B-Serie in den Ruhezustand)
A/B für Schattenkaskaden, Soft-Shadows, Schattenauflösung, SSAO, MSAA, Dunst, Nachbearbeitung, Lichtpfützen; Adaptive Auflösung an;
V-Sync-Lauf; 10-min-Dauertest. Die Serie `tmp/perf/series1.sh` läuft nach dem Aufwachen vermutlich weiter (`logs/perf_series1.out`).
