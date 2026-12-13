KOBLENZ DIGITAL TWIN – ULTRA REALISTIC OPEN WORLD FPV SIMULATOR

1. Übergeordnetes Ziel

Überarbeite die bereits vorhandene Koblenz-Map meines FPV-Simulators grundlegend und entwickle sie zu einer außergewöhnlich realistischen, geografisch korrekten und hochdetaillierten digitalen Rekonstruktion der echten Stadt Koblenz weiter.

Die beigefügten Screenshots zeigen den bisherigen Entwicklungsstand. Verwende sie zur Analyse vorhandener Schwachstellen, nicht als alleinige Vorlage für die endgültige Qualität.

Das Ziel ist keine Stadt, die lediglich Ähnlichkeiten mit Koblenz besitzt. Das Ziel ist ein digitaler Zwilling, bei dem Menschen, die Koblenz kennen, ihre Stadt unmittelbar wiedererkennen.

Die visuelle Qualität soll sich an folgenden Referenzen orientieren:

* Microsoft Flight Simulator
* Google Earth 3D
* Uncrashed FPV Drone Simulator
* Unreal Engine 5 City Environments
* Professionelle Photogrammetrie
* Hochwertige Architekturvisualisierungen
* Fotorealistische Open-World-Spiele

Die technische Umsetzung erfolgt weiterhin innerhalb meines bestehenden Unity-6-URP-Projekts für macOS und Apple Silicon.

Jede noch so kleine sichtbare Einzelheit muss berücksichtigt werden. Keine generischen Gebäude, keine kantigen Rundungen, keine pixeligen Texturen und keine lieblos platzierten Objekte.

2. Bestehendes Projekt analysieren

Untersuche zunächst das vollständige vorhandene Projekt.

Analysiere:

* Aktuelle Stadtgeometrie
* Vorhandene Geländedaten
* Gebäudemodelle
* Materialien
* Texturen
* Beleuchtung
* Vegetation
* Wasseroberflächen
* Seilbahnsystem
* Straßen und Gehwege
* Kollisionsgeometrien
* Performance
* Speicherverbrauch
* Aktuelle LOD-Systeme

Erstelle vor größeren Änderungen einen wiederherstellbaren Git-Stand.

Überarbeite vorhandene brauchbare Komponenten, anstatt funktionierende Systeme unnötig zu entfernen.

Die bereits entwickelten Drohnen, Flugphysik, Steuerungen und Menüs müssen weiterhin vollständig funktionieren.

3. Echte geografische Daten verwenden

Verwende reale geografische Daten als Grundlage für die gesamte Stadt.

Offizielle Datenquellen:

https://lvermgeo.rlp.de/geodaten-geoshop/open-data

https://lvermgeo.rlp.de/produktinformationen/geotopografie/3d-geodaten/3d-gebaeudemodell

https://geoportal.koblenz.de/

https://www.openstreetmap.org/

Nutze nach Möglichkeit:

* Amtliche LoD2-Gebäudemodelle
* Digitale Geländemodelle DGM1
* Digitale Oberflächenmodelle
* Hochauflösende Orthofotos
* Verfügbare Laserscandaten
* Gebäudekataster
* OpenStreetMap-Geometrien
* Tatsächliche Straßenverläufe
* Reale Gebäudepositionen
* Reale Gebäudehöhen
* Tatsächliche Dachformen
* Verfügbare Baumkataster
* Gewässergeometrien
* Brückengeometrien
* Vermessungsdaten
* Historische Architekturaufnahmen

Lade geeignete und rechtlich nutzbare Datensätze tatsächlich herunter und integriere diese.

Beachte sämtliche Nutzungsbedingungen, Lizenzvorgaben und Namensnennungspflichten. Verwende geschützte Karten- und Photogrammetriedaten nicht ohne entsprechende Erlaubnis.

Transformiere alle Geodaten sauber in ein gemeinsames Koordinatensystem und anschließend in lokale Unity-Koordinaten.

Ein Unity-Meter muss exakt einem realen Meter entsprechen.

Verhindere geografische Verschiebungen, Höhenfehler, ungenaue Skalierungen und falsch positionierte Gebäude.

4. Größe und Abdeckung der Spielwelt

Die Map soll nicht nur aus einem kleinen Bereich rund um das Deutsche Eck bestehen.

Entwickle eine zusammenhängende, frei befliegbare Stadtlandschaft.

Priorisiere zunächst einen hochdetaillierten Kernbereich mit folgenden Orten:

