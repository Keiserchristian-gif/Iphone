# Air65 II: Messung nach den Produktbildern

Die drei Produktbilder des Nutzers dienen nur zum Ansehen und Ausmessen (nicht im Repo, keine Textur, nichts Beschriftetes
uebernommen). Massstab: Ringabstand (Mittelpunkt zu Mittelpunkt benachbarter Ringe) = 46 mm (65 mm Motordiagonale / 1,414),
bei Bild 1 gegengeprueft: Nabe-zu-Nabe Ost-West 715 px = 65 mm -> 11,0 px/mm.

## Bild 1 (Draufsicht schraeg, weisser Grund, 1320 x 1149 px)

| Groesse | Bild (px) | mm | im Modell |
|---|---|---|---|
| Ring Aussendurchmesser (links, West) | 404 | 36,7 | 36,0 (ringOut 18 mm) |
| Wandstaerke Ring (gemessen am blauen Band) | 9 bis 12 | 0,8 bis 1,1 | 0,9 |
| Motor Nabe zu Nabe (Diagonale) | 715 | 65 | 65 (MotorXZ 23/23 mm) |
| Platine (dunkel, Kante in Bild) | ca. 300 zwischen Schraubenmitten | ca. 27 | 26 mm Quadrat, um 45 Grad gedreht |
| Antenne: Huelse (dick) Durchmesser | ca. 30 | ca. 2,7 | 3,0 |
| Antenne Laenge sichtbar (Bildebene) | 330 x 217 diagonal | ca. 32 (Schraegsicht) | 30 |
| Ringfarbe, Mittel RGB auf Weiss | (164, 194, 214) | | Flat (0,62 0,82 0,98) bei Alpha 0,58 |
| Kanzel (grau-weiss), Mittel RGB | (208, 208, 209) | | Flat (0,88 0,89 0,90) Alpha 0,86 |
| Drohne Bildbreite (Ringe aussen) | 1154 | 101 (um 45 Grad gedreht) | |

Aufbau: Ringe liegen in 2 x 2 Anordnung, die Drohne steht im Bild um 45 Grad gedreht (Ringe N/O/S/W), Frontlinse zeigt
links unten zum Betrachter, die Antenne lehnt nach hinten rechts oben. Die Platine ist um 45 Grad zum Rahmen gedreht (Ecken zeigen nach
vorn, hinten, links, rechts); von jeder Platinenkante geht ein Bund aus drei dicken schwarzen Kabeln zu einem Motor. Die Kanzel ist ein
Stueck aus milchig-weissem TPU: runde Kameraschale vorn, zwei gebogene Fluegel um die vorderen Kanten, ein Band um die Hinterkante und
ein Auge fuer die Antenne.

## Bild 3 (schraeg mit Akku, 1320 x 1027 px)

| Groesse | Bild (px) | mm | im Modell |
|---|---|---|---|
| Ringabstand (Mitte-Mitte, vorn-hinten) | ca. 440 | 46 (Massstab) | 46 |
| Akku Gruenkoerper Laenge | ca. 560 | ca. 57 | packL aus 8,2 g Akku: 62 mm Gesamt, Gruen 58 |
| Akku Endklotz schwarz (hinten) | ca. 60 | ca. 6 | 6,8 |
| Akku Breite | ca. 95 | ca. 9,5 | 10 |
| Akku Dicke | geschaetzt (Schraegsicht) | ca. 5 bis 6 | 5,6 |
| Halterahmen Akku | hellblauer TPU-Buegel mit Kreuz | | Bügel + Kreuz, 4,4 mm breit |
| Stecker | weiss, unter dem hinteren Ende | | weisser Block 6,8 x 4,4 x 7,2 mm |

Akkumuster: schwarz mit neongruen/gelbem Diagonalmuster; im Modell als abstrakte gruene Flaeche mit schraegen schwarzen und gelben
Streifen (keine Schrift, kein Logo).

## Bild 2 (Freestyle, zwei Ansichten + Motor/Propeller)

Props: GF1219S Dreiblatt, hell-durchsichtig, breite Blaetter (groesste Sehne ca. 9 mm bei 31 mm Durchmesser), kleine durchsichtige
Birnennabe. Motor: 0702, silbrig mit blauem Fuss, drei Schrauben im Fuss. Ring-Innendurchmesser ca. 1,1 x Propdurchmesser (34,2 mm
innen bei 31 mm Prop).

## Messverfahren (Vergleich Render gegen Referenz)

* `drohne_air65_ref1` (wie Bild 1), `ref2` (wie Bild 2), `ref3` (wie Bild 3): das Modell allein auf weissem Hintergrund,
  Telebrennweite wie auf den Produktbildern (Kameraabstand 0,21 m, 36 Grad horizontal), siehe PhotoTour.cs (`plain`).
* Auswertung mit Python (PIL, numpy): Farbmasken (Ring blau, Kanzel weiss, Akku gruen, Platine schwarz), Silhouetten auf die Bounding Box
  normiert, IoU Referenz gegen Render, Overlays (Kanten der Referenz rot ueber dem Render). Ergebnisse siehe unten bzw. im Schlussbericht.

