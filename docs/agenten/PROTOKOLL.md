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

### Bau 3: Boden unter Bäumen (Punkt 29) – Commits `8dbb2df`, `6d45863`, `7f70b57`, Fotos `k2c`, `k2d`, `k2e`
- Mangel in `k2b`: unter jeder Baumreihe Kleckse aus Rasen und Pflaster (`rheinufer_fpv`, `deutschherren`,
  `balduin_deck`), in Höfen Rasenflecken (`dach_schiefer`), im Schlossgarten verwaschene Wege (`schloss`).
- Ursache: Der Boden wird aus der Farbe des Luftbilds gelesen. Das Luftbild zeigt aber Kronen und Dächer, nicht den
  Boden darunter: jede Krone wurde Rasen, ihr Schatten Asphalt. Dazu machte `UnderTrees` unter jedem Baum alles
  außer Pflaster zu Rasen.
- Behebung: `streets.py` schreibt in `ground_hint.png` zusätzlich (grün) die Rasenflächen aus OpenStreetMap
  (537 Flächen) und (blau) wo das Oberflächenmodell mehr als 2 m über dem Gelände liegt, getrennt nach Kronen
  (30 % der Karte) und Dächern samt 4 m Rand (25 %). `GroundDetail.Classify` liest dort nicht die Farbe, sondern
  lässt den offenen Boden daneben abstimmen (10 offene Pixel im kleinsten Fenster bis 18 m; Boden unter
  Straßenflächen und Wasser zählt nicht). Ohne offenen Boden in der Nähe: unter Kronen Waldboden, am Haus wie
  bisher die Farbe. Harter Boden unter Bäumen bleibt hart. Einzelne Pixel Rasen im Pflaster und umgekehrt fallen
  weg. Import-Log `k2e`: 51 % der Fläche verdeckt, davon 36 % nach dem offenen Boden entschieden, 8 % Waldboden.
- Neu zum Prüfen ohne Flug: der Import schreibt die Bodenschichten als Karte nach
  `ci/FPVSim/Logs/ground_layers.png` (Pflaster hell, Asphalt dunkelgrau, Rasen grün, Luftbild magenta).
- Zwischenstand `k2c` war falsch und ist behoben: Die Abstimmung verlangte 4 % offenen Boden im Fenster, am Rhein
  ist das halbe Fenster Wasser, also blieb es dort beim alten Fleckenmuster (an der Karte der Bodenschichten
  gesehen, nicht am Foto). Und dunkle Kronen im Wald wären als Asphalt stehen geblieben.
- Urteil am Foto `k2e`: `rheinufer_fpv` Rasenstreifen unter der Allee ohne Kleckse; `deutschherren` Pflaster links,
  Rasen rechts, klare Kante; `balduin_deck` eine Rasenfläche statt Flecken; `schloss` Rasenfelder und Wege sauber;
  `dach_schiefer` ein Rasen im Hof; `strasse_ring`, `gasse_fpv`, `seilbahn_berg`, `umland_hoch` ohne Rückschritt.
  Ob unter den Bäumen am Rhein in Wirklichkeit Rasen oder Kies liegt, weiß ich nicht: Das Luftbild zeigt es nicht.
- Rest: Die Kante Rasen/Pflaster im Gelände ist 1 m weich (Gewichtskarte 1,1 m je Pixel) und folgt unter Bäumen dem
  Kronenrand; blasser Saum um den Rasen im Hof (`dach_schiefer`); weiche Flecken an der Bergstation
  (`seilbahn_berg`).

### Tests und fps am Ende (Stand `7f70b57`)
- EditMode-Tests im Projekt `ci` mit dem Stand von `work` (`./ci_work.sh test_k2e -runTests …`): 86 von 86 bestanden
  (`logs/test_k2e.xml`).
- fps (Hoch, 1440×900, 60 s, Editor zu, am Netzteil): 102,2 im Mittel, schlechteste 1 %: 62,0
  (`logs/bench_k2e.txt`). Ziel gehalten, die 1 % liegen knapp darüber.
- Frage zur Eckenschattierung: Die App rechnet sie im halben Bild (`RenderSetup.cs`, `Downsample = true`); die
  91,8 / 54,4 aus dem ersten Durchgang waren ein Versuch im vollen Bild mit dem Testschalter.

### Offen nach diesem Durchgang
- Punkt 26 (Rheinufer: Böschung, Kaimauer), 24 (Auslagen der Schaufenster sind bunte Klötze, `laden_nah`,
  `platz_muenz`), 27 (Testwiese) nicht begonnen.