* Deutsches Eck
* Koblenzer Altstadt
* Rheinanlagen
* Moselufer
* Festung Ehrenbreitstein
* Stadtteil Ehrenbreitstein
* Schlosspark
* Kurfürstliches Schloss
* Jesuitenplatz
* Görresplatz
* Münzplatz
* Florinsmarkt
* Zentralplatz
* Löhrstraße
* Schängelbrunnen
* Basilika St. Kastor
* Liebfrauenkirche
* Florinskirche
* Alte Burg
* Balduinbrücke
* Europabrücke
* Pfaffendorfer Brücke
* Koblenzer Seilbahn

Erweitere die Umgebung anschließend schrittweise um weitere Stadtteile und Landschaftsbereiche.

Die entfernte Umgebung muss ebenfalls der tatsächlichen Topografie entsprechen.

Keine abrupt endenden Stadtlandschaften, künstlichen Horizontgrenzen oder sichtbaren Kartenränder.

5. Deutsches Eck – höchste Detailpriorität

Das Deutsche Eck ist das wichtigste Wahrzeichen der Map und muss außergewöhnlich präzise rekonstruiert werden.

Kaiser-Wilhelm-Denkmal

Rekonstruiere sämtliche Bestandteile:

* Kaiser Wilhelm I.
* Anatomisch korrekt modelliertes Pferd
* Begleitfigur
* Kleidung und Uniformdetails
* Gesichtszüge
* Mähne und Schweif
* Bronzeoberfläche
* Patina
* Originalgetreue Sockelgeometrie
* Inschriften
* Steinverzierungen
* Säulen
* Bögen
* Aussparungen
* Treppenanlagen
* Plattformen
* Geländer

Die Statue darf keinesfalls durch eine grobe Silhouette oder ein vereinfachtes Platzhaltermodell ersetzt werden.

Verwende hochauflösende Referenzaufnahmen aus möglichst vielen Perspektiven.

Gesamte Anlage

Rekonstruiere außerdem:

* Exakte Form der Landspitze
* Tatsächlichen Verlauf der Ufermauern
* Unterschiedliche Geländehöhen
* Sämtliche Treppenstufen
* Pflastersteine
* Bodenplatten
* Flaggenmasten
* Originale Flaggenanordnung
* Sitzgelegenheiten
* Beleuchtung
* Hinweisschilder
* Begrünung
* Kleine Mauern
* Wege
* Übergänge zwischen Land und Wasser

Die Landspitze darf nicht wie eine glatte, weiße Betonfläche aussehen.

Berücksichtige kleine Farbabweichungen, natürliche Abnutzung, Fugen, feine Verschmutzungen und realistische Steinstrukturen.

6. Festung Ehrenbreitstein

Rekonstruiere die komplette Festungsanlage anhand realer Geodaten, Luftbilder und Architekturaufnahmen.

Berücksichtige:

* Exakte Gebäudeanordnung
* Unterschiedliche Mauerhöhen
* Historische Festungsmauern
* Bastionen
* Innenhöfe
* Torbögen
* Fenster
* Türen
* Durchgänge
* Treppen
* Brüstungen
* Dachformen
* Dachziegel
* Schornsteine
* Geländer
* Historische Sandsteinstrukturen
* Natürliche Felsformationen
* Felswände
* Vegetation
* Aussichtspunkte

Die Festung darf nicht einfach aus einer Reihe rechteckiger Gebäude bestehen.

Modelliere die charakteristischen historischen Formen und Höhenunterschiede sorgfältig aus.

Auch der darunterliegende Felsmassivbereich benötigt eine realistische Geometrie mit Schichtungen, natürlichen Unebenheiten und glaubwürdigen Übergängen zur Vegetation.

7. Koblenzer Seilbahn

Die Seilbahn muss vollständig neu bewertet und bei Bedarf detaillierter rekonstruiert werden.

Die aktuell sichtbaren einfachen Gondelgehäuse und Aufhängungen entsprechen noch nicht dem gewünschten Qualitätsniveau.

Rekonstruiere das reale Dreiseil-Umlaufbahnsystem anhand offizieller technischer Informationen und Originalaufnahmen.

Gondeln

Jede Gondel benötigt:

* Originalgetreue Außenform
* Sauber abgerundete Ecken
* Realistische Fensterflächen
* Transparente Verglasung
* Fensterrahmen
* Türen
* Türfugen
* Originalbeschriftungen
* Gondelnummern
* Dachkonstruktion
* Unterboden
* Innenraum
* Sitzgelegenheiten
* Haltestangen
* Realistische Materialübergänge
* Feine Gummidichtungen

