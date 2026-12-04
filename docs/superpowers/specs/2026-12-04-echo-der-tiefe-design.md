# Echo der Tiefe – Design-Dokument

Stand: 2026-12-04 · Status: Entwurf zur Freigabe
Präsentation: https://claude.ai/artifact/PRgYGybfzf4PDoZAfFd9ED

## 1. Absicht

Der Besitzer will ein düsteres 3D-Rollenspiel auf seinem iPhone, das sich spielt wie
Gruppen-Dungeons in World of Warcraft: Tank, Heiler, Schaden, Gegnergruppen, Bosse mit
Mechaniken, farbige Beute. Es gibt keine offene Welt, nur ein Lager als Treffpunkt und
aufwendig gebaute Dungeons. Das Spiel soll ihn lange binden: langsam stärker werden,
seltene Beute jagen. Es läuft als Web-App im Browser und liegt auf dem Homescreen.

Optische Vorlagen (vom Besitzer): Höhlenkarten in Draufsicht (türkise Grotte, violette
Kristallhöhle, Eishöhle, fackelbeleuchtete Höhle, Underdark-Karte) für Farben und
Stimmung; Gameplay-Bilder aus PC-MMOs für die Kameraperspektive (Third-Person hinter
dem Helden, Fähigkeitenleiste unten).

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- WoW-artiges Dungeon-Gefühl: Rollen, Bedrohung (Aggro), Gegnergruppen, Boss-Mechaniken.
- Düsterer, stimmungsvoller Look: dunkle Grundtöne, leuchtende Akzente (Türkis, Violett,
  Eisblau, Fackelglut), Nebel, Leuchten.
- Stabile 60 fps auf dem iPhone des Besitzers.
- Langzeitmotivation: Stufe 1–60, Talente, Beute in vier Stufen, danach endlose
  „Tiefenstufen“.
- Adaptiver Sound, der der Lage folgt und Spannung erzeugt. Kostenlos und rechtlich sauber.

**Nicht-Ziele (jetzt)**
- Offene Welt, Questgeber, Crafting, Handel zwischen Spielern, Chat.
- Echte Mehrspieler-Gruppen (kommt in Phase 4).
- App-Store-Veröffentlichung.

**Anti-Ziele (wäre ein Fehlschlag, selbst wenn es technisch läuft)**
- 1:1-Kopien von WoW-Dungeons, -Namen, -Bossen oder -Grafik. Bauprinzip ja, Inhalte eigen.
- Ruckeln, Überhitzung nach wenigen Minuten, Bedienung, die auf dem Touchscreen hakt.
- Grelle, bunte Comic-Optik; Beute, die sich wertlos anfühlt; Fortschritt, der in
  wenigen Stunden durch ist.
- Assets mit unklarer Lizenz im Repo.

## 3. Rahmenbedingungen

- **Gerät:** iPhone 17 Pro Max, iOS 27.2, Safari. Nur dieses Gerät muss hervorragend laufen;
  ältere iPhones sollen spielbar sein, sind aber kein Abnahmekriterium.
- **Plattform:** Web-App (PWA) im Querformat, Vollbild vom Homescreen, offline spielbar.
- **Hosting:** Vercel, Konto des Besitzers (Hobby-Plan). Freigabe liegt vor.
- **Repo:** `Keiserchristian-gif/Iphone`, öffentlich (Claude kann die Sichtbarkeit nicht ändern;
  der Besitzer kann es jederzeit selbst auf privat stellen). Daher nur Assets mit CC0
  oder eigene Assets ins Repo. Dateien mit Weitergabeverbot (Sonniss, Pixabay, Mixkit)
  nicht roh einchecken.
- **Werkzeuge in der Cloud-Umgebung:** Node 22, Python 3.13 mit `bpy` (Blender 5.3, headless,
  getestet). Der bpy-Wheel hat kein Draco/Meshopt: Kompression danach mit `gltf-transform`.
- **Mac:** Wird voraussichtlich nicht gebraucht. Falls doch (z. B. Safari-Web-Inspector am
  iPhone zum Profilieren), kommt das ganz am Ende und der Besitzer wird vorher informiert.

## 4. Ansätze

### Grafik-Engine
| Ansatz | Vorteile | Nachteile |
|---|---|---|
| **Three.js** (gewählt) | Größtes Ökosystem (glTF, KTX2, Meshopt, Postprocessing), kleines Bundle, `WebGPURenderer` mit WebGL2-Rückfall | Spiel-Features (Physik, UI) selbst bauen |
| Babylon.js | Viel eingebaut (Physik, GUI, Inspector) | Schwereres Bundle, weniger Beispiele |
| PlayCanvas | Sehr schnell auf Mobilgeräten | Auf gehosteten Editor ausgelegt, passt schlecht zu skriptbasierter Blender-Pipeline |

