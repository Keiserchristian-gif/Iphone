import numpy as np
import pytest
import trimesh


@pytest.fixture
def box_m(tmp_path):
    p = tmp_path / "box.obj"
    trimesh.creation.box(extents=[0.1, 0.1, 0.1]).export(p)
    return p


@pytest.fixture
def open_box_m(tmp_path):
    m = trimesh.creation.box(extents=[0.1, 0.1, 0.1])
    # Unterseite (z = -0.05): beide Dreiecke entfernen
    keep = ~np.all(np.isclose(m.triangles[:, :, 2], -0.05), axis=1)
    assert keep.sum() == len(m.faces) - 2
    m = trimesh.Trimesh(m.vertices, m.faces[keep], process=False)
    p = tmp_path / "open_box.obj"
    m.export(p)
    return p


@pytest.fixture
def cylinder_m(tmp_path):
    p = tmp_path / "cylinder.obj"
    trimesh.creation.cylinder(radius=0.02, height=0.05, sections=64).export(p)
    return p
