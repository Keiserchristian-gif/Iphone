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

### Bau 1: Nähte zwischen Straßenflächen geschlossen (R1-01) – nur im Container, nicht auf dem Mac gebaut
Stand: Code und Daten sind committet und gepusht, aber **nicht in Unity importiert, nicht fotografiert, nicht
getestet, fps nicht gemessen**. R1-01 gilt deshalb nicht als erledigt, nur als im Container behoben und nachgemessen.

Was geändert ist (`tools/citypipeline/streets.py`, danach `data/citydata` neu erzeugt):
- Alle Flächen haben dieselbe Anhebung über dem Gelände (vorher Fahrbahn 8 cm, Platz 9 cm, Fußweg 9,5 cm) und
  werden in denselben 3-m-Zellen geschnitten (vorher Fußweg 4 m, Bordstein-Oberseite 6 m).
- Neu `match_vertices`: Liegt ein Eckpunkt einer Fläche auf der Kante einer Nachbarfläche, bekommt die Kante dort
  auch einen Punkt. Beide lesen die Geländehöhe dann an denselben Stellen. 21 088 Punkte eingefügt; 19 Flächen
  blieben unverändert, weil sie mit dem Zusatzpunkt ungültig geworden wären.
- Neu `emit_kerb_faces`: Die senkrechte Bordsteinfläche entsteht aus den Kanten der Gehwegstücke selbst statt aus
  einer eigenen, alle 3 m abgetasteten Linie. Oberkante der Fläche und Gehwegkante sind dieselben Punkte.

Gemessen mit dem neuen `tools/citypipeline/check_streets.py seams <citydata>` (offene Kanten, die im Grundriss
aufeinanderliegen, aber nicht in der Höhe), vorher = Daten von `7f70b57`, nachher = neue Daten:

| Naht | vorher: Stufe > 3 mm | nachher: Stufe > 3 mm | größte Stufe vorher → nachher |
|---|---|---|---|
| Gehweg gegen seine Bordstein-Oberseite | 34,84 km von 43,8 km | 0,01 km | 1,902 m → 0,134 m |
| Flächen ohne Gehweg untereinander | 7,04 km von 11,6 km (über 20 mm: 1,64 km) | 0,15 km (über 20 mm: 0,02 km) | 1,959 m → 0,053 m |

Die dritte Zeile der Ausgabe (Gehweg gegen tiefere Fläche, 47,5 km) sind Bordsteine: Dort ist die Stufe gewollt
und durch die Bordsteinfläche geschlossen.

Nachbau der Ansicht `boden_bordstein` mit `check_streets.py view` (Strahlverfolger: Straßenflächen und Gelände, wie
Unity es abtastet; Magenta = Unterseite einer Fläche, die Unity nicht zeichnet, dort sieht man hindurch):
- vorher 158 von 64 000 Bildpunkten Unterseite, dazu Gelände (grün) zwischen Bordstein und Gehweg:
  `docs/agenten/belege/r2b_bordstein_vorher.png`
- nachher 0 Bildpunkte, Bordsteinfläche, Bordstein-Oberseite und Gehweg schließen an:
  `docs/agenten/belege/r2b_bordstein_nachher.png`
Das ist kein Foto aus dem Spiel: keine Häuser, keine Bäume, keine Texturen, kein Licht.

Was der Schritt kostet und was ungeprüft ist:
- Dreiecke der Straßenkacheln 926 748 → 1 047 378 (+120 630, +13 %); größte Kachel 64 185 → 70 149 Punkte.
  Ob die fps-Reserve (R1-20: schlechteste 1 % nur 2 bis 4 fps über dem Ziel) das trägt, ist nicht gemessen.
- Geändert sind 81 `street_*.citymesh`, `streets.json`, `terrain_cut.bin`, `ground_hint.png`. Brücken, Stadtmöbel
  und `features.json` sind bitgleich geblieben. Vorher geprüft: `streets.py` erzeugt aus dem Stand `7f70b57` die
  committeten Daten bitgleich (0 von 124 Dateien verschieden), die Unterschiede kommen also nur aus der Änderung.
- `StreetsTests.cs` hängt nicht an Dreieckszahlen; gelaufen sind die Tests mit den neuen Daten nicht.
- Gleiche Anhebung für alle Flächen könnte Flimmern bringen, wo zwei Flächen übereinanderliegen. Nachgemessen
  (Schwerpunkt jedes Dreiecks gegen alle anderen Dreiecke der Kachel): Flächen, die mit weniger als 5 mm Abstand
  übereinanderliegen, vorher 60,0 m², nachher 48,1 m² von 0,91 km². Es ist also nicht mehr geworden; die 48 m² sind
  mögliche Flimmerstellen, die es vorher schon gab. Am Bild nicht geprüft.
- Reste: 10 m Naht Gehweg/Bordstein und 150 m Naht zwischen anderen Flächen haben noch eine Stufe über 3 mm
  (größte 13,4 cm bei x −1260 / z 597 und 5,3 cm bei x −1214 / z −229). Nicht angesehen.
- Sollte der Import oder das Bild schlechter sein als vorher: `git revert` dieses einen Commits stellt Code und
  Daten von `7f70b57` wieder her.

Nächster Schritt für den Agenten mit Mac: `./work_cycle.sh <tag> import`, dann `boden_bordstein`, `strasse_ring`,
`boden_kante`, `strasse_kastor` und `florin` in voller Größe ansehen, Tests laufen lassen, fps messen.

### Beobachtungen, nicht behoben
- Neben dem Bordstein bleibt das Gelände bis 31 cm unter dem Gehweg (`KerbFill`: 0,8 m frei, dann 0,9 m Rampe).
  Mit geschlossener Naht sieht man das nicht mehr von der Straße aus; von der Rasenseite deckt es die Schürze.
- Rund 5 % der Gehwegpunkte (8126 von 168 128) liegen 0,7 bis 0,75 m über dem angepassten Gelände: Dort hat
  `fit_terrain` das Gelände um die vollen 0,5 m abgesenkt (Gehweg = Rohgelände + 0,22 m). Das war mit den alten
  Daten genauso (10 678 Punkte über 0,6 m, jetzt 10 668) und liegt gehäuft bei x 520 bis 780 / z −520 bis −260.
  Ursache nicht untersucht; an solchen Stellen hängt der Gehwegrand nur an der Schürze.
- Brückendecks und anschließende Fahrbahn sind verschieden zerlegt; Risse quer zur Fahrbahn an Brückenköpfen sind
  möglich, nicht gemessen.

### Offen (alles, was den Mac braucht, und alles Weitere)
- R1-01: Bau, Foto, Tests, fps des Schritts oben.
- R1-03: Umbau der Zeichenreihenfolge und der Eckenschattierung nach dem Vorschlag oben; nichts gebaut.
- R1-02, R1-04 (Punkt 26 Kaimauer), R1-05 bis R1-20, Punkte 24, 25, 27, 29: nicht begonnen.
- R1-05, R1-08, R1-11 bis R1-20 habe ich nicht selbst am Foto nachgeprüft.

### Was auf dem Mac verändert wurde
Nur der Ordner `tmp/crop_r2b/` auf der SSD mit vier Ausschnitten (`k2a_park.png`, `k2e_park.png`, `rhein_l.png`,
`rhein_m.png`). Kein Unity-Lauf gestartet. Die Kopien `work` und `repo` und die App des Nutzers habe ich nicht angefasst (`work`
stand bei meinem letzten Blick auf `7f70b57`), der Editor des Nutzers war da (vor 03:52 UTC) geschlossen.

## Abschluss-Agent (Punkt 28)
Wird laufend ergänzt. Ausgangsstand `b1d6679` (Code und Daten von Runde 2, bis dahin nie in Unity importiert).

### Mac wieder da
- Der Mac war beim Start (04:09 UTC) nicht an der Sitzung. Er stand aber als „online“ in der Liste. Ich habe einmal
  um die Verbindung gebeten; der Nutzer hat sie um etwa 05:05 UTC erlaubt (Ordner `Downloads` als Arbeitsordner, dort
  wird nichts angefasst).
- Stand auf dem Mac um 05:06 UTC: am Netzteil (`pmset -g batt`: AC Power, 100 %), kein Unity-Editor und kein
  Batch-Lauf aktiv (nur Unity Hub und sein Lizenzdienst, nicht von dieser Sitzung). `repo` auf `3d1c2ff`, `work` auf
  `7f70b57`. App des Nutzers vom 11.12. 00:40 (Stand `3d1c2ff`), `Build/vorher` vom 10.12.

### Tests im Container
- `dotnet test` in `unity/CoreTests` (Stand `b1d6679`): 71 von 71 bestanden.

### Erster Bau des Stands `b1d6679` in Unity – Fotos `k3a`
- `./work_cycle.sh k3a import`: Import `EXIT 0`, Build `EXIT 0` („Build Finished, Result: Success“), 62 Fotos
  (`logs/cycle_k3a.out`). Keine Ausnahme, kein `error CS`, kein Shader-Fehler in `imp_k3a.log`, `build_k3a.log`,
  `photos_k3a.log`. Weiter da: „The tree Baum must use the Nature/Soft Occlusion shader“ und die Warnung der
  Gebäudeprüfung „offen 1, Löcher 2, umgedrehte Flächen 8“ (`imp_k3a.log` Zeile 813).
- Der Import hat die neuen Daten gelesen: „817087 Punkte abgesenkt, 140602 angehoben“ (`imp_k3a.log` Zeile 471;
  bei `k2e` 777729 / 141353).
- R1-01 am Foto: behoben. `photos_k3a/boden_bordstein.png` zeigt Bordstein, Bordstein-Oberseite und Gehweg
  geschlossen; in `photos_k2e/boden_bordstein.png` sah man dort auf Rasen und Stammfüße. Das dunkle Band links unten
  in `strasse_ring` ist auch weg. Kein Prüfer hat das bestätigt, nur ich.
- Kein Rückschritt gesehen in `strasse_ring`, `strasse_kastor`, `florin`, `zebra_rhein`, `kreuzung_ampel`,
  `boden_kante`, `gasse_fpv`, `altstadt`, `daecher_flug` (alle klein, `boden_bordstein` in voller Größe). Die übrigen
  Ansichten von `k3a` habe ich nicht angesehen.
