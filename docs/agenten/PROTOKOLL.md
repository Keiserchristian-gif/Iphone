# Protokoll der Agenten

Jeder Agent hängt unten einen Abschnitt an (siehe AUFTRAG.md, „Das Protokoll“).

## Start
- Stand GitHub: `37f9581`. Arbeits-App und Fotos `photos_b1` sind von diesem Stand, noch ungeprüft.
- Unity-Editor des Nutzers ist auf `repo` (Stand `3d1c2ff`) geöffnet.

## Karten-Agent A, Runde 1 (Bau) – vom Nutzungslimit unterbrochen
Eingetragen von der Hauptsitzung aus `git log` und den Logs auf der SSD, weil der Agent vor seinem Eintrag
gestoppt wurde. Nichts davon ist von einem Prüfer bestätigt.

- Commits (alle gepusht, Container sauber): `8ed3045`, `e94b981`, `b1c3d44`, `53c4d4e`, `2d4d17e`.
- Boden (Punkt 29):
  - Brückendecks gehen an den Enden in die Straße über; das dunkle, ausgefranste Band an der Rampe
    Friedrich-Ebert-Ring soll weg sein (`streets.py`, Brücken-Meshes neu).
  - Das Gelände wird unter die Straßenflächen gedrückt (`terrain_cut.bin`): vorher lagen 1,7 % der Straßenfläche
    unter dem Gelände, laut Commit jetzt 0,4 %.
  - Bordsteine werden nach der Eckenschattierung gezeichnet (kein schwarzes Stufenband).
  - Asphalt: zweiter Scan Asphalt031 statt des viel dunkleren Asphalt026B, weich und gleich hell eingemischt.
  - Fußgängerstraßen und Wege: PavingStones110 statt PavingStones126A.
  - Gelände: Bodenart je Pixel mit 1,1 m; die Scans tragen 80 %, das Luftbild tönt nur noch.
  - Bäume, deren Stamm auf Fahrbahn oder Weg stand, sind an den Rand gerückt (1599) oder entfernt (172).
- Dächer (Punkt 25): Shader `FPVSim/Dach` mit Scans RoofingTiles004 (Schiefer, 2 m) und RoofingTiles014B (Ziegel,
  3,5 m), entlang der Dachfläche verlegt; Ziegel oder Schiefer je Gebäude aus dem Luftbild (29 von 2101 Ziegel).
- Neue Fotoansichten: Ziegeldach, Schiefer aus drei Metern, Bordstein in der Altstadt; `rheinufer_fpv` versetzt.
- Fototage: `k1a` (8ed3045), `k1b` (b1c3d44), `k1b_noao`, `k1c` (53c4d4e), `k1d` (2d4d17e, 62 Fotos, keine
  Ausnahme im Log). Die Arbeits-App ist vom Stand `2d4d17e`.
- fps (Hoch, 1440×900, 60 s, Editor zu, am Netzteil), Schalter `-dbgAoHalf` aus `2d4d17e`:
  - Eckenschattierung auf dem halben Bild: 103,6 im Mittel, schlechteste 1 %: 63,5 (`logs/bench_k1d_half.txt`)
  - Eckenschattierung auf dem vollen Bild: 91,8 im Mittel, schlechteste 1 %: 54,4 (`logs/bench_k1d_full.txt`)
  - Welche Einstellung die App ohne Schalter benutzt und warum der Vergleich gemacht wurde, ist nicht notiert.
- Offen bzw. nicht mehr begonnen: Ansicht der Fotos `k1d` mit Urteil, Punkte 26 (Rheinufer), 24 (Schaufenster),
  27 (Testwiese), Unity-Tests mit dem neuen Stand.
- Der Unity-Editor des Nutzers ist geschlossen. `repo` steht noch auf `3d1c2ff`.

## Karten-Agent A, Runde 1 (Bau), zweiter Durchgang
Wird laufend ergänzt. Baut auf dem unterbrochenen Durchgang auf (Stand `2d4d17e`, Fotos `photos_k1d`).

### Fotos `k1d` angesehen (eigenes Urteil)
- Gut: Asphalt aus der Nähe (`boden_asphalt`, `boden_kante`), Kopfsteinpflaster (`boden_gasse`, `gasse_fpv`),
  Bogenpflaster (`boden_platz`, `platz_plan`), Schieferdeckung aus drei Metern (`daecher_nah`).
