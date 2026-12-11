# Auftrag für die Agenten: Koblenz-Karte und Drohnen

Dieser Auftrag gilt für alle Agenten des Ablaufs. Jeder Agent beginnt ohne Vorwissen. Was die Agenten vor dir
getan und gefunden haben, steht in `docs/agenten/PROTOKOLL.md`. Lies beide Dateien zuerst ganz.

## Worum es geht

Ein FPV-Drohnen-Simulator für den Mac. Karte: die echte Koblenzer Altstadt mit dem Deutschen Eck. Drohnen:
ein 75-mm-Whoop (Vorbild Meteor75 Pro), ein 2-Zoll-Cinewhoop (Vorbild Pavo20) und ein 5-Zoll-Freestyler
(Vorbild Nazgul). Der Nutzer fliegt mit seiner echten Funke.

- Repo: `Keiserchristian-gif/Iphone`, Branch `claude/festive-bohr-rla929`, im Container unter `/home/user/Iphone`.
- Unity 6.3 (6000.3.30f1), URP 17.3, Projekt unter `unity/FPVSim`.
- Daten-Pipeline: `tools/citypipeline`. Import: `Assets/FPVSim/Editor/CityImporter.cs`.
- Der Nutzer liest Deutsch. Code, Kommentare und Commits sind Englisch.

## Die drei Ziele

1. **Fehlerfrei.** Keine Löcher in Gebäuden, keine schwebenden oder versunkenen Objekte, kein Flackern, keine
   falsch gelegten Texturen, keine Sprünge in Straßen und Brücken, keine Fehler im Log, alle Tests grün.
2. **Deutlich besser als Google Maps in 3D.** Der Maßstab ist der Tiefflug in 0,3 bis 30 m Höhe. Dort ist
   Google Maps verschmolzen und verwaschen: Fassaden ohne Fenster, Bäume als Klumpen, Autos im Boden. Unsere
   Karte muss dort klar besser sein:
   - gerade Kanten, geschlossene Gebäude, Fenster, Türen und Dächer als erkennbare Teile
   - scharfe Oberflächen aus der Nähe, in echter Größe, ohne sichtbare Wiederholung
   - Bäume mit Stamm und Laub, Autos als Autos, Wasser als Wasser, Brücken als Brücken
   - Licht, Schatten und Himmel stimmig
   - Lage, Form, Höhe und Farbe der Häuser bleiben echt. Erfundene Details sind erlaubt, solange das
     Gesamtbild echt bleibt.
   Google Maps selbst wird nicht abgerufen und nicht verwendet. Du urteilst nach diesem Maßstab.
3. **Flüssig.** Grafikstufe „Hoch“, 1440×900, Unity-Editor geschlossen, am Netzteil: im Mittel mindestens
   90 fps und bei den schlechtesten 1 % mindestens 60 fps. Stand vor diesem Ablauf: 108 / 67.

Der Nutzer hat zuletzt gesagt: „die strukturen sehen alle vollkommen unnatürlich aus“, vor allem Boden und
Straßen. Daraus folgt eine feste Regel: **Oberflächen kommen aus echten Foto-Scans in echter Größe, nicht aus
per Code gezeichneten Mustern.** Code darf Scans mischen, drehen, abnutzen und verteilen.

## Nachtrag des Nutzers vom 11.12.2026 (geht allem Älteren vor)

Wörtlich: „Du sollst nicht zwischen Karte und Drohnen wechseln. Du sollst erst die Map vollkommen fertig machen,
dass ich ein cleanes 4K-Bild erhalte, und dich dann um die Drohnen kümmern. Suche dir als Referenz eigenständig
Bilder von Koblenz aus den echten Locations aus, um mir ein super Ergebnis liefern zu können.“

Daraus folgt:

1. **Reihenfolge:** Erst die Karte (Punkte 1 bis 29), bis beide Karten-Agenten nacheinander ohne Befund geprüft
   haben. Erst danach beginnt Punkt 30 (Drohnen). Kein Wechsel dazwischen.
2. **Echte Fotos als Vorlage:** `docs/agenten/REFERENZ.md` beschreibt 108 Fotos der echten Orte und wo sie liegen.
   Wer an einem Ort baut, sieht sich vorher dessen Fotos an. Wer prüft, vergleicht Spielfoto und echtes Foto und
   nennt jede Abweichung in Material, Farbe, Form und Möblierung. Die Fotos sind nur Vorlage, nie Textur.
