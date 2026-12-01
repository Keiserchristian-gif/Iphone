import time

import pytest
import trimesh
from OCP.Bnd import Bnd_Box
from OCP.BRepBndLib import BRepBndLib
from OCP.BRepCheck import BRepCheck_Analyzer
from OCP.BRepGProp import BRepGProp
from OCP.GProp import GProp_GProps
from OCP.IFSelect import IFSelect_RetDone
from OCP.STEPControl import STEPControl_Reader
from OCP.TopAbs import TopAbs_COMPOUND, TopAbs_FACE, TopAbs_SHELL, TopAbs_SOLID
from OCP.TopExp import TopExp_Explorer

from scan2cad.cleanup import clean_mesh
from scan2cad.errors import EngineError
from scan2cad.mesh_io import load_mesh
from scan2cad.simplify import simplify_mesh
from scan2cad.step_mesh import mesh_to_shape, write_step


def read_step(path):
    reader = STEPControl_Reader()
    assert reader.ReadFile(str(path)) == IFSelect_RetDone
    reader.TransferRoots()
    return reader.OneShape()


def volume(shape):
    props = GProp_GProps()
    BRepGProp.VolumeProperties_s(shape, props)
    return props.Mass()


def bbox_extents(shape):
    box = Bnd_Box()
    box.SetGap(0.0)
    BRepBndLib.Add_s(shape, box)
    lo, hi = box.CornerMin(), box.CornerMax()
    return [hi.X() - lo.X(), hi.Y() - lo.Y(), hi.Z() - lo.Z()]


def count_faces(shape):
    return count(shape, TopAbs_FACE)


def count(shape, kind):
    explorer = TopExp_Explorer(shape, kind)
    n = 0
    while explorer.More():
        n += 1
        explorer.Next()
    return n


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
    assert BRepCheck_Analyzer(shape).IsValid()
    write_step(shape, tmp_path / "offen.step")
    assert not read_step(tmp_path / "offen.step").IsNull()


def test_face_count_matches(cylinder_m):
    mesh, _ = clean_mesh(load_mesh(cylinder_m))
    assert count_faces(mesh_to_shape(mesh)) == len(mesh.faces)


def test_50k_triangles_under_60s():
    big, _ = simplify_mesh(trimesh.creation.icosphere(7, 50), 50_000)
    t = time.perf_counter(); shape = mesh_to_shape(big)
    assert time.perf_counter() - t < 60
    assert shape.ShapeType() == TopAbs_SOLID


def test_step_file_is_ap214_in_mm(tmp_path):
    out = tmp_path / "box.step"
    write_step(mesh_to_shape(trimesh.creation.box(extents=[100, 100, 100])), out)
    text = out.read_text()
    assert "AUTOMOTIVE_DESIGN" in text              # AP214
    assert "SI_UNIT(.MILLI.,.METRE.)" in text
    assert "CARTESIAN_POINT('',(-50.,-50.,50.))" in text


def test_inverted_mesh_still_positive_volume():
    m = trimesh.creation.box(extents=[100, 100, 100])
    m.invert()
    shape = mesh_to_shape(m)
    assert shape.ShapeType() == TopAbs_SOLID
    assert volume(shape) == pytest.approx(1e6, rel=1e-6)


def test_degenerate_triangle_is_engine_error():
    m = trimesh.Trimesh([[0, 0, 0], [1, 0, 0], [2, 0, 0]], [[0, 1, 2]], process=False)
    with pytest.raises(EngineError) as e:
        mesh_to_shape(m)
    assert e.value.code == "step_conversion_failed"


def test_write_failure_is_engine_error(tmp_path):
    shape = mesh_to_shape(trimesh.creation.box(extents=[100, 100, 100]))
    with pytest.raises(EngineError) as e:
        write_step(shape, tmp_path / "fehlt" / "x.step")
    assert e.value.code == "step_write_failed"


def test_write_keeps_stdout_clean(tmp_path, capfd):
    write_step(mesh_to_shape(trimesh.creation.box(extents=[100, 100, 100])), tmp_path / "b.step")
    assert capfd.readouterr().out == ""


def test_two_disjoint_boxes_become_compound_of_solids(tmp_path):
    a = trimesh.creation.box(extents=[100, 100, 100])
    b = trimesh.creation.box(extents=[100, 100, 100])
    b.apply_translation([200, 0, 0])
    shape = mesh_to_shape(trimesh.util.concatenate([a, b]))
    assert shape.ShapeType() == TopAbs_COMPOUND
    assert count(shape, TopAbs_SOLID) == 2
    assert BRepCheck_Analyzer(shape).IsValid()
    write_step(shape, tmp_path / "zwei.step")
    back = read_step(tmp_path / "zwei.step")
    assert count(back, TopAbs_SOLID) == 2
    assert volume(back) == pytest.approx(2e6, rel=1e-4)


def test_two_disjoint_triangles_become_compound_of_shells():
    m = trimesh.Trimesh(
        [[0, 0, 0], [1, 0, 0], [0, 1, 0], [5, 0, 0], [6, 0, 0], [5, 1, 0]],
        [[0, 1, 2], [3, 4, 5]],
        process=False,
    )
    shape = mesh_to_shape(m)
    assert shape.ShapeType() == TopAbs_COMPOUND
    assert count(shape, TopAbs_SHELL) == 2
    assert count(shape, TopAbs_SOLID) == 0
    assert BRepCheck_Analyzer(shape).IsValid()