- Mängel:
  - `zebra_rhein`, `boden_oben`, `kreuzung_ampel`: Quer über jede Straße liegt alle 64 m ein 1 m breiter Graben.
    Ursache gefunden (Rechnung im Container): `grid_pieces` in `streets.py` schneidet jeden 64-m-Block in
    `int(64 // 3) = 21` Zellen zu 3 m, also nur 63 m. 3,1 % aller Fahrbahn- und Gehwegflächen fehlen, bei den
    Bordstein-Oberseiten (6-m-Zellen) 12,2 %. Der Fehler steckt seit dem ersten Straßen-Commit `30e49a9` drin.
  - `strasse_kastor`, `altstadt`: dunkle, gezackte Naht zwischen Asphalt und Pflaster. Vermutete Ursache: jede Fläche
    wird einzeln vereinfacht (`simplify(0.06)`), die gemeinsamen Kanten passen danach nicht mehr.
  - `zebra_rhein`, `rheinufer_fpv`: Flächen enden mit offener Kante 8 bis 22 cm über dem Gelände (Gehweg-Rückseite
    22 cm). Aus Whoop-Höhe sieht man darunter.
  - `boden_oben`: Fußweg-Stummel mit runden Enden liegen als helle Lappen auf dem gepflasterten Gelände.
  - `daecher_flug`, `dach_schiefer`: Schiefer zu hell und fleckig (weiße Flecken). `dach_ziegel`: zu dunkel/violett.
  - `dach_schiefer`, `altstadt`: Gelände in Höfen mit verwaschenen grünen Klecksen.
  - `laden_nah`: Auslagen sind bunte Flächen (Punkt 24 offen). `rheinufer_fpv`: Stämme fast schwarz.
- Frage Eckenschattierung/fps geklärt: Die App rechnet die Eckenschattierung ohne Schalter auf dem halben Bild
  (`RenderSetup.cs` setzt `Downsample = true`; im Bauprojekt steht `Assets/Settings/PC_Renderer.asset`: `Downsample: 1`).
  Der Wert ohne Schalter ist also der „halbe“: 103,6 / 63,5 fps (`logs/bench_k1d_half.txt`), Ziel erfüllt. Die Messung
  „voll“ (91,8 / 54,4) war ein Versuch und ist nicht der Stand der App. Wird am Ende ohne Schalter nachgemessen.

### Bau 1: Straßenflächen lückenlos (Punkt 29) – Commits `44a9a54`, `c596d71`, Fotos `k2a`, `k2b`
- `grid_pieces`: Zellen decken jetzt den ganzen 64-m-Block. Nachgerechnet: fehlende Fläche 0 % bei 1/2/3/4/6-m-Zellen
  (vorher 3,1 % bzw. 12,2 %). Der Quergraben ist weg (`photos_k2a/small/zebra_rhein.jpg`, `kreuzung_ampel.jpg`).
- Nachbarflächen werden gemeinsam vereinfacht (`simplify_together`, GEOS `coverage_simplify`). Schlitze zwischen
  Flächen in vier Testfeldern (80 × 80 m, Raster 2 cm): vorher 0,29 bis 1,91 m², jetzt 0,13 bis 0,27 m², größter Rest
  0,02 m² (Ecken). Die gezackte Naht in `strasse_kastor` ist weg (`photos_k2b/small/strasse_kastor.jpg`).
- Freie Kanten laufen als 45 cm breite Schräge ins Gelände (`emit_aprons`, 319 208 Dreiecke); gezeichnet nach der
  Eckenschattierung (eigene Sub-Meshes `*_rim`), sonst schwarzer Rand um jeden Parkplatz (`k2a` gegen `k2b`,
  `parkplatz_ufer`).
- Hinter dem Gehweg liegt das Gelände auf Gehweghöhe (`KerbFill`, `fit_terrain`; `terrain_cut.bin` hebt jetzt auch:
  777 729 Punkte abgesenkt, 141 353 angehoben, Zeile im Import-Log). Wege und Plätze folgen. Bordsteinflächen nur
  noch dort, wo ein Gehweg an eine andere Fläche stößt.
- Bushaltestellen-Plattformen (45) sind Gehweg, Übergänge verbinden Wege mit dem Bordstein, Lücken unter 1,5 m
  zwischen Flächen sind geschlossen (6078 Stück, 10 140 m²).
- Gelände neben Straßen nimmt Pflaster oder Asphalt von der nächsten Straßenfläche (`ground_hint.png`,
  `GroundDetail.StreetHint`): keine Asphaltflecken mehr neben dem Gehweg (`photos_k2b/small/boden_oben.jpg`).
- Urteil am Foto: `zebra_rhein`, `kreuzung_ampel`, `boden_oben`, `strasse_kastor`, `altstadt`, `rheinufer_fpv` deutlich
  besser, keine Platten in der Luft mehr gesehen. Rest: Asphalt-Stichstraßen enden als runde Zunge auf dem Pflaster
  (`strasse_kastor`), dünne dunkle Linie um Parkplätze (`parkplatz_ufer`), Rasenkleckse in Höfen (`dach_schiefer`).

### Bau 2: Dächer im Ton (Punkt 25) – Commit `6c9a4e7`, Fotos `k2b`
- Das Luftbild gibt nur noch den Ton je Dachfläche (Mittel über etwa 8 m), begrenzt auf das, was Schiefer
  (anthrazit) und Ziegel (stumpfes Rot) sein können. Vorher: Schiefer blassblau mit weißen Flecken, Ziegel violett.
- Belege: `photos_k2b/small/daecher_flug.jpg`, `dach_schiefer.jpg`, `dach_ziegel.jpg`, `daecher_nah.jpg`.

### fps nach Bau 1 und 2 (Hoch, 1440×900, 60 s, Editor zu, am Netzteil, ohne Schalter)
- 103,6 im Mittel, schlechteste 1 %: 62,4 (`logs/bench_k2b.txt`). Die 320 000 Dreiecke mehr kosten nichts Messbares.