- Punkt 29: Asphalt-Stichstraßen enden als runde Zunge auf dem Pflaster (`strasse_kastor`); dünne dunkle Linie an der
  Rückseite mancher Gehwege (`strasse_ring`, links unten); Flachdächer zeigen das unscharfe Luftbild.
- Baumstämme im Schatten fast schwarz (`rheinufer_fpv`, `platz_muenz`).
- Ansicht `gasse_firmung` steht mit der Kamera an einer Hauswand (halbes Bild Wand).
- Bruchstein-Textur an einzelnen Fassaden zu groß (`deutschherren`, Mauer im Hintergrund).
- Auf dem Mac angelegt: `photos_k2a` bis `photos_k2e`, `logs/*k2*`, `tmp/crop/`, `ci/FPVSim/Logs/ground_layers.png`.
  Die Arbeits-App und die Fotos `k2e` sind vom Stand `7f70b57`. `repo` und die App des Nutzers sind unberührt.

## Karten-Agent B, Runde 1 (Prüfung)
Wird laufend ergänzt. Geprüft wird der Stand `7f70b57` (Arbeits-App, Fotos `photos_k2e`). Kein Code geändert.

### Tests, fps, Logs (selbst nachgeprüft)
- EditMode-Tests im Projekt `ci` mit dem Stand von `work` (`7f70b57`, `./ci_work.sh test_r1b -runTests …`):
  86 von 86 bestanden (`logs/test_r1b.xml`). `repo` nicht angefasst.
- fps selbst gemessen (Hoch, 1440×900, 60 s, Editor zu, am Netzteil): 103,1 im Mittel, schlechteste 1 %: 63,8
  (`logs/bench_r1b_1.txt`). Meldung des Bau-Agenten war 102,2 / 62,0. Ziel erreicht, die 1 % mit wenig Luft.
- Logs `k2e`: `cycle_k2e.out` Import und Build `EXIT 0`, 62 Fotos. `imp_k2e.log`, `build_k2e.log`,
  `photos_k2e.log`: keine Ausnahme, kein Shader-Fehler. Nur Hinweise: `warning CS0219` (`FacadeGen.cs(618,19)`,
  Variable `ppm` unbenutzt), „The tree Baum must use the Nature/Soft Occlusion shader“ (`photos_k2e.log`).

### Fotos `k2e`: Zwischenstand (alle 62 klein angesehen, Boden/Ufer bisher in voller Auflösung)
Ausschnitte dazu liegen auf der SSD unter `tmp/crop_r1b/`.
- R1-01 (Fehler, Schweben): `boden_bordstein` – am Friedrich-Ebert-Ring schwebt die Gehwegplatte. Zwischen Bordstein
  und Pflaster sieht man aus 0,7 m Höhe unter der Platte hindurch auf Rasen und Stammfüße
  (`tmp/crop_r1b/bordstein_c.png`). In `strasse_ring` ist derselbe Spalt als dunkles Band links unten zu sehen.
- R1-02 (Fehler, Ufer): `baeume_nah` – aus der Uferböschung stehen Pflasterstücke mit dunkler Unterseite heraus
  (`ufer_a.png`, `ufer_b.png`), die Böschung hat eine gezackte Kante und zum Wasser hin gestreckte Textur, das
  Pflaster läuft ohne Kaimauer ins Wasser. Punkt 26 ist nicht begonnen.
- R1-03 (Schlitze): schwarze, gestrichelte Linien zwischen Wegfläche und Randstreifen (`rheinufer_fpv`,
  `rhein_a.png`, `rhein_b.png`), schwarze Linie am Rand der Asphaltfläche (`strasse_kastor`, `kastor_a.png`),
  dunkle Linien um die Flächen in `parkplatz_ufer`. Die Meldung „keine sichtbaren Schlitze“ stimmt so nicht.
- Kein Fehler: das dunkle Band auf der Fahrbahn in `kreuzung_ampel` / `boden_oben` ist der Schatten des linken Hauses.

### Ergebnis der Prüfung (Stand `7f70b57`, Fotos `k2e`): nicht fertig
Alle 62 Ansichten klein angesehen, 42 davon zusätzlich in voller Auflösung, dazu 17 vergrößerte Ausschnitte
(`tmp/crop_r1b/` auf der SSD). Nur klein gesehen: `denkmal_nah`, `denkmal_mauer`, `europabruecke_deck`, `felsen_nah`,
`seilbahn_tal`, `kastor`, die Brücken- und Umland-Totalen, `baum_*`, `werkstatt_*`, die Himmel.