## Ergebnis des Vergleichs (Stand der Messlaeufe r2 bis f1)

Bildbasis: Von den Produktbildern 1 und 3 wurden Farbmasken (Ring blau, weiss/grau fuer Kanzel und Props, schwarz, Akku gruen/gelb) mit
einer festen Schwellwert-Klassifikation erzeugt und auf 280 px Breite gebracht; auf der SSD liegen nur diese Masken
(`/Volumes/Externe SSD/FPV-Sim/tmp/ref_air65/ref1_m.png`, `ref3_m.png`), nicht die Bilder selbst. Das Modell wird vor weissem Grund mit
derselben Klassifikation ausgewertet (Skript `cmp.py` dort), Massstab und Verschiebung werden je Ansicht so gesucht, dass die
Silhouetten-IoU maximal ist (Seitenverhaeltnis des Modells bleibt unveraendert).

| Ansicht | Kamera | Silhouette (IoU) | Ring (IoU) | Seitenverhaeltnis Render / Bild |
|---|---|---|---|---|
| Bild 1 (ohne Akku), erste Naeherung | Azimut 45, Elevation 55 | 0,62 | 0,28 | 1,14 / 1,22 |
| Bild 1, Faecher Azimut 20 bis 80, Elevation 45 bis 65 | beste Zelle Azimut 50, Elevation 45 | 0,62 | 0,25 | 1,20 / 1,22 |
| Bild 1, nach Umbau von Kanzel, Kabeln, Akku | Azimut 44, Elevation 45 | 0,68 | 0,38 | 1,20 / 1,22 |
| Bild 3 (mit Akku), erste Naeherung | von hinten, Elevation 60 | 0,50 | 0,12 | 1,08 / 0,92 |
| Bild 3, Faecher hinten -20 bis 25 Grad, Elevation 35 bis 55 | beste Zelle 10 Grad, Elevation 55 | 0,54 | 0,12 | 1,09 / 0,92 |

Das Ziel IoU 0,8 wird nicht erreicht. Gruende (gemessen bzw. am Overlay gesehen):

* Duenne Strukturen (Ringwand 1 mm = rund 2,6 px bei 280 px Breite) verfehlen sich schon bei einem Pixel Versatz; die Ring-IoU bleibt
  deshalb niedrig, obwohl Ringdurchmesser und Abstand uebereinstimmen (Ring-Aussendurchmesser 36 mm, Motorabstand 65 mm diagonal).
* Props: im Bild halb undurchsichtig und grau schattiert, im Modell heller und durchsichtiger; dadurch zaehlen Teile der Propflaechen
  im Render als Hintergrund.
* Bild 3 ist eine Schraegansicht mit starker Perspektive aus unbekannter Kameralage; Seitenverhaeltnis und Akkulage weichen um rund
  20 Prozent ab. Die Akkulaenge (64 mm Herstellerangabe) sieht im Bild laenger aus (perspektivisch verkuerzte Ringe).
* Die Kamerakanzel des Originals ist ein einziges geschwungenes Spritzteil; das Modell setzt sie aus Zylinder, zwei Baendern und
  einem Streifen zusammen (kantiger, Aufbau stimmt, Feinform nicht).
* Farben: Ring Mittel im Render (173, 199, 219) gegen Bild (161, 185, 205) (Bild 3) bzw. (164, 192, 212) (Bild 1); Kanzel (210, 214, 219)
  gegen (220, 222, 224). Akku-Gruen (122, 181, 45) gegen (195, 211, 115) im Bild (dort heller, ueberbelichtet).

## Runde 2 (Kanzel als Korb mit Rueckwand, Paddel-Props, ovale Verbindungen, gebogene Kabel, Akku kuerzer/schmaler)

| Ansicht | Kamera | Silhouette (IoU) | Ring (IoU) | Akku (IoU) |
|---|---|---|---|---|
| Bild 1, Stand Runde 2 | Azimut 44, Elevation 48 | 0,693 | 0,397 | n. a. (Bild ohne Akku) |
| Bild 1, Stand Runde 2 | Azimut 44, Elevation 42 | 0,689 | 0,360 | n. a. |
| Bild 3, Stand Runde 2 | von hinten 16 Grad, Elevation 66 | 0,565 | 0,170 | 0,35 |
| Bild 3, Stand Runde 2 | von hinten 8 Grad, Elevation 58 | 0,552 | 0,123 | 0,26 |

Versuch Ringwand 0,9 mm statt 1,2 mm: schlechter (0,686 / 0,388), deshalb zurueck auf 1,2 mm. Die Ziele (Silhouette 0,75, Ring 0,5)
sind nicht erreicht. Ursachen wie oben: Primitiv-Geometrie (Kanzel nicht als ein geschwungenes Spritzteil), Ringwand nur 2 bis 3 px breit,
Bildlage von Bild 3 unbekannt (Seitenverhaeltnis 15 bis 20 Prozent daneben), Propellertransparenz.