Gewählt: Three.js. Auf iOS 27.2 wird `WebGPURenderer` genutzt, mit automatischem Rückfall auf
WebGL2 für ältere Geräte. Version wird fest gepinnt.

### Mitspieler
| Ansatz | Bewertung |
|---|---|
| **KI-Begleiter zuerst, Server später** (gewählt, vom Besitzer bestätigt) | Spielbar ohne Server, Gruppengefühl sofort; Spiellogik wird so gebaut, dass sie später auf einem Server laufen kann |
| Sofort Mehrspieler-Server | Hohe Kosten und Aufwand, ohne Mitspieler leer |
| Nur Solo ohne Gruppe | Verliert den WoW-Kern (Rollen) |

## 5. Entscheidungen des Besitzers

1. Look, Spielablauf und Beute-System wie in der Präsentation: freigegeben.
2. Eigene Dungeons nach WoW-Bauprinzip statt Kopien: freigegeben.
3. Erst KI-Begleiter, Mehrspieler später: freigegeben.
4. Name „Echo der Tiefe“: freigegeben.
5. Beute-Farben Grün, Blau, Lila, Gold; Gold nur von Bossen.
6. Veröffentlichung über sein Vercel-Konto: freigegeben.
7. Arbeit am Mac, falls nötig, als Letztes.
8. 3D-Figuren komplett selbst in Blender bauen (kostenlos, ohne fremde Lizenzen).
9. Der Besitzer testet während Phase 1 regelmäßig Vorschau-Links am iPhone und schickt
   Screenshots der Leistungsanzeige.
10. Vier spielbare Klassen ab Phase 1: Tank, Nahkämpfer, Magier, Schurke – je zwei Talentbäume.

## 6. Spieldesign

### 6.1 Spielschleife
Lager → Dungeon und Schwierigkeit wählen → Gegnergruppen → Bosse → Beute und Erfahrung →
zurück ins Lager (Ausrüstung, Talente, Händler). Ein Lauf: 15–25 Minuten, jederzeit
pausierbar (Pause speichert den Stand im Dungeon nicht über einen App-Neustart hinaus;
Abbruch = zurück ins Lager, Beute bleibt).

### 6.2 Kampf (WoW-artig, für Touch angepasst)
- Ziel-basiert: Gegner antippen = Ziel. Ohne Ziel wählt eine Fähigkeit automatisch den
  nächsten Gegner vor dem Helden.
- Automatischer Grundangriff auf das Ziel in Reichweite.
- Fähigkeiten mit globaler Abklingzeit (1,0 s) und eigenen Abklingzeiten; Ressource je Klasse
  (Wut, Mana, Energie).
- Bedrohung (Aggro): Gegner greifen an, wer die meiste Bedrohung erzeugt; Tank-Fähigkeiten
  erzeugen viel Bedrohung, Spott erzwingt sie.
- Ausweichrolle (Abklingzeit 6 s) zum Verlassen von Bodeneffekten.
- Zauber von Gegnern haben sichtbare Zauberleisten und können teils unterbrochen werden.
- Bodeneffekte werden 1–1,5 s vorher klar angezeigt (leuchtende Markierung).
- Spieler und Begleiter sterben einzeln; stirbt die ganze Gruppe: zurück zum letzten
  Kontrollpunkt (Eingang oder nach dem letzten Boss), Gegner seitdem setzen sich zurück.

### 6.3 Klassen (Entscheidung des Besitzers: vier spielbare Klassen ab Phase 1)
| Klasse | Rolle | Ressource | Waffe | Kernfähigkeiten (Start) |
|---|---|---|---|---|
| Wächter | Tank | Wut | Schwert und Schild | Schildschlag, Spott, Donnerhieb (Fläche), Schildwall (Abwehr) |
| Berserker | Nahkampf | Wut | Zweihänder oder zwei Waffen | Wuchtschlag, Wirbelwind (Fläche), Ansturm (heranspringen), Kniesehne (verlangsamt) |
| Arkanist | Magier, Fernkampf | Mana | Stab | Feuerkugel, Frostlanze (verlangsamt), Flammenring (Fläche), Gegenzauber (Unterbrechen) |
| Schattenklinge | Schurke, Nahkampf | Energie + Kombopunkte | Zwei Dolche | Finstere Klinge, Giftstich, Ausweiden (Finisher), Tritt (Unterbrechen) |