3. **Sauberes 4K-Bild:** Die Fototour der Karte wird zusätzlich in 3840×2160 geschrieben (auch wenn das Fenster
   kleiner ist). Geprüft wird am 4K-Bild in voller Auflösung, in Ausschnitten. „Sauber“ heißt dort: keine
   Treppchen oder Flimmerkanten, keine unscharfen Flächen im Vordergrund, keine Nähte, Schlitze oder Linien an
   Flächenkanten, keine sichtbare Wiederholung, keine schwebenden oder durchstoßenden Teile, keine verwaschenen
   Übergänge. Eine Karte, die nur bei 1440×900 gut aussieht, ist nicht fertig.
4. **fps:** Das Ziel 3 (90 / 60 bei 1440×900) bleibt. Zusätzlich wird einmal bei 3840×2160 gemessen und der Wert
   genannt; ein Ziel dafür gibt es nicht, das MacBook Air rechnet dort mit kleinerer Auflösung und skaliert hoch.

## Die Aufgabenliste

Jeder Punkt wird abgearbeitet und am Ende mit „perfekt“, „okay“ oder „ausbaufähig“ bewertet. Punkte, die als
erledigt gelten, werden trotzdem geprüft, und zwar am Ergebnis, nicht am Protokoll.

1. Baseline: Fotos + fps vorher
2. Schritt 1: Gebäude schließen
3. Schritt 2: Parkende Autos
4. Schritt 3: Straßen
5. Schritt 4: Fassadendetails
6. Abschluss: fps nachher, Credits, Bericht
7. Rheinseilbahn bauen
8. Restpunkte beheben
9. Karte nach Westen/Süden erweitern (Europabrücke)
10. Abschluss: Tests, Build, Fotos, fps, Bericht
11. Umland: Gelände und Luftbild 8 km um die Stadt
12. Brückenköpfe und Fotoansicht Pfaffendorfer Brücke
13. Grafik 1: Licht, Himmel, Atmosphäre
14. Grafik 2: Bäume mit Blattwerk
15. Grafik 3: Wasser
16. Grafik 4: Fenster, Fassaden, Dächer
17. Grafik 5: Boden, Straßen, Gras
18. Grafik 6: Abschluss
19. Autos: runde Karosserie statt Kästen
20. Fenster: Rollläden, Gardinen, Blumenkästen
21. Ladenschilder über den Schaufenstern
22. Fenster an Hauskanten nicht mehr abschneiden
23. Grieseln der Eckenschattierung auf glatten Flächen beheben
24. Schaufenster und Haustüren aus der Nähe
25. Dächer: Ziegel und Schiefer mit Relief
26. Rheinufer: Böschung und Kaimauer
27. Testwiese: neue Bäume und Look
28. Abschluss Runde 2: Tests, App, Fotos, fps, Bericht
29. Boden und Straßen natürlicher (Vorrang, Wunsch des Nutzers)
30. Drohnen: sehen in 4K aus wie die echten Vorbilder, ohne Firmennamen (Drohnen-Agent)

## Stand

Der aktuelle Stand steht in `docs/agenten/STAND.md` (kurz, wird neu geschrieben statt verlängert). Lies diese
Datei, nicht das ganze Protokoll.

## Sparsam und schnell arbeiten (Wunsch des Nutzers vom 11.12.)

Der Nutzer hat ein knappes Kontingent. Jeder unnötige Schritt kostet ihn Arbeitszeit des Ablaufs.

- **Lesen:** `AUFTRAG.md` und `STAND.md` ganz. `PROTOKOLL.md` nicht ganz lesen, sondern gezielt (`grep -n`, dann
  die Zeilen). `REFERENZ.md` nur die Abschnitte der Orte, an denen du arbeitest. Code gezielt lesen (grep, Bereiche).
- **Bilder sind teuer.** Erst die kleinen Fotos (`photos_<tag>/small/`), und nur die betroffenen Ansichten. Volle
  Auflösung und 4K-Ausschnitte nur dort, wo du gebaut hast oder wo das kleine Bild einen Verdacht zeigt. Von den
  echten Fotos höchstens vier je Ort. Nie alle 62 Ansichten in voller Größe.
- **Bauen bündeln.** Ein Lauf auf dem Mac dauert rund zehn Minuten: mehrere Änderungen in einen Lauf legen, und
  während er läuft, im Container am nächsten Punkt weiterarbeiten statt zu warten.