- fps zweite Messung: 102,5 / 61,9 (`logs/bench_r1b_2.txt`). Drei Läufe zusammen (k2e, r1b_1, r1b_2): 102,2 bis 103,1 im
  Mittel, schlechteste 1 %: 61,9 bis 63,8. Ziel erreicht, Reserve 2 bis 4 fps.
- Meldung des Bau-Agenten, geprüft:
  - bestätigt: Graben alle 64 m ist weg (`zebra_rhein`, `kreuzung_ampel`, `boden_oben`); Dächer anthrazit bzw. stumpf rot
    (`daecher_flug`, `dach_ziegel`, `daecher_nah`); Importzahlen (`imp_k2e.log` Zeilen 531, 595); Tests; fps; Scans statt
    Muster (keine gezeichneten Muster in `BodenForward.hlsl`, `DachForward.hlsl`; Quellen in `LIZENZ.txt`).
  - widerlegt: „keine sichtbaren Schlitze“ (R1-03); „Kanten laufen ins Gelände statt als Platten in der Luft“ gilt am
    Friedrich-Ebert-Ring nicht (R1-01).
  - nur zum Teil: „Kleckse unter Bäumen und in Höfen sind weg“ stimmt für `rheinufer_fpv`, `deutschherren`,
    `balduin_deck`, nicht für `boden_oben`, `dach_ziegel` (links), `parkplatz_ufer` (R1-06).
  - nicht nachgeprüft: 6078 geschlossene Lücken (Ausgabe der Pipeline; in `imp_k2e.log` und `cycle_k2e.out` steht die Zahl nicht).
- Mängel (blocker = Fehler oder Ziel verfehlt, wichtig = fällt im Flug auf, klein = Schönheitsfehler):
  - R1-01 blocker: Gehwegplatte schwebt am Friedrich-Ebert-Ring (`boden_bordstein`, `strasse_ring`), siehe oben.
  - R1-02 blocker: Rheinufer – Pflasterstücke ragen aus der Böschung, gezackte Kante, gestreckte Textur, keine
    Kaimauer (`baeume_nah`, `alte_burg`). Punkt 26 nicht begonnen.
  - R1-03 wichtig: schwarze, gestrichelte Schlitze an Flächenkanten (`rheinufer_fpv`, `strasse_kastor`,
    `parkplatz_ufer`, Bordstein in `florin`).
  - R1-04 wichtig: Deutsches Eck – graue Blöcke stecken im Pflaster, Geländehaufen am Denkmalsockel, Kaimauer nur als
    Bruchstück, die Spitze läuft als Schräge ins Wasser (`festung`, `eck_fpv`, `eck_a.png`, `eck_b.png`).
  - R1-05 wichtig: Gelände zeigt stellenweise verwaschenes Luftbild statt Scan: Bergstation (`seilbahn_berg`,
    `berg_a.png`, streifiger Rasen), Ufer Ehrenbreitstein (`seilbahn_rhein`, Bäumchen im Wasser), Wege im
    Schlossgarten (`schloss`).
  - R1-06 wichtig: Rasen mit grauen, verwaschenen Flecken und meterbreit weichen Rändern (`boden_oben`, `oben_b.png`,
    `dach_ziegel` links, `parkplatz_ufer`, Saum in `dach_schiefer`).
  - R1-07 wichtig: Flachdächer zeigen das unscharfe Luftbild mit eingebackenen Schatten (`boden_oben` rechts und oben
    links).
  - R1-08 wichtig: Schaufenster – Auslagen sind bunte Klötze, Puppen flache grüne Flächen
    (`laden_nah`, `gasse_fpv`, `gasse_mehl`, `platz_muenz`). Punkt 24 nicht begonnen.
  - R1-09 wichtig: Baumstämme im Schatten fast schwarz, in der Sonne hellbeige (`rheinufer_fpv`, `deutschherren`,
    `platz_muenz` gegen `baeume_nah`).
  - R1-10 wichtig: Asphalt endet als runde Zunge oder liegt als dunkles Oval auf dem Pflaster (`strasse_kastor`,
    `florin`, `florin_a.png`).
  - R1-11 wichtig: Testwiese (Punkt 27) hat keine Fotoansicht und ist nicht begonnen: nicht prüfbar.
  - R1-12 klein: weiße Splitter am Bordsteinende (`boden_bordstein`, `bordstein_b.png`).
  - R1-13 klein: Gebäudeprüfung im Import: „offen 1, Löcher 2, umgedrehte Flächen 8 (z. B. Gebäude 1652)“
    (`imp_k2e.log` Zeile 873); der Test duldet das (laut Kommentar ein 2 cm breiter Spalt). Nicht am Foto gesehen.
  - R1-14 klein: Fotoansichten – `gasse_firmung` klebt an einer Wand, `baum_krone` steht in der Krone, `zebra_rhein`
    zeigt keinen Zebrastreifen; es fehlen Testwiese, Kaimauer am Deutschen Eck aus Whoop-Höhe, Gebäude 1652. Flackern
    ist aus Einzelfotos nicht prüfbar.
  - R1-15 klein: gerade Kante im Moselwasser am Kartenrand (`wolkenschatten` links), grüne Schmierer auf der Straße am
    Kartenrand (`umland_rand`).
  - R1-16 klein: dunkle senkrechte Streifen an Hauskanten und dunkles Band am Sockel (`loehrstrasse` links, `florin`
    rechts unten); Bruchstein zu groß und fleckig (`dach_ziegel`).
  - R1-17 klein: Laub wächst durch ein Gebäude (`altstadt` unten rechts).
  - R1-18 klein: Balduinbrücke einfarbig braun ohne erkennbares Mauerwerk (`balduin_deck`); Seilbahnstationen schlichte
    Kästen; Autos kantig mit flachen Rädern (`autos_nah`); Tonnen und Kästen als graue Kisten (`florin`, `laden_nah`).
  - R1-19 klein: Hinweise im Log: `warning CS0219` (`FacadeGen.cs(618,19)`), „The tree Baum must use the Nature/Soft
    Occlusion shader“.
  - R1-20 klein: 1 %-fps nur 2 bis 4 über dem Ziel; für die Punkte 24, 26, 27 bleibt kaum Reserve.
