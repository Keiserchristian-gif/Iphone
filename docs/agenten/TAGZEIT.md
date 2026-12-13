# Tageszeit, Wetter und Umgebungsklang (Agent tagzeit, 13.12.2026)

Auftrag: Pflichtenheft Abschnitte 17 (Tag-Nacht-Zyklus, Sonnenstand Koblenz), 18 (Wetter, nur Kern) und 24 (Umgebungsgeräusche). Nur im Container gearbeitet (Mac nicht erreichbar).

## Kern (reines C#, `Runtime/Core`, Tests `Tests/EditMode/TagzeitTests.cs`, laufen auch in `unity/CoreTests`)
- `Sonnenstand.cs`: `Sonne.Position(utc)`, `PositionLokal(datum, stunden)`, `AufUnter`, `MittagsHoehe`; Koblenz 50,36 N, 7,60 O; `Mez` (Sommerzeit nach EU-Regel). Verfahren NOAA/Meeus.
  Geprüft gegen das unabhängige Programm ephem (PyEphem 4.2): Höhe (ohne Strahlenbrechung) auf 0,06 Grad, Azimut auf 0,12 Grad, Auf- und Untergang auf 2 Minuten, Kulmination auf 1,5 Minuten, an 7 Stichtagen (Tag-und-Nacht-gleiche, Sonnenwenden, 15.1., 15.7., 13.12.). Mittagshöhe Sommer 63,08, Winter 16,20 Grad.
- `Tageszeit.cs`: `Tagesphase` (Sonnenaufgang bis Nacht) als Funktion der Sonnenhöhe: Nacht < -10 Grad; steigend: Sonnenaufgang bis 2 Grad, Früher Morgen bis 8 Grad, Vormittag; Mittag ab 85 % der Tagesmaximalhöhe; fallend: Nachmittag, Golden Hour (8 bis 2 Grad), Sonnenuntergang (2 bis -1,5), Blue Hour (-1,5 bis -10).
  `LichtWerte` (nur Daten): Sonnenhöhe und -richtung (für `Look.SetSun(Höhe, Richtung des Lichts = Azimut + 180)`), Sonnenfarbe (Planck 1900 bis 5800 K), Sonnenstärke (Luftmasse Kasten/Young, Meinel; 1 = klarer Sommermittag), Himmel (Zenit, Horizont), Umgebungslicht, Schattenlänge und -weichheit, Lampen, Fensterlicht-Anteil (Haushaltsplan nach Uhrzeit), Schaufenster, Nebeldichte (Koschmieder). `Tageszeit.Mit(Licht, Wetter)` dämpft die Sonne, graut den Himmel, schaltet Lampen bei dunklem Wetter früher an.
  `TageszeitZustand`: Datum, Uhrzeit, Zeitraffer (Spielsekunden je Sekunde), Phase, `Licht()`.
- `Wetter.cs`: Sonnig, Leicht bewölkt, Stark bewölkt, Nebel, Leichter Regen, Starker Regen, Wind, Schnee; `WetterParameter` (Bewölkung, Sichtweite, Nässe, Pfützen-Anteil, Windstärke und -richtung, Böigkeit, Niederschlag, Schneedecke).
  `WetterZustand`: weicher Übergang (Sichtweite im Logarithmus gemischt, Windrichtung auf dem kürzeren Weg), Nässe/Pfützen/Schnee als Speicher (Regen füllt in Minuten, trocknet in einer Viertelstunde bis Stunde), `Boe(t)`, `Oberflaeche()` (Albedo-Faktor, Glätte, Pfützenspiegelung). `WetterAutomatik` (Markov, fester Startwert, Schnee nur im Winter). Darstellung (Wolken, Regen im Bild, Pfützen) fehlt noch.
- `Klang.cs`: Mischregeln (Vogelrate mit Morgenchor, Verkehrs- und Stadtplan nach Uhrzeit, Wetter und Zone), Zonen Gasse/Platz/Wasser/Freifeld mit Hallvorgaben, `Glocken.Schlaege` (volle Stunde N Schläge, halbe Stunde 1), `VogelPlaner` (Poisson), `Linie` (Bogenlänge), `KlangOrte` (Kirchen mit Tonhöhe und Versatz, Plätze).
  `KlangDaten.cs` ist erzeugt (`tools/umgebungsklang/klangkarte.py`): Mittellinien von Rhein und Mosel aus der Wassermaske, Seilbahnlinie, 80 Verkehrspunkte (Haupt-/Bundesstraßen), 28 Gassenzentren.

