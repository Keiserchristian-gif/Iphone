# Neutrale Drohnennamen und ihre Vorbilder (nur für die Entwicklung)

Stand 13.12.2026. Im Spiel stehen keine Hersteller- oder Produktnamen mehr: weder im Menü, in der Werkstatt, auf der Karte, im
OSD, bei der Basisauswahl beim USB-Einlesen noch auf den Modellen (Aufdrucke, Logos). Diese Tabelle sagt, welche echte Drohne
hinter welchem Namen steht, damit Werte und Quellen nachvollziehbar bleiben. Sie gehört nicht in das Spiel.

| Name im Spiel | Taste | interne id (bleibt) | Vorbild (Arbeitsname) |
|---|---|---|---|
| Whoop 75 (1S) | 1 | `meteor75pro` | BETAFPV Meteor75 Pro |
| Cinewhoop 2" (3S) | 2 | `pavo20` | BETAFPV Pavo20 |
| Freestyle 5" (eigener Quad) | 3 | `nazgul5` | iFlight Nazgul5 (Quad des Nutzers) |
| Freestyle 5" Carbon | 4 | `era5` | itsFPV ERA 5 (altes prozedurales Modell) |
| Whoop 65 (1S) | 5 | `air65ii` | BETAFPV Air65 II Freestyle |
| Freestyle 5" Neon (HD) | 6 | `era5meps` | itsFPV ERA 5 O4 mit MEPS SZ2207 V2, DJI O4 Air Unit Pro |

Die ids, Dateinamen, Ordner (`Art/Drones/Era5`, `air65ii`) und Klassennamen (`DroneRig.Air65.cs`) bleiben, weil gespeicherte
Setups (`setups/<id>.json`), die gespeicherte Drohnenwahl und Tests daran hängen; der Spieler sieht sie nicht.

## Teile mit geänderten Namen

| neu | vorher | Vorbild |
|---|---|---|
| 2207 1750KV | SZ2207 V2 1750KV | MEPS SZ2207 V2 |
| 2207 1950KV | SZ2207 V2 1950KV | MEPS SZ2207 V2 |
| 5.1x4.5x3 (rauchschwarz) | SZ5145 5.1x4.5x3 (rauchschwarz) | MEPS SZ5145 |
| 4.9x4.2x3 | SZ4942 4.9x4.2x3 | MEPS SZ4942 |

Gespeicherte Setups behalten alle Werte; beim Laden bekommen die Teile nur den neuen Namen (`PartsLibrary.NeutralName`,
`SetupData.NeutralizePartNames`, Test `OldSavedPartNames_GetTheirNeutralNames`). Ein vom echten Flugregler eingelesener
`craft_name` ist Nutzerdatum und bleibt, wie er ist.

## Aufdrucke auf den Modellen (neutral ersetzt)

| Modell | vorher | jetzt |
|---|---|---|
| Whoop 65: Akku | LAVA-Schriftzug, Flaggenmuster, BETAFPV auf der Kappe, „BT2.0“ | eigene Grafik (Wabenmuster, Blitzstreifen), „1S 320mAh 3.8V HV“, Kappe ohne Schrift |
| Whoop 65: Platine | „Matrix 1S 5IN1 II“, „BETAFPV“, Logo-Dreieck | „FC 1S 5IN1“, „FC-1S V2.1“, Bestückungsrahmen statt Logo |
| Whoop 65: Kameraplatine | Seriennummer der Originalkamera | „CM65-HD 2508“ (erfunden) |
| Whoop 65: Motor | „0702 25000KV“, „Freestyle“-Schriftzug | „0702“ / „25000KV“ und eigene Strichmarke |
| Freestyle 5" Neon: Motor | MEPS-Logo, „SZ2207“, „II KV1750“, Prüfzeichen | „2207 · 1750KV“ und Strichmarke |
| Freestyle 5" Neon: Videosender, Kamera, Antennen | dji-Zeichen, „O4 AIR UNIT PRO“ | „HD VTX“, Kenndaten ohne Marke, glatte Antennenkappen |
| Freestyle 5" Neon: Druckteile | STL-Ableitungen itsFPV (CC BY-NC-SA): Kufen, Kamera-Einlagen, Antennenhalter, Kabelhalter | eigene Konstruktion: Rosetten-Kufe, rundes TPU-Lager, Halter mit Rohrstutzen; Käfig neu (siehe ERA5_MODELL.md) |

Knotennamen in den Spielmodellen sind ebenfalls neutral: Wurzel `Freestyle5` bzw. `Whoop65`, `Motor2207_XX`, `HD_Camera`,
`HD_VTX`, `VTX_Antenna_X`. Ältere Commits enthalten die alten Aufdrucke und STL-Ableitungen noch (Git-Geschichte wird nicht
umgeschrieben).