Die Gondeln dürfen nicht aus einfachen schwarzen Würfeln bestehen.

Seilbahntechnik

Modelliere die sichtbaren technischen Bauteile:

* Tragseile
* Zugseile
* Laufwerke
* Rollen
* Aufhängungen
* Befestigungen
* Stahlkonstruktionen
* Stützen
* Umlenkmechanismen
* Talstation
* Bergstation

Verwende reale Abmessungen und korrekt positionierte Seilbahnkomponenten, soweit dokumentiert.

Animation

Implementiere:

* Kontinuierlich fahrende Gondeln
* Gleichmäßige Abstände
* Realistische Fahrgeschwindigkeiten
* Leichte Pendelbewegungen
* Dezente Windbewegungen
* Korrekte Ausrichtung entlang des Seilverlaufs
* Realistische Beleuchtung der Kabinen bei Nacht

Die Seile müssen aus der Nähe sauber und rund dargestellt werden.

Keine verpixelten Linien, frei schwebenden Gondeln oder geometrisch falschen Aufhängungen.

8. Koblenzer Altstadt

Die Altstadt muss auch bei Flügen unmittelbar auf Straßenhöhe überzeugend aussehen.

Erstelle keine generischen Gebäudewürfel mit sich ständig wiederholenden Fenstertexturen.

Jedes charakteristische Gebäude benötigt seine tatsächliche Form und möglichst originalgetreue Fassade.

Berücksichtige:

* Gebäudebreite
* Gebäudehöhe
* Geschossanzahl
* Dachneigung
* Dachform
* Fassadenfarbe
* Fensteranzahl
* Fensterpositionen
* Fensterrahmen
* Fensterbänke
* Türen
* Hauseingänge
* Schaufenster
* Balkone
* Dachrinnen
* Fallrohre
* Schornsteine
* Dachgauben
* Markisen
* Fassadenschmuck
* Historische Ornamente
* Fachwerk
* Naturstein
* Putzstrukturen
* Hausnummern
* Straßenschilder

Fenster und Türen müssen in besonders detaillierten Bereichen echte räumliche Tiefe besitzen.

Verwende keine flachen aufgemalten Fenster als endgültige Lösung für Gebäude, die aus unmittelbarer Nähe betrachtet werden.

Rekonstruiere enge Gassen, Fußgängerzonen, Plätze und Straßenverläufe anhand der tatsächlichen Stadtgeometrie.

9. Kirchen und historische Gebäude

Besonders bekannte Bauwerke benötigen individuelle, hochwertige Einzelmodelle.

Dazu gehören:

* Basilika St. Kastor
* Liebfrauenkirche
* Florinskirche
* Kurfürstliches Schloss
* Alte Burg
* Rathaus
* Historische Gebäude am Jesuitenplatz
* Historische Gebäude am Münzplatz

Achte auf:

* Exakte Turmformen
* Historische Dachkonstruktionen
* Fensterbögen
* Kirchenfenster
* Steinverzierungen
* Ornamente
* Säulen
* Fassadenreliefs
* Dachziegel
* Kupferdächer
* Kirchturmuhren
* Originale Eingangsportale

Runde Türme, Bögen und Fenster dürfen keine sichtbaren Polygonstufen besitzen.

Die charakteristische Koblenzer Skyline muss bereits aus mehreren Kilometern Entfernung wiedererkennbar sein.

10. Straßen, Gehwege und Bodenoberflächen

Die gesamte Stadt benötigt detaillierte und abwechslungsreiche Bodenmaterialien.

Erstelle:

* Realistischen Asphalt
* Kopfsteinpflaster
* Natursteinpflaster
* Betonplatten
* Gehwegplatten
* Bordsteine
* Radwege
* Sandflächen
* Kieswege
* Rasenflächen
* Historische Platzbeläge

Berücksichtige außerdem kleine Details:

* Gullideckel
* Kanalabdeckungen
* Abflussrinnen
* Straßenmarkierungen
* Zebrastreifen
* Fahrbahnbegrenzungen
* Kleine Risse
* Reparaturstellen
* Verwitterung
* Reifenspuren
* Laub
* Dezente Verschmutzungen
* Materialfugen
* Höhenunterschiede

Sämtliche Übergänge zwischen Straßen, Gehwegen, Gebäuden und Grünflächen müssen sauber ausgearbeitet werden.

