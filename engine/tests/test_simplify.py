import pytest
import trimesh

from scan2cad.errors import EngineError
from scan2cad.mesh_io import load_mesh
from scan2cad.simplify import simplify_mesh


def test_small_mesh_untouched(box_m):
    m = load_mesh(box_m)
    assert len(simplify_mesh(m, 50_000).faces) == len(m.faces)


def test_reduces_large_mesh():
    big = trimesh.creation.icosphere(subdivisions=7, radius=50)  # ~327k Dreiecke
    out = simplify_mesh(big, 50_000)
    assert len(out.faces) <= 50_000
    assert out.volume == pytest.approx(big.volume, rel=0.01)


def test_invalid_limit(box_m):
    with pytest.raises(EngineError) as e:
        simplify_mesh(load_mesh(box_m), 2)
    assert e.value.code == "invalid_option"