**Heiler (Lichtweber):** in Phase 1 nur als KI-Begleiter, nicht spielbar (Builder-Entscheidung,
damit jede Gruppe geheilt wird). Spielbar frühestens ab Phase 2, wenn der Besitzer das möchte.

**Talentbäume – je Klasse zwei:**
| Klasse | Baum 1 | Baum 2 |
|---|---|---|
| Wächter | **Bollwerk:** Blocken, Schadensreduktion, Gruppe schützen | **Blutwacht:** Lebensentzug, Selbstheilung über verursachten Schaden |
| Berserker | **Schlächter:** schwere Einzelschläge, Hinrichten unter 20 % Leben | **Raserei:** zwei Waffen, schnelle Angriffe, Wut-Stapel |
| Arkanist | **Feuer:** Brand-Effekte, Explosionen, Flächenschaden | **Frost:** Verlangsamen, Einfrieren, kritische Eislanzen |
| Schattenklinge | **Gift:** Gifte und Schaden über Zeit | **Schatten:** Tarnung, Hinterhalt, Sprung hinter das Ziel, hoher Sofortschaden |

Regeln (klassisch, Builder-Entscheidung zu den Zahlen):
- Ab Stufe 2 ein Talentpunkt pro Stufe (59 Punkte bis Stufe 60), frei auf beide Bäume verteilbar
  (Mischformen möglich).
- Jeder Baum hat 7 Reihen; eine Reihe öffnet sich nach je 3 Punkten im selben Baum. Talente haben
  1–3 Ränge (meist Zahlenwerte, einige verändern Fähigkeiten); Reihe 7 ist eine starke neue
  Fähigkeit.
- Umskillen im Lager kostenlos.
- **Phase 1** (bis Stufe 10, also 9 Punkte): Reihen 1–3 jedes Baumes vollständig ausgearbeitet;
  Reihen 4–7 sind im Talentfenster sichtbar, aber gesperrt („ab Phase 2“).

Weitere Grundfähigkeiten bekommt jede Klasse alle paar Stufen.

### 6.4 KI-Begleiter
- Die Gruppe hat immer fünf: Tank, Heiler, drei Schaden. Der Spieler füllt die Rolle seiner
  Klasse, Begleiter füllen den Rest (z. B. Spieler = Arkanist → Begleiter: Wächter, Lichtweber,
  Berserker, Schattenklinge). Spielt der Spieler nicht den Tank, führt der Wächter-Begleiter:
  er läuft zu Gegnergruppen erst, wenn der Spieler das Signal „Weiter“ gibt oder nahe bei ihm steht.
- Folgen dem Spieler in Formation, greifen dessen Ziel an.
- Rollenlogik: Heiler heilt nach Dringlichkeit und weicht Bodeneffekten aus; Schaden
  unterbricht Zauber, wenn möglich; alle verlassen Bodeneffekte.
- Befehle über ein kleines Menü: „Ziel angreifen“, „zurückziehen“, „hier warten“.
- Bewusst nicht perfekt: kleine Reaktionsverzögerung (0,3–0,6 s), damit der Spieler zählt.

### 6.5 Dungeons
Bauprinzip (alle Dungeons): ein Hauptweg mit Seitenpfaden, 3–4 Bosse, Gegnergruppen aus
gemischten Typen (Nahkampf, Zauberer, Heiler), ein Ereignis in der Mitte, Abkürzung bzw.
Kontrollpunkt nach jedem Boss, Endboss als Höhepunkt mit Phasen.

| Dungeon | Stufen | Stimmung | Endboss |
|---|---|---|---|
| Versunkene Grotte | 1–10 | Türkise Becken, schwarzer Fels, Schmugglerreste | Gezeitenkrake |
| Glutstollen | 10–20 | Zwergenmine, Fackeln, Lava, Lorenfahrt | Der Schmelzmeister |
| Kristallschlund | 20–30 | Violette Kristalle, Spinnenwesen | Die Brutmutter |
| Frostgruft | 30–40 | Eisblaue Königsgruft, Untote | Die Eiskönigin |
| Moderhain | 40–50 | Unterirdischer Pilzwald, Gift, Sporen | Der Wurzelgolem |
| Thron der Leere | 50–60 | Tiefste Ebene, Leere, Violett-Schwarz | Endboss in drei Phasen |