Asphalt darf nicht einfach eine einfarbige graue Fläche sein.

Verhindere sichtbare Texturwiederholungen und verschwommene Bodenoberflächen.

Besonders bei niedrigen FPV-Flügen muss die Bodenstruktur glaubwürdig bleiben.

11. Stadtmobiliar und kleinste Details

Eine realistische Stadt entsteht erst durch ihre vielen kleinen Objekte.

Rekonstruiere und platziere unter anderem:

* Straßenlaternen
* Historische Laternen
* Parkbänke
* Mülleimer
* Fahrradständer
* Poller
* Absperrungen
* Geländer
* Verkehrsschilder
* Ampeln
* Bushaltestellen
* Informationsschilder
* Werbetafeln
* Blumenkübel
* Außengastronomie
* Tische
* Stühle
* Sonnenschirme
* Parkautomaten
* Stromkästen
* Hydranten
* Brunnen
* Fahrradwege
* Schiffsanleger
* Treppengeländer

Platziere diese Objekte möglichst entsprechend ihrer tatsächlichen Position.

Verwende keine zufällige Objektverteilung, wenn reale Referenzdaten vorhanden sind.

Auch dünne Metallstangen, Geländer und Laternen müssen sauber modelliert und aus der Nähe glaubwürdig sein.

12. Spielplätze und Parkanlagen

Überarbeite sämtliche sichtbaren Parkanlagen und Spielplätze.

Insbesondere die auf den Screenshots dargestellte Schaukel muss hochwertiger und detaillierter modelliert werden.

Berücksichtige:

* Holzmaserung
* Abgerundete Holzbalken
* Metallverbindungen
* Schrauben
* Schweißstellen
* Ketten
* Schaukelsitze
* Befestigungspunkte
* Realistische Bodenmaterialien
* Sand
* Fallschutzflächen
* Kleine Unebenheiten
* Sitzbänke
* Zäune
* Bepflanzung

Weitere Spielgeräte sollen entsprechend ihrer realen Position und Bauform rekonstruiert werden, soweit Referenzdaten verfügbar sind.

Implementiere glaubwürdige leichte Bewegungen ausgewählter Objekte durch Wind.

13. Vegetation – grundlegende Überarbeitung

Die Vegetation muss deutlich realistischer werden als auf den aktuellen Screenshots.

Vermeide insbesondere identisch aussehende Bäume, grobe Blätterklumpen und sich wiederholende Baumformen.

Verwende verschiedene realistische Baumarten entsprechend dem tatsächlichen Baumbestand.

Berücksichtige:

* Unterschiedliche Baumhöhen
* Individuelle Kronenformen
* Realistische Stammverläufe
* Verzweigte Äste
* Feine Zweige
* Hochwertige Blätter
* Rindenstrukturen
* Wurzelbereiche
* Unterschiedliche Grüntöne
* Natürliche Blattdichte
* Kleine Lücken innerhalb der Baumkronen
* Lichtdurchlässigkeit der Blätter
* Realistische Schatten

Bäume müssen auch beim Durchfliegen der Kronen eine hochwertige und glaubwürdige räumliche Struktur besitzen.

Ergänze:

* Sträucher
* Büsche
* Wildpflanzen
* Blumen
* Gräser
* Bodendecker
* Moos
* Heruntergefallene Blätter

Nutze GPU Instancing und effiziente LOD-Systeme.

Implementiere natürliche Windbewegungen, wobei dünne Zweige stärker reagieren als massive Baumstämme.

Keine synchronen, künstlich gleichförmigen Bewegungen aller Bäume.

14. Rhein und Mosel

Das Wasser ist ein zentrales visuelles Element der gesamten Map.

Rekonstruiere die tatsächlichen Gewässerverläufe und Uferformen von Rhein und Mosel.

Die beiden Flüsse müssen an ihrer realen Position zusammenfließen.

Verwende ein hochwertiges, speziell für Fließgewässer entwickeltes URP-Wassersystem.

Berücksichtige:

* Unterschiedliche Wellenlängen
* Unterschiedliche Wellenhöhen
* Mehrschichtige Wasser-Normal-Maps
* Natürliche Strömungsrichtung
* Unterschiedliche Strömungsgeschwindigkeiten
* Fresnel-Effekt
* Realistische Reflexionen
* Abhängigkeit der Wasserfarbe von Beleuchtung und Umgebung
* Feine Oberflächenbewegungen
* Uferbereiche
* Dezente Gischt an Hindernissen
* Unterschiedliche Wellenstrukturen bei Wind
* Realistische Lichtreflexionen bei Sonnenuntergang
* Spiegelungen von Gebäuden und Straßenlaternen bei Nacht