- Urteile: perfekt: 22. okay: 1 bis 11, 13 bis 21, 23, 25. okay mit Fehler R1-01 im Bild: 12. ausbaufähig: 24, 26, 27,
  28, 29. Begründungen stehen in der Rückmeldung an den Ablauf.
- Gut gelungen und klar besser als der Maßstab: Asphalt, Kopfstein- und Bogenpflaster aus der Nähe (`boden_asphalt`,
  `boden_gasse`, `boden_platz`), Gassen (`gasse_fpv`, `gasse_mehl`), Schieferdächer (`daecher_flug`, `daecher_nah`).
- Auf dem Mac angelegt: `logs/test_r1b.*`, `logs/bench_r1b_1.*`, `logs/bench_r1b_2.*`, `tmp/crop_r1b/`. `repo`, die App
  des Nutzers und die Arbeits-App sind unverändert. Der Unity-Editor des Nutzers bleibt geschlossen.

## Karten-Agent B, Runde 2 (Bau) – blockiert: der Mac hat sich abgemeldet
Wird laufend ergänzt. Ausgangsstand `1c1fef3` (Code `7f70b57`, Fotos `photos_k2e`). Der Mac
(`macbook-air-von-christian`) hat sich um 03:52 UTC von der Sitzung abgemeldet, bevor der erste eigene Bau lief.
Seitdem ist nichts gebaut, fotografiert oder gemessen. Alles unten stammt aus den Fotos `k2e` (bis 03:52 angesehen)
und aus Rechnungen im Container.

### Mängel am Foto nachgeprüft (bevor der Mac weg war)
- Bestätigt am Foto: R1-01 (`photos_k2e/boden_bordstein.png`, `tmp/crop_r1b/bordstein_c.png`), R1-02
  (`baeume_nah`), R1-03 (`rheinufer_fpv`, `strasse_kastor`, `parkplatz_ufer`, `tmp/crop_r1b/rhein_a.png`,
  `kastor_a.png`, `florin_a.png`; neue Ausschnitte `tmp/crop_r2b/rhein_l.png`, `rhein_m.png`), R1-04 (`eck_fpv`,
  `festung`), R1-06 und R1-07 (`boden_oben`), R1-09 (`rheinufer_fpv`), R1-10 (`strasse_kastor`, `florin_a.png`).
