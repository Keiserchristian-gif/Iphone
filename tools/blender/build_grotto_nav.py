"""Rasterise the grotto walk grid -> src/data/nav/grotto_nav.json (+ docs/lookdev/nav_debug.png).

Run:  .venv/bin/python tools/blender/build_grotto_nav.py
      .venv/bin/python tools/blender/build_grotto_nav.py --map map1   (Echo-Grotte, build_map1.py)

`--map` picks a preset (GLB, JSON, debug PNG, blocker and water node names); see MAPS. Nodes are
matched with their descendants, so chunked meshes under one parent (map1's Floor / Walls) count as one.
Besides the spawns, the JSON carries `bossSpawn` and `wingExits` when the GLB has BossSpawn / WingExit_*.

Reads the built src/assets/models/grotto_lookdev.glb (no rebake). The GLB is meshopt-compressed,
which Blender cannot import, so it is first decoded to a temp copy with the repo's gltf-transform.

A 0.25 m cell is walkable when
  * a downward ray from high above hits `Floor` (and the `Pool_*` water is not above that hit),
  * the floor normal there is within 35 degrees of vertical,
  * nothing of `Walls` / `Rocks` / `Props` comes within 0.08 m of the vertical axis between 0.2 m and
    1.8 m above the hit (a thin capsule of radius 0.08 m, sampled every 0.05 m; the entity radius is NOT baked in, NavGrid erodes by it), and
  * the cell is connected (4-neighbourhood) to the HeroSpawn cell; cave-exterior floor is dropped.
HeroSpawn must land on a walkable cell where a 0.4 m disc fits, else this exits non-zero naming the node. An EnemySpawn_* that is blocked or where a 0.5 m
disc does not fit is moved to the nearest cell where it fits (in the main 0.5 m region) within 12 m (printed as NOTE / WARNING), else non-zero naming
the node. The grid is cropped to the walkable area plus a 1 m margin.

JSON frame = glTF world (x, z): Blender (x, y, z) -> glTF (x, z, -y). originX/originZ are glTF coords and
rows run along +z. `walkable` is base64, 1 bit per cell, row-major, bit i = byte[i >> 3] >> (i & 7), 1 = walkable.
Spawn yaw: rotation about +Y with facing (local +Z in glTF) = (sin yaw, cos yaw) in (x, z).
"""
from __future__ import annotations

import argparse
import base64
import json
import math
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import common  # noqa: E402

ROOT = common.ROOT
MAPS = {
    "grotto": dict(glb="grotto_lookdev.glb", json="grotto_nav.json", png="nav_debug.png", px=6,
                   blockers=("Walls", "Rocks", "Props"), water=r"Pool_\d+"),
    "map1": dict(glb="map1.glb", json="map1_nav.json", png="map1_nav.png", px=3,
                 blockers=("Walls", "Rocks", "Props", "Ruins", "Glow"), water=r"Pool_\d+|Sea|HallWater"),
}
GLB = ROOT / "src" / "assets" / "models" / "grotto_lookdev.glb"
OUT_JSON = ROOT / "src" / "data" / "nav" / "grotto_nav.json"
OUT_PNG = ROOT / "docs" / "lookdev" / "nav_debug.png"

CELL = 0.25
NUDGE_MAX = 12.0  # m, how far an enemy spawn may be moved onto walkable ground
NUDGE_WARN = 2.5  # m, moves beyond this are reported as warnings (spawn is deep inside geometry)
SPAWN_GAP = 1.0  # m, nudged spawns keep this distance from every other spawn
CROP_MARGIN = 4  # cells of padding around the walkable area in the committed grid
RAY_FROM_Z = 20.0
MAX_SLOPE_DEG = 35.0
CAPSULE_R = 0.08  # near-raw footprint: 'is there blocking geometry here'. NavGrid erodes by the entity radius.
CAPSULE_Z0, CAPSULE_Z1, CAPSULE_STEP = 0.2, 1.8, 0.05
HERO_R, ENEMY_R = 0.4, 0.5  # radii the spawns must fit at (same as the game's entities)
PX = 6  # debug image pixels per cell

# cell state codes (debug image only)
OPEN, OFF, POOL, SLOPE, WALL, ROCK, PROP, ORPHAN = range(8)
COLORS = {
    OFF: (0.02, 0.02, 0.03), POOL: (0.15, 0.45, 0.95), SLOPE: (0.95, 0.55, 0.1), WALL: (0.55, 0.12, 0.12),
    ROCK: (0.85, 0.2, 0.2), PROP: (0.9, 0.2, 0.85), ORPHAN: (0.25, 0.25, 0.35),
}


