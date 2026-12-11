# Stand (kurz halten, höchstens 90 Zeilen; wer etwas ändert, schreibt diese Datei neu statt anzuhängen)

Zuletzt geändert: Karten-Agent A, Runde 2 (Prüfung des Baus `66a338a`), 11.12.2026

## Was gilt
- **Geprüft:** Bau von Karten-Agent B bis `2eb9505` (Arbeits-App, Fotos `photos_k4g`, 4K `photos_k4g_4k`, Testwiese
  `photos_k4e_wiese`). Urteil: **nicht fertig.** Kein Punkt 1 bis 29 hat sein Urteil geändert.
- **Tests:** Unity-Tests **89 von 89** bestanden (`repo` per Fast-Forward auf `66a338a`, `ci` neu importiert mit
  `logs/imp_r2a.log`, Tests `logs/test_r2a.xml`). Kern-Tests 71 von 71 (Meldung Bau-Agent, `b88f68e`).
- **Logs `k4g`:** Import, Bau, Fotolauf und 4K-Lauf ohne `error CS`, ohne Shader-Fehler, ohne Ausnahme (grep).
- **fps:** nur mit offenem Editor gemessen: 99,7 / 60,4 (`logs/bench_k4g_open.txt`). **Gültige Messung mit
  geschlossenem Editor fehlt weiter:** auch dem Prüfer wurde das Beenden des Editors (Prozess 78263) verweigert.
  Der Nutzer muss den Editor selbst schließen oder das Schließen erlauben; danach `./bench_work.sh <tag> 40`.
- **Mac:** `_host: mac`, am Netzteil. Editor des Nutzers läuft weiter (78263), `repo` steht jetzt auf `66a338a`.
- **Werkzeug Prüfer:** `tmp/r2a/sheet.swift` setzt mehrere Fotos/4K-Ausschnitte zu einem Bild zusammen
  (`swift sheet.swift out.jpg <spalten> <breite> a.jpg "b.png@x,y,w,h" …`), spart Bild-Aufrufe.
  Prüfbilder dieser Runde: `tmp/r2a/reg1.jpg`, `reg2.jpg`, `cmp1.jpg`, `ov4k.jpg`, `c1.jpg` bis `c3.jpg`, `wiese.jpg`.
- **4K-Fotos:** `VIEWS4K="a,b" ./work_cycle.sh <tag> …` schreibt `photos_<tag>_4k`; `WIESE=1` die Testwiese.
- **Echte Fotos:** `docs/agenten/REFERENZ.md`. **Reihenfolge (Nutzer):** erst die Karte fertig, dann die Drohnen.

