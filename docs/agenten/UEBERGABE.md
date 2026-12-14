# Übergabe (14.12.2026)

Kurzer Stand für die nächste Sitzung. Ausführlich: `docs/agenten/STAND.md`, Gesamtauftrag: `docs/digitaler_zwilling/AUFTRAG.md` und `PLAN.md`.

## Fertig und im Hauptzweig
- Drohnen: Air65 II und ERA 5 MEPS als Blender-Modelle, neutrale Namen ohne Marken (`docs/drohnen/NAMEN.md`).
- 26 Spielplätze, Karte mit Legende (Taste P), adaptive Auflösung, Menügröße, Schwebe-Knöpfe 20/30/40/50 %.
- Tageszeit (Sonnenstand Koblenz), Wetter-Kern, 63 Umgebungsklänge, Menüseite „Tageszeit“ (`docs/agenten/TAGZEIT.md`).
  Am 14.12. auf dem Mac kompiliert (Fix `c4c8c23`), im Spiel noch nicht ausprobiert, Klang nicht angehört.
- Schiffe: 7 Blender-Modelle und Fahrwege (`tools/schiffe/`, `schiffe.json`), noch nicht im Spiel.
- Seilbahn (Gondel-Modell), Fassadendetails, Deutsches Eck (Anlage, Inschriften): im Hauptzweig, auf dem Mac noch nicht vollständig geprüft (Fotos, fps).

## Auf eigenen Zweigen (nach Prüfung zusammenführen, Zweige danach löschen)
- `claude/grafik-wip`: Qualitätsprofile, TAA, Reflexionsproben, angefangene Foto-Stimmungen (Nebel, Wasserglitzern, Looks).
- `claude/eck-wip`, `haeuser-wip`, `claude/karte-wip`.

## Halbfertig, gesichert in `tools/zwischenstand/` (siehe LIESMICH.md)
- Denkmal Runde 3 (Figur in Blender), neue Bäume (Arten, Wind, Shader), Festung Ehrenbreitstein mit Fels.
  Ungeprüft; erst zurückkopieren, im Container mit Roslyn prüfen, dann auf dem Mac importieren und testen.

## Nächste Schritte
1. App bauen: `zsh "/Volumes/Externe SSD/FPV-Sim/tmp/haupt_build.sh"` (Import, Tests, Build nur bei grün; Status in `logs/haupt.status`).
2. Wip-Zweige einzeln auf dem Mac prüfen (Tests, Fotos, fps mit geschlossenem Editor) und zusammenführen.
3. Zwischenstände fertigbauen: Bäume, Festung, Denkmal; Schiffe ins Spiel; Foto-Stimmungen.
4. Weitere Wellen laut PLAN.md: Wasser mit Flow-Map, Kirchen, Brücken-Unterseiten, Stadtmobiliar, Materialklänge.
