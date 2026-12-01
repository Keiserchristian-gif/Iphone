"""Netz säubern: Scan-Artefakte entfernen und Löcher schließen."""
from dataclasses import dataclass

import numpy as np
import trimesh


@dataclass
class CleanReport:
    removed_components: int
    filled_holes: bool
    watertight: bool


def clean_mesh(
    mesh: trimesh.Trimesh, min_component_ratio: float = 0.01
) -> tuple[trimesh.Trimesh, CleanReport]:
    """Gibt ein gesäubertes Netz (Kopie) und einen Bericht zurück."""
    m = mesh.copy()
    m.merge_vertices()
    m.update_faces(m.nondegenerate_faces())
    m.update_faces(m.unique_faces())
    m.remove_unreferenced_vertices()

    parts = m.split(only_watertight=False)
    removed = 0
    if len(parts) > 1:
        total = sum(p.area for p in parts)
        kept = [p for p in parts if p.area >= min_component_ratio * total]
        removed = len(parts) - len(kept)
        if removed:
            m = trimesh.util.concatenate(kept)
            m.merge_vertices()

    trimesh.repair.fix_normals(m)
    was_watertight = m.is_watertight
    trimesh.repair.fill_holes(m)
    filled = (not was_watertight) and m.is_watertight
    trimesh.repair.fix_normals(m)

    return m, CleanReport(
        removed_components=removed,
        filled_holes=filled,
        watertight=bool(m.is_watertight),
    )
