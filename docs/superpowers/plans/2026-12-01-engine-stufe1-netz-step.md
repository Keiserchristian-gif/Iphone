# Engine Stufe 1 – Netz → Netz-STEP/STL/OBJ Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ein eigenständiges Python-Paket `scan2cad` mit Kommandozeile, das ein Scan-Netz (OBJ/PLY/STL) säubert, vereinfacht, in Millimeter umrechnet und als Netz-STEP (geschlossener Körper, wenn möglich), STL und OBJ exportiert.

**Architecture:** Pipeline aus kleinen Modulen (laden → säubern → vereinfachen → exportieren), gesteuert über eine JSON-Auftragsdatei; Ergebnis als JSON auf stdout. Die Mac-App (spätere Stufe) ruft genau diese Kommandozeile als Hilfsprozess auf; ein Server könnte dasselbe tun.

**Tech Stack:** Python ≥ 3.11, numpy, trimesh, fast-simplification, cadquery-ocp (OpenCASCADE), pytest.

**Spec:** `docs/superpowers/specs/2026-12-01-3d-scanner-design.md`

## Global Constraints

- STEP-Variante **AP214**, Einheit **Millimeter**.
- Netz-STEP Richtwert **≤ 50 000 Dreiecke** (Standardwert von `max_triangles`).
- Eingabe von Apple Object Capture ist in **Metern**; Standard `input_unit = "m"`, Ausgabe immer mm.
- Anti-Ziel: STEP muss als gültige Form wieder einlesbar sein (`BRepCheck_Analyzer.IsValid()`); geschlossenes Netz → **Solid**, offenes Netz → **Shell** plus Warnung.
- Fehlermeldungen für den Nutzer auf **Deutsch**; Fehlercodes englisch, maschinenlesbar.
- Keine binären Testdateien im Repo: Testnetze werden mit `trimesh.creation` erzeugt.
- Alles liegt unter `engine/`; keine Abhängigkeit auf Apple-Software.

## Review Focus

1. **Offenes / nicht geschlossenes Netz** (typisch bei Scans ohne Unterseite) – erwartet: kleine Löcher werden gefüllt; bleibt es offen, wird trotzdem ein STEP (Shell) geschrieben, `watertight: false` und eine deutsche Warnung. Test in Task 2 und Task 4.
2. **Falsche Einheit** – Netz in Metern muss als mm-Modell herauskommen (10 cm Würfel → bbox 100 mm). Test in Task 1 und Task 5.
3. **Sehr großes Netz** (Object Capture „raw“, > 1 Mio. Dreiecke) – wird auf `max_triangles` reduziert, STEP-Erzeugung von 50 000 Dreiecken < 60 s. Test in Task 3 und Task 4.
4. **Kaputte / leere / unbekannte Eingabedatei** – kein Absturz mit Traceback, sondern `{"ok": false, "error": {...}}` und Exit-Code 1. Test in Task 1 und Task 5.
5. **Pfade mit Leerzeichen und Umlauten** (macOS-Ordner „Gescannte Teile/Halterung ä.obj“) – müssen funktionieren. Test in Task 5.

---

## File Structure

```
engine/
  pyproject.toml              Paket, Abhängigkeiten, Einstiegspunkt scan2cad
  README.md                   Installation, Aufruf, JSON-Format
  src/scan2cad/
    __init__.py               __version__
    errors.py                 EngineError(code, message)
    mesh_io.py                load_mesh, Einheiten-Umrechnung
    cleanup.py                clean_mesh -> CleanReport
    simplify.py               simplify_mesh
    step_mesh.py              mesh_to_shape, write_step
    pipeline.py               Job/Result-Datentypen, run_job
    cli.py                    main(argv) -> Exit-Code
  tests/
    conftest.py               Fixtures: Testnetze
    test_mesh_io.py
    test_cleanup.py
    test_simplify.py
    test_step_mesh.py
    test_cli.py
```

---

### Task 1: Paketgerüst, Fehler-Typ, Netz laden mit Einheiten

**Files:**
- Create: `engine/pyproject.toml`, `engine/src/scan2cad/__init__.py`, `engine/src/scan2cad/errors.py`, `engine/src/scan2cad/mesh_io.py`, `engine/tests/conftest.py`, `engine/tests/test_mesh_io.py`

