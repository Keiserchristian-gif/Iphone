"""Netz vereinfachen: Dreiecksanzahl auf ein Limit reduzieren."""
import fast_simplification
import numpy as np
import trimesh

from scan2cad.errors import EngineError

_MAX_PASSES = 5
# Unterhalb dieser Reduktion (Anteil der Dreiecke) gilt die Vereinfachung als gescheitert.
_MIN_REDUCTION = 0.05


def simplify_mesh(
    mesh: trimesh.Trimesh, max_triangles: int = 50_000
) -> tuple[trimesh.Trimesh, str | None]:
    """Gibt ein Netz (Kopie) mit höchstens `max_triangles` Dreiecken zurück.

    Das Limit ist ein Richtwert: Wird es nicht erreicht, kommt das beste
    Ergebnis mit einer Warnung zurück. `simplify_failed` nur, wenn das Netz
    praktisch gar nicht reduziert wurde (weniger als 5 %).
    """
    if max_triangles < 4:
        raise EngineError(
            "invalid_option",
            "Die maximale Dreiecksanzahl muss mindestens 4 betragen.",
        )
    original = len(mesh.faces)
    if original <= max_triangles:
        return mesh.copy(), None

    points, faces = mesh.vertices, mesh.faces
    for _ in range(_MAX_PASSES):
        if len(faces) <= max_triangles:
            break
        before = len(faces)
        reduction = 1 - max_triangles / before
        points, faces = fast_simplification.simplify(
            points, faces, target_reduction=reduction
        )
        if len(faces) >= before:  # kein Fortschritt mehr
            break

    warning = None
    if len(faces) > max_triangles:
        if len(faces) > (1 - _MIN_REDUCTION) * original:
            raise EngineError(
                "simplify_failed",
                "Das Netz konnte nicht vereinfacht werden.",
            )
        warning = f"Das Netz konnte nur auf {len(faces)} Dreiecke reduziert werden."
    return _drop_duplicate_faces(trimesh.Trimesh(points, faces, process=False)), warning


def _drop_duplicate_faces(mesh: trimesh.Trimesh) -> trimesh.Trimesh:
    """Entfernt Dreiecke, deren Punkte mehrfach vorkommen – alle Exemplare.

    An nicht-mannigfaltigen Kanten hinterlässt die Vereinfachung gegenläufige
    Paare deckungsgleicher Dreiecke (Flächen ohne Volumen). Ein Exemplar zu
    behalten ergäbe eine lose Fahne; beide zu entfernen schließt die Stelle.
    """
    mesh.merge_vertices()
    _, inverse, counts = np.unique(
        np.sort(mesh.faces, axis=1), axis=0, return_inverse=True, return_counts=True
    )
    unique = counts[inverse.ravel()] == 1
    if not unique.all():
        mesh.update_faces(unique)
        mesh.remove_unreferenced_vertices()
    return mesh