**Phase-1-Dungeon „Versunkene Grotte“ (detailliert):**
1. Eingang: Strand in einer Höhle, Licht fällt von oben (Lichtschacht), 2 Gruppen Krabbenwesen.
2. Schmugglerlager: 3 Gruppen Schmuggler (Schläger, Armbrustschütze, Feldscher als Heiler).
   **Boss 1 – Kapitän Rask:** wirft Pulverfässer (Bodeneffekt), ruft zwei Schläger bei 50 %.
3. Ereignis: Flut steigt – die Gruppe muss über Felsinseln zu einer höheren Ebene, während
   Wellen von Krabbenwesen angreifen (ca. 90 s).
4. Leuchtende Becken: 3 Gruppen Wasserwesen (Zauberer mit unterbrechbarem „Wasserstrahl“).
   **Boss 2 – Die Muschelhexe:** Schutzblase, die erst zerschlagen werden muss; unterbrechbare
   Heilung.
5. Tiefe Kammer am See. **Endboss – Gezeitenkrake:** Tentakel schlagen auf markierte Flächen;
   Phase 2 (unter 40 %): Tentakel greifen Begleiter, Wasser steigt, Kampffläche schrumpft.

**Fallen, Hebeltür, Flüche (aus der Präsentation, Phase 1 in kleiner Form):**
Druckplatten-Fallen im Schmugglerlager (sichtbar, wenn man aufpasst), eine Hebeltür vor
der tiefen Kammer (zwei Hebel, je von einem Seitenpfad), die Muschelhexe belegt Gruppenmitglieder
mit einem Fluch, den der Lichtweber-Begleiter entfernt.

**Abwechslung bei Wiederholung (Builder-Entscheidung):** Bei jedem Lauf werden die Gruppen
aus einem Pool zusammengestellt (Typen, Anzahl, Positionen leicht variiert), und jede dritte
Gruppe kann ein „Elite“-Merkmal haben (z. B. „gepanzert“, „rasend“).

### 6.6 Fortschritt
- Stufe 1–60. Erfahrung bis zur nächsten Stufe: `XP(L) = round(250 · L^1.6)` (Startwert, Balance
  später). Gegner geben Erfahrung abhängig von Stufe und Typ; Bosse viel.
- Zielspielzeit: Stufe 1–10 ca. 3 h, 10–30 ca. 15 h, 30–60 ca. 40 h.
- Gegner in einem Dungeon passen sich der Gruppenstufe innerhalb der Dungeon-Spanne an.
- **Gegenstandsstufe (iLvl):** Durchschnitt der getragenen Ausrüstung, bestimmt, welche
  Schwierigkeit machbar ist.
- **Schwierigkeit unter Stufe 60 (Builder-Entscheidung):** „Normal“ und „Heroisch“.
  Heroisch wird freigeschaltet, wenn die Gruppe die Höchststufe des Dungeons erreicht
  (Grotte: Stufe 10): Gegner auf Höchststufe +2, mehr Leben und Schaden, höheres iLvl, doppelte
  Chance auf Lila und Gold. In Phase 1 also: Grotte normal (1–10), danach heroisch.
- **Tiefenstufen (ab Stufe 60):** Jeder Dungeon mit Stufe +1, +2, … ohne Obergrenze; Gegner
  +10 % Leben/Schaden je Stufe, Zeitlimit, Bonus-Effekte ab +4; bessere Beute.

### 6.7 Beute
- Ausrüstungsplätze: Kopf, Schultern, Brust, Hände, Beine, Füße, Hauptwaffe, Nebenhand,
  Ring, Schmuckstück.
- Werte: Stärke/Beweglichkeit/Intellekt (je nach Klasse), Ausdauer, Tempo, kritische Treffer,
  Rüstung.
- Seltenheit (Anteil an allen Beutestücken, Startwerte):

| Stufe | Farbe | Anteil | Quelle | Werte |
|---|---|---|---|---|
| Ungewöhnlich | Grün | 70 % | Normale Gegner | 1–2 Zusatzwerte |
| Selten | Blau | 25 % | Gegner und Bosse | 2–3 Zusatzwerte, höheres iLvl |
| Episch | Lila | 5 % | Meist Bosse | 3–4 Zusatzwerte, Set-Boni |
| Legendär | Gold | 1–2 % pro Boss | **Nur Bosse** | Einzigartige Fähigkeit |

- Bosse geben immer mindestens ein blaues Teil. Beute wird für den Spieler gewürfelt;
  Begleiter haben feste, mit der Spielerstufe wachsende Werte (kein eigener Beute-Anteil).