**Interfaces:**
- Produces:
  - `class EngineError(Exception)` mit Attributen `code: str`, `message: str` (deutsch).
  - `UNIT_TO_MM: dict[str, float] = {"m": 1000.0, "cm": 10.0, "mm": 1.0}`
  - `load_mesh(path: str | Path, input_unit: str = "m") -> trimesh.Trimesh` – lädt OBJ/PLY/STL (Szenen werden zu einem Netz zusammengeführt), skaliert auf mm.
  - Fehlercodes: `"file_not_found"`, `"unsupported_format"`, `"empty_mesh"`, `"invalid_unit"`.
  - Fixtures in `conftest.py`: `box_m(tmp_path) -> Path` (OBJ, Würfel 0,1 m Kantenlänge), `open_box_m(tmp_path) -> Path` (derselbe Würfel ohne die 2 Dreiecke der Unterseite), `cylinder_m(tmp_path) -> Path` (r=0,02 m, h=0,05 m, 64 Segmente).

- [ ] **Step 1: `pyproject.toml`** – Name `scan2cad`, `requires-python = ">=3.11"`, Abhängigkeiten `numpy`, `trimesh`, `fast-simplification`, `cadquery-ocp`; extra `test = ["pytest"]`; Skript `scan2cad = "scan2cad.cli:main"`; src-Layout. `__version__ = "0.1.0"`.

- [ ] **Step 2: Failing tests** in `test_mesh_io.py`:

```python
def test_load_scales_meters_to_mm(box_m):
    mesh = load_mesh(box_m, "m")
    assert np.allclose(mesh.extents, [100, 100, 100], atol=1e-6)

def test_load_mm_unchanged(box_m):
    assert np.allclose(load_mesh(box_m, "mm").extents, [0.1] * 3)

def test_missing_file(tmp_path):
    with pytest.raises(EngineError) as e:
        load_mesh(tmp_path / "fehlt.obj")
    assert e.value.code == "file_not_found"

def test_unsupported_format(tmp_path):
    p = tmp_path / "x.txt"; p.write_text("hallo")
    with pytest.raises(EngineError) as e:
        load_mesh(p)
    assert e.value.code == "unsupported_format"

def test_empty_obj(tmp_path):
    p = tmp_path / "leer.obj"; p.write_text("# leer\n")
    with pytest.raises(EngineError) as e:
        load_mesh(p)
    assert e.value.code == "empty_mesh"

def test_invalid_unit(box_m):
    with pytest.raises(EngineError) as e:
        load_mesh(box_m, "inch")
    assert e.value.code == "invalid_unit"
```

- [ ] **Step 3: Run** `cd engine && pip install -e '.[test]' && pytest tests/test_mesh_io.py -v` → FAIL (ImportError).
- [ ] **Step 4: Implement** `errors.py`, `mesh_io.py` (Endungen `.obj .ply .stl` case-insensitive, sonst `unsupported_format`; `trimesh.load(..., force="mesh")`; 0 Dreiecke → `empty_mesh`).
- [ ] **Step 5: Run** `pytest tests/test_mesh_io.py -v` → PASS.
- [ ] **Step 6: Commit** `feat(engine): Paketgerüst und Netz laden mit Einheiten`

---

### Task 2: Netz säubern

**Files:**
- Create: `engine/src/scan2cad/cleanup.py`, `engine/tests/test_cleanup.py`

**Interfaces:**
- Consumes: `load_mesh`, Fixtures aus Task 1.
- Produces:
  - `@dataclass CleanReport: removed_components: int, filled_holes: bool, watertight: bool`
  - `clean_mesh(mesh: trimesh.Trimesh, min_component_ratio: float = 0.01) -> tuple[trimesh.Trimesh, CleanReport]` – Vertices verschmelzen, degenerierte/doppelte Flächen entfernen, Bestandteile mit weniger als `min_component_ratio` der Gesamtfläche verwerfen (Scan-Krümel), Normalen konsistent ausrichten, Löcher füllen (`trimesh.repair.fill_holes`), Eingabe nicht verändern (Kopie).

- [ ] **Step 1: Failing tests:**

