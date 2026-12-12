# Spielplätze im Spiel

Erzeugt von `tools/citypipeline/playgrounds_list.py` aus `data/citydata/playgrounds.json` (Pipeline `playgrounds.py`,
Angaben je Platz in `playgrounds_spec.json`). Karte: `karte.png`. Kartendaten © OpenStreetMap-Mitwirkende (ODbL),
Luftbild LVermGeo RLP (DOP 20 cm, 2025, und `ortho.jpg`).

Quellen je Gerät: **o** = OpenStreetMap (Lage und Art), **l** = Luftbild (Lage, Form; die Art ist eine Deutung),
**f** = freies Foto, **g** = geschätzt. Die Zahl hinter dem Kürzel ist die Anzahl. Die Form jedes Geräts ist unser
Modell (`Runtime/Game/PlaygroundGeo.cs`, `PlaygroundGeoKit.cs`), Maße nach üblichen Geräten.

| Nr | Name | OSM | Fläche m² | Geräte (Quelle) | Untergrund | Startpunkt (x, z, Blick) | geschätzt / Hinweis |
|---|---|---|---|---|---|---|---|
| P1 | Wasserspielplatz am deutschen Eck | way/4745759 | 1116 | 1 Becken (l1); 1 Ringsitz (l1); 4 Sandbeet (l4); 4 Holzstamm (l4); 1 Rutsche (l1); 2 Pfosten (l2); 26 Stumpf (l26) | Sand 557, Pflaster 528, EPDM 30 | -196.5, -140.1, 150° | – |
| P2 | Spielplatz Peter-Altmeier-Ufer | way/75535807 | 1454 | 1 Federwippe (o1); 1 Sandkasten (o1); 1 Schaukel (o1); 1 Rutsche (o1) | Erde 1312, Sand 142 | -376.9, -213.0, 198° | Boden geschätzt: Erde, Sand; Richtung geschätzt bei 4; Zaun 1 Stück (staketen) |
| P3 | Spielplatz Zentralplatz (Spielzone) | relation/19789302 | 307 | 6 Balancierbalken (o6); 2 Federbrett (o2) | Kunstrasen 307 | -683.8, -663.1, 276° | Richtung geschätzt bei 8 |
| P5 | Spielplatz Schloss / Neustadt | way/151702462 | 505 | 2 Sonnensegel (l2); 1 Bodentrampolin (l1); 1 Kletterkuppel (l1) | Gummi rot 505 | -454.0, -902.8, 354° | – |
| P6 | Spielplatz Neuendorfer Straße | way/1275202719 | 1650 | 1 Rutsche (l1); 5 Stumpf (l5); 1 Balancierbalken (l1); 2 Federwippe (l2) | Rasen 1155, Sand 494 | -645.4, 140.3, 265° | Richtung geschätzt bei 2; Zaun 3 Stück (staketen) |
| P7 | Spielplatz Brenderweg | way/1225121546 | 615 | 1 Schaukel (g1); 1 Sandkasten (g1) | Erde 505, Sand 110 | -610.8, 343.3, 64° | Geräte geschätzt: Sandkasten, Schaukel; Boden geschätzt: Erde, Sand; Richtung geschätzt bei 2 |
| P8 | Spielplatz Douquéstraße | way/34967497 | 655 | 1 Spielkombination (l1); 1 Federwippe (l1) | Erde 564, Sand 92 | -997.7, 320.5, 106° | Boden geschätzt: Erde; Richtung geschätzt bei 2 |
| P9 | Spielplatz Douquéstraße (klein) | way/131684602 | 125 | 1 Sandkasten (l1); 1 Spielhaus (l1) | Sand 125 | -902.6, 375.7, 116° | Richtung geschätzt bei 1 |
| P10 | Spielplatz An der Ringmauer | way/618196492 | 1832 | 1 Federwippe (l1); 1 Schaukel (g1) | Erde 1749, Sand 83 | -1381.1, 331.5, 350° | Geräte geschätzt: Schaukel; Boden geschätzt: Erde; part west of the map edge (x < -1399) left out; Richtung geschätzt bei 2; Zaun 1 Stück (staketen) |
| P11 | Spielplatz Weinbergstraße (Schulhof) | node/5843392225 | 229 | 1 Klettergerüst (l1) | Rasen 229 | -1337.9, 296.0, 176° | – |
| P12 | Spielplatz Felsenweg (Festung) | way/1325597663 | 1432 | 1 Rutsche (o1); 2 Tischtennis (o2); 1 Sandkasten (o1); 1 Spielhaus (o1); 1 Federwippe (l1); 1 Wippe (l1) | Pflaster 1391, EPDM 28, Gummi rot 12 | 496.1, -126.8, 286° | Richtung geschätzt bei 4 |
| P13 | Spielplatz Trottgasse | way/1274251263 | 113 | 1 Rutsche (l1); 2 Bank (l2) | Fallschutz dunkel 113 | 310.3, -482.0, 190° | – |
| P14 | Spielplatz Rheinsteigufer | way/116002688 | 296 | 1 Karussell (l1); 2 Federwippe (l2) | Erde 190, Sand 106 | 216.1, -671.9, 197° | Boden geschätzt: Erde; Richtung geschätzt bei 2; Zaun 2 Stück (staketen) |
| P15 | Spielplatz Vor dem Sauerwassertor | way/404288704 | 2850 | 1 Schaukel (g1); 1 Spielkombination (g1); 1 Sandkasten (g1); 2 Federwippe (g2) | Erde 2676, Sand 173 | 619.6, -369.2, 192° | Geräte geschätzt: Federwippe, Sandkasten, Schaukel, Spielkombination; Boden geschätzt: Erde, Sand; Richtung geschätzt bei 5 |
| P16 | Spielplatz Am Luisenturm (West) | way/1533257895 | 2265 | 1 Spielkombination (l1); 1 Balancierbalken (l1); 1 Schaukel (l1); 1 Federwippe (l1) | Rasen 2121, Sand 144 | 738.6, -883.2, 106° | Richtung geschätzt bei 2 |
| P17 | Spielplatz Am Luisenturm (Ost) | way/1533270311 | 2686 | 1 Spielkombination (l1) | Rasen 2338, Sand 226, Erde 122 | 848.1, -890.0, 13° | part east of the map edge (x > 903) left out; Richtung geschätzt bei 1 |
| P18 | Spielplatz Lindenallee | way/90245691 | 697 | 1 Sandkasten (l1); 1 Rutsche (l1); 1 Bank (l1) | Erde 603, Sand 94 | 808.6, -1324.8, 147° | Boden geschätzt: Sand; Richtung geschätzt bei 1; Zaun 3 Stück (staketen) |
| P19 | Spielplatz Grillwiese Neuendorf | node/6433988080 | 488 | 1 Wippe (l1) | Sand 488 | 157.5, 723.5, 360° | – |
| P20 | Skaterpark | way/151702636 | 654 | 2 Quarterpipe (g2); 1 Funbox (g1); 1 Rail (g1) | Beton 654 | -487.3, -1007.9, 193° | Geräte geschätzt: Funbox, Quarterpipe, Rail |
| P21 | Bolzplatz Neuendorf | way/1135258285 | 1272 | 2 Tor (g2) | Rasen 1272 | -247.6, 456.1, 42° | Geräte geschätzt: Tor; Richtung geschätzt bei 2 |
| P22 | Basketballplatz Lützel | way/286641158 | 422 | 2 Basketballkorb (o2) | Asphalt 422 | -1327.6, -848.5, 350° | – |
| P23 | Calisthenics-Anlage Asterstein | way/1473525433 | 85 | 1 Calisthenics (o1) | Gummi rot 85 | 714.5, -1349.7, 219° | – |
| P24 | Bolzplatz Weinbergstraße | way/1055101236 | 586 | 2 Tor (g2) | Tartan 586 | -1349.6, 239.8, 95° | Geräte geschätzt: Tor; Richtung geschätzt bei 2; Zaun 1 Stück (stabmatte) |
| P25 | Spielpunkte Löhrrondell | node/13536209062 | 353 | 1 Klangspiel (o1); 2 Sprechrohr (o2) | Erde 353 | -1021.8, -788.9, 198° | Boden geschätzt: Erde; Richtung geschätzt bei 3 |
| P26 | Basketballkorb Neuendorfer Straße | node/11361168506 | 64 | 1 Basketballkorb (o1) | Asphalt 64 | -596.6, 397.5, 167° | Boden geschätzt: Asphalt; Richtung geschätzt bei 1 |
| P27 | Tischtennis Rheinanlagen | node/12688346200 | 49 | 1 Tischtennis (o1) | Pflaster 49 | -292.0, -227.9, 309° | Boden geschätzt: Pflaster; Richtung geschätzt bei 1 |

