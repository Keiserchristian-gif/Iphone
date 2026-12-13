# Grafik 2 (Agent grafik, 13.12.2026)

Stand: Zweig `claude/grafik-wip`, noch nicht im Hauptzweig. Messungen und Fotos unten sind nur eingetragen, wenn sie auf dem Mac gelaufen sind.
`-dbgGrafik 0` zeigt das Bild wie vorher (für Vergleich und Benchmark-A/B: `-benchmarkAB -dbgGrafik=0`).

## Profile (Quality.cs, Abschnitt 23 des Pflichtenhefts)
| Nr | Name | früher | Render-Skala | Kanten | Schatten | Spiegelungen | Anisotrop |
|---|---|---|---|---|---|---|---|
| 0 | Performance | Niedrig | 0,67 + FSR | FXAA | 70 m, 1 Kaskade | nur Himmel | 2–4x |
| 1 | Balanced | Mittel | 0,85 + FSR | TAA Medium | 160 m, 2 Kaskaden | 64er Würfel | 4–8x |
| 2 | High | Hoch | 1,0 | TAA High | 260 m, 3 Kaskaden | 128er Würfel | 8–16x |
| 3 | Ultra | neu | 1,0 | TAA Very High | 340 m, 4 Kaskaden, weiche Schatten High | 256er | 16x |
| 4 | Cinematic | neu | 1,5 (Supersampling, max. 4x Pixelbudget) | TAA Very High | 420 m, 4 Kaskaden | 256er | 16x |

- Gespeicherte Stufe (`fpvsim.quality`) behält ihre Nummer: Niedrig/Mittel/Hoch werden Performance/Balanced/High.
- Adaptive Auflösung (dynamische Renderauflösung, 0,92er Schritte bis 0,72, Schattenreichweite mit) bleibt in 0–3 an, in Cinematic aus.
- Menü „Kantenglättung“: Auto (= Profil), Aus, FXAA, SMAA, MSAA 2x, MSAA 4x, TAA; `-aa <name>`, Test `-dbgAA 1..6`.

## Kantenglättung: warum TAA ab Balanced
- MSAA glättet nur Dreieckskanten; Laub (Alpha-Test), Leitungen, Geländer, Fensterrahmen in der Ferne und Glanzpunkte flimmern weiter.
  SMAA/FXAA glätten Treppen im Einzelbild, aber nicht das Flimmern zwischen Bildern. TAA mittelt über Bilder und löst beides.
- Gegen Verschmieren im Flug: `Quality.TaaTick` senkt den Anteil alter Bilder mit der Kamerabewegung (still 88 %, ab 15 m/s oder 90°/s 72 %),
  engere Farbklemme und etwas mehr Nachschärfen; Schnitte (Neustart, Fotoansicht) zählen nicht als Bewegung. Mip-Bias −0,4 gegen weiche Texturen.
- Grenzen: Straßen/Brückendecks (Queue 2501) und Wasser stehen nicht im Tiefenbild; ihre Rückprojektion nimmt die Fläche darunter
  (auf Brückendecks im schnellen Flug etwa 2 px Versatz, leicht weich). Eigene Shader haben keinen MotionVectors-Pass: nur Kamerabewegung,
  Baumwind ohne Bewegungsvektoren (kleine Amplitude). Alpha-to-Coverage (Laub.shader) wirkt nur mit MSAA; unter TAA glättet das Jitter die Alpha-Kanten.

## Licht und Farbe (Look.cs, Tag; Nacht unverändert bis auf Linsenschmutz 1,5)
- ACES; Sonne 1,65 (wärmer), Himmelslicht 0,9, Schattenstärke 0,95; Kontrast 12, Sättigung 8, leichte Trennung kühle Schatten/warmes Licht (SMH).
- Bloom nur auf echten Lichtern (Schwelle 1,1, 0,28, HQ), prozeduraler Linsenschmutz; Vignette 0,18.
- Luftperspektive im Dunst-Pass (`_DunstBlau`): mittlere Ferne wird bläulicher, nicht zur Sonne hin.
- Alle Werte zur Laufzeit stimmbar: `-lk<Name> <Wert>` (Exp, Con, Sat, Temp, Tint, Lift, Split, BloomTh, Bloom, Dirt, Vig, Sun, SunG, SunB, Shadow, Amb, Blau, NExp, NCon, NSat, NBloom, NDirt).
- Sonnenstand: `Look.SetSun(elevation, yaw)` für den späteren Tageszeit-Zyklus (Panorama dreht mit, seine gemalte Sonne bleibt auf 47,9°).

## Spiegelungen (Spiegelungen.cs)
12 Echtzeit-Reflexionssonden (Eck, Rheinanlagen, Kastorhof, Altstadtplätze, Löhrstraße, Rhein) mit Box-Projektion und Überblendung 12 m,
einmal gerendert und nach Tag/Nacht-Wechsel eine Sonde pro Bild neu. Fassaden-, Boden-, Dach- und Wasser-Shader lesen sie (URP-Probe-Atlas).

## Ruhe im Bild (Abschnitt 20/21)
- LOD-Gruppen (Denkmal, Spielplatzgeräte, Drohnen) blenden gedithert über statt zu springen (`Quality.CrossFadeLods`, nur wenn alle Shader
  `LOD_FADE_CROSSFADE` können); unter TAA wird das Dithern zu einer weichen Blende. Bäume (TreeField, Zellen-Varianten) springen weiter: Vegetation-Agent.
- Schattenkaskaden: Unitys Kaskadenberechnung rastet auf Texel ein (kein Wabern bei Drehung); weiche Schatten High erst ab Ultra.

## Messungen
Basis v0 (Hauptzweig vor Grafik 2, 13.12. 17:43, leicht belastet: ChatGPT/Codex ~25 % CPU, NetPulse ~30 %), 1440x900, High (= Hoch):
| Lauf | FPS Mittel | 1%-Low |
|---|---|---|
| Route Tag (adaptiv an) | 110,3 | 77,1 |
| Route Nacht (adaptiv an) | 95,9 | 63,5 |
| 15 Orte Tag (adaptiv aus) | 94,0 | 62,5 |
| 15 Orte Nacht (adaptiv aus) | 90,1 | 56,4 |

Nachher (v1, Grafik 2, A/B im selben Lauf, Balanced Route Tag/Nacht, Balanced Orte Nacht): **noch nicht gemessen** (Mac schlief ein, Job v1 steht).
Logs: `logs/gr_<tag>_<lauf>.txt` auf der SSD; Fotos `photos_gr_<tag>`.