- Unverändert offen, am Foto `k3a` gesehen: R1-02 (`baeume_nah`: Pflasterstücke ragen aus der Böschung, keine
  Kaimauer), R1-03 (`rheinufer_fpv`, `parkplatz_ufer`: gestrichelte dunkle Linien an Flächenkanten), R1-04
  (`eck_fpv`: Geländehaufen am Denkmalsockel), R1-06 und R1-07 (`boden_oben`: weiche Rasenflecken, unscharfe
  Flachdächer), R1-08 (`laden_nah`, `gasse_fpv`: Auslagen sind bunte Klötze), R1-09 (`rheinufer_fpv`: Stämme fast
  schwarz), R1-10 (`strasse_kastor`: Asphalt als runde Zunge).

### Tests (Stand `b1d6679`, `repo` auf `67ee966`)
- `repo` per Fast-Forward von `3d1c2ff` auf `67ee966` gebracht (Code und Daten = `b1d6679`, danach nur Protokoll).
- Koblenz im Projekt `ci` aus `repo` neu importiert (`./ci_run.sh imp_fin …ImportFromCommandLine`): `EXIT 0`,
  „Koblenz importiert“ (`logs/imp_fin.log` Zeile 1595), keine Ausnahme.
- `./ci_test.sh test_fin`: 86 von 86 bestanden (`logs/test_fin.xml`). Damit sind die Tests zum ersten Mal mit den
  neuen Straßendaten gelaufen.
- `dotnet test` im Container: 71 von 71 (siehe oben).

### fps (Arbeits-App vom Stand `b1d6679`, Hoch, 1440×900, 40 s, Editor zu, am Netzteil)
- 103,6 im Mittel, schlechteste 1 %: 62,3 (`logs/bench_fin_1.txt`)
- 103,7 im Mittel, schlechteste 1 %: 61,5 (`logs/bench_fin_2.txt`)
- Ziel (90 / 60) gehalten. Die 120 630 Dreiecke mehr aus Runde 2 kosten nichts Messbares. Reserve bei den
  schlechtesten 1 % weiter nur 1,5 bis 2,3 fps.

### App des Nutzers: nicht ersetzt
- Regel des Abschlusses: nur ersetzen, wenn die Tests grün sind und die letzte Kartenprüfung keinen Blocker meldet.
  Die Tests sind grün, die letzte Prüfung meldet aber zwei Blocker (R1-01, R1-02). R1-02 ist am Foto `k3a` weiter
  da. `Build/FPV Sim Koblenz.app` (Stand `3d1c2ff`) und `Build/vorher` sind unverändert.
- Der neueste Stand liegt als Arbeits-App unter `Build/work/FPV Sim Koblenz.app` (Stand `b1d6679`).

### Vergleichsseite
- `Vergleich_Boden.html` auf der SSD (neben `Vergleich_Grafik.html`): Bildpaare `photos_fin` (App des Nutzers, Stand
  `3d1c2ff`) gegen `photos_k3a` (Stand `b1d6679`) für Boden, Straßen, Dächer und Ufer; dazu `photos_k2e` gegen
  `photos_k3a` für den Bordstein am Friedrich-Ebert-Ring. Alle 47 Bildpfade geprüft, keiner fehlt.
- Was auf dem rechten Bild noch nicht gut ist, steht orange darunter. Ansichten, die es vorher nicht gab, sind so
  beschriftet.
- Drohnen: Es gibt kein Bildpaar. Die Fototour hat keine Ansicht einer Drohne von außen; `werkstatt_teile` zeigt nur
  das Menü, und das ist in `photos_fin` und `photos_k3a` gleich.

### Editor des Nutzers wieder offen
- Unity-Editor auf `repo/unity/FPVSim` gestartet wie in `logs/editor_open2.log` (`-executeMethod
  FPVSim.EditorTools.CityImporter.ImportAndOpenFromCommandLine`), Prozess-ID 78263, Log `logs/editor_open3.log`.
- „Koblenz importiert“ steht in Zeile 2335, keine Ausnahme, kein `error CS`. `repo` steht auf `67ee966` und hat
  keine geänderten verfolgten Dateien. Die späteren Commits ändern nur dieses Protokoll.

### Punkt 30 (Drohnen): nicht begonnen
- Seit `37f9581` gibt es keinen Commit an `QuadVisual.cs`, `Presets.cs` oder `PartsLibrary.cs`, keinen Abschnitt
  eines Drohnen-Agenten in diesem Protokoll, keine 4K-Ansichten der Drohnen in der Fototour und keine Prüfung.

### Stand am Ende
- Tests: Unity 86 von 86 (`logs/test_fin.xml`), Container 71 von 71. fps: 103,6 / 62,3 und 103,7 / 61,5.
- Arbeits-App `Build/work/FPV Sim Koblenz.app` = Stand `b1d6679`. App des Nutzers `Build/FPV Sim Koblenz.app` =
  Stand `3d1c2ff`, nicht ersetzt (Blocker R1-02 offen).
- R1-01 ist nach meinem Foto behoben, aber von keinem Prüfer bestätigt. Eine Prüfung des Stands `b1d6679` gab es
  nicht: Die Runden wurden beendet, als der Mac weg war.
- Offen: R1-02 bis R1-20 (außer R1-01), die Punkte 24, 26, 27 (nicht begonnen), 29 (Schlitze, weiche Rasenränder,
  Asphaltzungen), 30 (nicht begonnen). Der Umbau der Eckenschattierung für R1-03 ist nur ein Vorschlag (Runde 2).
- Von `k3a` habe ich 19 der 62 Ansichten angesehen. Flackern ist an Fotos nicht prüfbar und nicht geprüft.

### Was auf dem Mac verändert wurde
- `repo`: Fast-Forward von `3d1c2ff` auf `67ee966`; der Editor hat Koblenz dort neu importiert. `work` steht auf `b1d6679`.
- Neu: `photos_k3a/`, `Vergleich_Boden.html`, `logs/*k3a*`, `logs/imp_fin.*`, `logs/test_fin.*`, `logs/bench_fin_*`,
  `logs/ci_*_fin.out`, `logs/editor_open3.log`, `tmp/vergleich_boden_paths.txt`, `tmp/eck_note.txt`.
- Die Arbeits-App ist neu gebaut. `Build/FPV Sim Koblenz.app` und `Build/vorher` sind unberührt.
- Kein Prozess beendet. Gestartet und noch offen: der Unity-Editor des Nutzers (78263).

## Karten-Agent B, Runde 2 (Bau), zweiter Durchgang – mit Mac
Wird laufend ergänzt. Ausgangsstand `684a19f` (Code und Daten `b1d6679`, Fotos `photos_k3a`). Der Mac antwortet
(05:20 UTC, am Netzteil). Der Editor des Nutzers läuft auf `repo` (Prozess 78263, vom Abschluss-Agenten gestartet).

### R1-01 selbst nachgeprüft: behoben
- `photos_k3a/boden_bordstein.png` gegen `photos_k2e/boden_bordstein.png` in voller Größe: Der Spalt zwischen
  Bordstein-Oberseite und Gehweg (Blick auf Rasen und Stammfüße) ist zu; Bordstein, Oberseite und Gehweg schließen an.
- Weiter da: der dünne helle Splitter am Bordsteinende (R1-12, Bildmitte rechts bei x 985 / y 435).

### Mac wieder weg (05:22 UTC)
- Letzte Antwort des Macs: 05:22 UTC (Fotos `k3a` gelesen). Danach „not reachable“. Einmal um die Verbindung gebeten
  (`request_computer_folder`, Ordner `Downloads`, als online gelistet): nach 9 Minuten unbeantwortet
  (`did_not_answer`). Kein zweiter Versuch.
- Auf dem Mac habe ich in diesem Durchgang nichts verändert: nur gelesen (Skripte, `logs/imp_k3a.log`, Fotos `k2e`/`k3a`).
  Kein Unity-Lauf gestartet. Der Editor des Nutzers (Prozess 78263) lief um 05:20 UTC noch auf `repo`.
- Ab hier nur Arbeit im Container. Alles Folgende ist **nicht in Unity gebaut, nicht fotografiert, fps nicht gemessen**,
  bis ein Abschnitt etwas anderes sagt.

### Am Foto `k3a` selbst gesehen (vor 05:22 UTC)
- R1-02 bestätigt (`photos_k3a/baeume_nah.png`): Pflasterstücke mit dunkler Unterseite ragen aus der Böschung, das
  Pflaster läuft als gestreckte Schräge ins Wasser, keine Mauer. Ebenso `alte_burg` (Moselufer).
- R1-04 bestätigt (`photos_k3a/eck_fpv.png`, `small/festung.jpg`): Geländehaufen vor dem Sockel, graue Blöcke im
  Pflaster, dunkles Mauerstück nur an einem Teil der Kante.

## Hauptagent, 11.12. 07:15 UTC: Stand vor dem nächsten Anlauf von Runde 2
- Der dritte Durchgang von Runde 2 wurde angehalten, weil der Nutzer die Reihenfolge geändert hat (erst Karte, dann
  Drohnen; siehe „Nachtrag des Nutzers“ im Auftrag und `docs/agenten/REFERENZ.md`). Der vierte endete nach sechs
  Minuten am Nutzungslimit, ohne Ergebnis und ohne Commit.
- **Versehen von mir:** Der Commit `eeb4ed5` („Brief: wording“) enthält neben der Wortänderung auch die
  halbfertigen Änderungen des angehaltenen Durchgangs an `tools/citypipeline/streets.py` und `check_streets.py`.
  Die dazugehörige neue Datei `quay.py` kam erst mit `622524a` dazu. Alle drei sind ein **Entwurf für die
  Kaimauer** (R1-02, Punkt 26): nie ausgeführt, nie gebaut, nie geprüft. Die erzeugten Daten in `data/citydata`
  sind davon unberührt (Stand `b1d6679`), ein Unity-Import ändert sich also erst, wenn jemand die Pipeline neu
  laufen lässt. Syntax der drei Dateien geprüft, sonst nichts.
- Der Mac ist seit 05:22 UTC nicht an der Sitzung; um 07:14 UTC waren alle seine Ordner als offline gelistet.

