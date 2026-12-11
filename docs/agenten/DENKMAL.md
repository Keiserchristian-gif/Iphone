# Reiterstandbild am Deutschen Eck: was die Fotos zeigen und wie es gebaut ist

Quelle: `deutsches_eck_00` (frontales Tele), `_03` (Profil von der Moselseite über das Wasser, Pferd von seiner rechten Seite),
`_04` (Dreiviertel von vorn); Fotos nur angesehen, nicht im Repo (siehe REFERENZ.md). Alle Maße in Metern, aus den Fotos
über die Plattenbreite und die DOM-Höhe (39,7 m Spitze) geschätzt, also ±0,5 m.

## Pferd
- Schreitet. **Linkes Vorderbein (zum Genius hin) gehoben und angewinkelt**: Knie nach vorn, Röhre hängt, Huf etwa 2,3 m über der
  Platte. Rechtes Vorderbein steht, linkes Hinterbein steht, rechtes Hinterbein folgt nach hinten.
- Kopf stark herangenommen (Nase zur Brust), leicht nach links gedreht, Ohren aufgestellt. Zaumzeug mit Nasenriemen,
  Backenriemen, Gebiss; Zügel zur linken Hand des Reiters; Brustring. Mähne auf dem Kamm, Stirnschopf.
- Schweif lang, wellig, hängt hinter dem Hinterbein bis etwa Sprunggelenkhöhe, schwingt nach hinten.
- Körper dunkles Schokoladenbraun (wenig Patina), Kopf und Reiter grüner.
- Maße: Rumpf etwa 8,3 m lang, Bauch 4,0 m, Rücken 8,1 m, Genick etwa 10,5 m über der Platte.

## Reiter (Kaiser Wilhelm I.)
- Aufrecht, Rock mit Epauletten und Schärpe, hohe Stiefel in den Steigbügeln.
- **Pickelhaube** mit Visier und hohem, dunklem Rosshaarbusch (1,5 bis 2 m, fällt nach hinten). Großer Schnurrbart, Backenbart.
- **Mantel** über den Schultern, hängt an beiden Flanken bis zur Sprunggelenkhöhe herab; raue, pelzartige Fläche, oben grün,
  unten dunkelbraun.
- **Marschallstab in der rechten Hand**, nach außen geneigt, unteres Ende am Oberschenkel. Linke Hand mit den Zügeln vor der Brust.
- Maße: Sitz 8,0 m, Schultern 11,2 m, Helm 12,7 bis 13,1 m, Busch bis 14,0 m über der Platte.

## Genius
- Weiblich, etwa 9 m hoch (0,65 der Gruppenhöhe; Fotos `dk_02`, `dk_06`), steht **links neben dem linken Vorderbein** (x etwa -3,0 bis -3,4 m von der
  Pferdeachse), Blick nach vorn.
- Langes Gewand mit senkrechten Falten, von einer Schulter gerutscht, Kopf barhäuptig mit langen mittelgescheitelten Haaren, Sandalen mit Riemen, nackte Arme.
- **Beide Hände auf Hüfthöhe: Kaiserkrone (mit Kreuz) und Lorbeerkranz mit Bändern.**
- Zwei gefiederte Flügel: der **äußere ist lang (etwa 5 bis 6 m von der Schulter bis zur Spitze) und waagerecht über den Plattenrand hinaus gehalten**, der innere kürzer und steil hinter dem Pferdebrust. (Korrektur: die erste Fassung hatte kompakte Flügel nach `deutsches_eck_00`; `dk_06` zeigt die Länge.)

## Proportionen und Höhen
- Gruppe etwa 13,9 m hoch (Platte 25,84 m + 13,9 m = 39,7 m = DOM-Spitze), also passt der Sockel (PedestalTop 25 m) ohne Änderung.
- Breite der Gruppe etwa -5,6 bis +4,0 m um die Pferdeachse. Die Platte ist bündig mit der obersten Dachstufe und etwa 9,8 m breit
  (vorher 7,6): die Dachstufe und die Platte sind jetzt 9,8 x 13 m, die Gruppe sitzt 0,76 m rechts der Achse.
- Verhältnis Pferd : Reiter : Genius : Gruppe = Rücken 8,1 : Helm 13 : Genius 9 : 13,9.

## Bau (frei, prozedural; keine Vorlage als Textur oder Modell)
- `Editor/DenkmalFigur.cs` (Loft-Werkzeug `Sweep`, Patina/Abnutzung je Ecke, Farbverlauf `RampColour`), `DenkmalPferd.cs`,
  `DenkmalReiter.cs`, `DenkmalGenius.cs`; `DenkmalFigurCheck.cs` prüft Netz (Indizes, Normalen, offene Kanten, Maße, Dreieckszahl).
