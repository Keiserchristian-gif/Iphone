# Referenz: So sieht Koblenz wirklich aus

Wunsch des Nutzers (11.12.2026): „Suche dir als Referenz eigenständig Bilder von Koblenz aus den echten Locations
aus, um mir ein super Ergebnis liefern zu können.“

108 Fotos der echten Orte liegen im Container unter

    /tmp/claude-0/s/724276479117/scratchpad/referenz/<ort>/<ort>_NN.jpg

Fehlt der Ordner (er kann bei einem Neustart verschwinden): `python3 tools/referenz/hole_bilder.py <ordner>` lädt
sie neu. Titel, Urheber und Lizenz jedes Fotos stehen in `tools/referenz/bilder.json`.

## Regeln

- **Nur ansehen.** Die Fotos stehen unter CC BY oder CC BY-SA. Sie kommen nicht ins Repo, nicht auf die SSD ins
  Projekt und nicht als Textur ins Spiel. Oberflächen bleiben CC0-Scans (Regel im Auftrag).
- **Vor jedem Bau an einem Ort** die Fotos dieses Orts in voller Größe ansehen (Read). **Bei jeder Prüfung** das
  Spielfoto neben das echte Foto legen und sagen, was abweicht: Material, Farbe, Form, Höhe, Möblierung.
- Ladennamen, Marken und Schriftzüge aus den Fotos werden nicht nachgebaut.
- Reicht ein Foto nicht, suche weitere auf Wikimedia Commons (API `commons.wikimedia.org/w/api.php`, langsam
  abfragen, bei 429 warten), trage sie in `bilder.json` ein und beschreibe sie hier. Google Maps und Street View
  werden nicht abgerufen.
- Die Fotos sind aus verschiedenen Jahren (2003 bis 2026). Wo Luftbild, LoD2 oder OpenStreetMap etwas anderes
  zeigen, gelten für Lage und Form die amtlichen Daten, für Material und Aussehen die Fotos.

## Was die Fotos zeigen (von mir gesehen, Hauptagent)

Die Beschreibungen stammen aus Übersichten und zwölf Fotos in voller Größe. Sieh selbst nach, bevor du baust.

### Deutsches Eck (`deutsches_eck`, `daecher_02`, `daecher_03`)
- **Platz:** sehr hell, fast weiß, gleichmäßig und weit (`deutsches_eck_01`, `_02`). Keine dunklen Flecken, kein
  Rasen auf dem Platz. Im Spiel ist dort bisher Pflaster mit Geländehaufen am Sockel (Mangel R1-04).
- **Denkmal:** Sockel aus dunklem, fast schwarz verwittertem Granit in groben Quadern, gestuft, mit breiter Treppe
  und einer Pfeilerhalle im Halbrund dahinter. Reiter grünschwarze Bronze (`deutsches_eck_00`, `_04`).
- **Ufer an der Spitze:** senkrechte Kaimauer aus graubraunen Quadern, in zwei Stufen (unten ein schmaler Absatz
  knapp über dem Wasser, darüber die hohe Mauer), oben Eisengeländer (`deutsches_eck_03`). Keine Böschung.
- **Von oben:** Die Spitze ist ein scharf geschnittener heller Keil. Links und rechts dichte Baumreihen
  (Platanen), entlang der Mosel eine Reihe Fahnenmasten, am Rhein Schiffsanleger (`daecher_03`).

### Rheinufer / Konrad-Adenauer-Ufer (`rheinufer`, `schloss_03`)
- **Zwischen Eck und Pegelhaus:** gepflasterte dunkle Schrägböschung, darauf Rampen und Stege zu schwimmenden
  Anlegern, weiße Ausflugsschiffe. Am Wasser ein schmaler heller Kiesstreifen (`rheinufer_04`, `_07`, `_08`).
- **Vor dem Schloss:** breite helle Steinstufen bis ans Wasser, rund neun Stufen auf über 100 m Länge, links davon
  helle Steinschüttung (`schloss_03`).