## Offene Mängel (Prüfung Runde 2, Karten-Agent A)
| id | Schwere | Mangel (Beleg) |
|---|---|---|
| R1-01 | wichtig | Bordstein am Friedrich-Ebert-Ring: in `k4c_4k/boden_bordstein` kein Spalt mehr sichtbar, aber sehr hoher Granitblock; Nachweis in 4K am aktuellen Stand fehlt |
| R1-02 | wichtig | Kaimauern sauber, aber nicht wie echt: am Rhein senkrechte Mauer statt gepflasterter Schrägböschung mit Rampen und Anlegern (`rheinufer_04`), vor dem Schloss Mauer statt breiter Stufen (`schloss_03`), keine Geländer, Versprünge an der Moselseite der Spitze (`c1.jpg`) |
| R1-03 | wichtig | Rest: gezackte Kerbe am Fahrbahnrand, gestrichelte Linie in der Kehle des Mauerabsatzes (Meldung Bau-Agent, vom Prüfer nicht neu gesehen) |
| R1-04 | wichtig | Eck (`k4c_4k/eck_spitze`, `c1.jpg`): Platz glatt grau mit weichen dunklen Flecken und verwaschenen Bändern statt gleichmäßig hell; Kieskorn nicht sichtbar; Pfeilerhalle und offene Arkaden im Sockel fehlen (glatte Wände), keine Fahnenmasten, keine Geländer, Reiter grob |
| R1-05 | wichtig | offen (Boden Bergstation und Ufer Ehrenbreitstein) |
| R1-06 | wichtig | Gras des Geländes mit weichen, verwaschenen Rändern und hellen Flecken (`k4g_4k/dach_ziegel`, `boden_oben`, `c2.jpg`, `c3.jpg`); kartierter Rasen dagegen sauber (`k4g_4k/boden_rasen`) |
| R1-07 | wichtig | Flachdächer im 4K glatt grau mit weichen Schlieren, kein Kieskorn, keine Attika, keine Aufbauten (`k4g_4k/boden_oben`) |
| R1-08 | wichtig | Schaufenster: bunte Klötze statt Auslagen (`c1.jpg` unten, `c3.jpg` unten), Punkt 24 nicht begonnen |
| R1-10 | wichtig | bestätigt in `k4g_4k/boden_oben`: dunkler Fahrstreifen endet als runde Zunge auf hellerem Asphalt |
| R1-11 | wichtig | Testwiese gebaut, aber im Überflug deutliches Schachbrett aus hellen und dunklen Kacheln (`wiese_hoch`); Betonbau und Tore einfarbige Kästen; Vordergrund im 4K weich |
| R1-20 | wichtig | gültige fps-Messung mit geschlossenem Editor fehlt (Schließen verweigert); offen gemessen 60,4 bei 1 %, keine Reserve |
| R2-01 | wichtig | 4K-Tour am aktuellen Stand unvollständig: `k4g_4k` hat nur 5 Ansichten; Eck, Kaimauern, Bordstein nur aus älteren Läufen (`k4b_4k`, `k4c_4k`). Nächster Lauf: alle Ansichten der Mängel in 4K |
| R2-02 | wichtig | fast weiße, verwaschene Bodenflächen mit weichen Grünübergängen und unscharfen Baumschatten an der Balduinbrücke und an der Seilbahn-Talstation (`k4g/balduin_deck`, `seilbahn_tal`); echt rötlich-graues Pflaster (REFERENZ, Moselufer) |
| R2-03 | wichtig | Pflaster über Geländebuckeln an Hausfüßen am Peter-Altmeier-Ufer und Fels-Textur auf Geländestufe neben der Alten Burg (`k4c_4k/kaimauer_mosel`, `c1.jpg`) |
| R2-04 | klein | weißes schräges Rechteck auf der Fahrbahn an der Ampel, weiche helle/dunkle Flecken im Gehweg (`k4g_4k/boden_oben`, `c2.jpg`) |
| R2-05 | klein | `check_streets`: 0,03 km Stufen über 20 mm, größte 0,233 m bei (179,8 / 632,5) |
| R1-12 bis R1-19 | klein | offen wie in Runde 1 (Splitter am Bordstein, Gebäude 1652, Ansichten, Kartenrand, Bruchstein zu groß und bunt `c3.jpg`, Laub durch Dach, Brücke/Stationen/Autos schlicht, CS0219 `FacadeGen.cs:618`) |

Behoben und am Foto bestätigt: Streifen auf den Kaimauern (`k4g/kaimauer_eck` gegen `k4a`), Rinde der Stämme
(R1-09, `k4c_4k/boden_bordstein`, `k4g_4k/rheinufer_fpv`), kartierter Rasen scharf (`k4g_4k/boden_rasen`).
Rückschritte in 16 kleinen Ansichten (`reg1.jpg`, `reg2.jpg`): keine gefunden.

## Nächste Schritte (Bau-Agent), in dieser Reihenfolge
1. Nutzer: Editor schließen lassen, dann fps 40 s messen (R1-20).
2. R1-06 und R2-02 (Gras- und Bodenränder scharf, Boden an Balduinbrücke/Seilbahn als Pflaster), R1-10, R1-07.
3. R1-04 (Platz gleichmäßig hell, Pfeilerhalle, Fahnen, Geländer), R1-02 (Schräge am Rhein, Stufen am Schloss).
4. R1-11 Kachelmuster der Testwiese, R2-03, R1-05, R1-08 (Punkt 24), R1-03-Rest, kleine Mängel.
5. Jeder Lauf mit `VIEWS4K` für alle betroffenen Ansichten (R2-01).