```python
def test_closed_box_stays_watertight(box_m):
    mesh, rep = clean_mesh(load_mesh(box_m))
    assert rep.watertight and mesh.is_watertight
    assert mesh.volume == pytest.approx(1e6, rel=1e-6)

def test_small_hole_is_filled(open_box_m):
    mesh, rep = clean_mesh(load_mesh(open_box_m))
    assert rep.filled_holes and rep.watertight

def test_crumbs_removed(box_m):
    big = load_mesh(box_m)
    crumb = trimesh.creation.box([1, 1, 1]); crumb.apply_translation([500, 0, 0])
    mesh, rep = clean_mesh(trimesh.util.concatenate([big, crumb]))
    assert rep.removed_components == 1
    assert np.allclose(mesh.extents, [100] * 3)

def test_input_not_mutated(box_m):
    m = load_mesh(box_m); n = len(m.faces)
    clean_mesh(m)
    assert len(m.faces) == n

def test_large_open_mesh_reports_not_watertight():
    # Halbkugel: großes Loch, nicht füllbar durch fill_holes-Dreiecke -> darf offen bleiben
    sphere = trimesh.creation.icosphere(subdivisions=3, radius=50)
    half = sphere.slice_plane([0, 0, 0], [0, 0, 1])
    mesh, rep = clean_mesh(half)
    assert rep.watertight == mesh.is_watertight
```

- [ ] **Step 2: Run** `pytest tests/test_cleanup.py -v` → FAIL.
- [ ] **Step 3: Implement** `clean_mesh` wie oben beschrieben (`mesh.split(only_watertight=False)` für Bestandteile, Fläche über `.area`).
- [ ] **Step 4: Run** → PASS.
- [ ] **Step 5: Commit** `feat(engine): Netz säubern`

---

### Task 3: Vereinfachen

**Files:**
- Create: `engine/src/scan2cad/simplify.py`, `engine/tests/test_simplify.py`

**Interfaces:**
- Produces: `simplify_mesh(mesh: trimesh.Trimesh, max_triangles: int = 50_000) -> trimesh.Trimesh` – unverändert zurück (Kopie), wenn schon ≤ `max_triangles`; sonst `fast_simplification.simplify` auf Zielanzahl; `max_triangles < 4` → `EngineError("invalid_option", ...)`.

- [ ] **Step 1: Failing tests:**

```python
def test_small_mesh_untouched(box_m):
    m = load_mesh(box_m)
    assert len(simplify_mesh(m, 50_000).faces) == len(m.faces)

def test_reduces_large_mesh():
    big = trimesh.creation.icosphere(subdivisions=7, radius=50)  # ~327k Dreiecke
    out = simplify_mesh(big, 50_000)
    assert len(out.faces) <= 50_000
    assert out.volume == pytest.approx(big.volume, rel=0.01)

def test_invalid_limit(box_m):
    with pytest.raises(EngineError) as e:
        simplify_mesh(load_mesh(box_m), 2)
    assert e.value.code == "invalid_option"
```

- [ ] **Step 2: Run** `pytest tests/test_simplify.py -v` → FAIL.
- [ ] **Step 3: Implement** (Zielreduktion `1 - max_triangles/len(faces)`, Ergebnis notfalls ein zweites Mal reduzieren, bis ≤ Limit).
- [ ] **Step 4: Run** → PASS.
- [ ] **Step 5: Commit** `feat(engine): Netz vereinfachen`

---

### Task 4: Netz → B-Rep → STEP

**Files:**
- Create: `engine/src/scan2cad/step_mesh.py`, `engine/tests/test_step_mesh.py`

**Interfaces:**
- Produces:
  - `mesh_to_shape(mesh: trimesh.Trimesh) -> OCP.TopoDS.TopoDS_Shape` – ein ebenes Dreiecks-Face pro Dreieck, **gemeinsame Kanten und Vertices werden geteilt** (pro Netzkante genau eine `TopoDS_Edge`, pro Netzpunkt ein `TopoDS_Vertex`, aufgebaut mit `BRep_Builder`; nicht per Sewing, das ist für 50 000 Flächen zu langsam). Geschlossenes Netz → `TopoDS_Solid` aus der Shell, sonst `TopoDS_Shell`.
  - `write_step(shape: TopoDS_Shape, path: str | Path) -> None` – `STEPControl_Writer`, Schema AP214 (`Interface_Static.SetCVal_s("write.step.schema", "AP214IS")`), Einheit mm (`"write.step.unit", "MM"`); Fehler → `EngineError("step_write_failed", ...)`.
  - Test-Helfer (in der Testdatei): `read_step(path) -> TopoDS_Shape` über `STEPControl_Reader`.