Verwende eine geeignete Flow Map, um die Fließrichtungen am Deutschen Eck plausibel darzustellen.

Das Wasser darf nicht wie ein tropisches Meer, eine künstliche blaue Fläche oder ein sich ständig wiederholendes Wellenmuster aussehen.

Auch unmittelbar über der Wasseroberfläche muss die Darstellung überzeugen.

15. Schiffe und bewegliche Objekte

Ergänze glaubwürdigen, konfigurierbaren Schiffsverkehr auf Rhein und Mosel.

Modelliere unterschiedliche Schiffstypen:

* Frachtschiffe
* Flusskreuzfahrtschiffe
* Ausflugsschiffe
* Kleine Motorboote
* Passagierschiffe

Berücksichtige:

* Originalgetreue Proportionen
* Fenster
* Geländer
* Decks
* Navigationsbeleuchtung
* Aufbauten
* Schornsteine
* Antennen
* Anker
* Seile
* Rettungsringe

Implementiere realistische Wasserverdrängung, Bugwellen und Heckwellen.

Schiffe sollen sich entlang plausibler Fahrwege bewegen.

Ergänze optional Straßenverkehr, Fahrräder und Fußgänger als abschaltbare Umgebungssimulation.

Keine unnatürlichen Animationen, schwebenden Fahrzeuge oder Objekte, die durch andere Objekte hindurchfahren.

16. Brücken

Alle Brücken müssen anhand ihrer tatsächlichen Bauform rekonstruiert werden.

Berücksichtige:

* Brückenpfeiler
* Widerlager
* Historische Steinbögen
* Stahlkonstruktionen
* Fahrbahnen
* Geländer
* Fußgängerbereiche
* Beleuchtung
* Dehnungsfugen
* Unterseiten
* Tragstrukturen
* Treppen
* Zufahrten

Besonders die Unterseiten müssen detailliert sein, da sie im Simulator aus ungewöhnlichen Blickwinkeln betrachtet werden können.

Verwende geschlossene, kollisionsfähige Geometrien und realistische Materialien.

17. Tag-Nacht-Zyklus

Entwickle einen vollständig dynamischen Tag-Nacht-Zyklus mit unterschiedlichen atmosphärischen Zuständen.

Tageszeiten

* Sonnenaufgang
* Früher Morgen
* Vormittag
* Mittag
* Nachmittag
* Golden Hour
* Sonnenuntergang
* Blue Hour
* Nacht

Die Sonnenposition soll geografisch plausibel für Koblenz berechnet werden können.

Tageslicht

Berücksichtige:

* Physikalisch plausible Sonnenfarben
* Realistische Schattenlängen
* Weiche Schattenübergänge
* Indirekte Beleuchtung
* Atmosphärische Perspektive
* Natürliche Umgebungsreflexionen

Nachtbeleuchtung

Überarbeite die bereits vorhandene Nachtdarstellung vollständig.

Fenster dürfen nicht ausschließlich aus gleichmäßig leuchtenden weißen oder gelben Rechtecken bestehen.

Erstelle:

* Individuell beleuchtete Innenräume
* Unterschiedliche Fensterhelligkeiten
* Unterschiedliche Lichtfarben
* Teilweise geschlossene Vorhänge
* Unbeleuchtete Fenster
* Beleuchtete Schaufenster
* Warme Straßenlaternen
* Moderne LED-Straßenbeleuchtung
* Dezente Fassadenbeleuchtung
* Beleuchtete Wahrzeichen
* Beleuchtete Schiffe
* Beleuchtete Seilbahngondeln
* Realistische Lichtreflexionen auf Wasserflächen

Verhindere übertriebenes Bloom, künstliche Neonfarben und vollständig schwarze Bereiche ohne räumliche Tiefe.

Die Nachtszene soll wie eine hochwertige echte Nachtaufnahme aussehen.

18. Wetter und Atmosphäre

Implementiere ein modular einstellbares Wettersystem.

Wetterzustände:

* Sonnenschein
* Leicht bewölkt
* Stark bewölkt
* Nebel
* Leichter Regen
* Starker Regen
* Wind
* Optional Schnee

Berücksichtige:

* Realistische Wolkenstrukturen
* Dynamische Wolkenbewegungen
* Atmosphärischen Dunst
* Sichtweiten
* Bodennässe
* Wasserpfützen
* Nasse Straßenoberflächen
* Veränderte Wasserbewegungen
* Windbewegungen von Bäumen und Flaggen
* Realistische Lichtstimmungen

