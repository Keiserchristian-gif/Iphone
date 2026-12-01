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

Das Ergebnis steht als JSON auf **stdout** (sonst nichts). Meldungen von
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
- Formate: `step-mesh` (STEP AP214, Volumenkörper bzw. offene Fläche), `stl`, `obj`.
- Zielordner werden bei Bedarf angelegt.

## Ergebnis

Erfolg:

```json
{"ok": true, "engine_version": "0.1.0",
 "outputs": [{"format": "step-mesh", "path": "..."}],
 "stats": {"triangles": 12, "watertight": true, "bbox_mm": [100.0, 100.0, 100.0],
           "removed_components": 0, "filled_holes": false},
 "warnings": []}
```

Ist das Netz nach dem Säubern nicht geschlossen, enthält `warnings`:
"Das Netz ist nicht geschlossen. Das STEP enthält eine offene Fläche statt eines Volumenkörpers."

Fehler:

```json
{"ok": false, "engine_version": "0.1.0",
 "error": {"code": "file_not_found", "message": "Datei nicht gefunden: ..."}}
```

## Fehlercodes

| Code | Bedeutung |
|---|---|
| `invalid_job` | Auftrag nicht lesbar, kein gültiges JSON oder Pflichtfelder fehlen |
| `invalid_option` | Unbekanntes Format oder ungültige Option (z. B. `max_triangles`) |
| `invalid_unit` | Unbekannte `input_unit` |
| `file_not_found` | Eingabedatei existiert nicht |
| `unsupported_format` | Eingabeformat nicht unterstützt (erlaubt: .obj, .ply, .stl) |
| `empty_mesh` | Datei oder Netz enthält keine Dreiecke |
| `simplify_failed` | Vereinfachung erreicht das Dreieckslimit nicht |
| `step_conversion_failed` | Netz konnte nicht in eine STEP-Form umgewandelt werden |
| `step_write_failed` | STEP-Datei konnte nicht geschrieben werden |
| `internal_error` | Unerwarteter Fehler (Traceback auf stderr) |