- Noch nicht selbst nachgeprüft: R1-05, R1-08, R1-11 bis R1-20. Widerlegt ist keiner.

### Ursache R1-01 (schwebende Gehwegplatte): gefunden, nachgerechnet
- Es ist keine Brücke und keine Platte ohne Unterbau: An der Stelle liegen Bordstein-Oberseite (`kerb`) und
  Gehweg (`sidewalk`) der Straßenkachel `street_3_0`. Sie stoßen aneinander, haben aber nicht dieselben Eckpunkte:
  Der Gehweg ist in 3-m-Zellen geschnitten, die Bordstein-Oberseite in 6-m-Zellen, Fußwege in 4-m-Zellen, und jede
  Fläche liest die Geländehöhe nur an ihren eigenen Punkten. Auf der gewölbten Rampe klafft zwischen beiden ein
  senkrechter Spalt von einigen Zentimetern. Aus 0,7 m Höhe sieht man hindurch unter den Gehweg (das Gelände liegt
  dort 10 bis 31 cm tiefer, Rückseiten werden nicht gezeichnet) bis zum Rasen dahinter.
- Beleg: Nachbau der Ansicht mit einem kleinen Strahlverfolger im Container. Der Strahl trifft zwischen
  Bordsteinkante (Höhe 13,33 bei z = −1152,9) und Gehweg (13,36 bis 13,38 bei z = −1152,5) das Gelände in 13,29
  bzw. die Rückseite der Gehweg-Schürze.
- Das ist kein Einzelfall. Gemessen über alle Straßenkacheln (Stand `7f70b57`): Von 43,7 km Naht zwischen Gehweg
  und Bordstein-Oberseite sind nur 8,9 km bündig (≤ 3 mm). 21,7 km haben eine Stufe von 3 bis 20 mm, 10,4 km von
  20 bis 100 mm, 2,7 km über 100 mm. Dazu Asphalt/Pflaster 2,4 km und Pflaster/Gehweg 1,7 km mit 3 bis 20 mm
  (verschiedene Anhebungen 8 / 9 / 9,5 cm für Fahrbahn, Platz, Fußweg).

### Ursache R1-03 (schwarze, gestrichelte Linien an Flächenkanten): gefunden, noch nicht behoben
- Die Linie liegt genau auf der Naht zwischen Fläche und Schürze (`tmp/crop_r2b/rhein_m.png`: Pflaster, schwarze
  Sägezahnlinie, hellerer Streifen = Schürze, Rasen). Dort gibt es keinen Spalt: Schürze und Fläche benutzen
  dieselben Punkte (`emit_aprons`).
- Es ist die Eckenschattierung. Sie läuft nach den deckenden Flächen im halben Bild und liest nur die Tiefe
  (`RenderSetup.cs`: `AfterOpaque`, `Source = Depth`, `Downsample`). Schürzen und Bordsteine werden erst danach
  gezeichnet (`renderQueue` 2501, `StreetImporter.SurfaceMaterial`), stehen also nicht im Tiefenbild. Für die
  Schattierung endet jede Fläche als 8 bis 22 cm hohe Stufe über dem Gelände; der Fuß der Stufe wird schwarz, und
  beim Hochrechnen vom halben Bild läuft das Schwarz auf die Randpixel der Fläche. Die Schürze deckt nur die
  Geländeseite zu. Dasselbe am Bordstein: Die Bordstein-Oberseite steht nicht im Tiefenbild, die Gehwegkante
  daneben bekommt die „Kerben“ (`florin_a.png`).
- Der hellere Streifen neben Wegen ist dieselbe Sache von der anderen Seite: Schürzen bekommen keine
  Eckenschattierung, die Fläche daneben schon.
- Die Schürzen mit in das Tiefenbild zu nehmen ist keine Lösung: Das war der Stand `k2a`, mit dunklem Band um jeden
  Parkplatz (`tmp/crop_r2b/k2a_park.png`).
- Vorschlag, nicht gebaut und nicht geprüft: alle liegenden Straßenflächen nach der Eckenschattierung zeichnen
  (dann sieht sie nur das glatte Gelände, keine Stufe), die Brückenkörper davor lassen. Die Schattierung am Fuß der
  Hauswände, die den Straßen dann fehlt, als feste Karte „Abstand zur nächsten Hauswand“ aus der Pipeline in
  `BodenForward.hlsl` einrechnen. Danach fps neu messen (mehr Überzeichnung des Geländes).