Bei Regen müssen sich Materialien physikalisch plausibel verändern.

Asphalt soll dunkler und reflektierender werden. Pfützen sollen sich an geeigneten Stellen bilden und Licht reflektieren.

Verwende performancegerechte Wettereffekte für Apple Silicon.

19. Fotorealistische Materialien

Erstelle hochwertige PBR-Materialien für sämtliche sichtbaren Oberflächen.

Insbesondere:

* Naturstein
* Sandstein
* Basalt
* Kopfsteinpflaster
* Beton
* Asphalt
* Holz
* Baumrinde
* Putz
* Fachwerk
* Ziegel
* Dachschiefer
* Bronze
* Kupfer
* Stahl
* Aluminium
* Glas
* Kunststoff
* Gras
* Erde
* Sand
* Wasser

Verwende bedarfsgerecht:

* Albedo Maps
* Normal Maps
* Roughness Maps
* Metallic Maps
* Ambient Occlusion Maps
* Height Maps
* Detail Maps
* Decals

Nutze hochauflösende 4K- und bei besonders wichtigen Objekten gegebenenfalls 8K-Texturen als Mastermaterialien.

Setze für die Spielversion geeignete Texturauflösungen, Mipmaps, Kompression und Texture Streaming ein.

Vermeide künstlich wirkende, zu saubere und sterile Materialien.

Reale Oberflächen besitzen kleine Unregelmäßigkeiten, Abnutzung, Verwitterung und individuelle Farbabweichungen.

20. Absolute Geometriequalität

Dieser Abschnitt besitzt höchste Priorität.

Sämtliche sichtbaren Objekte müssen über saubere, hochwertige Geometrien verfügen.

Verwende geeignete professionelle Modellierungstechniken:

* Smooth Shading
* Subdivision Surfaces
* Bevel Modifier
* Weighted Normals
* Saubere Mesh-Topologie
* Hochauflösende Kurven
* Präzise Boolean-Operationen
* Korrekte Normalenausrichtung
* Physikalisch plausible Materialstärken
* Hochwertiges UV-Unwrapping

Besonders runde Bauteile müssen sauber und kontinuierlich modelliert werden.

Dazu gehören:

* Straßenlaternen
* Geländer
* Flaggenmasten
* Kirchtürme
* Torbögen
* Seilbahngondeln
* Seilbahnrollen
* Metallrohre
* Brunnen
* Statuen
* Baumstämme
* Historische Verzierungen

Absolut verboten

* Sichtbare Polygonstufen
* Kantige Rundungen
* Pixelige Texturen
* Verschwommene Fassaden
* Gezackte Konturen
* Flackernde Kanten
* Z-Fighting
* Fehlerhafte Schatten
* Schwebende Gebäude
* Schwebende Bäume
* Überlappende Geometrien
* Löcher im Gelände
* Fehlerhafte Normalen
* Grobe Texturwiederholungen
* Unnatürliche Materialreflexionen
* Generische Gebäudeersatzmodelle
* Low-Poly-Optik
* Sichtbare Kartenübergänge
* Abrupte LOD-Wechsel
* Unnötig sichtbare Pop-in-Effekte

Die Map darf unter keinen Umständen wie eine einfache prozedural generierte Stadt aussehen.

21. Spezielle Anforderungen für FPV-Flüge

Diese Stadt ist keine reine Architekturvisualisierung.

Sie muss aus allen Perspektiven frei befliegbar sein.

Optimiere die Umgebung sowohl für:

* Kleine 65-mm-Tiny-Whoops
* 75-mm-Whoops
* Cinewhoops
* 3,5-Zoll-Drohnen
* 5-Zoll-Freestyle-Drohnen
* Weitere vorhandene Drohnenprofile

Die Geometrie muss insbesondere bei sehr niedrigen Flughöhen überzeugen.

Berücksichtige:

* Flüge wenige Zentimeter über dem Boden
* Enge Gassen
* Unterschiedliche Geländehöhen
* Parkanlagen
* Frei befliegbare öffentliche Plätze
* Vegetation
* Große Höhen
* Schnelle Richtungswechsel
* Schnelle Vorwärtsflüge
* Langsame cinematische Flüge

Keine künstlichen unsichtbaren Wände innerhalb der vorgesehenen Spielbereiche.

