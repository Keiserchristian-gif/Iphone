# Quellen und Schätzwerte der Drohnen ERA 5 und Air65 II

Stand der Abfragen: 12.12.2026, Namen und Aufdrucke 13.12.2026. **Neutral:** Im Spiel tragen die Drohnen nur neutrale
Namen („Freestyle 5\" Carbon“, „Freestyle 5\" Neon (HD)“, „Whoop 65 (1S)“ ...), die Modelle keine Herstellernamen, Logos oder
Markenaufdrucke, und kein Teil stammt aus einer Datei mit nicht kommerzieller Lizenz. Die Vorbilder stehen hier und in
`NAMEN.md` nur für die Nachvollziehbarkeit der Werte. Fotos aus dem Netz und vom Nutzer wurden nur angesehen, nie ins Repo
kopiert, nie als Textur benutzt.

## Freestyle 5" Carbon (id `era5`, 5-Zoll-Freestyle, 6S)

Gemeint ist der Carbonrahmen mit Nylon-Kamerakäfig. Vier Referenzfotos des Nutzers (Aufbau im Gelände-Stil mit pinken
TPU-Teilen, Rahmen von schräg oben, Top-Platte nah, Rahmen von unten) waren die Form-Vorlage.

| Wert | Modell | Quelle |
|---|---|---|
| Radstand 225 mm | `motorOffsetX/Z` 0,0765 / 0,0825 m (Diagonale 225 mm, etwas länger als breit) | Händlerseiten DefianceRC (https://www.defiancerc.com/products/itsfpv-era-5-inch-o4-frame-kit), DIYFPV (https://www.diyfpv.com/de/product/itsfpv-era-5-inch-frame-kit) |
| Arme 6 mm Carbon (T700), Bodenplatte 2,5 mm vorn / 2 mm hinten, Top-Platte 2 mm | Arm- und Plattendicken im Modell | dieselben Seiten |
| Propeller bis 5,2 Zoll, Motoraufnahme 16x16, Stack 30,5x30,5 und 20x20 | Prop 5,1 Zoll (129,5 mm) | dieselben Seiten |
| Standoffs 20 mm (Aluminium), 2 Klettgurte (250 mm), 4 Skids und Kabelschützer aus Nylon, TPU-Teile | Standoff-Höhe, Gurte, Skids (Blumenform), Rampe, Kamera-Einsätze | dieselben Seiten und die Fotos des Nutzers |
| Kamerakäfig aus Nylon (Spritzguss) | Käfig vorn mit großer Linsenöffnung | DefianceRC |
| Motoren 2306.5 (Foto: olivfarbene Glocke mit Speichen und Schlitzen, Gewindebolzen) | Motor „2306.5 1950KV“, 33,7 g | Masse und KV-Bereich: Händlerliste eines 2306.5 1960KV (https://racedayquads.com/collections/all/products/axis-flying-ae2306-5-1960kv-motor); die genaue Motorwahl ist eine Annahme |
| Rotorbuilds-Hinweis: Tune für etwa 680 g Abfluggewicht mit 2306.5, 1050 mAh 6S in der Vorlage | zur Plausibilität des Gewichts | Suchtreffer zu https://rotorbuilds.com/build/32828 (die Seite selbst war nicht abrufbar, nur der Suchauszug) |

**Geschätzt (kein Herstellerwert gefunden):**
- Gewicht ohne Akku 0,42 kg: Rahmen etwa 125 g, vier Motoren 135 g, Stack etwa 38 g, Kameraeinheit etwa 38 g, Props 16 g, Rest
  (Kabel, Antennen, Schrauben, Gurte) etwa 65 g. Mit 6S 1300 mAh (0,21 kg) ergeben sich 0,63 kg. Der Rahmen hat auf den
  Händlerseiten kein Gewicht.
- Motorwerte (Widerstand 0,031 Ohm, Leerlaufstrom 1,4 A, Max. 52 A, Rotorträgheit), Prop-Beiwerte (ct 0,105, cp 0,078 für
  ein 5,1x4,3-Zweiblatt) und der Akku (6S 1300 mAh, 28 mOhm, 0,21 kg): aus der bestehenden Teile-Bibliothek des Spiels
  abgeleitet. Eine Schubtabelle des Motors wurde nicht gefunden; der Schub ergibt sich aus dem Modell (Prüfstand: etwa 5100 gf
  bei 109 A, Schub/Gewicht 8,1 mit Spannungseinbruch).
- Trägheit (2,4 / 4,1 / 1,95 e-3 kg m2), Luftwiderstandsflächen: wie beim Nazgul-Modell skaliert.
- Betaflight: PIDs P45/I80/D40(Dmin 30)/F120 und Raten (Actual 7 / 67 / 0, also Mitte 70 und Maximum 670 Grad/s) sind die
  Betaflight-4.5-Standardwerte (aus dem Wissen über die Firmware, nicht aus einer Seite abgerufen). Schwebegas (thr_hover = thr_mid
  = 22) kommt aus dem Schubmodell (`SetupStats.HoverThrottle`), nicht aus einer Quelle.


## Freestyle 5" Neon (HD) (zusätzliche Drohne, Slot 6, id `era5meps`)

Eigenes Blender-Modell mit 2207-V2-Motoren und eigenem Flugprofil aus den Schubtabellen des Motorherstellers; Aufdrucke neutral,
Druckteile (Kufen, Kameralager, Antennenhalter, Käfig) eigene Konstruktion statt der NC-lizenzierten Hersteller-STL. Quellen,
Masse (belegt / aus Foto gemessen / geschätzt), Motorversion, Schubdaten und Grenzen: `docs/drohnen/ERA5_MODELL.md`. Die
prozedurale Drohne oben (id `era5`) bleibt unverändert.
## Whoop 65 (1S) (id `air65ii`)

| Wert | Modell | Quelle |
|---|---|---|
| Gewicht 17,8 g (Händlerseiten; BETAFPV-Tabelle nennt 17,7 g) | `massWithoutBattery` 0,0178 kg | https://betafpv.com/collections/air-series/products/air65-ii-brushless-whoop-quadcopter und GetFPV (https://www.getfpv.com/new-arrivals-1/betafpv-air65-ii-brushless-whoop-freestyle.html) |
| Radstand 65 mm | Diagonale der Motoren 65 mm | dieselbe Tabelle |
| Motoren 0702 25000 KV (Messing-Buchsen), Props GF 1219S 3-Blatt | Motor „0702 25000KV“, Prop 31 mm 3-Blatt | dieselbe Tabelle; 31 mm laut Nutzerangabe |
| Flugzeit 5:00 mit 1S 320 mAh | zur Plausibilität (Prüfstand: etwa 7,5 min Schwebeflug, kein Flugprofil) | dieselbe Tabelle |
| Empfohlene Akkus 280 / 320 mAh (HV, BT2.0) | „1S 320mAh HV“ 8,2 g, „1S 280mAh HV“ 6,8 g | BETAFPV-Akkutabelle (8,2 g für 320 mAh, 6,8 g für 280 mAh; 64 x 10 x 6 mm) und GetFPV, Rotorama |
| FC „1S 5in1“, ESC 12 A dauer / 18 A Spitze, Kamera C03, Canopy | Motor-Maximalstrom 4,5 A je Motor (4 x 4,5 = 18 A Spitze) | BETAFPV-Tabelle |

Der Nutzer nannte „mit Akku etwa 6 g mehr“: Für den 320-mAh-Akku nennt der Hersteller **8,2 g**, für 280 mAh 6,8 g. Das Modell
rechnet mit 17,8 g + 8,2 g = 26,0 g Abfluggewicht.

**Geschätzt:** Motorwiderstand 0,34 Ohm, Leerlaufstrom 0,45 A, Prop-Beiwerte ct 0,20 / cp 0,16 (Prüfstand: Schub etwa 96 gf,
Schub/Gewicht 3,7), Akku-Innenwiderstand 75 mOhm, Trägheit und Luftwiderstand (aus der Meteor75 skaliert), PIDs und Raten (wie
die Meteor75 derselben Klasse; die Firmware des Herstellers wurde nicht gelesen), Schwebegas 33 % aus dem Schubmodell.
Die Rahmenmaße (Ringdurchmesser, Höhe) sind nach den Produktfotos des Nutzers geschätzt; ein Maßblatt gibt es nicht.

## Darstellung (Stand Nachbesserung)

- Props und Ringe der Kanal-Drohnen (Meteor75, Pavo20, Air65 II) sind flache, eingefärbte Sprite-Materialien mit eingebackener
  Schattierung (`MeshBuilder.BakeShade`, `DroneMaterials.Flat`): Das Lit-Material färbte solche Teile im Fotomodus schwarz
  (Sonnenschatten und Umgebungsverdeckung). Air65-Ringe: Alpha 0,58, Wand 0,9 mm, Höhe 7 mm (geschätzt nach den Nutzerfotos).
- Akku des Whoop 65: 64 x 10,8 x 5,6 mm (Maße 64 x 10 x 6 mm laut Herstellerliste, siehe oben); Folie mit eigener Grafik
  (Verlauf, Waben, Blitzstreifen, „1S 320mAh 3.8V HV“), ohne Marke.
- Nazgul: `cameraUp` 0,02 auf 0,03 m (nur die Lage des Kamerapunkts, damit der geneigte Kamerakörper nicht unter dem Rahmen hängt).