- [ ] **Step 1: Failing tests:**

```python
def test_box_becomes_valid_solid(box_m, tmp_path):
    mesh, _ = clean_mesh(load_mesh(box_m))
    shape = mesh_to_shape(mesh)
    assert shape.ShapeType() == TopAbs_SOLID
    assert BRepCheck_Analyzer(shape).IsValid()
    out = tmp_path / "würfel test.step"
    write_step(shape, out)
    back = read_step(out)
    assert volume(back) == pytest.approx(1e6, rel=1e-4)       # mm³
    assert bbox_extents(back) == pytest.approx([100, 100, 100], abs=1e-3)

def test_open_mesh_becomes_shell(tmp_path):
    half = trimesh.creation.icosphere(3, 50).slice_plane([0, 0, 0], [0, 0, 1])
    shape = mesh_to_shape(half)
    assert shape.ShapeType() == TopAbs_SHELL
    write_step(shape, tmp_path / "offen.step")
    assert read_step(tmp_path / "offen.step") is not None

def test_face_count_matches(cylinder_m):
    mesh, _ = clean_mesh(load_mesh(cylinder_m))
    assert count_faces(mesh_to_shape(mesh)) == len(mesh.faces)

def test_50k_triangles_under_60s():
    big = simplify_mesh(trimesh.creation.icosphere(7, 50), 50_000)
    t = time.perf_counter(); shape = mesh_to_shape(big)
    assert time.perf_counter() - t < 60
    assert shape.ShapeType() == TopAbs_SOLID
```

(`volume`, `bbox_extents`, `count_faces` sind kleine Helfer in der Testdatei über `GProp_GProps`/`BRepGProp.VolumeProperties_s`, `Bnd_Box`/`BRepBndLib.Add_s`, `TopExp_Explorer`.)

- [ ] **Step 2: Run** `pytest tests/test_step_mesh.py -v` → FAIL.
- [ ] **Step 3: Implement** `mesh_to_shape` und `write_step`. Kantenaufbau: Dictionary `(min(i,j), max(i,j)) -> TopoDS_Edge` (`BRepBuilderAPI_MakeEdge` aus den geteilten `TopoDS_Vertex`), Wire je Dreieck mit korrekter Orientierung (`edge.Reversed()` wenn Richtung entgegen), Face über `BRepBuilderAPI_MakeFace(wire, True)` (planar). Solid: `BRep_Builder.MakeSolid` + `Add(shell)`, anschließend sicherstellen, dass das Volumen positiv ist (sonst Shell umkehren).
- [ ] **Step 4: Run** → PASS (inkl. Laufzeit-Test).
- [ ] **Step 5: Commit** `feat(engine): Netz als STEP-Körper exportieren`

---

### Task 5: Auftrag, Pipeline und Kommandozeile

**Files:**
- Create: `engine/src/scan2cad/pipeline.py`, `engine/src/scan2cad/cli.py`, `engine/tests/test_cli.py`, `engine/README.md`

**Interfaces:**
- Consumes: alles aus Task 1–4.
- Produces (die Schnittstelle, auf die sich die Mac-App verlässt):
  - Aufruf: `scan2cad convert <auftrag.json>` → Ergebnis-JSON auf **stdout**, Exit-Code 0 bei `ok: true`, 1 bei `ok: false`. `scan2cad --version` gibt `__version__` aus.
  - Auftrag:
    ```json
    {"input": "/pfad/scan.obj", "input_unit": "m", "max_triangles": 50000,
     "outputs": [{"format": "step-mesh", "path": "/pfad/teil.step"},
                 {"format": "stl", "path": "/pfad/teil.stl"},
                 {"format": "obj", "path": "/pfad/teil.obj"}]}
    ```
    `input_unit` und `max_triangles` optional (Standard `"m"`, `50000`). Formate: `"step-mesh"`, `"stl"`, `"obj"`; unbekannt → `invalid_option`.
  - Ergebnis bei Erfolg:
    ```json
    {"ok": true, "engine_version": "0.1.0",
     "outputs": [{"format": "step-mesh", "path": "..."}],
     "stats": {"triangles": 12, "watertight": true, "bbox_mm": [100.0, 100.0, 100.0],
               "removed_components": 0, "filled_holes": false},
     "warnings": []}
    ```
    Nicht geschlossenes Netz → Warnung `"Das Netz ist nicht geschlossen. Das STEP enthält eine offene Fläche statt eines Volumenkörpers."`
  - Ergebnis bei Fehler: `{"ok": false, "engine_version": "0.1.0", "error": {"code": "...", "message": "..."}}`; ungültiges JSON im Auftrag → `invalid_job`. Unerwartete Ausnahmen → `internal_error` (kein Traceback auf stdout; Traceback auf stderr).
  - `run_job(job: dict) -> dict` in `pipeline.py` (gleiche Form wie das Ergebnis-JSON).
  - STL/OBJ-Export über `mesh.export(path)`; Zielordner wird bei Bedarf angelegt.

