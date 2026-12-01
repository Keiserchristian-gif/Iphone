import re
from pathlib import Path

import fast_simplification
import numpy as np
import pytest
import trimesh

from scan2cad.pipeline import run_job


def test_textured_obj_exports_geometry_only(tetra_uv_obj, tmp_path):
    out_dir = tmp_path / "aus"
    res = run_job({"input": str(tetra_uv_obj), "input_unit": "mm", "outputs": [
        {"format": "obj", "path": str(out_dir / "teil.obj")}]})
    assert res["ok"], res
    assert sorted(p.name for p in out_dir.iterdir()) == ["teil.obj"]
    assert res["stats"]["triangles"] == 4 and res["stats"]["watertight"] is True
    back = trimesh.load(out_dir / "teil.obj", force="mesh")
    assert len(back.faces) == 4 and back.is_watertight


def test_simplify_warning_is_reported(monkeypatch, tmp_path):
    def stall(points, faces, target_reduction):
        return points, faces[: int(len(faces) * 0.9)]

    monkeypatch.setattr(fast_simplification, "simplify", stall)
    p = tmp_path / "kugel.stl"
    trimesh.creation.icosphere(subdivisions=4, radius=0.05).export(p)
    res = run_job({"input": str(p), "max_triangles": 1000, "outputs": []})
    assert res["ok"], res
    assert any(w.startswith("Das Netz konnte nur auf ") for w in res["warnings"])



def step_entities(path, name):
    return len(re.findall(rf"\b{name}\(", Path(path).read_text()))


# Rauschen in der Größenordnung der Kantenlänge: Die Vereinfachung hinterlässt
# dann an nicht-mannigfaltigen Kanten doppelte, gegenläufige Dreiecke, aus denen
# zusätzliche Körper ohne Volumen wurden. Das offene Netz zeigt das schon bei
# 20 000 Dreiecken (schneller), das geschlossene erst beim Standardlimit.
@pytest.mark.parametrize("half, max_tri", [(False, 50_000), (True, 20_000)])
def test_noisy_scan_gives_single_step_body(tmp_path, half, max_tri):
    rng = np.random.default_rng(1)
    scan = trimesh.creation.icosphere(subdivisions=7, radius=50)
    scan.vertices += rng.normal(scale=0.2, size=scan.vertices.shape)
    if half:
        scan = scan.slice_plane([0, 0, 0], [0, 0, 1])
    src = tmp_path / "scan.ply"
    scan.export(src)
    step, stl = tmp_path / "teil.step", tmp_path / "teil.stl"
    res = run_job({"input": str(src), "input_unit": "mm", "max_triangles": max_tri,
                   "outputs": [{"format": "step-mesh", "path": str(step)},
                               {"format": "stl", "path": str(stl)}]})
    assert res["ok"], res
    # Genau ein Körper: ein Solid (geschlossen) bzw. eine offene Shell, kein Compound.
    assert step_entities(step, "MANIFOLD_SOLID_BREP") == (0 if half else 1)
    assert step_entities(step, "OPEN_SHELL") == (1 if half else 0)
    assert res["stats"]["watertight"] is (not half)
    assert res["stats"]["watertight"] == trimesh.load(stl).is_watertight
