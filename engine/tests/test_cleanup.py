import numpy as np
import pytest
import trimesh

from scan2cad.cleanup import clean_mesh
from scan2cad.mesh_io import load_mesh


def test_closed_box_stays_watertight(box_m):
    mesh, rep = clean_mesh(load_mesh(box_m))
    assert rep.watertight and mesh.is_watertight
    assert mesh.volume == pytest.approx(1e6, rel=1e-6)


def test_small_hole_is_filled(open_box_m):
    mesh, rep = clean_mesh(load_mesh(open_box_m))
    assert rep.filled_holes and rep.watertight


def test_crumbs_removed(box_m):
    big = load_mesh(box_m)
    crumb = trimesh.creation.box([1, 1, 1])
    crumb.apply_translation([500, 0, 0])
    mesh, rep = clean_mesh(trimesh.util.concatenate([big, crumb]))
    assert rep.removed_components == 1
    assert np.allclose(mesh.extents, [100] * 3)


def test_input_not_mutated(box_m):
    m = load_mesh(box_m)
    n = len(m.faces)
    clean_mesh(m)
    assert len(m.faces) == n


def test_large_open_mesh_reports_not_watertight():
    # Halbkugel: grosses Loch, nicht fuellbar durch fill_holes -> bleibt offen
    sphere = trimesh.creation.icosphere(subdivisions=3, radius=50)
    half = sphere.slice_plane([0, 0, 0], [0, 0, 1])
    mesh, rep = clean_mesh(half)
    assert rep.watertight == mesh.is_watertight
    assert rep.watertight is False