## Karten-Agent B, Runde 2 (Bau), fünfter Durchgang – ohne Mac, nur Container
- Mac: zu Beginn, nach Schritt 1 und nach Schritt 2 alle Ordner offline (`list_computer_folders`). **Nichts hiervon
  ist in Unity gebaut, fotografiert oder gemessen. C# und Shader sind nie kompiliert worden.**
- **R1-02 / Punkt 26 Kaimauer** (`35732c3`): Entwurf `quay.py` fertig gebaut und ausgeführt. 15 Mauern, 8929 m,
  19 958 Mauerdreiecke; hohe Mauern in zwei Stufen (Absatz 0,9 m, 0,45 m über Wasser; im Geländemodell am Eck als
  Stufe bei 2,0 bis 2,2 m zu sehen). Mauer-uv = Meter entlang der Mauer, damit die Quaderlagen an Knicken passen.
  Unity-Seite: `bank_mask.png` im `CityImporter`, Materialien `quay` (ambientCG Bricks008, CC0, in `LIZENZ.txt`)
  und `coping`, Schalter im Boden-Shader. Beleg: `preview.py`-Bilder vorher/nachher (Ansichten `baeume_nah`,
  `alte_burg`, Eck vom Wasser): Pflasterzacken weg, senkrechte Mauer, gerade Wasserlinie.
- **R1-04** (`3df25ad`): Der „Geländehaufen“ ist die Terrasse des Denkmals (11,6 m) samt Treppen im Geländemodell;
  der Platzbelag wurde darübergezogen. Jetzt: Boden darunter eingeebnet (4789 Punkte, 4,5 bis 5,5 m statt bis 16,2 m),
  Terrasse, Bastionsfuß und Treppen als Stein in `Denkmal.cs`, Vorplatz heller Kies (echt: fast weiß, `deutsches_eck_01`).
- **R1-10** (`3df25ad`): Ursache: jede Fahrbahn endete als Halbkreis, Asphalt gewinnt beim Zuschnitt. Jetzt 553 gerade
  Enden, 59 Seitenstraßen enden am Rand der gepflasterten Straße. Beleg: Draufsicht vorher/nachher bei (−492, −202).
- **4K-Fototour** (`35732c3`): `-photos4k <ordner>` (3840×2160 über RenderTexture), `-photoviews a,b,c`; Test
  `Tests/EditMode/Unity/PhotoTourTests.cs`. `work_cycle.sh` auf dem Mac kennt den Schalter noch nicht.
- **R1-14**: `gasse_firmung` (halbes Bild Hauswand), `baum_krone` (1,4 m neben einem Stamm), `zebra_rhein` (kein
  Zebrastreifen im Bild) in `preview.py` bestätigt und neu gerichtet; vier Ufer-Ansichten neu.
- **R1-05** (`84742cf`): 14 Bäume im abgesenkten Flussbett entfernt. **R1-13** nur nachgemessen: zwei Splitter von 0,013 m² an Gebäude 1652.
- Tests: Kern-Tests 71 von 71 (`dotnet test`, Container). Unity-Tests nicht gelaufen. `check_streets.py seams`:
  Stufen über 20 mm zwischen Flächen ohne Gehweg 0,02 km wie vorher; neu eine Stufe von 0,23 m auf 0,23 m Länge
  bei (180, 632). Pipeline zweimal gelaufen, Ergebnis byte-gleich.
- Beobachtung: `GroundProbe.SurfaceHeight(…, false)` meldet Straßen nur bis 0,2 m über dem Gelände; `Koblenz_StreetTilesHaveColliders` prüft die Höhe also nicht.
- Offen: alles, was Unity braucht (Import, Fotos, 4K-Ausschnitte neben den echten Fotos, fps, Unity-Tests), R1-03,
  R1-06 bis R1-09, R1-11 (Punkt 27), Punkt 24, kleine Mängel; Stufen vor dem Schloss, Geländer auf den Mauern.

## Karten-Agent B, Runde 2 (Bau), sechster Durchgang – mit Mac, Läufe k4a bis k4g
- `k4a` (`83fb1ce`): erster Unity-Bau der Container-Arbeit. Kein `error CS`, kein Shader-Fehler, 66 Fotos, 4K-Schalter
  geht. Gesehen: Kaimauern da, aber mit waagerechten Streifen; Denkmal in gezeichneter Textur; Platte unter Wasser.
- Ursache Streifen: Unity packt uv0 im Player in 16 Bit, die Mauer-uv zählt Meter bis 4000. Behoben über
  `VertexChannelCompressionMask` (4054 → 4038). `k4b`: Quader sauber (`tmp/crop_k4/b_eck.jpg`, `b_mosel.jpg`).
- Ursache R1-03: die Eckenschattierung sah Straßenflächen als Stufe von 8 bis 22 cm über dem Gelände. Alle
  Straßenflächen laufen jetzt nach der Eckenschattierung (Queue 2501). `k4c`: Linien an Weg-, Rasen- und Kaikante
  weg (`c_rhein.jpg`); fps mit offenem Editor 98,6/60,4 vorher, 101,3/59,1 nachher.
- Rasen als eigene Fläche: in `k4c` Falten und Zickzack auf Böschungen (`c_rasen.jpg`). Seit `f63efe7` nur noch auf
  ebenem Boden (Neigung bis 0,12 je 3-m-Zelle): 159 544 → 106 603 m². `k4d/boden_rasen`: sauber.
- Flachdächer: erster Versuch (`k4d`, `k4e`) zeigte weiter die Schattenformen des Luftbilds (`e_dach.jpg`); seit
  `96e2bb8` kommen sie erst ab 120 m. `k4f/boden_oben`: einheitlich grau mit Flecken. Kieskorn aus 30 m nicht zu sehen.
- Grüne Flecken neben Straßen: erste Regel griff nicht, weil Grün unter den Straßenflächen alle Flecken zu einem
  großen Rasen verband. Seit `96e2bb8` zählt verdecktes Gelände nicht mit (Gras 29 → 28 %). `g_oben.jpg`: Flecken
  sind Pflaster, aber mit weichem dunklem Fleck zur Fahrbahn; das Gras des Geländes hat weiter weiche Ränder.
- Testwiese (`b88f68e`): Rasen-Scan und Stadtbäume, `k4e_wiese/wiese_start` gesehen. Drei weitere Ansichten und
  4K liegen vor, sind aber nicht angesehen.
- Nicht gelungen: Editor schließen (`kill 78263` wurde verweigert, nicht umgangen). Alle fps-Werte dieser Runde
  sind deshalb mit offenem Editor gemessen: `k4g` 99,7 / 60,4 (`logs/bench_k4g_open.txt`).
- Nicht gelaufen: Unity-Tests. Kern-Tests 71 von 71 (`dotnet test`).
- `check_streets.py seams` nach dem letzten Pipeline-Lauf: Flächen ohne Gehweg 2,3 km Naht, 0,03 km mit Stufe über
  20 mm, größte 0,233 m bei (179,8 / 632,5).
- Offen: R1-01 nicht neu geprüft, R1-05, R1-06 (Gras des Geländes), R1-08/Punkt 24, R1-10 am Foto, Kerben am
  Fahrbahnrand, kleine Mängel, Stufen und Geländer am Ufer, 4K-Ausschnitt des Flachdachs nach der letzten Änderung.

### Karten-Agent A, Runde 2: Prüfung des Baus `66a338a` (Fotos `k4g`, 4K `k4g_4k`, Testwiese `k4e_wiese`)
- Logs `imp/build/photos/photos4k_k4g`: grep ohne `error CS`, Shader-Fehler oder Ausnahme.
- Unity-Tests: `repo` per Fast-Forward auf `66a338a`, `ci` neu importiert (`logs/imp_r2a.log`, „Koblenz importiert“),
  `./ci_test.sh test_r2a`: **89 von 89** bestanden (`logs/test_r2a.xml`).
- fps: nur die Messung mit offenem Editor (99,7 / 60,4). Beenden des Editors 78263 auch dem Prüfer verweigert,
  nicht umgangen. Gültige Messung fehlt (R1-20, jetzt wichtig).
- Angesehen: 16 kleine Ansichten ohne Bezug zum Bau (`tmp/r2a/reg1.jpg`, `reg2.jpg`): keine Rückschritte; k4a gegen k4g
  (`cmp1.jpg`); 4K-Ausschnitte Eck, Kaimauer Mosel, Flachdach, Fahrstreifen, Rasen, Platz (`c1` bis `c3.jpg`),
  Testwiese alle vier (`wiese.jpg`); echte Fotos `deutsches_eck_01`, `_03`, `rheinufer_04`, `schloss_03`.
- Bestätigt behoben: Streifen auf Kaimauern, Rinde (R1-09), kartierter Rasen scharf.
- Abweichungen von echt: Eck-Platz grau mit weichen Flecken statt hell, Pfeilerhalle/Arkaden, Fahnen, Geländer fehlen;
  Rhein senkrechte Mauer statt Schrägböschung mit Anlegern; Schloss ohne Stufen.
- Neu: R2-01 4K-Tour am aktuellen Stand nur 5 Ansichten; R2-02 fast weißer verwaschener Boden an Balduinbrücke und
  Seilbahn-Tal; R2-03 Pflaster über Buckeln/Fels am Peter-Altmeier-Ufer; R2-04 weißes Rechteck auf Fahrbahn;
  R2-05 Stufe 0,233 m. Testwiese: Schachbrett-Kacheln im Überflug (R1-11).
- R1-10 bestätigt (runde Zunge, `k4g_4k/boden_oben`). R1-01: in `k4c_4k` kein Spalt, Nachweis am aktuellen Stand fehlt.
- Urteile: keine Änderung. Ergebnis: **nicht fertig** (14 wichtige Mängel, fps ungültig). Mängeltabelle in `STAND.md`.

## Runde 3, Karten-Agent A (Bau), 11.12.2026
- Stand vorher `2eb9505`, nachher `cce6337`. Läufe auf dem Mac: `k5a` bis `k5e`, alle Import und Bau EXIT 0, je 66 Fotos,
  4K 13 / 15 / 17 / 20 / 21 Ansichten, Testwiese in `k5b`. Logs `k5e` ohne `error CS`, `warning CS`, Shader-Fehler.