- **Promenade:** heller Belag, breite Rasenflächen, einzelne große Bäume, Bänke, weiße Schirme der Lokale
  (`rheinufer_00`, `rheinufer_06`). Asphaltwege mit hellem Randstreifen bei der Pfaffendorfer Brücke
  (`bruecken_02`).
- **Regierungsgebäude:** gelbbrauner Quaderbau mit Türmen und Schieferdach, davor das kleine weiße Pegelhaus mit
  blauer Haube.

### Moselufer / Peter-Altmeier-Ufer (`moselufer`, `alte_burg`)
- **Kaimauer:** senkrecht, rund vier Meter hoch, dunkelbraune bis schwarze Quader, am Fuß ein hellerer Streifen
  (Spundwand), Leitern und Poller. Die Straße liegt direkt dahinter, mit Geländer (`alte_burg_01`).
- **Alte Burg:** weißer Putz, rote Sandsteinrahmen, Schieferdach mit kleinen Gauben, runde Türme mit
  Schieferhauben. Darunter ein Rest Stadtmauer aus Bruchstein (`alte_burg_00` bis `_03`).
- **Balduinbrücke:** Bögen aus graubraunem Bruchstein mit spitzen Pfeilervorlagen, oben ein gusseisernes Geländer
  mit Kugeln. Am Ufer ein Weg aus rötlich-grauem Pflaster mit schlichtem Stahlgeländer (`alte_burg_04`, `_05`).
- **Häuserzeile zur Mosel:** vier bis fünf Geschosse, Putz in Weiß, Creme, Gelb, Schiefer-Mansarddächer mit vielen
  Gauben; dazwischen der rote Backsteinturm „Deutscher Kaiser“ mit Zinnen (`moselufer_00`, `_02`, `gassen_16`).

### Altstadt: Gassen und Plätze (`gassen`, `florinsmarkt`, `am_plan`, `jesuitenplatz`, `loehrstrasse`)
- **Gassen (Mehlgasse):** etwa fünf Meter breit, kleines graues Natursteinpflaster ohne Bordstein, in der Mitte ein
  glatteres Band. Fassaden weiß und creme, vier Geschosse, hohe schmale Fenster mit kleinen Eisengittern,
  Wandlaternen, Ausleger mit Schildern, Blumenampeln, Tische an der Hauswand, Wimpelketten (`gassen_00`, `_01`).
- **Florinsmarkt:** Fachwerk rotbraun mit weißen Feldern neben Putzhäusern in Hellgrün, Blau, Weiß; steile
  Schieferdächer, Giebel zur Straße. Fahrbahn dunkler, fleckiger Asphalt mit Kanaldeckel, daneben eine Rinne aus
  drei Reihen Pflaster, niedriger Granitbord, Gehweg aus kleinem Pflaster in Bögen. Dunkle Basaltpoller mit rundem
  Kopf, gusseiserne Laternen mit vierseitigem Kopf (`florinsmarkt_03`).
- **Florinskirche:** weißer Putz mit ockergelben Kanten und Bändern, zwei Türme mit spitzen Schieferhelmen
  (`florinsmarkt_04` bis `_07`). Bürresheimer Hof: cremeweiß, sehr hohes Schieferdach mit drei Reihen Gauben.
- **Am Plan:** Brunnen aus hellem Sandstein mit dunklem Becken, Häuser weiß und hellgrün mit Schieferdach, dahinter
  die Zwiebeltürme der Liebfrauenkirche in Rot und Schiefer (`am_plan_00` bis `_02`, `_07`).
- **Münzplatz, Jesuitenplatz:** helle Platten, Bäume, Kandelaber-Laternen, Marktstände. Häuser weiß mit roten
  Sandsteinrahmen, Schiefer-Mansarddach mit roten Gauben (`jesuitenplatz_05`, `_06`). Rathaus ockergelb
  (`jesuitenplatz_00`).