- **Umfang Phase 1 (Builder-Entscheidung):** alle vier Farbstufen; drei legendäre Gegenstände
  mit echter Spezialfähigkeit (z. B. „Schildschlag wirft Welle zurück“); Set-Boni erst ab Phase 3.
- Händler im Lager: kauft Beute für Gold-Münzen, verkauft Tränke.

### 6.8 Steuerung und Oberfläche
Querformat. Links schwebender Joystick (Laufen), rechte Bildschirmhälfte wischen = Kamera,
unten rechts sechs Fähigkeiten + Ausweichrolle, Gegner antippen = Ziel. Oben links
Gruppenleben, oben Mitte Boss-Leben, oben rechts Minikarte. Safe Areas (Dynamic Island,
Home-Leiste) werden berücksichtigt. Kein Zoom, kein Text-Markieren.

## 7. Grafik und Stil

- Palette: Nachtblau `#0A0F1C` als Grundton; Akzente Grottentürkis `#3FD6C1`, Kristallviolett
  `#7A4DFF`, Eisblau `#9FD3FF`, Fackelglut `#F0A24A`, Moosgrün `#5E8C3A`.
- Ziel ist stimmungsvoller, leicht stilisierter Realismus (kein Fotorealismus wie in
  PC-Spielen): handgemachte Wirkung der Höhlenkarten in 3D.
- Licht: in Blender vorberechnete Lichtkarten und Umgebungsverdeckung; Fackeln und
  Kristalle als leuchtende Materialien; 2–4 Echtzeit-Lichter nahe der Gruppe.
- Effekte: Nebel, Leuchten (Bloom, halbe Auflösung), Vignette, Tonemapping in einem Durchgang;
  Partikel für Zauber, Wasser, Staub.
- Schatten: Kontaktschatten unter Figuren; höchstens eine Schattenkarte.

## 8. Technik

### 8.1 Aufbau
- TypeScript, Vite, Three.js (gepinnt).
- **Spiellogik getrennt von der Darstellung:** Simulation mit festem Takt (30 Hz) in einem
  eigenen Modul ohne Three.js-Abhängigkeit, damit sie später auf einem Server laufen kann.
  Darstellung interpoliert zwischen Simulationsschritten.
- Daten (Klassen, Fähigkeiten, Gegner, Beute-Tabellen, Dungeons) als JSON/TS-Daten, nicht im Code
  verstreut, damit Balance leicht anpassbar ist.
- Kollision: Navigationsnetz pro Dungeon (aus Blender exportiert) für Laufwege von Spieler,
  Begleitern und Gegnern.

### 8.2 Leistungsbudget (Startwerte, am Gerät zu prüfen)
- Ziel 60 fps fest (ProMotion-120 Hz nicht nötig); optionaler Akku-Modus 30 fps.
- ≤ 150 Zeichenaufrufe, ≤ 300 k sichtbare Dreiecke, Texturen als KTX2, Geometrie mit Meshopt.
- Pixelverhältnis höchstens 2, dynamische Auflösung, wenn ein Bild länger als 16 ms braucht.
- Texturspeicher gesamt deutlich unter 300 MB.

### 8.3 Asset-Pipeline
- Blender (bpy, headless) per Python-Skript: Höhlengeometrie, Requisiten, Lichtkarten-Backen
  (Cycles auf CPU), Export als glTF/GLB.
- Nachbearbeitung mit `gltf-transform` (Meshopt, KTX2).
- **Figuren und Animationen (Entscheidung des Besitzers): alles selbst in Blender per Skript
  gebaut** – Held, Begleiter, Gegner, Bosse inklusive Rig und Animationen (Laufen, Angriff,
  Zaubern, Treffer, Tod). Kein Mixamo, keine bezahlten KI-Generatoren. Der Look darf dadurch
  einfacher und kantiger sein; Wirkung entsteht über Licht, Materialien, Silhouette und Effekte.
- **Qualitäts-Bausteine für Blender (alle kostenlos, CC0 bzw. in Blender enthalten):**
  Poly Haven (fotogescannte Felsmodelle, Texturen, HDRIs; 37 Felsmodelle erreichbar),
  ambientCG (PBR-Materialien für Stein, Eis, Moos, Holz, Metall), Rigify (in Blender enthalten,
  für Skelette der Figuren), MakeHuman/MPFB (realistische Menschenkörper als Basis für Held und
  Begleiter, Lizenz der Ausgabe CC0 – Einsatz headless wird zu Beginn getestet). Rüstung,
  Gegner und Bosse werden darauf aufbauend per Skript modelliert.
