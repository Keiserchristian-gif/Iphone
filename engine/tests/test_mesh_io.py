import numpy as np
import pytest

from scan2cad.errors import EngineError
from scan2cad.mesh_io import load_mesh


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
    p = tmp_path / "x.txt"
    p.write_text("hallo")
    with pytest.raises(EngineError) as e:
        load_mesh(p)
    assert e.value.code == "unsupported_format"


def test_empty_obj(tmp_path):
    p = tmp_path / "leer.obj"
    p.write_text("# leer\n")
    with pytest.raises(EngineError) as e:
        load_mesh(p)
    assert e.value.code == "empty_mesh"


def test_invalid_unit(box_m):
    with pytest.raises(EngineError) as e:
        load_mesh(box_m, "inch")
    assert e.value.code == "invalid_unit"


def test_open_box_fixture_has_two_fewer_triangles(box_m, open_box_m):
    assert len(load_mesh(open_box_m, "mm").faces) == len(load_mesh(box_m, "mm").faces) - 2


def test_cylinder_fixture_dimensions(cylinder_m):
    assert np.allclose(load_mesh(cylinder_m, "m").extents, [40, 40, 50], atol=0.1)