- Ein Netz, ein Material (Farbverlauf-Textur 128 x 2, URP Lit, metallisch 0,55). Weiche Normalen aus dem Gitter.
- Vorschau ohne Unity: `dotnet run -c Release --project tools/denkmalpreview -- <ordner>` und
  `python3 tools/denkmalpreview/render.py <ordner>/figur.json <png> front side back head rider genius`.
- Ansichten für den Vergleich: `dk_front`, `dk_seite`, `dk_seite_links`, `dk_hinten`, `dk_kopf`, `dk_genius` (15 bis 40 m),
  `dk_reiter_nah`, `dk_kopf_nah`, `dk_genius_nah` (6 m), `dk_nacht` (mit `-night`).

## Messblätter je Ansicht (Runde 2, Fotos nur angesehen; Zuordnung Ansicht zu Foto)
Maße der Figur in Modell-Metern (Platte = 0, x = rechts vom Pferd, z = Blickrichtung); die Fotos geben Verhältnisse, keine Maße.

| Ansicht (PhotoTour) | Referenzfoto | Was das Foto zeigt, woran gemessen wird |
|---|---|---|
| `dk_front`, `dk_nah` Front | `deutsches_eck_00`, `dk_02` (CC0), `dk_06` | Pferdebrust breit, Kopf tief und leicht nach links (zum Genius), Genius steht am linken Vorderbein, linkes Vorderbein im Knie gebeugt und gehoben (Huf unter dem Knie). Stab links außen. Mantelfläche rau. Außenflügel waagerecht, etwa so lang wie der Genius breit-hoch (5 bis 6 m). |
| `dk_seite` (Pferd von rechts) | `dk_01`, `deutsches_eck_03` | Rücken 8,1 m, Bauch 4,0 m, Kopf nach unten (Nase etwa auf Brusthöhe), Hals gewölbt mit Mähne auf der rechten Seite, Reiter aufrecht, Stab senkrecht, Schabracke mit Spitze, Schweif schwingt nach hinten und endet in einer Strähne. |
| `dk_seite_links` | `dk_06`, `dk_00` | Genius 9 m, Kopf auf Höhe der Reiterschulter, Gewand von einer Schulter gerutscht, Krone (Kreuz) vor der Brust und Kranz mit zwei Quasten in beiden Händen auf Hüfthöhe, Sandalen mit Riemen. |
| `dk_hinten` | `dk_04`, `dk_05`, `dk_13` (Silhouette von hinten) | Mantel wie eine Wand hinter dem Reiter, Schweif breit bis zum Sprunggelenk, Platte hell mit geschwungener Kante, Flügel steil nach oben außen. |
| `dk_kopf`, `dk_kopf_3m` | `dk_02`, `dk_06` | Stirn breit, Augen groß mit schweren Lidern, Nüstern, Zaumzeug mit Stirn- und Nasenriemen, Kinnkette, Gebiss mit Ringen, Stirnschopf zwischen den Ohren, Ohren lang und oval. |
| `dk_reiter_nah`, `dk_reiter_3m` | `dk_06`, `dk_03` (Original-Kopf) | Pickelhaube mit Sternplatte oben, Lorbeerband am Fuß, Visier vorn, hoher Busch; Schnurrbart nach oben, Backenbart; Halsschutz; Epauletten, Schnüre und Orden auf der Brust. |
| `dk_genius`, `dk_genius_3m` | `dk_02`, `dk_06` | Gesicht rund, Haare mittig gescheitelt, bis zu den Schultern; kein Schleier. |
| `dk_sockel` | `dk_09` | Bastionswand aus großen, rau bossierten, fast schwarzen Quadern (Fugen etwa 1 m hoch), oben breites Schriftband „WILHELM DER GROSSE“, darunter Zahnschnitt, mittig ein flaches Relief: Adler mit nahezu waagerecht gespreizten Schwingen (etwa 55 Prozent der Wandbreite), Schlangen am Fuß, Sockel mit Eckblöcken; Flügel- und Schlangenrelief ist eingetieft (flach), nicht erhaben. Grünliche Moosflecken, hellere Regenspuren. |
| `dk_halle` | `dk_09`, `dk_04` | Drei Öffnungen je Seite zwischen Eckpfeilern, Wappenschilde mit Wappentier-Köpfen oben auf den Eckpfeilern, Schriftband „Nimmer wird das Reich zerstöret…“ über den Öffnungen, Gesims und Zahnschnitt, Stufendach mit Luken. |
| `dk_treppe` | `dk_09`, `dk_08` | Sehr breite Treppe, etwa 25 flache Stufen, helle Kanten, dunkle Fläche, Kopfsteinpflaster davor. |
| `dk_nacht` | (kein Nachtfoto) | Strahler bleiben; Bronze braun-grün, Kanten hell. |

Stand der Umsetzung gegenüber den Blättern: siehe Abschlussbericht (Abweichungen zuerst: Gesichter, Faltenwurf, Mähne, Reliefs sind Annäherungen).