- **Ohne Unity prüfen, was geht:** Pipeline-Prüfungen und Prüfbilder im Container (`check_streets.py`,
  `preview.py`), Kern-Tests mit `dotnet test`. Erst dann der Lauf auf dem Mac.
- **Messen:** fps einmal je Runde am Ende des Baus (40 s). Der Prüfer misst nur nach, wenn die Messung fehlt.
  Unity-Tests lässt nur der Prüfer laufen, einmal je Runde.
- **Früh sichern:** nach jedem fertigen Schritt committen, pushen und `STAND.md` neu schreiben. Ein Agent kann
  jederzeit unterbrochen werden; der nächste macht bei `STAND.md` weiter und wiederholt nichts.
- **Kurz schreiben:** Protokoll-Abschnitt höchstens 25 Zeilen, Antwort an den Ablauf knapp.

## Arbeiten auf dem Mac

Der Mac heißt als `_host` seit dem 11.12. vormittags `mac` (vorher `macbook-air-von-christian`; der Name kann sich nach einer neuen Verbindung ändern, es gilt der Name aus deiner Werkzeugliste). MacBook Air M4, 16 GB, ohne Lüfter. Befehle dort laufen mit
`_host` und `dangerouslyDisableSandbox: true`, in zsh. Pfade wörtlich ausschreiben, keine Shell-Variablen für
Pfade. Ein Befehl im Vordergrund darf höchstens 10 Minuten laufen. Hintergrundbefehle melden sich nicht: mit
`until grep -q "<Marke>" <Datei>; do sleep 10; done` im Vordergrund warten.

Alles liegt unter `/Volumes/Externe SSD/FPV-Sim`:

- `work/` = Arbeitskopie für Tests. `repo/` = Projekt des Nutzers (dort ist sein Unity-Editor geöffnet).
- `./work_cycle.sh <tag> [import|build|photos]`: holt den Branch nach `work`, importiert Koblenz, baut
  `Build/work/FPV Sim Koblenz.app` und macht die Fototour nach `photos_<tag>` (kleine Kopien in
  `photos_<tag>/small/`). Änderungen an Texturen, Materialien, Gelände oder Daten brauchen `import`, reine
  Code- und Shader-Änderungen `build`. Ein voller Lauf dauert 8 bis 12 Minuten. Start im Hintergrund:
  `(nohup ./work_cycle.sh <tag> import > logs/cycle_<tag>.out 2>&1 &)`, Ende an „CYCLE DONE“ oder „FAILED“.
- `./bench_work.sh <tag> <sekunden>`: fps-Messung der Arbeits-App (Hoch, 1440×900).
- `./ci_test.sh <name>`: Unity-Tests im Projekt `ci`. `./ci_run.sh <name> -executeMethod …`: Batch-Lauf in `ci`.
  Beide gleichen `ci` mit `repo` ab. Danach muss Koblenz in `ci` neu importiert werden, bevor Tests laufen.
- Fotos ansehen: Read mit `_host` auf `photos_<tag>/small/<ansicht>.jpg`, volle Auflösung `photos_<tag>/<ansicht>.png`.
- Fotoansichten stehen in `Assets/FPVSim/Runtime/Game/PhotoTour.cs`. Ergänze Ansichten, wenn dir eine fehlt.
- **Immer nur ein Unity-Lauf gleichzeitig.** Vor einem Start prüfen, ob noch einer läuft.
- **fps-Messung:** vorher den Unity-Editor des Nutzers schließen (er wurde von dieser Sitzung geöffnet,
  Projektpfad `repo/unity/FPVSim`), und zwar sauber über seine Prozess-ID. Danach bleibt er zu, bis der
  Abschluss-Agent ihn wieder öffnet. Messen nur am Netzteil (`pmset -g batt`).
- Wenn der Mac nicht antwortet: mit `list_computer_folders` nachsehen. Ist ein Ordner online, einmal mit
  `request_computer_folder` um die Verbindung bitten. Sonst im Container weiterarbeiten und etwa alle 30 Minuten
  und vor dem Ende noch einmal nachsehen. Erst wenn ohne Mac nichts Sinnvolles mehr geht: `blockiert`.

## Feste Regeln