def decode_glb(dst: Path) -> None:
    tool = ROOT / "node_modules" / ".bin" / "gltf-transform"
    subprocess.run([str(tool), "copy", str(GLB), str(dst)], check=True, capture_output=True)


def meshes_of(obj) -> list:
    """The object and all its descendants that are meshes."""
    out = [obj] if obj.type == "MESH" else []
    for child in obj.children_recursive:
        if child.type == "MESH":
            out.append(child)
    return out


def world_bvh(obj) -> BVHTree:
    verts, tris = [], []
    for ob in meshes_of(obj):
        mesh = ob.data
        mesh.calc_loop_triangles()
        m = ob.matrix_world
        base = len(verts)
        verts += [m @ v.co for v in mesh.vertices]
        tris += [tuple(base + i for i in t.vertices) for t in mesh.loop_triangles]
    return BVHTree.FromPolygons(verts, tris)


def to_gltf(v) -> tuple[float, float]:
    """Blender world (x, y, ...) -> glTF (x, z)."""
    return v[0], -v[1]


def spawn_yaw(obj) -> float:
    # glTF local +Z maps to Blender -Y under the importer's basis change.
    d = obj.matrix_world.to_3x3() @ Vector((0.0, -1.0, 0.0))
    fx, fz = d.x, -d.y
    return math.atan2(fx, fz)


