"""Checks the committed grotto navigation grid (src/data/nav/grotto_nav.json) against the GLB it came from."""
import base64
import json
import math
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NAV = ROOT / "src" / "data" / "nav" / "grotto_nav.json"
GLB = ROOT / "src" / "assets" / "models" / "grotto_lookdev.glb"


def load_nav():
    return json.loads(NAV.read_text())


def glb_nodes():
    data = GLB.read_bytes()
    length = struct.unpack_from("<I", data, 12)[0]
    return {n["name"]: n for n in json.loads(data[20:20 + length])["nodes"]}


def bit(nav, ix, iz):
    i = iz * nav["width"] + ix
    return (base64.b64decode(nav["walkable"])[i >> 3] >> (i & 7)) & 1


def walkable_at(nav, x, z):
    ix = math.floor((x - nav["originX"]) / nav["cell"])
    iz = math.floor((z - nav["originZ"]) / nav["cell"])
    if not (0 <= ix < nav["width"] and 0 <= iz < nav["height"]):
        return False
    return bool(bit(nav, ix, iz))


def facing_yaw(q):
    """Yaw about +Y of a glTF quaternion (x, y, z, w): facing (local +Z) = (sin yaw, cos yaw) in (x, z)."""
    x, y, z, w = q
    fx = 2 * (x * z + w * y)
    fz = 1 - 2 * (x * x + y * y)
    return math.atan2(fx, fz)


def test_header_and_size():
    nav = load_nav()
    assert nav["version"] == 1
    assert nav["cell"] == 0.25
    assert nav["width"] > 0 and nav["height"] > 0
    raw = base64.b64decode(nav["walkable"])
    assert len(raw) == math.ceil(nav["width"] * nav["height"] / 8)
    assert NAV.stat().st_size < 12_000


def test_walkable_fraction():
    nav = load_nav()
    n = nav["width"] * nav["height"]
    ones = sum(bit(nav, i % nav["width"], i // nav["width"]) for i in range(n))
    assert ones / n >= 0.30


def test_spawns_are_walkable_and_match_glb():
    nav = load_nav()
    nodes = glb_nodes()
    hero = nodes["HeroSpawn"]
    hx, _, hz = hero["translation"]
    assert abs(nav["heroSpawn"]["x"] - hx) < 2e-3
    assert abs(nav["heroSpawn"]["z"] - hz) < 2e-3
    d = (nav["heroSpawn"]["yaw"] - facing_yaw(hero["rotation"]) + math.pi) % (2 * math.pi) - math.pi
    assert abs(d) < 5e-3
    assert walkable_at(nav, hx, hz)

    names = sorted((n for n in nodes if n.startswith("EnemySpawn_")), key=lambda s: int(s.split("_")[1]))
    assert len(names) == len(nav["enemySpawns"]) > 0
    exact = 0
    for name, sp in zip(names, nav["enemySpawns"]):
        x, _, z = nodes[name]["translation"]
        # a few look-dev spawns sit inside rocks/props: the script moves those onto walkable ground
        assert math.hypot(sp["x"] - x, sp["z"] - z) <= 12.0, name
        assert walkable_at(nav, sp["x"], sp["z"]), name
        exact += math.hypot(sp["x"] - x, sp["z"] - z) < 2e-3
    assert exact >= len(names) - 6


def test_pools_and_edges_are_blocked():
    nav = load_nav()
    nodes = glb_nodes()
    # Pool node translations are (centre x, height, centre z) in glTF coordinates
    for name in ("Pool_1", "Pool_2", "Pool_3"):
        x, _, z = nodes[name]["translation"]
        assert not walkable_at(nav, x, z), name
    assert not walkable_at(nav, nav["originX"] - 1, 0)