Die Umgebung muss auch bei schnellen Bewegungen stabil dargestellt werden.

Verhindere flackernde Schatten, Texturflimmern, ungewollte Kamerasprünge und abrupte Qualitätswechsel.

22. Kollisionen

Erstelle zuverlässige und performanceoptimierte Kollisionsgeometrien.

Berücksichtige:

* Gebäude
* Dächer
* Böden
* Treppen
* Mauern
* Bäume
* Äste in relevanten Bereichen
* Laternen
* Geländer
* Straßenmobiliar
* Brücken
* Spielgeräte
* Bewegliche Objekte
* Wasseroberflächen

Verwende vereinfachte Collider, deren Silhouetten möglichst genau zur sichtbaren Geometrie passen.

Achte darauf, dass kleine Whoops nicht an unsichtbaren, zu großen Collidern hängen bleiben.

Verwende geeignete Verfahren zur kontinuierlichen Kollisionserkennung bei hohen Fluggeschwindigkeiten.

Implementiere unterschiedliche Kollisionsreaktionen und Sounds abhängig vom getroffenen Material.

23. Performanceoptimierung für MacBook Air M4

Die visuelle Qualität ist wichtig, aber die Simulation muss gleichzeitig flüssig spielbar bleiben.

Optimiere gezielt für Unity 6 URP und Apple Silicon.

Verwende:

* GPU Instancing
* SRP Batcher
* Occlusion Culling
* Frustum Culling
* LOD Groups
* HLOD-Systeme
* Texture Streaming
* Additive Scene Loading
* Asynchrones World Streaming
* Objekt-Pooling
* Effiziente Shader
* Reflection Probes
* Light Probes
* Optimierte Schatten
* Geeignete Anti-Aliasing-Verfahren
* Anisotrope Texturfilterung
* Dynamische Renderauflösung
* Performancegerechte Vegetation

Unterteile die gesamte Stadt in logisch strukturierte und dynamisch ladbare Sektoren.

Nutze bei großen Entfernungen ein Floating-Origin-System, falls dies zur Vermeidung numerischer Präzisionsprobleme notwendig ist.

Qualitätsprofile

Erstelle folgende auswählbare Grafikprofile:

Performance

Maximale Bildrate bei guter visueller Qualität.

Balanced

Ausgewogene Darstellung für den normalen Simulatorbetrieb.

High

Sehr hohe visuelle Qualität mit detaillierten Nahbereichen.

Ultra

Maximale Detailtreue, hochwertige Materialien, Vegetation und Reflexionen.

Cinematic

Maximale Renderqualität für Screenshots, Trailer und Präsentationen.

Strebe im Balanced-Profil eine möglichst stabile Bildrate von 60 FPS auf meinem MacBook Air M4 an.

Überprüfe die tatsächliche Performance durch Messungen und dokumentiere die erreichbaren Bildraten, Renderauflösungen und Frametimes.

Behaupte nicht, ein Performanceziel erreicht zu haben, wenn es nicht tatsächlich gemessen wurde.

24. Umgebungsgeräusche

Entwickle eine hochwertige räumliche Soundkulisse.

Berücksichtige:

* Rhein- und Moselwasser
* Wind
* Blätterrauschen
* Vogelgeräusche
* Entfernten Straßenverkehr
* Schiffsgeräusche
* Dezente Stadtgeräusche
* Kirchenglocken
* Seilbahngeräusche
* Regen
* Unterschiedliche Umgebungsakustik

Verwende räumliche 3D-Audioquellen.

Enge Gassen, offene Plätze und Gewässerbereiche sollen sich akustisch unterscheiden.

Die Drohnengeräusche müssen sich natürlich in die Umgebung integrieren.

Verhindere hörbar wiederholte Soundschleifen.

25. Automatisierte Erstellungspipeline

Entwickle eine reproduzierbare Pipeline zur Erstellung und Erweiterung der Stadt.

Verwende geeignete Werkzeuge wie:

* Blender
* Blender-Python-API
* Python
* GDAL
* QGIS
* GeoPandas
* CityGML-Importer
* Unity Editor Scripts
* C#
* Git

Die Pipeline soll folgende Schritte unterstützen:

1. Download zulässiger Geodaten.
2. Koordinatentransformation.
3. Geländeerstellung.
4. Import amtlicher Gebäudemodelle.
5. Verbesserung der Gebäudefassaden.
6. Erstellung hochwertiger Einzelobjekte.
7. Materialzuweisung.
8. Vegetationsplatzierung.
9. Erstellung von LOD-Modellen.
10. Erstellung der Collider.
11. Integration in Unity.
12. Performanceanalyse.
13. Qualitätskontrolle.

