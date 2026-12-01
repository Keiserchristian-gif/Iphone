"""Netz vereinfachen: Dreiecksanzahl auf ein Limit reduzieren."""
import fast_simplification
import trimesh

from scan2cad.errors import EngineError

_MAX_PASSES = 5


def simplify_mesh(mesh: trimesh.Trimesh, max_triangles: int = 50_000) -> trimesh.Trimesh:
    """Gibt ein Netz (Kopie) mit höchstens `max_triangles` Dreiecken zurück."""
    if max_triangles < 4:
        raise EngineError(
            "invalid_option",
            "Die maximale Dreiecksanzahl muss mindestens 4 betragen.",
        )
    if len(mesh.faces) <= max_triangles:
        return mesh.copy()

    points, faces = mesh.vertices, mesh.faces
    for _ in range(_MAX_PASSES):
        if len(faces) <= max_triangles:
            break
        reduction = 1 - max_triangles / len(faces)
        points, faces = fast_simplification.simplify(
            points, faces, target_reduction=reduction
        )
    if len(faces) > max_triangles:
        raise EngineError(
            "simplify_failed",
            "Das Netz konnte nicht auf die gewünschte Dreiecksanzahl vereinfacht werden.",
        )
    return trimesh.Trimesh(points, faces, process=False)
