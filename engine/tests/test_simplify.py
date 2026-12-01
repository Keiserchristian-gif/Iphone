import fast_simplification
import numpy as np
import pytest
import trimesh

from scan2cad.errors import EngineError
from scan2cad.mesh_io import load_mesh
from scan2cad.simplify import simplify_mesh


def test_small_mesh_untouched(box_m):
    m = load_mesh(box_m)
    out, warning = simplify_mesh(m, 50_000)
    assert len(out.faces) == len(m.faces) and warning is None


def test_reduces_large_mesh():
    big = trimesh.creation.icosphere(subdivisions=7, radius=50)  # ~327k Dreiecke
    out, warning = simplify_mesh(big, 50_000)
    assert len(out.faces) <= 50_000 and warning is None
    assert out.volume == pytest.approx(big.volume, rel=0.01)


def test_invalid_limit(box_m):
    with pytest.raises(EngineError) as e:
        simplify_mesh(load_mesh(box_m), 2)
    assert e.value.code == "invalid_option"


def _keep_fraction(fraction):
    """Ersatz für fast_simplification.simplify, der je Durchgang nur `fraction`
    der Dreiecke behält (unabhängig vom gewünschten Ziel)."""
    def fake(points, faces, target_reduction):
        return points, faces[: int(len(faces) * fraction)]
    return fake


def test_stalling_simplification_returns_best_result_with_warning(monkeypatch):
    monkeypatch.setattr(fast_simplification, "simplify", _keep_fraction(0.9))
    sphere = trimesh.creation.icosphere(subdivisions=4, radius=50)  # 5120 Dreiecke
    out, warning = simplify_mesh(sphere, 1000)
    assert 1000 < len(out.faces) < 0.95 * len(sphere.faces)
    assert warning == f"Das Netz konnte nur auf {len(out.faces)} Dreiecke reduziert werden."


@pytest.mark.parametrize("fraction", [1.0, 0.995])
def test_no_meaningful_reduction_is_simplify_failed(monkeypatch, fraction):
    monkeypatch.setattr(fast_simplification, "simplify", _keep_fraction(fraction))
    sphere = trimesh.creation.icosphere(subdivisions=4, radius=50)
    with pytest.raises(EngineError) as e:
        simplify_mesh(sphere, 1000)
    assert e.value.code == "simplify_failed"


def _noisy_sphere(seed=1):
    rng = np.random.default_rng(seed)
    s = trimesh.creation.icosphere(subdivisions=7, radius=50)
    s.vertices += rng.normal(scale=0.2, size=s.vertices.shape)
    return s


def test_no_duplicate_faces_after_simplify():
    out, _ = simplify_mesh(_noisy_sphere(), 50_000)
    merged = trimesh.Trimesh(out.vertices, out.faces, process=False)
    merged.merge_vertices()
    _, counts = np.unique(np.sort(merged.faces, axis=1), axis=0, return_counts=True)
    assert counts.max() == 1
