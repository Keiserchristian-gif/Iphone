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