- [ ] **Step 1: Failing tests** (CLI per `subprocess.run([sys.executable, "-m", "scan2cad.cli", ...])`, dafür `if __name__ == "__main__": sys.exit(main())` in `cli.py`):

```python
def test_full_job_with_umlaut_paths(box_m, tmp_path):
    out = tmp_path / "Gescannte Teile" / "Halterung ä"
    job = {"input": str(box_m), "outputs": [
        {"format": "step-mesh", "path": str(out / "teil.step")},
        {"format": "stl", "path": str(out / "teil.stl")},
        {"format": "obj", "path": str(out / "teil.obj")}]}
    res, code = run_cli(job, tmp_path)
    assert code == 0 and res["ok"]
    assert res["stats"]["bbox_mm"] == pytest.approx([100, 100, 100], abs=1e-3)
    assert res["stats"]["watertight"] is True
    for o in job["outputs"]:
        assert Path(o["path"]).stat().st_size > 0

def test_open_mesh_warns(tmp_path):
    p = tmp_path / "halb.obj"
    trimesh.creation.icosphere(3, 0.05).slice_plane([0, 0, 0], [0, 0, 1]).export(p)
    res, code = run_cli({"input": str(p), "outputs": [
        {"format": "step-mesh", "path": str(tmp_path / "h.step")}]}, tmp_path)
    assert code == 0 and res["stats"]["watertight"] is False
    assert any("nicht geschlossen" in w for w in res["warnings"])

def test_missing_input_is_json_error(tmp_path):
    res, code = run_cli({"input": str(tmp_path / "fehlt.obj"), "outputs": []}, tmp_path)
    assert code == 1 and res["ok"] is False
    assert res["error"]["code"] == "file_not_found"

def test_broken_job_file(tmp_path):
    p = tmp_path / "job.json"; p.write_text("{kaputt")
    r = subprocess.run([sys.executable, "-m", "scan2cad.cli", "convert", str(p)],
                       capture_output=True, text=True)
    assert r.returncode == 1 and json.loads(r.stdout)["error"]["code"] == "invalid_job"

def test_unknown_format(box_m, tmp_path):
    res, code = run_cli({"input": str(box_m), "outputs": [
        {"format": "iges", "path": str(tmp_path / "x.igs")}]}, tmp_path)
    assert code == 1 and res["error"]["code"] == "invalid_option"
```

(`run_cli(job, tmp_path)` schreibt den Auftrag nach `tmp_path/"job.json"`, ruft die CLI auf und gibt `(json.loads(stdout), returncode)` zurück.)

- [ ] **Step 2: Run** `pytest tests/test_cli.py -v` → FAIL.
- [ ] **Step 3: Implement** `run_job` (laden → säubern → vereinfachen → exportieren; Formate vor dem Laden prüfen) und `main(argv: list[str] | None = None) -> int` mit `argparse`.
- [ ] **Step 4: Run** `pytest -v` (alle Tests) → PASS.
- [ ] **Step 5: README** `engine/README.md`: Installation (`python3 -m venv .venv && . .venv/bin/activate && pip install -e '.[test]'`), Aufruf, Auftrags- und Ergebnisformat (wie oben), Fehlercodes-Liste.
- [ ] **Step 6: Commit** `feat(engine): Auftrags-Pipeline und Kommandozeile`

---

## Nächste Pläne (nicht Teil dieses Plans)

- Stufe 2: Mac-App (Fotoordner → `PhotogrammetrySession` → OBJ → `scan2cad convert`).
- Stufe 3: iPhone-App (geführter Scan, Übertragung).
- Stufe 4: Formerkennung + Feature-STEP; Abnahme in Fusion 360.
- Stufe 5: Interaktive Korrektur.