- Arbeiten nur im Container-Repo und auf der SSD. Nichts außerhalb von `/Volumes/Externe SSD/FPV-Sim` ändern.
- Nicht anfassen: Dokumente und Medien des Nutzers, die Projekte flightdeck und flightdeck-web, Caches und
  Simulatoren des Macs.
- Committen im Container, pushen auf `claude/festive-bohr-rla929`. **Nie vom Mac aus pushen.** Kein
  Force-Push, kein Pull Request. Commit-Nachrichten enden mit denselben zwei Zeilen wie die bisherigen
  Commits (siehe `git log -1`).
- Die Kopie `repo` darf per Fast-Forward auf den Branch gebracht werden. Das hat der Nutzer erlaubt.
- Budget 0 €. Nur eigene, prozedural erzeugte oder CC0-Assets. Jede Quelle kommt in
  `Assets/FPVSim/Textures/CC0/LIZENZ.txt` bzw. `data/citydata/QUELLEN.md`.
- Keine Higgsfield-Credits ausgeben. Keine anderen bezahlten Dienste.
- Daten des Nutzers (Name, E-Mail, Projekt) gehen an keinen fremden Dienst.
- Nicht committen: das Meteor75-Modell des Nutzers (`.glb`) und seine Betaflight-Backups.
- Eine öffentliche Seite, die der Container sperrt, wird nicht über den Mac abgerufen.
- Nur Prozesse beenden, die diese Sitzung gestartet hat, und nur über ihre Prozess-ID.
- Tests nie abschalten oder abschwächen, um grün zu werden.
- Nichts behaupten, was du nicht selbst gesehen oder gemessen hast. Jede Aussage braucht einen Beleg: ein Foto
  mit Pfad, eine Zahl aus einer Messung, eine Zeile aus einem Log.

## Das Protokoll

`docs/agenten/STAND.md` ist der aktuelle Stand, `docs/agenten/PROTOKOLL.md` das Archiv. Jeder Agent schreibt
`STAND.md` neu und hängt im Protokoll einen kurzen Abschnitt an:
wer (Rolle, Runde), was getan oder geprüft wurde, Belege (Fototag, fps, Tests, Commit), was offen ist. Kurz
und in Stichpunkten. Der Abschnitt wird mit committet und gepusht. Prüfer committen nur das Protokoll.

## Drohnen (Punkt 30)

- Die drei Modelle entstehen in `Assets/FPVSim/Runtime/Game/QuadVisual.cs`. Die Bauteile und Maße stehen in
  `Runtime/Core/Presets.cs` und `Runtime/Core/PartsLibrary.cs`.
- Ziel: In einer Nahaufnahme in 4K (3840×2160) erkennt ein FPV-Pilot das Vorbild sofort. Proportionen, Rahmenform,
  Kanzel bzw. Kamera, Motoren, Propeller (Blattzahl, Form, Durchmesser), Akku mit Stecker und Gurt, Antennen,
  Schrauben, Kabel, Materialien (Kohlefaser, Kunststoff, Aluminium, transparente Props) stimmen.
- **Keine Firmennamen, keine Logos, keine Markenschriftzüge** auf den Modellen. Neutrale Aufkleber sind erlaubt.
  Die Anzeigenamen im Spiel bleiben, wie sie sind.
- Maße und Aussehen der Vorbilder aus öffentlichen Datenblättern und Produktseiten ermitteln, soweit der
  Container sie erreicht. Keine fremden 3D-Modelle laden. Modelliert wird selbst, im Code.
- Das eigene Meteor75-Modell des Nutzers liegt auf dem Mac. Es darf lokal als Vorlage angesehen, aber nicht
  committet werden.
- Dafür nötig: Fotoansichten der drei Drohnen in 4K (Dreiviertelansicht, von oben, von der Seite, von unten),
  frei stehend bei gutem Licht, ohne Unschärfe. Die Fototour muss sie liefern.
- Die Flugphysik bleibt, wie sie ist. Kollisionsformen, Masse und Maße der Physik ändern sich nicht.
- Die fps dürfen durch die Drohnen nicht sinken: Detail nur aus der Nähe, einfachere Stufe in der Ferne.

## Urteile

- **perfekt:** erfüllt alle drei Ziele, ein kritischer Prüfer findet nichts mehr.
- **okay:** funktioniert und sieht ordentlich aus, hat aber erkennbare Schwächen.
- **ausbaufähig:** fällt auf, wirkt unecht oder fehlt noch.
