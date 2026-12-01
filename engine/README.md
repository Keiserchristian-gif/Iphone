# scan2cad Engine

Wandelt 3D-Scan-Netze (OBJ, PLY, STL) in STEP, STL und OBJ für CAD um.
Die Engine wird von der Mac-App als Hilfsprozess aufgerufen.

## Installation

```sh
python3 -m venv .venv && . .venv/bin/activate && pip install -e '.[test]'
```

Tests: `pytest`.

## Aufruf

```sh
scan2cad convert auftrag.json
scan2cad --version
```

Das Ergebnis steht als JSON auf **stdout** (sonst nichts; reines ASCII,
Umlaute als `\u00fc` usw.). Meldungen von
OpenCASCADE und Tracebacks gehen nach **stderr**. Exit-Code 0 bei `ok: true`,
1 bei `ok: false`.

## Auftrag

```json
{"input": "/pfad/scan.obj", "input_unit": "m", "max_triangles": 50000,
 "outputs": [{"format": "step-mesh", "path": "/pfad/teil.step"},
             {"format": "stl", "path": "/pfad/teil.stl"},
             {"format": "obj", "path": "/pfad/teil.obj"}]}
```

- `input_unit` (`"m"`, `"cm"`, `"mm"`) und `max_triangles` sind optional
  (Standard `"m"` und `50000`). Die Ausgabe ist immer in Millimetern.
- `max_triangles` ist ein Richtwert (siehe Warnungen).
- Formate: `step-mesh` (STEP AP214, Volumenkörper bzw. offene Fläche), `stl`, `obj`.
- Zielordner werden bei Bedarf angelegt. Eine Ausgabe darf nicht die
  Eingabedatei sein.
- Texturen, Materialien und Farben der Eingabe werden ignoriert; ausgegeben
  wird nur die Geometrie (OBJ ohne MTL/Texturbild).

## Ergebnis

Erfolg:

```json
{"ok": true, "engine_version": "0.1.0",
 "outputs": [{"format": "step-mesh", "path": "..."}],
 "stats": {"triangles": 12, "watertight": true, "bbox_mm": [100.0, 100.0, 100.0],
           "removed_components": 0, "filled_holes": false},
 "warnings": []}
```

`stats` und `warnings` beschreiben das exportierte Netz (nach Säubern und
Vereinfachen). `warnings` ist eine Liste deutscher Hinweise; der Auftrag
ist trotzdem erfolgreich. Mögliche Warnungen:

- Netz nicht geschlossen: "Das Netz ist nicht geschlossen. Das STEP enthält
  eine offene Fläche statt eines Volumenkörpers."
- Dreieckslimit nicht erreicht: "Das Netz konnte nur auf N Dreiecke
  reduziert werden." (das beste erreichte Ergebnis wird exportiert)
- Unplausible Größe (größte Ausdehnung unter 1 mm oder über 5000 mm):
  "Das Teil ist … mm groß. Vermutlich ist die Einheit falsch (input_unit '…')."

Fehler:

```json
{"ok": false, "engine_version": "0.1.0",
 "error": {"code": "file_not_found", "message": "Datei nicht gefunden: ..."}}
```

## Fehlercodes

| Code | Bedeutung |
|---|---|
| `invalid_job` | Auftrag fehlt/ungültig oder Pflichtfelder fehlen |
| `invalid_option` | Unbekanntes Format, ungültige Option (z. B. `max_triangles`) oder Ausgabe = Eingabedatei |
| `invalid_unit` | Unbekannte `input_unit` |
| `file_not_found` | Eingabedatei existiert nicht |
| `unsupported_format` | Eingabeformat nicht unterstützt (erlaubt: .obj, .ply, .stl) |
| `empty_mesh` | Datei enthält keine Dreiecke oder nach dem Säubern bleiben keine übrig |
| `simplify_failed` | Vereinfachung reduziert das Netz praktisch nicht (unter 5 %) |
| `step_conversion_failed` | Netz konnte nicht in eine STEP-Form umgewandelt werden |
| `step_write_failed` | STEP-Datei konnte nicht geschrieben werden |
| `output_write_failed` | Zielordner oder Ausgabedatei (STL/OBJ) konnte nicht angelegt bzw. geschrieben werden |
| `internal_error` | Unerwarteter Fehler (Traceback auf stderr) |
