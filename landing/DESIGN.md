# Design: FPV Koblenz Simulator – Warteliste

Richtung: dunkel, filmisch, technisch. Übernimmt den bereits freigegebenen Look der Reels
(`docs/film/STORY_STIL.md`, `tools/reel_vorlage/STIL.md`), damit Reel und Seite wie ein Produkt wirken.
Hinweis: UXKIN war nicht verbunden, die Richtung stützt sich auf die vorhandene Marke, nicht auf Vergleichsseiten.

## Farbe (nur dunkel; die Seite hat keinen Hell-Modus)
| Token | Wert | Rolle | Kontrast auf --bg |
|---|---|---|---|
| --bg | #060607 | Grund (wie im Reel) | – |
| --bg-raised | #0e0e11 | Karten, Eingabefeld | – |
| --line | #26262c | Linien, Rahmen | – |
| --text | #f2f2f4 | Fließtext, Überschriften | 18:1 |
| --text-muted | #9a9aa3 | Zweittext, Hinweise | 6,6:1 |
| --accent | #ff6a2b | Hauptknopf, Links, Hervorhebung (die Maskottchen-Farbe) | 7,1:1 |
| --on-accent | #060607 | Schrift auf Akzentfläche | 7,1:1 |
| --ok | #5fd38d | Erfolgsmeldung | 10:1 |
| --error | #ff6b6b | Fehlermeldung | 7,5:1 |
Es gibt genau einen Akzent. Keine Verläufe als Schmuck; erlaubt sind der weiche Schimmer hinter dem Hero
(Radialverlauf, wie im Reel) und feines Korn.

## Schrift
- Anzeige und Text: Montserrat (800 für Titel in Großbuchstaben, 600 für Zwischentitel, 400 Fließtext), selbst gehostet, keine externe Anfrage.
- Monospace für Kleinbeschriftungen, Zahlen, Werte: `ui-monospace, "SF Mono", Menlo, monospace`.
- Skala (rem): 0.8125 · 1 · 1.125 · 1.375 · 1.75 · 2.5 · clamp(2.5, 7vw, 5). Fließtext 1 rem (16 px), Zeilenhöhe 1.6, Textspalte max. 62 ch.

## Abstand und Breite
8-px-Skala: 4 · 8 · 16 · 24 · 32 · 48 · 72 · 112. Inhaltsbreite 1120 px, Textspalte 680 px. Abschnitte 72 px (Handy) bis 112 px (Desktop) Abstand.
Layout nicht durchgehend zentriert: Hero und Abschnittsköpfe linksbündig, Zentrierung nur beim Schlussaufruf.

## Form und Tiefe
Radius: 6 px (Felder, Knöpfe), 14 px (Karten), volle Rundung nur für Pillen. Keine Schatten außer dem Neon-Leuchten (`0 0 24px rgba(255,106,43,.35)`) am Hauptknopf im Fokus/Hover.
Kanten über 1-px-Linien in --line.

## Bausteine
- **Hauptknopf:** Fläche --accent, Schrift --on-accent, 600, 48 px hoch. Hover: heller + Leuchten; Fokus: 2 px Ring --text mit 2 px Abstand; deaktiviert: 40 % Deckkraft.
- **Zweitknopf / Link:** Rahmen --line bzw. Text --accent mit Unterstreichung.
- **Eingabefeld:** --bg-raised, Rahmen --line, 48 px hoch, Beschriftung immer sichtbar über dem Feld; Fokus Rahmen --accent.
- **Karte:** --bg-raised, Rahmen --line, Radius 14, Inhalt links ausgerichtet; nie drei gleiche Karten in Reihe als Hauptinhalt.
- **Pille:** Mono 0.8125 rem, Großbuchstaben, Rahmen --line (z. B. „macOS · Apple Silicon“).
- **Navigation:** schmale Leiste oben, Wortmarke links, ein Knopf „Warteliste“ rechts; auf dem Handy nur Wortmarke und Knopf.
- **Fußzeile:** Mono-Kleintext, Quellenangaben, Datenschutz, Impressum.

## Bilder und Symbole
- Platzhalter für echte Spielbilder sind sichtbar markiert („Bildschirmfoto folgt“). Es werden keine Renderings als Spielbilder ausgegeben.
- Ersatzweise Strichgrafik im Neon-Stil des Reels (SVG, 2 px Kontur, Leuchten per `drop-shadow`): Drohne, Funke, Karte. Symbole: eigene SVG-Linien (2 px), keine Emojis.
- Bewegung: nur Aufzeichnen der Linien und sanftes Einblenden; vollständig aus bei `prefers-reduced-motion`.

## Texton
Du-Ansprache, sachlich, Fachbegriffe wie Piloten sie nutzen (Acro, Rates, PID, Prop-Wash). Keine Termin-, Preis- oder Erfolgsversprechen. Markennamen nur neutral („EdgeTX-Funke“, „75-mm-Whoop“).