## Klänge (`tools/umgebungsklang/synth.py`, selbst synthetisiert, CC0, keine fremden Aufnahmen)
63 Dateien, Vorbis mono 32 kHz, 7,7 MB unter `Assets/FPVSim/Resources/Umgebung`. Dauerbetten (Wasser Rhein/Mosel, Wind, Blätter, Verkehr, Stadt, Regen leicht/stark, Seilbahn Motor/Seil) in zwei teilerfremden Längen (41 und 53 s), exakt periodisch (Rauschen im Frequenzbereich geformt, Modulationen mit ganzen Zyklen) oder überblendet; Naht im dekodierten Ogg unter dem typischen Sprung (Länge sample-genau).
Glocken (4, additiv mit Unterton, Prim, Mollterz, Quinte, Oktave ... und Schwebung), Vögel (8 Arten, 39 Rufe: Amsel, Meise, Rotkehlchen, Taube, Krähe, Möwe, Spatz, Zilpzalp), Schiffsdiesel und -horn. Spektrogramme: `bericht_tagzeit/klang_betten.jpg`, `klang_einzel.jpg` (Container-Scratchpad).
Zweite Runde: Wasser hatte regelmäßige Streifen (zu hohe Modulationsfrequenzen), Regen klang tonal (feste Tropfenfrequenz): beides ersetzt (log-uniforme Modulation, 40 Rauschstoß-Kerne); Glocke um obere Teiltöne ergänzt; Schiffsdiesel auf hörbare Bereiche gelegt.

## Unity (nur Roslyn geprüft, in Unity NICHT gelaufen)
- `Game/TageszeitSteuerung.cs`: aus, bis das Menü „Tageszeit“ sie einschaltet. Dann Uhr/Datum/Zeitraffer, Sonne über `Look.SetSun` (Reflexion; fehlt die Methode, dreht ein Rückfall nur Richtung/Farbe/Stärke von `RenderSettings.sun`), `Look.SetNight(nacht, false)` mit Hysterese; N springt auf 12:00 oder 23:00. Fehler: nach fünf Fehlern aus.
- `Game/Umgebung.cs`: Betten, Vögel (6 Quellen, zufällig), Glocken (6 Kirchen nach der Uhr der Tageszeit, nur bei Zeitraffer ≤ 120 und ohne Sprung), Schiff (zufällig auf dem Rhein), Hallzonen (8 Plätze City, 28 Gassen Alley, Wasser Mountains), Zone aus 8 Strahlen. Priorität 150 bis 200 (Drohne bleibt vorn), stille Quellen gestoppt, `Umgebung.DrohnenPegel` zum Absenken, Regler „Umgebung“ (`Umgebung.Volume`).
- `Game/Menu/MenuTageszeit.cs` + 3 Zeilen in `SettingsMenu.cs` (Sektion nach „Grafik“) + 5 Zeilen in `SimManager.cs` (nicht bei Benchmark, Fototour, Kino).
- `Editor/UmgebungImport.cs`: Importeinstellungen (mono, Betten im Speicher komprimiert).
- Bekannt: Drohnenton gibt es im Spiel noch nicht (kein AudioSource im Code); eine Funk-Schalterbelegung für „Nacht“ würde gegen die Tageszeitsteuerung arbeiten (sie setzt die Uhr jedes Mal zurück); Tageszeit und Wetter wirken heute nur auf Klang und (mit grafik-wip) Sonne, nicht auf Wolken oder Pfützen.

## Mac-Lauf später
```
cd unity/CoreTests && dotnet test               # Kern, 242 Tests
# Unity: Kompilieren und EditMode-Tests wie üblich (Tests/EditMode/TagzeitTests.cs)
# im Spiel: Menü „Tageszeit“, Schalter einschalten, Uhrzeit/Datum/Zeitraffer, Wetter, Regler „Umgebung“; mit Kopfhörern an Rhein, Mosel, Gasse, Platz, Seilbahn, Kirchen prüfen
# Klänge neu erzeugen: python3 tools/umgebungsklang/synth.py   (numpy, scipy, ffmpeg mit libvorbis)
```
Geschätzt statt gemessen: Lautstärken, Reichweiten, Hall-Presets (Mountains über Wasser), Tonhöhen der Glocken, Vogelraten, Lage der Gassenzonen (aus Straßenzellen), Flussmittellinien (aus der Maske). Kein Gehörtest möglich im Container.
