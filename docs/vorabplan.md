# Vorabplan: FPV-Sim „Koblenz Altstadt“

Stand: 2026-12-10 · zur Freigabe durch den Nutzer

## Zielgerät und Grafik

- **MacBook Air (M2 oder M3, lüfterlos).** Arbeitsspeicher noch offen; geplant wird vorsichtig für 8 GB.
- **Unity 6 mit URP** statt HDRP (Claudes Vorschlag): flüssige ≥ 60 fps auf dem Air sind beim FPV wichtiger
  als die letzten Grafikeffekte. Nicht final bestätigt.

## Was schon steht (heute erledigt)

Aus den echten, kostenlosen Daten wurde in dieser Sitzung eine 3D-Vorschau gebaut:

| Daten | Quelle | Ergebnis |
|---|---|---|
| 2.704 Gebäude mit echter Form und Dachform | LoD2, Landesamt RLP | als 3D-Modelle umgewandelt |
| Gelände 1 m genau | DGM1, Landesamt RLP | Höhenraster der Altstadt + Festungshang |
| Luftbilder 20 cm | DOP20, Landesamt RLP | Boden- und Dachtexturen (echte Dachfarben) |
| ~19.000 Bäume an echter Stelle | Oberflächenmodell DOM1 minus Gelände + Luftbild | Baumpositionen und -höhen |
| Straßen, Seilbahn | OpenStreetMap | Straßennetz für Verkehr, Rheinseilbahn |

Die Vorschaubilder sind damit **keine Erfindung**: Gebäude, Gelände, Bäume und Straßen stehen da, wo sie in
Koblenz wirklich stehen. Noch nicht echt sind Fassaden (Regel-Platzhalter), Bäume (Platzhalter-Form)
und das Deutsche-Eck-Denkmal (das fehlt in den LoD2-Daten und ist als Block angedeutet).

## Meine Schritte

1. **Flugkern (zuerst, ohne Stadt)**
   Unity-Projekt (URP), Pocket per USB als Joystick, Kalibrier-Bildschirm, eigene Flugphysik
   (Motoren, Akku, Prop-Wash), Betaflight-Rates, FPV-Kamera, OSD.
   *Abnahme: Du fliegst mit der Pocket auf einer Wiese und sagst, es fühlt sich richtig an.*
2. **Drohnen**
   Meteor75 Pro 2, Pavo20, dein 5-Zoll als Presets; Werkstatt-Menü. Feinabstimmung mit deinen
   Betaflight-Dumps und Blackbox-Logs.
3. **Stadt in Unity**
   Die heute gebaute Daten-Pipeline wird zum Unity-Import ausgebaut: Gebäude, Gelände, Luftbild, Bäume,
   Wasser von Rhein und Mosel, Kollision für Crashes. Stadt in Kacheln, damit sie auf dem Air flüssig läuft.
4. **Verkehr**
   Autos fahren auf dem echten Straßennetz, halten an Ampeln.
5. **Look**
   - Fassaden entlang deiner Lieblingsstrecken aus **deinen iPhone-Fotos** (Anleitung kommt von mir).
   - Übrige Fassaden: echte Farben, passende Fenster und Läden.
   - Deutsches-Eck-Denkmal, St. Kastor, Seilbahn, Schloss als Einzelmodelle.
   - Bessere Bäume, Straßenbeläge (Kopfsteinpflaster, Asphalt), Stadtmöbel aus kostenlosen
     CC0-Bibliotheken bzw. Higgsfield.
   - Licht, Wasser, Tag/Nacht.
6. **Feinschliff**
   Sound, DVR-Replay, optionale Gates, Credits.

## Was ich von dir brauche (wann)

| Wann | Was |
|---|---|
| jetzt | Freigabe dieses Plans + URP; Speichergröße des Macs |
| vor Schritt 1 | Unity Hub auf dem Mac installieren (kostenlos), Pocket per USB-C bereit |
| Schritt 2 | Betaflight `diff all` + Blackbox-Logs, Teileliste vom 5-Zoll |
| Schritt 5 | Fotos der Fassaden entlang deiner Lieblingsstrecken (Liste kommt von mir) |

## Bilder

- `docs/preview/render_*.png`: echte Vorschau aus den Koblenz-Daten (Stand „Rohbau“, Schritt 3).
- `docs/preview/ziel_*.png`: Zielbild für den fertigen Look (Schritt 5). Mit KI (Higgsfield) aus dem jeweiligen
  Render erzeugt; Kamera und Stadtgeometrie stammen aus dem Render, Materialien und Licht zeigen das Ziel.
  Kleine Abweichungen der KI im Detail sind möglich.

Quellenvermerk: ©GeoBasis-DE / LVermGeoRP 2025, dl-de/by-2-0 · © OpenStreetMap-Mitwirkende, ODbL.
