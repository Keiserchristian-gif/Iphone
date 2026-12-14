# Zwischenstand gestoppter Agenten (14.12.2026)

Nutzer hat am 13.12. alle Agenten gestoppt. Hier liegt ihr unfertiger, **ungeprüfter** Spielcode,
bewusst außerhalb von `unity/FPVSim/Assets`, damit Unity ihn nicht kompiliert.

- `Editor/Denkmal.cs`, `Runtime/Game/TreeField.cs`: geänderte Fassungen; die Änderungen als Diff in `aenderungen_Denkmal_TreeField.patch` (gegen 0fae74a).
- Denkmal Runde 3: `Editor/Denkmal3Figur.cs` (Skripte in `tools/denkmal3/`).
- Vegetation: `Runtime/Core/Vegetation.cs`, `Runtime/Game/BaumBibliothek.cs`, `BaumKollider.cs`, `Editor/VegetationAssets.cs`, `Shaders/Baum*.shader|hlsl` (Skripte in `tools/vegetation/`).
- Festung: `Runtime/Core/FestungData.cs`, `data/festung/festung.bytes` (gehört nach `data/citydata/festung/`; Skripte in `tools/festung/`).

Weitermachen: Dateien an ihren Pfad unter `unity/FPVSim/Assets/FPVSim/` zurückkopieren, Patch anwenden,
im Container mit Roslyn prüfen, dann auf dem Mac importieren und testen.