**Summe:** 26 Plätze, 116 Geräte: 31 Stumpf, 11 Federwippe, 8 Balancierbalken, 6 Rutsche, 6 Sandkasten, 5 Schaukel, 4 Sandbeet, 4 Holzstamm, 4 Spielkombination, 4 Tor, 3 Tischtennis, 3 Bank, 3 Basketballkorb, 2 Pfosten, 2 Federbrett, 2 Sonnensegel, 2 Spielhaus, 2 Wippe, 2 Quarterpipe, 2 Sprechrohr, 1 Becken, 1 Ringsitz, 1 Bodentrampolin, 1 Kletterkuppel, 1 Klettergerüst, 1 Karussell, 1 Funbox, 1 Rail, 1 Calisthenics, 1 Klangspiel.
Quellen der Geräte: osm 25, luftbild 75, foto 0, geschaetzt 16.

Nicht gebaut: P4 Forum Mittelrhein (Spielecke im Untergeschoss des Einkaufszentrums, `level=-1`, innen);
die Trittpfosten an der Löhrstraße (zwei OSM-Punkte, zu klein), der Fitnessparcours am Kartenrand (nichts zu sehen),
Vereinssportplätze, Bouleplätze, Schulhöfe ohne Spielgeräte und die vielen verkehrsberuhigten Straßen (`living_street`).

Startpunkte: Name wie in der Spalte Name (Plätze, die kein Spielplatz sind, behalten ihren Namen); 0,3 m über dem Boden,
Blick auf die Mitte der Geräte. P1 behält seinen bisherigen Startpunkt „Spielplatz Wasserspielplatz“.
Fotoansichten `sp_<Nr>_whoop` (0,8 m) und `sp_<Nr>_hoch` (schräg von oben) in `PhotoTour.cs`;
Hindernisdateien `tools/film/whoop_line/out/hindernisse_<Nr>.json`.