def main() -> int:
    global GLB, OUT_JSON, OUT_PNG, PX
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--map", default="grotto", choices=sorted(MAPS))
    preset = MAPS[ap.parse_args().map]
    GLB = ROOT / "src" / "assets" / "models" / preset["glb"]
    OUT_JSON = ROOT / "src" / "data" / "nav" / preset["json"]
    OUT_PNG = ROOT / "docs" / "lookdev" / preset["png"]
    PX = preset["px"]
    tmp = Path(tempfile.mkdtemp(prefix="grotto_nav_"))
    try:
        decoded = tmp / "grotto.glb"
        decode_glb(decoded)
        common.reset_scene()
        bpy.ops.import_scene.gltf(filepath=str(decoded))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)

    objs = {o.name: o for o in bpy.data.objects}
    floor = world_bvh(objs["Floor"])
    pools = [world_bvh(o) for n, o in sorted(objs.items()) if re.fullmatch(preset["water"], n) and o.type == "MESH"]
    blockers = {n: world_bvh(objs[n]) for n in preset["blockers"] if n in objs}
    blocker_code = {n: {"Walls": WALL, "Rocks": ROCK}.get(n, PROP) for n in blockers}

    fb = [ob.matrix_world @ Vector(c) for ob in meshes_of(objs["Floor"]) for c in ob.bound_box]
    gx0, gx1 = min(v.x for v in fb), max(v.x for v in fb)
    gz0, gz1 = min(-v.y for v in fb), max(-v.y for v in fb)
    origin_x = math.floor(gx0 / CELL) * CELL
    origin_z = math.floor(gz0 / CELL) * CELL
    width = math.ceil((gx1 - origin_x) / CELL)
    height = math.ceil((gz1 - origin_z) / CELL)

    min_nz = math.cos(math.radians(MAX_SLOPE_DEG))
    state = [[OFF] * width for _ in range(height)]
    ground = [[0.0] * width for _ in range(height)]
    down = Vector((0.0, 0.0, -1.0))
    for j in range(height):
        gz = origin_z + (j + 0.5) * CELL
        for i in range(width):
            gx = origin_x + (i + 0.5) * CELL
            start = Vector((gx, -gz, RAY_FROM_Z))
            loc, nrm, _, _ = floor.ray_cast(start, down)
            if loc is None:
                continue
            ground[j][i] = loc.z
            if any((h := p.ray_cast(start, down))[0] is not None and h[0].z > loc.z for p in pools):
                state[j][i] = POOL
                continue
            if nrm.z < min_nz:
                state[j][i] = SLOPE
                continue
            code = OPEN
            z = CAPSULE_Z0
            while z <= CAPSULE_Z1 + 1e-9 and code == OPEN:
                pt = Vector((gx, -gz, loc.z + z))
                for name, tree in blockers.items():
                    if tree.find_nearest(pt, CAPSULE_R)[0] is not None:
                        code = blocker_code[name]
                        break
                z += CAPSULE_STEP
            state[j][i] = code

    def cell_of(gx: float, gz: float) -> tuple[int, int]:
        return math.floor((gx - origin_x) / CELL), math.floor((gz - origin_z) / CELL)

    def spawn(name: str) -> dict:
        o = objs[name]
        gx, gz = to_gltf(o.matrix_world.translation)
        return {"x": round(gx, 3), "z": round(gz, 3), "yaw": round(spawn_yaw(o), 4)}

    hero = spawn("HeroSpawn")
    enemy_names = sorted((n for n in objs if re.fullmatch(r"EnemySpawn_\d+", n)), key=lambda s: int(s.split("_")[1]))
    enemies = [spawn(n) for n in enemy_names]

    def at(sp: dict) -> tuple[int, int]:
        return cell_of(sp["x"], sp["z"])

    def fail(msg: str) -> int:
        print(msg, file=sys.stderr)
        write_debug_png(state, ground, width, height, origin_x, origin_z, hero, enemies)
        return 1

    def code_at(i: int, j: int) -> int:
        return state[j][i] if (0 <= i < width and 0 <= j < height) else OFF

    def flood(start: set, ok) -> set:
        seen_ = set(start)
        stack_ = list(start)
        while stack_:
            i, j = stack_.pop()
            for n in ((i - 1, j), (i + 1, j), (i, j - 1), (i, j + 1)):
                if n not in seen_ and 0 <= n[0] < width and 0 <= n[1] < height and ok(*n):
                    seen_.add(n)
                    stack_.append(n)
        return seen_

    hi, hj = at(hero)
    if code_at(hi, hj) != OPEN:
        return fail(f"HeroSpawn at ({hero['x']}, {hero['z']}) is not walkable (cell state {code_at(hi, hj)})")

    # keep only the region connected to the hero
    seen = flood({(hi, hj)}, lambda i, j: code_at(i, j) == OPEN)
    for j in range(height):
        for i in range(width):
            if state[j][i] == OPEN and (i, j) not in seen:
                state[j][i] = ORPHAN

    def fits(i: int, j: int, r: float) -> bool:
        """Disc of radius r centred on cell (i, j) keeps r clear of blocked cells and the grid edge."""
        cx, cz = origin_x + (i + 0.5) * CELL, origin_z + (j + 0.5) * CELL
        k = math.ceil(r / CELL) + 1
        for nj in range(j - k, j + k + 1):
            for ni in range(i - k, i + k + 1):
                if code_at(ni, nj) == OPEN:
                    continue
                lx, lz = origin_x + ni * CELL, origin_z + nj * CELL
                dx = max(lx - cx, 0.0, cx - lx - CELL)
                dz = max(lz - cz, 0.0, cz - lz - CELL)
                if dx * dx + dz * dz < r * r - 1e-9:
                    return False
        return True

    if not fits(hi, hj, HERO_R):
        return fail(f"HeroSpawn at ({hero['x']}, {hero['z']}): a disc of {HERO_R} m does not fit")
    fit_h = flood({(hi, hj)}, lambda i, j: (i, j) in seen and fits(i, j, HERO_R))
    # main region for enemies: cells where 0.5 m fits, inside the hero's 0.4 m region, largest component
    fit_e = {c for c in fit_h if fits(c[0], c[1], ENEMY_R)}
    main: set = set()
    left = set(fit_e)
    while left:
        comp = flood({next(iter(left))}, lambda i, j: (i, j) in left)
        left -= comp
        if len(comp) > len(main):
            main = comp

    # Enemy spawns that sit inside geometry or where a 0.5 m disc does not fit (the look-dev rocks/props
    # overlap several) move to the nearest main-region cell within NUDGE_MAX metres, >= SPAWN_GAP from others.
    taken = [hero] + [sp for sp in enemies if at(sp) in main]
    for k, (name, sp) in enumerate(zip(enemy_names, enemies)):
        if at(sp) in main:
            continue
        best = None
        r = math.ceil(NUDGE_MAX / CELL)
        ci, cj = at(sp)
        for dj in range(-r, r + 1):
            for di in range(-r, r + 1):
                if (ci + di, cj + dj) not in main:
                    continue
                d = math.hypot(di, dj) * CELL
                px_, pz_ = origin_x + (ci + di + 0.5) * CELL, origin_z + (cj + dj + 0.5) * CELL
                if d <= NUDGE_MAX and (best is None or d < best[0]) and \
                        all(math.hypot(px_ - t["x"], pz_ - t["z"]) >= SPAWN_GAP for t in taken):
                    best = (d, ci + di, cj + dj)
        if best is None:
            return fail(f"{name} at ({sp['x']}, {sp['z']}) has no cell where a {ENEMY_R} m disc fits within "
                        f"{NUDGE_MAX} m (cell state {code_at(ci, cj)})")
        moved = {"x": round(origin_x + (best[1] + 0.5) * CELL, 3), "z": round(origin_z + (best[2] + 0.5) * CELL, 3)}
        tag = "WARNING" if best[0] > NUDGE_WARN else "NOTE"
        print(f"{tag}: {name} does not fit at ({sp['x']}, {sp['z']}); moved {best[0]:.2f} m to "
              f"({moved['x']}, {moved['z']})")
        enemies[k] = {**sp, **moved}
        taken.append(enemies[k])

    # crop the grid to the walkable area plus a margin (out-of-grid counts as blocked at run time)
    open_cells = [(i, j) for j in range(height) for i in range(width) if state[j][i] == OPEN]
    i0 = max(0, min(i for i, _ in open_cells) - CROP_MARGIN)
    i1 = min(width, max(i for i, _ in open_cells) + 1 + CROP_MARGIN)
    j0 = max(0, min(j for _, j in open_cells) - CROP_MARGIN)
    j1 = min(height, max(j for _, j in open_cells) + 1 + CROP_MARGIN)
    state = [row[i0:i1] for row in state[j0:j1]]
    ground = [row[i0:i1] for row in ground[j0:j1]]
    origin_x += i0 * CELL
    origin_z += j0 * CELL
    width, height = i1 - i0, j1 - j0

    bits = bytearray((width * height + 7) // 8)
    count = 0
    for j in range(height):
        for i in range(width):
            if state[j][i] == OPEN:
                n = j * width + i
                bits[n >> 3] |= 1 << (n & 7)
                count += 1
    data = {
        "version": 1, "originX": origin_x, "originZ": origin_z, "cell": CELL, "width": width, "height": height,
        "walkable": base64.b64encode(bytes(bits)).decode("ascii"),
        "heroSpawn": hero, "enemySpawns": [{"x": e["x"], "z": e["z"]} for e in enemies],
    }
    if "BossSpawn" in objs:
        data["bossSpawn"] = spawn("BossSpawn")
    exits = sorted((n for n in objs if re.fullmatch(r"WingExit_\d+", n)), key=lambda s: int(s.split("_")[1]))
    if exits:
        data["wingExits"] = [{"name": n, **spawn(n)} for n in exits]
    OUT_JSON.parent.mkdir(parents=True, exist_ok=True)
    OUT_JSON.write_text(json.dumps(data, separators=(",", ":")) + "\n")
    print(f"grid {width}x{height} origin ({origin_x}, {origin_z}); walkable {count}/{width * height} "
          f"= {100 * count / (width * height):.1f} %; json {OUT_JSON.stat().st_size} bytes")

    write_debug_png(state, ground, width, height, origin_x, origin_z, hero, enemies)
    return 0


def write_debug_png(state, ground, width, height, ox, oz, hero, enemies) -> None:
    """Top-down: x to the right, glTF +z downwards. Grey = floor height, green = walkable, other colours = why blocked."""
    lo = min(min(r) for r in ground)
    hi = max(max(r) for r in ground)
    W, H = width * PX, height * PX
    px = [0.0] * (W * H * 4)

    def put(x, y, c):
        if 0 <= x < W and 0 <= y < H:
            k = ((H - 1 - y) * W + x) * 4  # Blender image rows run bottom-up
            px[k:k + 4] = [c[0], c[1], c[2], 1.0]

    for j in range(height):
        for i in range(width):
            g = 0.25 + 0.5 * (ground[j][i] - lo) / max(hi - lo, 1e-6)
            s = state[j][i]
            if s == OPEN:
                c = (0.15 + 0.2 * g, 0.55 + 0.35 * g, 0.2 + 0.1 * g)
            else:
                c = COLORS[s]
            for dy in range(PX):
                for dx in range(PX):
                    put(i * PX + dx, j * PX + dy, c)

    def mark(sp, c, r):
        cx, cy = int((sp["x"] - ox) / CELL * PX), int((sp["z"] - oz) / CELL * PX)
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                put(cx + dx, cy + dy, c)

    for e in enemies:
        mark(e, (1.0, 0.95, 0.2), 3)
    mark(hero, (1.0, 1.0, 1.0), 5)
    img = bpy.data.images.new("nav_debug", W, H, alpha=False)
    img.pixels = px
    img.filepath_raw = str(OUT_PNG)
    img.file_format = "PNG"
    OUT_PNG.parent.mkdir(parents=True, exist_ok=True)
    img.save()


if __name__ == "__main__":
    sys.exit(main())