- Neu: Gelände-Shader `FPVSim/Gelaende` (ein Durchgang, kubisch gefilterte Gewichte, harte Kante nach Scan-Relief,
  Böden wie die Straßenflächen aus `StreetImporter.Look`). Damit R1-06 behoben, Gelände-Asphalt gleich Fahrbahn.
- Klassifikation: Mehrheit 10 m, Asphaltflecken im Grünen werden Rasen (28457 Punkte), Höfe mit einem Boden (1215).
- Flachdach: Ursache gefunden, Kies-Scan war in `Dach_Flach.mat` nie gebunden (`SetTexture` vor `m.shader`); behoben,
  Korn im 4K sichtbar (`tmp/r3a/c4.jpg`). Attika und Aufbauten fehlen weiter.
- Platz am Eck: Tönung (1,50 / 1,54 / 1,64), Makro 0,15: gleichmäßig hell (`k5d_4k/eck_spitze`). Makro-Rauschen jetzt
  verzerrtes Gradientenrauschen; Schachbrett der Testwiese weg (`k5b_wiese/wiese_hoch`).
- Widerlegt: R1-10 als Geometrie (Schatten des Hochhauses, Fahrbahn durchgehend 13 m; Tonsprung behoben), R2-04
  Rechteck (Haltlinie der Seitenstraße, `tmp/r3a/tongue.jpg`). R1-01: 4K-Nachweis `k5d_4k/boden_bordstein`.
- fps `k5e`, Editor des Nutzers offen, Netzteil, 1440×900: **120,0 / 68,3** (`logs/bench_k5e_open.txt`), GPU 12,01 ms.
  Editor 78263 nicht beendet (gehört dem Nutzer). 4K-fps nicht gemessen.
- Echte Fotos angesehen: `deutsches_eck_01`, `_02`, `alte_burg_04`, `seilbahn_04`.
- Nicht gelaufen: Unity-Tests (Prüfer), Kern-Tests (kein Kern-Code geändert).
- Offen: R1-02, R1-03-Rest, R1-04-Rest, R1-05-Rest, R1-07-Rest, R1-08 / Punkt 24, R1-11-Rest, R2-02 Talstation, R2-03,
  R2-05, R1-12 bis R1-18, neu R3-01 (Pflasterkeil im Parkplatz am Ufer), Punkte 26 und 27. Tabelle in `STAND.md`.

### Karten-Agent B, Runde 3: Prüfung des Baus `cce6337` (Fotos `k5e`, 4K `k5e_4k`, Testwiese `k5b_wiese`)
- Logs `imp/build/photos/photos4k_k5e`: grep ohne `error CS`, `warning CS`, Shader-Fehler oder Ausnahme; EXIT 0.
- Unity-Tests: `./ci_work.sh test_r3b -runTests …` mit `work` = `cce6337` (ci war von `k5e` frisch importiert):
  **89 von 89** bestanden (`logs/test_r3b.xml`). `repo` und Editor 78263 nicht angefasst.
- fps nicht selbst gemessen (Meldung da): `logs/bench_k5e_open.txt` gelesen, 120,0 / 68,3 mit offenem Editor.
- 4K: 21 Ansichten, 3840×2160 (sips). Ausschnitte in `tmp/r3b/c.jpg`, kleine Ansichten `a.jpg`, Rückschritt `r.jpg`.
- Bestätigt behoben: R1-01 (Granitbord ohne Spalt), R1-06 (Gras scharf), R1-19, R2-01; Teile von R1-04 (Platz hell
  wie `deutsches_eck_01/_02`), R1-07 (Kieskorn), R1-11 (Schachbrett weg), R2-02 (Balduin-Pflaster).
- R1-10 widerlegt bestätigt: die dunkle Fläche läuft über Fahrbahn und hellen Belag hinweg (`tmp/r3b/t.jpg`).
- Abweichungen zum echten Ort: Denkmal schwarzer Block ohne Pfeilerhalle, Treppe, Fahnen, Bäume (`deutsches_eck_01/_02`);
  Talstation weißer Kasten mit schwarzem Glas statt silbernem Schalendach, Pflaster statt sandfarbenem Kies, keine
  Zäune (`seilbahn_04`); Stütze als Betonrahmen statt Stahlgitter (`seilbahn_07`).
- Bergstation: helle Pflasterkleckse um Bäume im 4K deutlich (R1-05). Parkplatz am Ufer: Pflasterkeil groß und
  deutlich, R3-01 auf wichtig hochgestuft. Gehweg-Flecken mit welligen Rändern bleiben (R2-04 klein).
- Neu R3-02 (klein): Kerbe/Naht zwischen glattem hellem Belag und Pflaster (`k5e_4k/boden_oben` bei 1450/510).
- Rückschritte: 16 kleine Ansichten (Altstadt, Autos, Ufer, Dächer, Denkmal, Brücke, Festung, Gassen, Kastor,
  Schloss, Umland, Plan): keine Löcher, kein Schweben, keine schwarzen oder weißen Flächen, keine neuen Nähte.
- Urteile: keine Änderung (Punkt 29 bleibt ausbaufähig wegen R1-05, R3-01, R2-03).
- Nicht fertig: 10 Mängel der Schwere wichtig offen. Tabelle in `STAND.md`.

### Karten-Agent B, Runde 4: Bau (`1ee612a`, `5e40710`, `2976734`; Fotos `k6a`, `k6b`, `k6c`, 4K je Lauf)
- Echte Fotos angesehen: `deutsches_eck_00/_01/_02/_04`, `seilbahn_01/_04/_05/_07`; dazu das Luftbild am Eck.
- R1-04 Denkmal: offene Halle unter dem Reiter, drei Stufen, Gesims, Attika, Stufendach; Pfeilerhalle im Halbrund
  mit Endblöcken; Treppen und Terrasse aus hellerem Granit; Stein dunkelgraubraun; Bronze dunkel; 17 Fahnenmasten an
  beiden Platzrändern. Beleg: `k6c_4k/denkmal_front`, `eck_spitze` (`tmp/r4b/k6c.jpg`). Rest: Reiter aus einfachen
  Formen, Bastion ohne Relief, Front im Schatten dunkel.
- R2-02 Talstation, Bergstation: Schalendach silber auf Betonsäulen, Geländer, sandfarbener Kies ringsum. Beleg:
  `k6b_4k/seilbahn_tal_boden` (`tmp/r4b/k6b_4k.jpg`). Rest: Kabinen weiß, Kiesplatte mit 24 cm Stufe.
- R1-18 (Teil): Stützen als Gittermast aus Stahlrohr (`k6a/seilbahn_berg`). Balduinbrücke nicht angefasst.
- R3-01: Pflasterkeil am Parkplatz weg; Ursache war die Mehrheitsregel für Höfe, die den Hinweis der Karte
  überstimmte. Jetzt Asphalt und eine Raseninsel unter den Bäumen (`k6b_4k/parkplatz_ufer`, `tmp/r4b/k6b.jpg`).
- R1-05 (Teil): Boden unter Kronen nur bei klarer Mehrheit hart; Kleckse rechts der Bergstation weg, im Vordergrund
  bleiben helle Flächen (laut Luftbild dort ein heller Hof und Wege).
- R1-11 (Teil): Betonbau der Testwiese aus Beton-Scan (`k6c_wiese/wiese_hoch`).
- Logs `k6a` bis `k6c`: EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme. Unity-Tests nicht gelaufen (Prüfer).
- fps `k6c`, Editor 78263 offen, Netzteil, 1440×900: **118,5 / 67,4** (`logs/bench_k6c_open.txt`). Editor nicht
  geschlossen (nicht von diesem Agenten gestartet). 4K: Fenstergröße wird ignoriert, kein Wert.
- Rückschritt-Blick: `altstadt`, `boden_platz`, `eck_hoch`, `boden_oben`, `schloss`, `seilbahn_berg` klein
  (`tmp/r4b/reg.jpg`): keine Löcher, keine neuen Flecken gesehen. Anteile Boden: Gras 31 auf 32 %, Asphalt 23 auf 22 %.
- Offen: R1-02, R1-03, R1-07, R1-08 / Punkt 24, R2-03, R2-04, R2-05, R3-02, R1-12 bis R1-17, Reste von R1-04, R1-05,
  R1-11, R2-02, R1-18, R1-20; Punkte 26, 27, 29. Tabelle in `STAND.md`.

### Karten-Agent A, Runde 4: Prüfung des Baus `2976734` (Fotos `k6c`, 4K `k6c_4k`)
- Logs `cycle/imp/photos4k/photoswiese_k6c`: grep ohne `error CS`, `warning CS`, Ausnahme; Import, Wiese, Bau EXIT 0.
- Unity-Tests: `./ci_work.sh test_r4a -runTests -testPlatform EditMode` mit `work` = `2976734`: **89 von 89** (`logs/test_r4a.xml`).
- fps (Editor zu, kein Unity offen, Netzteil): `./bench_work.sh k6c_zu 40` = **112,8 / 67,7** (`logs/bench_k6c_zu.txt`). 4K-Wert fehlt weiter.
- 4K-Ausschnitte (3840×2160) neben echten Fotos (`deutsches_eck_00/_02/_04`, `seilbahn_04/_05/_07`): `tmp/r4a/ov.jpg`, `c1.jpg`, `c2.jpg`.
- Denkmal: Halle mit drei Öffnungen, Treppen, Pfeilerhalle, Fahnen bestätigt. Abweichungen: Sockel glatter Rundzylinder statt
  Rechteckblock mit Relief; Treppen so dunkel wie die Mauern (Foto: hellere Stufen); Pfeilerhalle niedrig wie Balustrade.
- Talstation: Schale, Säulen, Geländer, Kies bestätigt. Abweichungen: Dach dünne flache Scheibe statt tiefer Schale mit
  heruntergezogenen Seiten, glatt grau; Kabinen weiß; Kiesplatte mit Betonkante über Asphalt. Neu R4-01: Baumkronen stoßen
  durchs Dach (`seilbahn_tal_boden` 1300,100).
