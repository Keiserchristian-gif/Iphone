from pathlib import Path

import trimesh

from scan2cad.errors import EngineError

UNIT_TO_MM: dict[str, float] = {"m": 1000.0, "cm": 10.0, "mm": 1.0}
_SUPPORTED = {".obj", ".ply", ".stl"}


def load_mesh(path: str | Path, input_unit: str = "m") -> trimesh.Trimesh:
    """Lädt OBJ/PLY/STL und skaliert auf Millimeter."""
    path = Path(path)
    if input_unit not in UNIT_TO_MM:
        raise EngineError(
            "invalid_unit",
            f"Unbekannte Einheit '{input_unit}'. Erlaubt: {', '.join(UNIT_TO_MM)}.",
        )
    if not path.is_file():
        raise EngineError("file_not_found", f"Datei nicht gefunden: {path}")
    if path.suffix.lower() not in _SUPPORTED:
        raise EngineError(
            "unsupported_format",
            f"Dateiformat '{path.suffix}' wird nicht unterstützt (erlaubt: .obj, .ply, .stl).",
        )
    try:
        mesh = trimesh.load(path, force="mesh")
    except Exception as exc:  # trimesh wirft je nach Format unterschiedliche Fehler
        raise EngineError("empty_mesh", f"Datei enthält kein lesbares Netz: {exc}") from exc
    if not isinstance(mesh, trimesh.Trimesh) or len(mesh.faces) == 0:
        raise EngineError("empty_mesh", "Die Datei enthält kein Netz mit Dreiecken.")
    # Nur die Geometrie behalten: Texturen (z. B. OBJ + MTL von Object Capture)
    # teilen Punkte an UV-Nähten. Neu aufgebaut werden Punkte nach Lage
    # zusammengeführt; UV, Material und Farben fallen weg.
    mesh = trimesh.Trimesh(mesh.vertices, mesh.faces, process=True)
    mesh.apply_scale(UNIT_TO_MM[input_unit])
    return mesh
