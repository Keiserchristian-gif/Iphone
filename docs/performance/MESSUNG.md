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

## Nachher (v5 = Stand ad7314d; ruhiger Mac unter der Sperre, vor dem Start 84 bis 91 % CPU frei)
Hoch, 1440x900, adaptive Auflösung an, V-Sync im Benchmark aus. Vorher-Spalte: v2 von 13:35 (ruhiger Mac; die Air war dort schon warm).
| Ort | Tag vorher | Tag nachher | Nacht vorher | Nacht nachher |
|---|---|---|---|---|
| Deutsches Eck FPV | 73,1 / 62,5 | 94,6 / 79,2 | 79,4 / 66,5 | 86,3 / 63,1 |
| Eck-Denkmalplatz | 72,2 / 60,5 | 94,0 / 70,4 | 79,1 / 66,7 | 87,3 / 74,1 |
| Eck-Spitze 30 m | 65,2 / 50,3 | 88,5 / 69,5 | 62,5 / 50,5 | 76,4 / 60,6 |
| Gasse Kornpfortstraße | 68,7 / 48,5 | 91,0 / 73,0 | 79,8 / 58,5 | 81,2 / 63,3 |
| Gasse Firmung | 88,4 / 72,0 | 105,1 / 85,4 | 101,2 / 78,1 | 109,9 / 91,0 |
| Altstadt 35 m | 72,1 / 59,4 | 94,2 / 76,0 | 78,3 / 65,3 | 88,1 / 68,5 |
| Kreuzung mit Autos | 96,9 / 79,4 | 124,6 / 99,1 | 107,7 / 88,4 | 115,9 / 90,0 |
| Rheinufer FPV | 65,3 / 51,4 | 84,9 / 68,3 | 60,9 / 45,6 | 71,9 / 57,9 |
| Rheinanlagen tief | 77,0 / 62,8 | 101,8 / 87,1 | 75,8 / 59,2 | 88,5 / 70,4 |
| Spielplatz P1 | 62,4 / 47,6 | 83,3 / 66,1 | 61,8 / 47,6 | 71,9 / 55,6 |
| Spielplatz P2 | 65,3 / 50,7 | 83,5 / 66,9 | 72,0 / 57,0 | 85,4 / 68,9 |
| Europabrücke | 133,8 / 107,6 | 172,6 / 138,4 | 100,2 / 84,3 | 143,2 / 118,7 |
| Pfaffendorfer Brücke | 137,1 / 111,4 | 171,7 / 140,0 | 102,8 / 83,8 | 139,4 / 116,0 |
| Karte nach Westen | 70,1 / 54,6 | 90,6 / 70,7 | 61,0 / 46,8 | 83,0 / 65,8 |
| Festung-Blick | 73,1 / 57,1 | 90,9 / 72,6 | 65,7 / 53,8 | 83,9 / 68,1 |
| **Gesamt** | 81,4 / 48,8 | **104,7 / 68,4** | 79,2 / 47,4 | **94,2 / 57,9** |

Derselbe Vergleich ohne Erwärmungsfehler (A/B im selben Lauf, neu gegen alt): Tag +11,6 % (105,9 gegen 94,9 fps), Nacht +17,5 % (97,3 gegen 82,8).

Route 70 s (v5, adaptive aus): Tag **130,0 / 81,6** (Haupt-App vorher 110,6 / 65,4), Nacht **101,9 / 69,2** (vorher 67,7 / 39,6, damals mit Fremdlast).
Mittel, Orte am Tag: Gesamt 119,9 / 80,2, schlechtester Ort 90,6 / 74,6. Niedrig: 154,3 / 96,3, schlechtester Ort 113,2 / 90,2.

**Dauerlauf 10 Minuten** (Nacht, Hoch, adaptive Auflösung an, Route in Schleife): 96,1 / 63,1. Minute 1: 105,4 / 70,8; Minuten 2 bis 10 stabil
zwischen 92,5 und 98,1 fps (1%-Low 61,5 bis 65,4). Die Air drosselt also nach rund einer Minute um etwa 10 % und bleibt dann stabil
(`pmset -g therm` meldete keine Warnstufe). Die adaptive Auflösung hat in den 10 Minuten 6-mal kurz eine Stufe genommen (Skala im Mittel 1,00).

**Mit V-Sync wie im Spiel** (Nacht, Route 70 s): adaptive aus 60,0 / 59,8 fps, adaptive an 60,0 / 57,0 fps, kein einziger Frame über 20 ms
(vorher fiel an den schweren Orten jeder vierte bis dritte Frame auf 30 fps).

**Messbedingungen:** Mac-Sperre gehalten, kein Unity-Batch, kein ffmpeg; Steam-Hintergrund nicht mehr auffällig. Am Netzteil.

**Fotos** vorher/nachher (Hoch live, 1440x900): `photos_perf_alt`, `photos_perf_neu`, Nacht `photos_perf_altN`, `photos_perf_neuN`,
Vergleichsbilder `tmp/perf/cmp/tag1.jpg`, `nacht1.jpg`, `crop1.jpg` (Ausschnitt 1,5-fach). Selbst angesehen: kein sichtbarer Unterschied,
auch nicht an Laternenkante und Laub im Ausschnitt. Fototour und Film rechnen auf Hoch weiter mit 4x MSAA und 4 Kaskaden (offline).

## Gegenprobe Endstand (v6 = Branch-Stand da58c25, 20:24)
- Testversion `/Volumes/Externe SSD/FPV-Sim/Build/perf/v6.app`, Build ohne Fehler.
- EditMode-Tests (ci_work, `logs/tests_perf6.xml`): 230 gesamt, 227 bestanden, 0 fehlgeschlagen, 3 übersprungen.
- Nacht, 15 Orte, Hoch, adaptiv an, unter der Sperre: 115,0 fps, 1%-Low 65,5, 0,0 % der Frames über 16,7 ms. GPU 12,3 ms (Metal-Wert, rund 1,4-fach überhöht), etwa 2540 Batches.

## Bleibt offen
- GC: etwa 30 Läufe pro Minute (Mono-Heap 18 MB). Kein langsamer Frame fiel damit zusammen, die Quelle ist nicht gefunden.
- Erster Frame nach dem Laden 33 bis 39 ms (Shader-Warmup nicht gebaut).
- Render-Thread in der Stadt 6 bis 8 ms bei rund 3000 Batches. Ein Zusammenlegen der Baumzellen wäre der nächste Hebel.
