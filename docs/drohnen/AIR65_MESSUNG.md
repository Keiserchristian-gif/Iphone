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