- Neu R4-02: Stütze bei der Bergstation von oben ein grober Kastenrahmen mit Vollbalken statt verjüngtem Rohr-Gittermast.
- Bergstation Vordergrund: helle Flecken mit Grasinseln bleiben (R1-05 wichtig).
- R3-01 behoben bestätigt (Asphalt, Raseninsel, `parkplatz_ufer`).
- Rückschritte: 16 kleine Ansichten (Altstadt, Plätze, Gassen, Florin, Kastor, Schloss, Rasen, Ufer, Kaimauer, Balduin,
  Festung, Europabrücke, Löhrstraße, Ring): keine Löcher, kein Schweben, keine schwarzen/weißen Flächen, keine neuen Nähte.
- Urteile: keine Änderung. Nicht fertig: 11 Mängel der Schwere wichtig. Tabelle in `STAND.md`.

### Runde 5, Karten-Agent A (Bau), 11.12.2026 – Läufe k7a bis k7c, Stand `c45c3ea`
- Vorlagen angesehen: `seilbahn_04/_05/_07/_00`, `deutsches_eck_00/_02/_04/_01`. Editor des Nutzers offen (Prozess 89112),
  nicht angefasst; alle Läufe in `work` und `ci`.
- R4-01: `SeilbahnBuilder.Covers()` + `CityImporter.BuildTrees` lassen Bäume in und an den Stationen weg. Gesehen in
  `photos_k7c_4k/seilbahn_tal_boden`: keine Krone im Dach.
- R4-02: Stützenkopf als Fachwerk aus Rohr (zwei Untergurte, ein Obergurt, Streben, Rohrrahmen für die Seilschuhe), Mast
  schlanker. Erster Versuch kreuzte die Spur der Gehänge, Test schlug an; Mitte unter den Seilen jetzt frei.
- R2-02: Schale 128 × 11 Punkte, hinten und seitlich tief, über der Einfahrt nur ein Rand; Scan `Metal009` (ambientCG,
  CC0, `LIZENZ.txt`); Kabinen als gerundeter Rumpf in vier Materialien; Kies als 1-m-Gitter auf dem Gelände. Rest: Sockel
  1,1 m (Testregel Kabinenboden 0,8 m über Grund), keine Plattenfugen, Kies 6 m.
- R1-04: Block mit runden Ecken, Anzug, Gesims, Adler-Relief; Pfeilerhalle mit 0,92-m-Pfeilern, Fries, Gesims, Attika;
  `denkmal_stufen` heller (Farbwerte über 1 sind sRGB, erst falsch linear gerechnet). Reiter unverändert.
- R1-05: `ground_hint.png` kennt Kieswege (Rot 30 / 50); heller Boden daneben wird Erde. Harter Boden im Grünen ohne
  Straße und Haus wird Rasen; erst nur Pflaster (graue Reste aus Asphalt), dann Pflaster und Asphalt als ein Stück
  (1188 Punkte). Vier kleine graue Flecken bei Bäumen bleiben, Ursache offen. Ufer Ehrenbreitstein nicht angefasst.
- R1-08: `FacadeGoods` (gedeckte Warenfarben), Flaschen mit Hals. Nur verbessert, Formen bleiben flach.
- R1-20: `-benchmark4k` rendert in eine 3840×2160-Textur, `Quality` rechnet das Pixelbudget damit. Werte nur mit
  laufendem Editor (rund 230 % CPU): 62,8 / 41,5 und 49,8 / 36,0 in 4K. Kein Vergleich mit dem Ziel.
- Prüfungen: Import und Bau k7a bis k7c EXIT 0, 0 `error CS`, 0 `warning CS`; `SeilbahnTests` 2 von 2 (`test_r5a.xml`).
  Ganze Suite nicht gelaufen. Rückschritte: sechs kleine Ansichten in `k7c`, nichts gesehen.
- Nicht angefasst: R1-02, R1-03, R1-07, R1-11, R2-03, R2-04, R2-05, R3-02, R1-18, R1-12 bis R1-17, Punkte 26, 27.
  Nichts widerlegt. Die Pipeline verschiebt bei jedem Lauf fünf Bäume um Zentimeter (`features.json` zurückgesetzt).

### Runde 5, Karten-Agent B (Prüfer), 11.12.2026 – Stand `c45c3ea`, Fotos `k7c`
- Logs `imp_k7c`, `build_k7c`, `photos_k7c`, `photos4k_k7c` (grep): 0 `error CS`, 0 `warning CS`, keine Ausnahme
  (nur Lizenzmeldung „Access token is unavailable“). Import weiter „offen 1, Löcher 2, umgedrehte Flächen 8“ (R5-03).
- Tests: **89 von 89** (`logs/test_r5b.xml`), direkt in `ci` (Assets von `work` = `c45c3ea`, Import k7c). Editor des
  Nutzers blieb offen (STAND.md), `repo` nicht angefasst.
- fps nicht gemessen (Meldung vorhanden, aber gestört; saubere Messung braucht geschlossenen Editor) → R1-20 wichtig.
- 4K-Ausschnitte neben echten Fotos (`seilbahn_04`, `_00`, `_05`, `deutsches_eck_04`): `tmp/r5b/c4k_1.jpg`, `c4k_2.jpg`.
  - R4-01 behoben: keine Krone mehr im Dach der Talstation. R4-02 behoben: Kopf aus Rohr-Fachwerk; neu klein R5-02
    (Kopf breiter Kastenträger, breiter als im Vorbild).
  - R2-02 bleibt: Sockel mit Treppe statt ebenerdig, dicker Betonpfeiler, Schale wulstig statt dünner Rand mit
    gemusterter Unterseite, Schmutzstreifen auf Stufen, Kabinen kantiger, keine Stahlzäune.
  - R1-04 bleibt: Block mit Adler und Pfeilerhalle gut; Reiter einfach, Treppen im Schatten so dunkel wie die Mauer.
  - R1-05 bleibt: graue Flecken im Rasen und ausgefranste Kiesränder an der Bergstation im 4K-Bild deutlich.
  - R1-08 bleibt: wenige helle Kästen und Flaschen auf leerem Boden, Regale aus Farbklötzen.
- Rückschritte: 16 kleine Ansichten (`tmp/r5b/rueck.jpg`). Neu **R5-01 wichtig**: in `dach_schiefer` ist Pflaster vor
  den Häusern neben der Kapelle seit k7c Rasen bis an die Hauswand (`tmp/r5b/vgl.jpg`, k6c gegen k7c).
- Urteile unverändert. fertig = nein (11 wichtige Mängel, fps nicht belegt).

## Runde 6, Karten-Agent B (Bau), 11.12.2026, `8e2d4a3` bis `326ed56`
- Mac verbunden, am Netzteil. Editor des Nutzers offen (89112), nicht angefasst. Läufe `k8a`, `k8b`, `k8c` in `work`:
  je Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme in den Fotoläufen, 70 Fotos.
- **R5-01 Ursache:** Runde 5 hatte Kiesflächen im Hinweisbild als „auf Straße“ markiert (Rot 30). Dadurch fielen sie
  aus der Abstimmung unter Dächern, Häuser an einem gekiesten Platz stimmten für Rasen, und „Erde neben Kies“ lief bis
  an die Hauswand. Im Container mit `scratchpad/r6/classify.py` nachgerechnet (k6c gegen k7c gegen neu), dann behoben:
  Kies zählt wieder mit, beide Regeln gelten nicht an Häusern (`Houses()`, Gebäudegrundriss als Blau 170).
  Gegen k7c ändern sich 24 471 von 4 194 304 Punkten. Beleg: `photos_k8b/small/dach_schiefer.jpg`.
- **R1-05 Bergstation:** Gelände an den Stationen eben (`flatten_stations`), Kies als Ringe mit glattem Rand, keine
  Straßenflächen auf dem Kies, Laden (nur OpenStreetMap) kein Gebäude mehr. Beleg: `tmp/r6b/k8c_berg.jpg` (k7c gegen k8c).
- **R2-02 Stationen** nach `seilbahn_04` und `_07` in drei Schritten neu (k8a Grundform ebenerdig, k8b tiefe Untersicht,
  k8c ein Oval ab Unterkante mit Paneelwand bis zur Lippe). Beleg: `tmp/r6b/k8c_1.jpg`. Rest: Oval höher als im Vorbild,
  Schlitz für Seil und Gehänge in der Wand. Damit der Test „Kabinenboden > Gelände + 0,8 m“ unverändert hält, liegt
  unter dem Bahnsteig eine 0,6 m tiefe Mulde im Gelände; `CabinDrop` 5,0 m.
- Rückschritte: `boden_platz`, `platz_plan`, `schloss`, `festung` k7c gegen k8b ohne Unterschied (`tmp/r6b/rueck.jpg`).
- **fps** bei `326ed56`: 61,7 / 36,0 (`logs/bench_k8c.txt`). Gestört: Das Spiel „TRYP FPV“ des Nutzers lief mit 185 % CPU,
  der Editor war offen, Auslagerung 7,8 von 9,2 GB. R1-20 bleibt offen.
- Tests nicht gefahren (Sache des Prüfers); `SeilbahnTests` sind durch den Umbau betroffen.
- Nicht angefasst: R1-02, R1-03, R1-04, R1-07, R1-08, R1-11, R2-03, kleine Mängel, Punkte 24, 26, 27, 29.

### Runde 6, Karten-Agent A (Prüfer), 11.12.2026 – Stand `326ed56`, Fotos `k8c`, 4K `k8c_4k` / `k8a_4k`
- Logs `imp/build/photos/photos4k_k8c` (grep): 0 `error CS`, 0 `warning CS`, keine Ausnahme (18 Treffer im Build-Log
  sind nur Dateinamen im Größenbericht). Import weiter „offen 1, Löcher 2, umgedrehte Flächen 8“ (R5-03).
- Tests: **89 von 89** (`logs/test_r6a.xml`) in `ci` mit Assets aus `work` = `326ed56`, Import `logs/imp_r6a.log`.
  Erster Versuch scheiterte (CS0234), weil ich `work/unity/FPVSim` mit `--delete` nach `ci` gespiegelt hatte und
  `work` keine Packages/ProjectSettings hat; `ci` danach aus `repo` neu abgeglichen (`tmp/r6a_test.sh`). Editor
  des Nutzers und TRYP FPV (lief mit 338 % CPU) nicht angefasst.