- **Vier Türme, Löhrstraße:** Eckerker in Rot und Stein, reich verziert, Fachwerkgiebel (`gassen_08` bis `_11`).
  Die Löhrstraße ist Fußgängerzone: heller Plattenbelag, moderne Geschäftshäuser mit Glas (`loehrstrasse_02`).
- **Görresplatz:** Brunnen mit Säule, Gründerzeithaus in Weiß mit großen Bogenfenstern (`gassen_12`).

### Kastor (`kastor`)
- Basilika aus hellem gelblichem Stein, zwei Türme mit dunklen Rautenhelmen aus Schiefer. Davor der
  Kastorbrunnen, ein dunkler Basaltblock auf Stufen. Garten mit geschnittenen Hecken, Wege aus hellem Kies
  (`kastor_00`, `_01`, `_05`, `_06`).

### Schloss (`schloss`)
- Hellgrau-weißer Putz, Säulenvorbau in der Mitte, graues Mansarddach. Davor Rasen und Rosenbeete mit hellen
  Kieswegen, zur Stadt hin eine Bruchsteinmauer mit Efeu (`schloss_03` bis `_06`).

### Straßen der Neustadt (`strassen`)
- **Friedrich-Ebert-Ring:** breiter, abgefahrener Asphalt, mittelgrau mit dunkleren Flicken und vergossenen
  Rissen. Weiße Leitlinien, Pfeile und Haltelinien, zum Teil abgenutzt. Mittelinseln mit Bord, Ampeln an Masten.
  Nachkriegsbauten mit vier bis fünf Geschossen in Gelb und Beige (`strassen_02`, `_03`).
- **Clemensstraße:** Asphalt, „BUS“ auf der Fahrbahn, abgesenkter Granitbord, Gehweg aus hellgrauen
  Betonplatten, viele Schilder, Fahrradbügel, moderne Glasfassaden (`strassen_05`).
- **Deinhardplatz:** Theater in Weiß mit Obelisk-Brunnen, daneben ein Haus in Altrosa (`strassen_08`).

### Seilbahn (`seilbahn`)
- **Talstation:** ein großes, gerundetes, silberweißes Schalendach auf Stützen, darunter offen. Boden ringsum
  heller, sandfarbener Kies, Stahlzäune (`seilbahn_04`, `_01`, `_03`). Im Spiel bisher ein Glaskasten.
- **Kabinen:** silber und schwarz, rundum verglast, an einem kräftigen Gehänge (`seilbahn_00`, `_09`).
- **Stützen und Bergstation:** graue Stahlgitterstütze, Bergstation mit gleichem Schalendach (`seilbahn_05`, `_07`).

### Brücken (`bruecken`)
- **Pfaffendorfer Brücke:** flache Stahlträgerbrücke in Blaugrau auf Betonpfeilern (`bruecken_00`, `_02`, `_03`).
- **Europabrücke:** heller Beton-Hohlkasten, zur Mitte hin flacher, breite Pfeiler; von unten zwei glatte Kästen
  (`bruecken_04`, `_06`). Staustufe und Moselschleuse von oben: `bruecken_07`.

### Festung und Rheintal (`festung`, `daecher`)
- Festung: ockergelbe Mauern auf dunklem Schieferfels mit grünem Gestrüpp; am Fuß lange Bauten in Rosa und Weiß
  (`festung_01` bis `_03`).
- Von oben: Die Dächer der Altstadt sind fast durchgehend dunkler Schiefer. Rote Ziegeldächer sind selten. Viel
  Grün an beiden Ufern, die Flüsse graugrün bis braun, nicht blau (`daecher_03`, `_04`, `rheinufer_06`).

## Was daraus für die Karte folgt (Vorschlag, bitte am Foto nachprüfen)

