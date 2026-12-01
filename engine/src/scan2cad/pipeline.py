"""Auftrags-Pipeline: laden, säubern, vereinfachen, exportieren."""
from pathlib import Path

from scan2cad import __version__
from scan2cad.cleanup import CleanReport, clean_mesh
from scan2cad.errors import EngineError
from scan2cad.mesh_io import load_mesh
from scan2cad.simplify import simplify_mesh
from scan2cad.step_mesh import mesh_to_shape, write_step

FORMATS = ("step-mesh", "stl", "obj")
# Größte Ausdehnung (mm), die für ein gescanntes Teil plausibel ist.
PLAUSIBLE_SIZE_MM = (1.0, 5000.0)
OPEN_MESH_WARNING = (
    "Das Netz ist nicht geschlossen. "
    "Das STEP enthält eine offene Fläche statt eines Volumenkörpers."
)


def _validate(job: dict) -> tuple[str, str, int, list[dict]]:
    if not isinstance(job, dict):
        raise EngineError("invalid_job", "Der Auftrag muss ein JSON-Objekt sein.")
    source = job.get("input")
    if not isinstance(source, str) or not source:
        raise EngineError("invalid_job", "Im Auftrag fehlt 'input' (Pfad der Scan-Datei).")
    unit = job.get("input_unit", "m")
    if not isinstance(unit, str):
        raise EngineError("invalid_option", "'input_unit' muss ein Text sein.")
    max_tri = job.get("max_triangles", 50_000)
    if isinstance(max_tri, bool) or not isinstance(max_tri, int):
        raise EngineError("invalid_option", "'max_triangles' muss eine ganze Zahl sein.")
    outputs = job.get("outputs")
    if not isinstance(outputs, list):
        raise EngineError("invalid_job", "Im Auftrag fehlt 'outputs' (Liste der Ausgaben).")
    for out in outputs:
        if not (isinstance(out, dict) and isinstance(out.get("format"), str)
                and isinstance(out.get("path"), str) and out["path"]):
            raise EngineError(
                "invalid_job", "Jede Ausgabe braucht 'format' und 'path' als Text."
            )
        if out["format"] not in FORMATS:
            raise EngineError(
                "invalid_option",
                f"Unbekanntes Ausgabeformat '{out['format']}'. Erlaubt: {', '.join(FORMATS)}.",
            )
        if Path(out["path"]).resolve() == Path(source).resolve():
            raise EngineError(
                "invalid_option",
                f"Eine Ausgabe darf die Eingabedatei nicht überschreiben: {out['path']}",
            )
    return source, unit, max_tri, outputs


def _require_faces(mesh) -> None:
    if len(mesh.faces) == 0:
        raise EngineError(
            "empty_mesh",
            "Nach dem Säubern enthält das Netz keine Dreiecke mehr "
            "(nur entartete Dreiecke oder Krümel).",
        )


def _run(job: dict) -> dict:
    source, unit, max_tri, outputs = _validate(job)
    mesh = load_mesh(source, unit)
    mesh, first = clean_mesh(mesh)
    _require_faces(mesh)
    mesh, simplify_warning = simplify_mesh(mesh, max_tri)
    # Nach dem Vereinfachen erneut säubern; Statistik und Warnungen beschreiben
    # das Netz, das tatsächlich exportiert wird.
    mesh, final = clean_mesh(mesh)
    _require_faces(mesh)
    report = CleanReport(
        removed_components=first.removed_components + final.removed_components,
        filled_holes=first.filled_holes or final.filled_holes,
        watertight=final.watertight,
    )

    for out in outputs:
        path = Path(out["path"])
        try:
            path.parent.mkdir(parents=True, exist_ok=True)
            if out["format"] == "step-mesh":
                write_step(mesh_to_shape(mesh), path)
            else:
                mesh.export(path, file_type=out["format"])
        except OSError as exc:
            raise EngineError(
                "output_write_failed",
                f"Die Ausgabedatei konnte nicht geschrieben werden: {path} "
                f"({exc.strerror or exc})",
            ) from exc

    warnings = [] if report.watertight else [OPEN_MESH_WARNING]
    if simplify_warning:
        warnings.append(simplify_warning)
    size = float(max(mesh.extents))
    if not PLAUSIBLE_SIZE_MM[0] <= size <= PLAUSIBLE_SIZE_MM[1]:
        warnings.append(
            f"Das Teil ist {size:.3g} mm groß. Vermutlich ist die Einheit falsch "
            f"(input_unit '{unit}')."
        )
    return {
        "ok": True,
        "engine_version": __version__,
        "outputs": [{"format": o["format"], "path": o["path"]} for o in outputs],
        "stats": {
            "triangles": int(len(mesh.faces)),
            "watertight": report.watertight,
            "bbox_mm": [float(x) for x in mesh.extents],
            "removed_components": report.removed_components,
            "filled_holes": report.filled_holes,
        },
        "warnings": warnings,
    }


def run_job(job: dict) -> dict:
    """Führt einen Auftrag aus; Engine-Fehler werden zum Fehler-Ergebnis."""
    try:
        return _run(job)
    except EngineError as exc:
        return error_result(exc.code, exc.message)


def error_result(code: str, message: str) -> dict:
    return {
        "ok": False,
        "engine_version": __version__,
        "error": {"code": code, "message": message},
    }