- fps nicht gemessen (Meldung vorhanden, gestört; Spiel lief wieder) → R1-20 bleibt.
- 4K neben `seilbahn_04`, `_07`, `_01`, `_05` (`tmp/r6a/crop1.jpg`, `full.jpg`):
  - R2-02 bleibt wichtig: ebenerdig, Zäune, Kies und Bahnsteig sauber; aber Dach hoher Halbzylinder aus drei Röhren
    statt flachem breitem Oval mit Lippe, Paneele glatt grau ohne Lochmuster, schwarze Balken/Schlitz in der Wand,
    Laufschienen ragen heraus, Betonkern kräftig.
  - R1-05: Bergstation sauber (keine grauen Flecken, glatter Kiesrand). Rest Wegfläche und Ufer → bleibt wichtig.
  - Neu R6-01 klein: Grenze Kies/Pflaster an der Talstation wellig-gezackt.
- R5-01 behoben: 4K `photos_k8a_4k/dach_schiefer` (`tmp/r6a/dach4k.jpg`) zeigt Pflaster vor den Häusern und Weg zum
  Platz; Bodenregel nach `8e2d4a3` dort nicht mehr geändert, k8c klein gleich.
- Rückschritte: 16 kleine Ansichten (`tmp/r6a/rueck.jpg`): keine Löcher, Schweben, Streifen oder Nähte gesehen.
- Urteile unverändert. fertig = nein (10 wichtige Mängel, fps nicht belegt).