1. **Ufer zuerst:** Wo im Spiel eine Böschung mit herausragendem Pflaster liegt, steht in echt eine senkrechte
   Kaimauer aus dunklen Quadern (Mosel, Spitze des Ecks), eine gepflasterte Schräge mit Anlegern (Rhein) oder
   eine Stufenanlage (vor dem Schloss).
2. **Platz am Deutschen Eck:** hell, eben, ohne Haufen; Sockel dunkel.
3. **Altstadtgassen:** Pflaster ohne Bordstein von Hauswand zu Hauswand, nicht Asphalt mit Gehweg.
4. **Seilbahnstationen:** Schalendach statt Kasten.
5. **Farben:** Dächer dunkler Schiefer; Putz weiß, creme, hellgelb, einzelne Pastelltöne; rote Sandsteinrahmen.

## Zusatzfotos zum Reiterstandbild (Ordner `denkmal_reiter`, `dk_00` bis `dk_08`, 11.12.2026)
Laden mit `python3 tools/referenz/hole_bilder.py <ordner>`. Nur ansehen (CC0 bis CC BY-SA), Titel und Urheber in `bilder.json`.
- `dk_00` Dreiviertel von vorn unten, `dk_01` Profil von der rechten Pferdeseite im Gegenlicht (hohe Zügel, Stab senkrecht in der Faust,
  Schabracke mit Spitze, linkes Vorderbein hinten gehoben), `dk_02` (CC0) Frontalansicht aus der Nähe: Pferdekopf breit, tief gesenkt,
  Genius mit Haaren, Krone und Lorbeerkranz in beiden Händen, Bein gehoben, Mantel rau.
- `dk_03` Original-Kopf des Kaisers im Museum (Helm mit Stern, Bartenden, Halsschutz). `dk_04` und `dk_05` Rückseite: Platte hell mit
  geschwungener Oberkante, Schweif breit bis zum Sprunggelenk, Flügel des Genius steil nach oben außen. `dk_06` die beste Gesamtansicht
  von vorn links: großer Außenflügel waagerecht über den Plattenrand, Sandalen mit Riemen, Gewand von der Schulter gerutscht.
- `dk_08` Gesamtansicht Platz mit Halle und Treppe. `dk_07` nicht angesehen.

### Runde 2: `dk_09` bis `dk_22` (alle angesehen, Zusammenschau am 11.12.2026; nur ansehen, Lizenzen in `bilder.json`)
- `dk_09` Sockel von vorn: sehr dunkle, rau bossierte Quader in Schichten, flaches Adlerrelief mit waagerecht gespreizten Schwingen, Schriftband, Halle mit Wappenschilden.
  `dk_10`, `dk_11`, `dk_12`, `dk_18` Nahaufnahmen der Reliefs: Schwingen und Schlangen sind **flach eingetieft**, am Ansatz der Schwingen sitzt ein
  grimmiges Gesicht mit Flügelhelm (Maske) an der Ecke, Schlangenköpfe mit Augen. Grünliche Moosränder an den Fugen.
- `dk_13` Rückseite aus der Ferne mit einer rostbraunen Stahlskulptur im Vordergrund (nur Silhouette), `dk_14` vom Rhein: Kaimauer, Fahnenreihe,
  Standbild klein über der Halle. `dk_20` Platz mit weißen Pylonen, `dk_21` Wappengalerie als Panorama (Balustrade mit Wappen der Länder).
- `dk_15` und `dk_19` angestrahlt bei Nacht (Goldgrün, Gesicht heller, Pferd rötlich), `dk_17` Standbild von unten: Dreiviertel von vorn rechts, Kopf des Pferds tief,
  Genius links mit Flügel zur Seite. `dk_22` und `dk_16` (Tafel mit Entwurfsdaten Bruno Schmitz, Emil Hundrieser) nur als Text beziehungsweise Silhouette.
- Bronze zeigt in allen Tagesfotos **graugrün bis dunkeloliv**, Pferd stellenweise rotbraun (Nachtfotos), nicht einheitlich braun.
