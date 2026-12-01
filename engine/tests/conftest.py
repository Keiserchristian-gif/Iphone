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


# Tetraeder mit UV-Naht: dieselben Punkte, aber pro Fläche andere `vt`-Indizes.
TETRA_UV_OBJ = """\
v 0 0 0
v 1 0 0
v 0 1 0
v 0 0 1
vt 0 0
vt 1 0
vt 0 1
vt 0.5 0.5
vt 0.2 0.2
vt 0.9 0.1
vt 0.3 0.8
vt 0.7 0.7
f 1/1 3/3 2/2
f 1/4 2/5 4/6
f 2/2 3/7 4/8
f 3/3 1/1 4/6
"""


@pytest.fixture
def tetra_uv_obj(tmp_path):
    p = tmp_path / "tetra_uv.obj"
    p.write_text(TETRA_UV_OBJ)
    return p


def _write_uv_atlas_obj(path, mesh, n_charts, seed=0):
    """Schreibt `mesh` als OBJ-Text mit UV-Atlas: jede Fläche gehört zu einer von
    `n_charts` Karten; an Kartengrenzen haben die Punkte verschiedene `vt`."""
    rng = np.random.default_rng(seed)
    seeds = mesh.triangles_center[rng.choice(len(mesh.faces), n_charts, replace=False)]
    dist = np.linalg.norm(mesh.triangles_center[:, None, :] - seeds[None, :, :], axis=2)
    chart = dist.argmin(axis=1)
    # Ein UV-Index je (Punkt, Karte)
    key = np.stack([mesh.faces.ravel(), np.repeat(chart, 3)], axis=1)
    uniq, inv = np.unique(key, axis=0, return_inverse=True)
    vt_faces = inv.reshape(-1, 3) + 1
    v_faces = mesh.faces + 1
    lines = [f"v {x:.9g} {y:.9g} {z:.9g}" for x, y, z in mesh.vertices]
    lines += [f"vt {u:.6f} {w:.6f}" for u, w in rng.uniform(size=(len(uniq), 2))]
    lines += [
        "f " + " ".join(f"{v}/{t}" for v, t in zip(vf, tf))
        for vf, tf in zip(v_faces.tolist(), vt_faces.tolist())
    ]
    path.write_text("\n".join(lines) + "\n")
    return path


@pytest.fixture
def write_uv_atlas_obj():
    return _write_uv_atlas_obj
