# Aufteilung der Karte in 16 Blöcke (Entwurf, wartet auf Freigabe)

Bild: `aufteilung.jpg` (Norden oben). Die Grenzen liegen auf dem Raster der Kartenkacheln (256 m), damit ein Block
einzeln neu gebaut werden kann. Lokale Koordinaten in Metern: Ursprung nahe Deutsches Eck, x nach Osten, z nach Norden.

| Nr | Block | Bereich x / z (m) | Gebäude | Spielplätze | Inhalt |
|---|---|---|---|---|---|
| 1 | Deutsches Eck & Rheinanlagen | -376..136 / -380..132 | 70 | P1, P2 | Denkmal, Kastor, Deutschherrenhaus, Seilbahn-Talstation, Rheinanlagen |
| 2 | Altstadt Mitte | -888..-376 / -892..-380 | 500 | P3, P4 | Am Plan, Liebfrauenkirche, Jesuitenplatz, Zentralplatz, Forum |
| 3 | Altstadt Nord | -888..-376 / -380..132 | 295 | – | Florinsmarkt, Alte Burg, Münzplatz, Moselufer |
| 4 | Schloss & Pfaffendorfer Brücke | -632..136 / -1404..-892 | 31 + Schloss | P5 | Kurfürstliches Schloss, Schlossgarten, Rhein-Mosel-Halle, Brücke |
| 5 | Görresplatz & Rheinufer Altstadt | -376..136 / -892..-380 | 75 | – | Görresplatz, Konrad-Adenauer-Ufer, Schulen |
| 6 | Schlossstraße West | -888..-632 / -1404..-892 | 272 | – | Schlossstraße, Theater-Umfeld |
| 7 | Löhr-Center & Löhrstraße | -1400..-888 / -892..-380 | 215 | – | Löhr-Center, Löhrrondell, Bahn |
| 8 | Südliche Vorstadt | -1400..-888 / -1404..-892 | 305 | – | Wohnviertel, Autobahnauffahrten |
| 9 | Moselbrücken West | -1400..-888 / -380..132 | 86 | – | Balduinbrücke, Eisenbahnbrücke, Autobahnbrücke, Moselufer |
| 10 | Neuendorf & Handelshafen | -888..-376 / 132..900 | 568 | P6, P7 | Handelshafen, Neuendorf, Sportplatz |
| 11 | Moselweiß | -1400..-888 / 132..900 | 298 | P8–P11 | Wohnviertel, Bahn, Moselweißer Spielplätze |
| 12 | Rheinufer Nord / Lützel | -376..136 / 132..900 | 296 | – | Uferpark, Campingplatz, Kleingärten |
| 13 | Festung Ehrenbreitstein West | 136..904 / -380..132 | 116 | P12 | Festungsaufzug, Schlosshof, Bastionen |
| 14 | Ehrenbreitstein Ort & Talstation | 136..904 / -892..-380 | 537 | P13–P15 | Ort am Rhein, Talstation Festungsaufzug, Hänge |
| 15 | Luisenturm / Asterstein | 136..904 / -1404..-892 | 119 | P16–P18 | Hanglage, Am Luisenturm, Lindenallee |
| 16 | Festungsplateau & -park | 136..904 / 132..900 | 45 | – | Festungspark, Plateau, Wald |

## Spielplätze (alle in OpenStreetMap als `leisure=playground` erfasst, innerhalb der Karte)
| Nr | Ort | Fläche | Was OSM zusätzlich weiß |
|---|---|---|---|
| P1 | Wasserspielplatz am Deutschen Eck (Esther-Bejarano-Straße) | 1116 m² | Pflasterbelag, Stadt Koblenz |
| P2 | Peter-Altmeier-Ufer | 1454 m² | 4 Geräte: Leiter, Rutsche, Balancier, Federbrett |
| P3 | Spielzone auf dem Zentralplatz | 2 Teilflächen | Kunstrasen |
| P4 | Forum Mittelrhein | Punkt | öffentlich |
| P5 | Schloss / Neustadt | 505 m² | – |
| P6 | Neuendorfer Straße | 1650 m² | – |
| P7 | Brenderweg | 615 m² | – |
| P8 | Douquéstraße | 655 m² | – |
| P9 | Douquéstraße (klein) | 125 m² | – |
| P10 | An der Ringmauer | 2799 m² | – |
| P11 | Weinbergstraße | Punkt | privat |
| P12 | Felsenweg (Festung) | 1432 m² | 2 Geräte; nur für Kunden |
| P13 | Trottgasse | 113 m² | – |
| P14 | Rheinsteigufer | 296 m² | Sand |
| P15 | Vor dem Sauerwassertor | 2850 m² | – |
| P16 | Am Luisenturm (West) | 2265 m² | – |
| P17 | Am Luisenturm (Ost) | 4140 m² | – |
| P18 | Lindenallee | 697 m² | – |

Geräte sind in OpenStreetMap nur an P2 und P12 einzeln erfasst. Für alle anderen lese ich Lage und Art der Geräte
aus dem Luftbild (25 cm pro Pixel, Sandkästen, Rutschenschatten, Zäune sind sichtbar) und aus freien Fotos zum Ansehen.
Im Spiel kennzeichne ich pro Gerät, ob es belegt (OSM / Luftbild / Foto) oder geschätzt ist.

## Ablauf pro Block
1. Vorlagen: freie Fotos des Ortes (nur zum Ansehen), Luftbild, OSM-Daten. Mängelliste des Blocks.
2. Gebäude: Fassaden, Dächer, Brandwände, Läden und Wahrzeichen nach den Vorlagen.
3. Straßen und Plätze: Pflastermuster, Bordsteine, Markierungen, Mobiliar nach OSM.
4. Spielplätze: echte Umrisse, Fallschutz, Zäune, Bänke, Bäume und die Geräte (Rutschen, Schaukeln, Klettergerüste,
   Wippen, Sandkästen, Karussells) mit Collidern. Enge Lücken, Türme und Tunnel sind für Whoops gedacht.
5. Nachtlook: Laternen, beleuchtete Fenster, Spiegelungen.
6. Prüfung: Fotos Tag und Nacht (auch 4K), Tests, fps (Ziel: im Mittel mindestens 90, schlechteste 1 % mindestens 60).
7. Freigabe durch dich anhand der Fotos, dann der nächste Block. Pro Block ein eigener Commit.