- CC0-Assets (z. B. Kenney, Quaternius) nur, wo sie zum düsteren Stil passen (Requisiten,
  Texturen). Herkunft und Lizenz jeder Datei in `ASSET_CREDITS.md`.

### 8.4 Audio
- Web Audio API mit eigenem schlanken Wrapper.
- Musik in Schichten (gleichzeitig gestartet, Lautstärke je Lage): Erkunden → Gegner nah →
  Kampf → Boss; bei wenig Leben Tiefpass-Filter und Herzschlag.
- Kurze Signaltöne (Entdeckt, Sieg, legendäre Beute) im Takt.
- Raumklang mit HRTF für die nächsten wichtigen Quellen; Höhlenhall per im Code erzeugter
  Impulsantwort.
- Im Code erzeugt: Dröhnen, Wind, Tropfen, Herzschlag, Spannungsanstieg vor Bossen.
- Samples: Freesound (nur CC0), Kenney, OpenGameArt (nur CC0). Format AAC (`.m4a`).
- **Musikquelle (Builder-Entscheidung):** CC0-Musik in Schichten gibt es kaum. Daher Musik
  überwiegend im Code erzeugt (Dröhnen, Streicherflächen aus Samples einzelner CC0-Instrumente,
  Trommeln), ergänzt um CC0-Stücke mit nachweisbarer Lizenz. Keine KI-Musik mit unklarer Lizenz.
- iOS: Audio beim ersten Tippen freischalten; `navigator.audioSession.type = "playback"`;
  bei Unterbrechung „Tippen zum Fortsetzen“; eigener Stumm-Schalter im Spiel.

### 8.5 Speichern und App
- Spielstand in IndexedDB, `navigator.storage.persist()` bei jedem Start; zusätzlich
  Export/Import als Code im Menü (Schutz vor Datenverlust).
- PWA: Manifest (Vollbild, Querformat), Service Worker (Workbox) für Offline-Betrieb.
- Veröffentlichung über Vercel; jede Version auf dem Entwicklungszweig erzeugt einen Link.

### 8.6 Messen am Gerät
- Leistungsanzeige im Spiel (fps, Bildzeit, Zeichenaufrufe, Dreiecke), per Einstellung ein-
  und ausschaltbar.
- Zuerst eine Benchmark-Szene (volle Grotten-Dichte, 5 Helden, 15 Gegner, Effekte), die der
  Besitzer über einen Vorschau-Link am iPhone öffnet, bevor der Rest gebaut wird.

## 9. Fahrplan

| Phase | Inhalt | Abnahme |
|---|---|---|
| **1 – Probe-Dungeon** | Lager (einfach), Versunkene Grotte komplett, 4 Klassen spielbar (Wächter, Berserker, Arkanist, Schattenklinge) mit je 2 Talentbäumen (Reihen 1–3), Heiler als KI-Begleiter, Gruppe immer aus 5 (Spieler + 4 KI-Begleiter), Stufe 1–10, Beute aller Stufen, adaptiver Sound, PWA, Vercel | Auf dem iPhone 17 Pro Max: 60 fps im Dungeon, ein kompletter Lauf ohne Fehler, Spielstand bleibt nach Neustart |
| 2 – Ausbau | Glutstollen + Kristallschlund, Talentreihen 4–5, Stufe 1–30, ggf. Heiler spielbar | |
| 3 – Endgame | Alle 6 Dungeons, Stufe 60, Tiefenstufen, Sets | |
| 4 – Mehrspieler | Server (z. B. Colyseus), Konten, echte Gruppen | |

Nach jeder Phase testet der Besitzer auf dem iPhone und gibt Rückmeldung.

## 10. Wenn Präsentation und Dokument sich widersprechen

Dieses Dokument gilt. Was aus der Präsentation fehlte (Fallen, Hebeltür, Flüche), ist oben ergänzt.

## 11. Dem Builder überlassen

- Genaue Zahlenwerte (Schaden, Leben, Abklingzeiten, Fallraten) innerhalb der Startwerte.
- Konkrete Ordnerstruktur, Test-Werkzeuge, Animationssystem, Partikelsystem.
- Welche CC0-Figuren/Animationen genutzt werden, solange Stil und Lizenz passen.
- Aussehen der Menüs im Rahmen der Palette und der Schriften (Cinzel für Überschriften,
  Inter für Text).