Dokumentiere alle Datenquellen, Lizenzen und verwendeten Koordinatensysteme.

Die Map soll später reproduzierbar erweitert und aktualisiert werden können.

26. Qualitätskontrolle anhand realer Referenzen

Führe nach jedem abgeschlossenen Bauabschnitt eine detaillierte Qualitätskontrolle durch.

Erstelle Vergleichsrenderings aus denselben Perspektiven wie reale Referenzaufnahmen.

Überprüfe:

* Gebäudeformen
* Dachformen
* Gebäudehöhen
* Gebäudeabstände
* Straßenverläufe
* Baumpositionen
* Geländehöhen
* Farben
* Materialien
* Oberflächen
* Schatten
* Wasserflächen
* Sichtachsen
* Skyline
* Kleinste sichtbare Details

Erstelle zusätzlich Vorher-Nachher-Vergleiche mit dem aktuellen Entwicklungsstand.

Teste die Map insbesondere aus folgenden Betrachtungshöhen:

* 5 cm
* 30 cm
* 1 m
* 5 m
* 20 m
* 50 m
* 100 m
* 150 m

Diese Höhen sind Testpositionen innerhalb der Simulation.

Erstelle sowohl Tages- als auch Nachtaufnahmen.

Kontrolliere besonders:

* Deutsches Eck
* Kaiser-Wilhelm-Denkmal
* Seilbahn
* Festung Ehrenbreitstein
* Rheinanlagen
* Altstadtgassen
* Vegetation
* Spielplätze
* Wasseroberflächen
* Historische Fassaden
* Kleine Straßenobjekte

Korrigiere erkannte Schwachstellen eigenständig.

Wiederhole den Vergleich, bis keine wesentlichen und vermeidbaren Abweichungen mehr vorhanden sind.

27. Tatsächliche Umsetzung

Erstelle nicht nur einen Plan, eine Beschreibung, eine schöne Vorschau oder ein Konzept.

Arbeite direkt am bestehenden Projekt, sofern du den notwendigen Zugriff besitzt.

Erstelle die tatsächlichen 3D-Modelle, Materialien, Texturen, Skripte und Unity-Szenen.

Führe notwendige Downloads, Datenkonvertierungen, Modellierungsarbeiten und Integrationen tatsächlich aus.

Arbeite in kontrollierten Bauabschnitten und überprüfe nach jeder größeren Änderung, ob das Projekt weiterhin funktioniert.

Verwende keine temporären Platzhalter als endgültige Lösung.

Dokumentiere fehlende Referenzen, geschätzte Abmessungen, technische Einschränkungen und noch nicht abgeschlossene Bereiche.

Täusche niemals eine abgeschlossene Umsetzung oder eine erfolgreiche Qualitätsprüfung vor.

28. Abschließender verbindlicher Qualitätsanspruch

Koblenz soll nicht einfach wie eine Stadt in einem Computerspiel aussehen.

Koblenz soll aussehen wie das echte Koblenz.

Jedes Gebäude, jede Straße, jede Treppe, jede Laterne, jedes Geländer, jede Baumkrone, jede Gondel und jede sichtbare Oberfläche muss mit größtmöglicher Sorgfalt ausgearbeitet werden.

Auch Details, die auf den ersten Blick kaum auffallen, müssen berücksichtigt werden.

Erfinde keine Architektur, wenn reale Informationen verfügbar sind.

Verwende keine groben Ersatzmodelle.

Sämtliche Rundungen müssen weich und sauber sein. Sämtliche Oberflächen müssen hochwertig und realistisch erscheinen. Sämtliche Texturen müssen ausreichend scharf sein.

Die Stadt muss sowohl aus großer Höhe als auch unmittelbar auf Bodenhöhe glaubwürdig aussehen.

Arbeite außergewöhnlich penibel, präzise, detailorientiert und selbstkritisch.

ZERO LOW POLY.

ZERO PIXELATED TEXTURES.

ZERO GENERIC BUILDINGS IN DETAILED AREAS.

MAXIMUM GEOGRAPHICAL ACCURACY.

MAXIMUM PHOTOREALISM.

MAXIMUM ATTENTION TO DETAIL.

Das Ziel ist einer der optisch hochwertigsten und geografisch detailgetreuesten FPV-Stadtsimulatoren, die sich auf Apple Silicon sinnvoll realisieren lassen.