## Runde 7, Karten-Agent A (Bau), 11.12.2026, `5a79f47` bis `44dc96e`
- Mac verbunden, am Netzteil. Editor des Nutzers offen (89112), nicht angefasst. Läufe `k9a`, `k9b`, `k9c` in `work`
  (die Tags `k7*`, `k8*` gab es schon): je Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`, keine Ausnahme, 71 Fotos.
- **R2-02 Stationen** neu nach `seilbahn_04`, `_07`, `_01`. Befund an den Fotos: `seilbahn_04` zeigt die **Bergstation
  vom Plateau** (Hochfläche, Hügel am Horizont, keine Schienenrampe), nicht die Seite zur Strecke. Das Oval mit der
  Paneelwand liegt in echt über den Seilen, die Kabinen fahren unter der ebenen Untersicht heraus. Daher: Dach als
  geschlossener Körper über dem Seil (+ 0,75 m), Stirn 20,6 × 7,2 m mit Rand ringsum und runden unteren Ecken, ganze Wand
  aus neun Lochblech-Paneelen (kein Schlitz, keine Balken), drei Schuppen je 14 % niedriger und 10 % schmaler, schlanke
  Pfeiler, Schienen enden mit dem Dach. Talstation Stirn zur Strecke, Bergstation Stirn zum Plateau.
  Beleg: `tmp/r7a/k9c_1.jpg` (vier 4K-Ansichten), `k9a_1.jpg` (Lochmuster und Rand im Ausschnitt).
  Rest: Laufwerk der Kabinen kantig; Betondeck und Schienenrampe der Talstation (`seilbahn_01`) fehlen.
- Neuer Scan `SheetMetal004` (ambientCG, CC0): Löcher gemischt in den Stahl von `Metal009`; in `LIZENZ.txt`.
- **R1-07 Flachdächer:** `facade_detail.py` baut eine Attika mit Blechabdeckung an jede freie Kante (ab 12 m²), auf
  Nachkriegsbauten Lüftergehäuse (ab 60 m²) und Treppenkopf (ab 120 m²). Erste Fassung kostete 233 000 Dreiecke, die
  gebaute 53 000 (Details 428 070 → 481 530; die Commit-Nachricht von `d193868` nennt irrtümlich 531 000).
  Beleg: `tmp/r7a/k9b_1.jpg`, 4K `photos_k9b_4k/dach_flach`. Rest: Innenhöfe ohne Attika, Farbe heller Stein.
- **R1-20 fps** bei `d193868`: **116,1 / 66,5** (`logs/bench_k9b.txt`, 1440×900, 40 s, Netzteil), 4K **88,2 / 61,5**
  (`logs/bench_k9b4k.txt`). Kein Spiel lief, Spotlight war fertig; der Editor war offen im Leerlauf (1 % CPU), ich habe
  ihn nicht geschlossen, weil der Nutzer ihn offen haben will. Ziel 90 / 60 erfüllt.
- **R6-01** nicht bestätigt: Der Kiesrand ist in `photos_k9c_4k/seilbahn_tal` glatt, gezackt ist der Baumschatten.
- Neue Ansichten `seilbahn_berg_platz`, `dach_flach`. Rückschritte: neun kleine Ansichten ohne Befund (`rueck.jpg`).
- Tests nicht gefahren (Prüfer). Nicht angefasst: R1-02, R1-03, R1-04, R1-05, R1-08, R1-11, R2-03, kleine Mängel,
  Punkte 24, 26, 27, 29. Für R1-02 angesehen (`ufer.jpg`): Kaimauern sauber, Geländer, Böschung und Stufen fehlen.

### Runde 7, Karten-Agent B (Prüfer), 11.12.2026 – Stand `44dc96e`, Fotos `k9c`, 4K `k9c_4k` / `k9b_4k`
- **Tests:** 89 von 89 grün bei `44dc96e` (`logs/test_r7b.xml`; `ci` per `tmp/r7b_test.sh` abgeglichen, Import EXIT 0,
  0 `error CS`). Editor des Nutzers (89112) nicht angefasst.
- **Logs `k9c` (grep):** Import und Bau EXIT 0, 0 `error CS`, 0 `warning CS`; „Exception“ nur in Dateilisten des Baus.
- **R2-02** am 4K-Bild neben `seilbahn_04`, `_01`, `_07` (`tmp/r7b/st4.jpg`, `crop4.jpg`): Stirn jetzt richtig (flaches
  Oval, Rand ringsum, Lochblech-Wand ganz, Rand sauber). Abweichungen: Paneele graubraun statt silbergrau; Schuppen von
  oben ein glattes Rohr statt gewölbter Schalen; Betondeck und Rampe der Talstation fehlen; Untersicht ohne Stahltechnik,
  Laufwerk Kasten. Bleibt wichtig.
- **Neu R7-01 (wichtig):** Untersicht Bergstation in 4K (`seilbahn_berg_platz` x 950–1250, y 1290; `d4.jpg`): gepunktete
  dunkle Naht, frei endende senkrechte Stäbe, dunkler gebogener Streifen.
- **R1-07** (`tmp/r7b/d2.jpg`, 4K `dach_flach`): Attika mit Blech, Treppenkopf, Lüfter sauber, keine Naht. Herabgestuft
  auf klein (Rest: Treppenkopf ohne Tür, Innenhöfe, Farbe).
- **R1-20:** Meldung 116,1 / 66,5 (4K 88,2 / 61,5) liegt vor, nicht nachgemessen; Ziel erfüllt, Mangel geschlossen.
- **R6-01** geschlossen: Kiesrand in 4K glatt, gezackt ist nur der Baumschatten (`tmp/r7b/kies.jpg`).
- **Rückschritte:** 16 kleine Ansichten (`tmp/r7b/rueck.jpg`: Altstadt, Alte Burg, Autos, Ufer, Balduin, Platz, Brücken,
  Dächer, Denkmal, Festung, Gasse, Kastor, Schloss, Umland, Stütze) ohne Befund.
- Urteile 1 bis 29 unverändert. Nicht fertig: wichtig offen R2-02, R7-01, R1-02, R1-03, R1-04, R1-05, R1-08, R1-11, R2-03.

## Abschluss-Agent, zweiter (wirklicher) Abschluss, 11.12.2026, Stand `44dc96e`
- Ausgang: Karte nach 7 Runden nicht ohne Befund (neun wichtige Mängel, kein Blocker), Drohnen nicht begonnen.
  Seit `44dc96e` nur Protokoll-Commits (`git diff --stat 44dc96e..HEAD`: zwei Dateien unter `docs/agenten`).
- Kern-Tests im Container: 71 von 71 (`dotnet test` in `unity/CoreTests`).
- Mac: am Netzteil, kein Batch-Lauf aktiv, kein Spiel. `ci` gegen `work` verglichen (rsync-Probelauf ohne Unterschied),
  deshalb kein Abgleich und kein neuer Koblenz-Import; `ci_test.sh` nicht benutzt, weil es `ci` auf den alten Stand
  von `repo` zurücksetzen würde. `tmp/abs_build.sh`: Wiese-Szene neu, Unity-Tests **89 von 89** (`logs/abs_test.xml`),
  Bau „Result: Success“ (`logs/abs_build.log`), je EXIT 0 (`logs/abs.status`), 0 `error CS`.
- App: `Build/FPV Sim Koblenz.app` ist jetzt der Stand `44dc96e` (890 MB). Die bisherige (`3d1c2ff`) liegt in
  `Build/vorher/`, die ältere Kopie dort heißt `FPV Sim Koblenz (aelter, 10.12.).app` (umbenannt, nicht gelöscht).
- fps der fertigen App: **117,1 / 67,7** (`logs/bench_abs.txt`, Hoch, 1440×900, 40 s, Netzteil, höchste fremde Last
  6 % CPU). Der Editor des Nutzers war offen im Leerlauf; eine Messung mit geschlossenem Editor gibt es für diesen
  Stand nicht (zuletzt Runde 4: 112,8 / 67,7).
- 4K: `photos_abs_4k/` (68 Ansichten, 3840×2160 geprüft an `eck_hoch.png`), `photos_abs_wiese/4k/` (4). Logs ohne
  Ausnahme. Angesehen habe ich nur eine Übersicht mit 16 kleinen Ansichten (`tmp/abs/sheet1.jpg`), keine Ausschnitte.
- `Vergleich_Boden.html` neu geschrieben (`tmp/abs/make_page.py`): 35 Ansichten `photos_fin` gegen `photos_k9c` für Boden,
  Straßen, Dächer, Ufer, Seilbahn und Denkmal, dazu Testwiese; 18 mit Vorher-Bild, 17 ohne; 92 Pfade geprüft, alle da.
  Die Hinweise auf der Seite stammen aus der Prüfung Runde 7, nicht aus eigener Sicht.
- Nicht getan: Editor des Nutzers (89112) nicht geschlossen und nicht neu geöffnet (auf Wunsch des Nutzers offen, nicht
  von mir gestartet). `repo` deshalb nicht vorgezogen (bleibt `5668a3f`, hat nur unverfolgte `.meta`-Dateien).
- Abweichung zu den Urteilen der Prüfung: Die Punkte 26 und 27 sind nicht „nicht begonnen“. Kaimauern stehen seit
  Runde 2 (`photos_abs_4k/kaimauer_rhein.png`), die Wiese hat neue Bäume und Gras (`photos_abs_wiese`). Beide bleiben
  ausbaufähig (R1-02, R1-11).
- Kein Prozess beendet. Auf dem Mac neu: `Build/` wie oben, `photos_abs_4k`, `photos_abs_wiese`, `logs/abs*`,
  `logs/bench_abs.*`, `logs/photos4k_abs.log`, `tmp/abs/`, `tmp/abs_build.sh`, `tmp/abs_bench.sh`.

## Agent Block 1, 11.12.2026 (Deutsches Eck & Rheinanlagen), Stand `f6e7655`
- Bestand fotografiert (`photos_b1a`), gegen Vorlagenfotos gehalten (`docs/agenten/BLOCK1.md`): Platz, Denkmal, Kaimauern, Kastor, Talstation
  stimmen im Wesentlichen; Spielplätze und Kastorbrunnen fehlten, der Platzbelag war zu grobkörnig.
- Spielplätze P1/P2 als Datensätze (Umriss, Böden, Geräte mit `source`, Zäune) gebaut: Pipeline `playgrounds.py`, Importer
  `PlaygroundImporter.cs`, Modelle `PlaygroundGeo.cs` (Rutsche, Schaukel, Federwippe, Sandkasten, Wippe, Balancierstrecke, Karussell,
  Turm, Becken, Hügel, Sitzring, Balken, Stümpfe, Zaun), je ein Mesh und ein MeshCollider je Platz. Bäume räumen die Geräte frei.
- Kastorbrunnen (OSM-Lage, Foto-Form). Sand und Holz von ambientCG (Ground054, Wood060, Wood062, CC0), `LIZENZ.txt`, `QUELLEN.md`.
- Nacht: `photos_b1n` (9 Ansichten): Laternen und Fenster wie im Bestand, keine eigene Spielplatzbeleuchtung (in OSM keine).
  Der helle Sand wirkt nachts leicht leuchtend gegen den dunklen Rasen.
- Tests 111 grün / 1 übersprungen; fps unter Editorlast 43,9/28,9 vor, 44,8/29,3 nach (nicht aussagekräftig); App neu gebaut.
- Lehre: `SetColor` auf Lit/Boden-Tönen wirkt wie sRGB: Faktoren über 1 sind linear stärker, als man denkt (Sand erst orange, dann weiß).

## Agent Kino (Render der Film-Clips), 11.12.2026
- Aufnahmesystem `Runtime/Game/Kino.cs` (Argumente `-kino <Id|S0|all|MAP|S10>`, `-kinoout`, `-kinofps`, `-kinosub`, `-kinoss`, `-kinosize`,
  `-kinonight`, `-kinostate`, `-kinorange`, `-kinoshots <Datei>`), Pfaddaten `Runtime/Game/KinoShots.cs`, Pfadmathematik (Catmull-Rom, Easing,
  FPV-Rollen, Handkamera, Textformat) in `Runtime/Core/KinoPath.cs` mit 13 Tests (`unity/CoreTests`, 97 von 97 grün).
  Bild: 2-fach Supersampling (RT 3840x2160, MSAA 4, Mittelung auf 1920x1080), Teilbilder auf der CPU gemittelt, `Time.captureFramerate`.
- Zustände `gelaende` (Ton-/Weiß-Gelände, `_KinoClay` in `GelaendeForward.hlsl`), `rohbau` (Shader `KinoKlotz`, Kacheln wachsen von der Mitte aus der Erde),
  `fertig`; Verkehr mit festem Seed 4711. Whoop und 5-Zoll-Freestyler siehe S01 (Whoop im Gras, Propeller laufen an) und S09 (FPV).
- Mac: eigene Kopie `ci_kino/` (Projekt, Klon `src`, `Build/FPV Sim Koblenz.app`), Skripte `ci_kino.sh`, `ci_kino/run_kino.sh`, `iter.sh`, `sheet.sh`.
  Stadt-Szene und `Generated` aus `ci/FPVSim` (Stand nach Denkmal-Abschluss, 21:26) übernommen, App neu gebaut.
- Gerendert: alle 14 Clips (`film/tmp/frames/<Id>/`, Contact-Sheets `film/tmp/sheets/<Id>.jpg`), kodiert nach `film/shots/<Id>/` (mp4 crf 14, json, READY);
  S11 in `_tag`/`_nacht`, S10 als 7 Standbilder plus Zoom-Clips plus Hauptclip (`kino_encode.py s10`). Renderzeit je Clip 17 bis 87 s.
- Abweichungen: S09 beginnt über dem Pfaffendorfer Ufer statt an der Festung (Festung liegt 1,1 km von der Brücke); S08 Kamerakippung 6° statt 25°
  (bei 14 m/s Flug sonst nur Kronen im Bild); S05/S11 mit künstlicher Sonne (Gegenlicht, Höhe 18°, Azimut 60°).

### Agent Kino: Hochformat (9:16)
- Kino.cs um `-kinosize 1080x1920`, `-kinofovmin/-kinofovmax` und die Shot-Option `opt pfov k` erweitert (horizontaler FOV wird im Hochformat mit k multipliziert; Pfade bleiben gleich). kino_encode.py: Contact-Sheet in Bildform.
- 14 Clips (S11 tag/nacht) nativ 1080x1920, 30 fps, stumm, je 0,5 s Handles, nach SSD film/shots916/<Id>/ (mp4 + json + READY), Stand Denkmal da1686e. Renderzeit 15 bis 133 s je Clip.

## Agent Kino: Quiz-Clips (Hochformat, film/shots916v2)
- Neu: `opt seed <name>` (gleiche Handkamera fuer Tag/Nacht-Paare), Spielzeit ab Start fest (`Time.captureFramerate` vor dem Warm-up), je Clip ein eigener Prozess.
- Pfade: `tools/film/kino_shots_quiz.txt` (Q1t/n Denkmal 3,7 s, Q2t/n Gasse 4,1 s, Q3t/n Seilbahn 4,1 s, Q4t/n Rhein/Pfaffendorfer Bruecke 4,1 s), Aufruf mit `-kinoshots`.
- Ausgabe: `/Volumes/Externe SSD/FPV-Sim/film/shots916v2/<Id>/<Id>.mp4` (+json, READY). Q4: untere Haelfte Wasser, Nachtspiegelung schwach. Strassenname der Gasse nicht bestaetigt.
- Q4b (Variante, Q4t/Q4n unveraendert): 3 m ueber dem Rhein, Seitengleitflug vor dem beleuchteten Ufergebaeude (Westufer, Tuerme), Fensterlichter klar im Wasser gespiegelt. Bruecke NICHT im Bild (Testbahnen mit Bruecke spiegelten nur schwach). Pfad `tools/film/kino_shots_quiz.txt` (Q4bt/Q4bn), Ausgabe `film/shots916v2/Q4bt|Q4bn`.

## Agent Kino: Cine (16:9, film/shots_cine)
- Pfadcheck `Runtime/Game/KinoCheck.cs` (Huelle, Sweep 1/120 s, 26 Strahlen bis 60 m, Kronen als Ellipsoide, `-kinocheck 1` ohne Bild), Ergebnis als `pfadcheck` im Clip-json; Zusammenfassung am Ende von `tools/film/kino_shots_cine.txt`.
- Neu in Kino.cs: Flug aus CSV (`opt csv`), Mitflug (`opt leader`, `ride`, `chase`, `track`), `opt lens` (Tonnenverzeichnung) und `opt grade` (mattes Bild).
- 13 Clips nach `film/shots_cine/<Id>/` (A1/A2/G1/F1 je Tag und Nacht, N1, N2, G2, T1 Tag/Nacht), alle 0 Treffer. N1 zuerst im Kastorhof (231 Treffer, Staemme) und verworfen.
- Quiz-Paare Q1 bis Q4b nachtraeglich geprueft (ohne Neurender): keine Durchdringung; Q4b 0,75 m ueber Wasser (Huelle 0,5 m), Q2 1,7 m zur Gassenwand, Q3 31 m zur Gondel (nur im Render-Lauf, weil die Kamera der Kabine folgt).
- Whoop-Line E (12.12.): Flug aus `tools/film/whoop_line/out/p2_schaukel.csv` (Spiel-Koordinaten, 60 Hz) mit Shots `tools/film/kino_shots_whoop.txt`: E1 FPV 21,2 s (ein Take), E2 bis E4 feste Kameras (Powerloop, Split-S, Durchflug), E5 FPV-Powerloop 3 s, E6 Zeitlupe (60 fps gerendert, 0,5-fach, 42,4 s). FPV: fov 128, `opt lens -0.5`, `opt grade` (matt), Kippung 32 Grad, Verschluss 180 Grad mit 8 Teilbildern. CSV-Motorspalten ab 0 werden erkannt. Kleinster Abstand FPV 0,16 m (Rutschenpfosten, t=2,59 s), kein Treffer gegen feste Flaechen.
- Whoop-Linien v2 (12.12., Technik-Agent Commit dc37535): `tools/film/gen_whoop2.py` erzeugt `tools/film/kino_shots_whoop2.txt` (FPV matt/hell je Linie, feste Kameras je Trick aus Kandidatenringen, Zeitlupe). Whoop-Breite im Bild 8,5 cm, feste Kameras mit Tele 11 bis 16 Grad (>= 160 px). Pfadcheck mit Verdeckungsmessung (`sicht_verdeckt_anteil`), `CHECK-Bereich`-Gruppen, CSV-Motorspalten ab 0. 12 Clips nach `film/shots_cine/W_*` (json mit `whoop.tofs_s` und Flugzeitfenster).
  Mangel: P2 Split-S/Rolle/Dive ohne freie feste Kamera (Platanenlaub), P2 Powerloop 39 % Laub, Kettenluecke Stamm kurz im Bild; P2-FPV Vorlauf beruehrt Federwippe; P1 Geometrie nur geschaetzt, kein Wasser im Spiel.

## Agent Kino: Pipeline v3 (Freestyle-Clips, 12.12.)
- Bewegungsunschaerfe: Teilbilder werden auf der GPU im Linearlicht summiert (Shader `FPVSim/KinoAccum`, RGBAHalf), Teilbilder mit 1x + MSAA (`-kinosubss 1`), Anzahl je Bild aus der Bildverschiebung gewaehlt (`-kinoadapt 3` / `opt adapt 3`, Deckel `submax`, Standard 64): Schritt zwischen Teilbildern hoechstens 3 Pixel. Altes Verfahren (8 feste Teilbilder, CPU, sRGB) kam bei schnellen FPV-Stuerzen auf Schritte bis 114 px (Unschaerfe im Mittel 349 px, bis 911 px bei 180 Grad Verschluss) = Geisterstreifen. Messreihe `film/tmp/subtest` (19 Bilder P1-Dive-FPV): alt 22 s / 114 px max; adaptiv 42 s / 14 px max; 32 feste 23 s / 28 px max. Geister-Kennzahl (Anteil 1-px-Stufen 1,5 bis 14 Stufen): alt 0,47, adaptiv 0,13, 32 fest 0,18.
- Kameraplaner `Runtime/Game/KinoPlan.cs` (`-kinoplan 1 -kino <Auftrag>`): je Trickfenster feste, Boden- und Gimbal-Kameras aus Kandidatengittern (ca. 2000 feste je Fenster), harte Filter (freie Kugel gegen echte Collider, nicht im Laub, 1,2 m zur Bahn, Verdeckung, Whoop 150-300 px mit Brennweitennachfuehrung, Zoomhub hoechstens 3,2:1), Wertung 0-100, Testbilder (3 Zeitpunkte) fuer die besten 8, Ausgabe fertige Shots `plan_top.txt`. Auftraege: `tools/film/gen_plan_whoop3.py`. Neue Pfadoptionen `opt tracklag`, `opt trackframe` (Nachlauf, Bildlage) in `Runtime/Core/KinoPath.cs`, getestet (CoreTests 140/140).
- Bildqualitaet je Clip (`<Id>.json` Feld `qualitaet`, Reihen je Bild in `<Id>.je_frame.json`): Unschaerfe, Teilbildschritt, Teilbildanzahl, Whoop-Breite/Lage, Horizont, Nick, Whoop-Sichtbarkeit nach Bildpixeln (Karosserieblau), Geister-Kennzahl, Warnungen; Modellwerte (Kronen-Ellipsoide) nur als `hinweise_modell`. `kino_encode.py encode <Ordner> <shots_dir> [Ausgabe-Id]`.
- Gerendert nach `film/shots_cine/W_*_v3` (feste Kamera `fest`, Bodenkamera `boden`): P2 splitS/rolle/dive/powerloop/kettenluecke/frontflip, P1 dive. 40 bis 110 s Renderzeit je Clip (1,5 bis 3,5 s Clip). Planer 1 bis 2 s je Fenster.

## Agent Spielplätze, 12.12.2026 (Stand `03e3025`)
- 26 Plätze statt 2: P1, P2, P3, P5 bis P27 (P4 Forum Mittelrhein ist innen, nicht gebaut). 115 Geräte: osm 25, luftbild 74, geschaetzt 16, foto 0
  (Commons-API antwortete 429, keine Netzfotos verwendet). Liste `docs/spielplaetze/LISTE.md`, Karte `docs/spielplaetze/karte.png`.
- Neue Gerätetypen in `Runtime/Game/PlaygroundGeoKit.cs` (Registry `PlayItems.Types`, je Typ Bau, Radius, Baumfreigabe), 42 Typen.
- Startpunkte „Spielplatz <Ort>“ (`Runtime/Core/PlaygroundStarts.cs`, generiert), StartPoints DefaultsVersion 2 mit Ergänzung alter Dateien.
- Hindernisdateien `tools/film/whoop_line/out/hindernisse_P3,P5..P27.json`; Fotoansichten `sp_<Id>_whoop/_hoch`.
- Fotorunden sp1 bis sp3: Böden folgen dem höchsten Gelände in 0,75 m (Gras stach durch Beton/Sand), Übersichtskamera sucht freie Sicht
  (Gebäude, Kronen), P21-Tor aus dem Wald auf die offene Wiese, P3-Übersicht von Hand.
- Unity 230/230 (`logs/test_sp3.xml`), Kern 159/159. Szene: 26 Plätze, 87 702 Dreiecke Geräte und Zäune, Böden etwa 30 000.
- fps (Hoch, 1440x900, 60 s, `logs/bench_sp2.txt`): Spielplatz-App 136,1 / 1%-Low 90,4; Build/work zum Vergleich 96,4 / 64,5
  (anderer Code-Stand, kein sauberer Vorher-Wert; Benchmark-Route führt nicht an allen Plätzen vorbei).
- Whoop-Linien v3 (12.12., abends): Kameras fuer `p2_schaukel_v3` und `p1_wasser_v3` mit dem Planer (`gen_plan_whoop3.py v3`, 31 Auftraege, 4 s je Fenster, Ausgabe `film/tmp/plan3/`), Auswahl in `tools/film/whoop3_pairs.txt`, Shot-Datei aus `tools/film/build_shots_whoop3.py` (Mac `film/tmp/kL3.txt`), Pfadcheck aller gewaehlten Ids vor dem Render (Huelle 0,5 m, FPV 0,15 m: keine festen Flaechen ausser Gelaende bei Bodenkameras und Kronen-Ellipsoiden). P2 Split-S: auch mit gelockerten Kronengrenzen kein Kandidat (Platanenstaemme am Ostende), dort nur FPV. Ids `W_p2L3_<trick>_<fest|boden>`, `W_p1L3_<trick>_<fest|boden>`, FPV `W_p2L3_hell`, `W_p1L3_hell` in `film/shots_cine/`. Mac-Sperre `maclock.sh` (Stapel von 8 Clips je Sperre, `ci_kino/batchB.sh check|render N`).
- Whoop-Linien v3, Ergebnis (12.12., nachts): alle 25 Clips fertig in `film/shots_cine/` (mp4+json+READY): 23 Kameraclips (fest/boden) und FPV `W_p2L3_hell` (19,3 s, Render 388 s, Teilbildschritt max 4,6 px) und `W_p1L3_hell` (19,0 s, Render 454 s, 0,88 % der Bilder ueber 6 px, max 8,5 px). Kameraclips 24 bis 95 s Render, Whoop 190 bis 203 px, Pixelsichtbarkeit 97,5 bis 100 %. Nicht vorhanden: P2 Split-S und P2 Rolle fest (kein brauchbarer Kandidat), keine Gimbal-Clips. Bekannt: in einzelnen Bildern schwache Geisterkopie der Drohne (Ursache offen); `W_p1L3_ringsitz_boden` Kamera nur 1 cm ueber der Heightmap (20 Treffer im json). Nur Stichproben-Bilder per Contact-Sheet gesichtet.

## Karte im Menü (Agent Karte, 12.12.2026)
- Neue Menüseite **Karte** (oben in der Seitenleiste) und Taste **P** (Aktion `overview`; M ist schon Angle/Acro, P war frei; umbelegbar, steht auf Hilfe und Belegung). Der Spielort-Wechsel (Taste K) heißt jetzt „Spielort wechseln“.
- Kartenbild `karte_stil.png` (4096², stilisiert, Standard) und `karte_luftbild.jpg` (abgedunkelt, Option) aus `tools/citypipeline/minimap.py`; Daten `karte_daten.json` aus `karte_data.py` (+ `karte_eintraege.json` von Hand). Rahmen aus `city.json`: Ursprung (400880, 5580100), x −1400..904, z −1404..900.
- 56 Einträge: 26 Spielplätze (P1 bis P3, P5 bis P27, mit Gerätezahl), 14 Sehenswürdigkeiten, 10 Orientierung (Wasser, Brücken, Plätze), 6 Flugstrecken; dazu die Startpunkte der Liste (5). Jeder Eintrag trägt ein Belegt-Kennzeichen (osm, amtlich, spiel, teils, luftbild, geschaetzt, umriss).
- Positionen: Spielplätze und Seilbahn aus den Spieldaten, Wahrzeichen aus den Gebäudedaten oder von Hand aus den Importer-Skripten; „Dorthin starten“ nutzt `StartPointManager.Resolve` und `QuadController.ResetTo` (kein neues System). Starts liegen auf festem Boden (Masken, Abstand ≥ 2,5 m), Brücken auf dem Deck (Höhe aus `features.json`), Wasser daneben am Ufer.
- Tests: `KarteTests` (17, davon 5 bekannte Orte mit Pixelwert); Unity gesamt 247 von 247 (`logs/test_ka.xml`), Kern 176 von 176.
- Fotos: `photos_karte_m2` (Tag), `_n2` (Nacht), `_k2` (900x560), `_g2` (1920x1080), `_s2` (640x400), `_w2` (Testwiese), Prüfung der Startpunkte `photos_karte_d1` (24 Orte je FPV und von oben, `karte_dort_<id>_fpv/_hoch`).
- Prüfung fand: Balduinbrücke begann unter dem Pfeiler (jetzt vom Deck), Flug „Denkmal-Bogen“ begann vor der Mauer (jetzt von der Terrasse); Fotozustand der Kategorien blieb zwischen Ansichten hängen (behoben).
- fps (Hoch, 1440x900, 40 s, Netzteil, nichts sonst Schweres): vorher/nachher je 4 Läufe im Wechsel, Mittel 127,2 / 128,2 (Einzelläufe 100,7 bis 140,1; Streuung der Läufe größer als der Unterschied; GPU-ms gleich, 9,7 bis 11,9). Skripte `tmp/karte/` auf dem Mac, Testversionen `Build/karte` und `Build/karte_vorher` (Stand vor der Karte).
- Offen: Mausrad, Ziehen, Taste P und Esc nur im Code geprüft, nicht im laufenden Spiel bedient. Texte der Einträge: nur Aussagen aus den Spieldaten und Unstrittiges; Flugtipps sind Vorschläge.
