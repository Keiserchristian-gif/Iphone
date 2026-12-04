"""Build the look-dev section of the "Versunkene Grotte" -> src/assets/models/grotto_lookdev.glb.

Run:  .venv/bin/python tools/blender/build_grotto_lookdev.py            (full build, bake, export, render)
      .venv/bin/python tools/blender/build_grotto_lookdev.py --preview  (no bake/export, quick renders)

CONVENTIONS FOR THE GAME (Task 7)
---------------------------------
Axes: glTF +Y up. Blender (x, y, z) -> glTF (x, z, -y). The cave runs along X (beach at -X,
glowing pools at +X), about 40 x 25 m, floor near y = 0..1.

Light map: the static meshes (Floor, Walls, Ceiling, Rocks, Props) keep their tiling PBR
textures on TEXCOORD_0 and carry ONE shared 2048 x 2048 light map on TEXCOORD_1, stored in
the material's `emissiveTexture` (emissiveFactor 1). It holds the baked diffuse light
(direct + bounce + ambient occlusion, no surface colour): sRGB-encoded radiance of a white
diffuse surface divided by LIGHTMAP_RANGE (= 4).
  * Intended use in Three.js, per material that has an emissiveMap:
        m.lightMap = m.emissiveMap;            // same Texture object: channel 1 and the
        m.lightMapIntensity = Math.PI * 4;     // meshopt UV de-quantisation transform stay
        m.emissiveMap = null; m.emissive.set(0x000000);
    (three multiplies light-map irradiance by albedo / PI, hence PI * LIGHTMAP_RANGE.)
    Keep MeshStandardMaterial, so the 2-4 realtime lights add gloss on the wet rock.
  * Without that swap the file still shows the baked light as plain emission (no albedo).
Not baked: `Water` (Pool_*; emissive turquoise, alpha blend, animate it), `Flame` (Flames),
`SkyGlow` (SkyOpening, the bright hole above the beach).

Empties (plain nodes, read world position + quaternion):
  CameraShot_1..4, LightShaft   local -Z is the view / light direction, +Y is up (camera
                                convention: copy position and quaternion onto a camera).
  HeroSpawn, EnemySpawn_*       local +Z is the facing direction (Object3D.lookAt convention).
  Torch_1..4                    position of the flame (place the warm point light here).
"""
from __future__ import annotations

import argparse
import math
import random
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import bpy
import bmesh  # noqa: I001  (needs bpy loaded first)
import numpy as np
from mathutils import Matrix, Vector
from mathutils import noise as mnoise

sys.path.insert(0, str(Path(__file__).resolve().parent))
import common  # noqa: E402

ROOT = common.ROOT
OUT_GLB = ROOT / "src" / "assets" / "models" / "grotto_lookdev.glb"
OUT_RENDER = ROOT / "docs" / "lookdev" / "blender_grotto.png"

# Palette (spec section 7)
TURQUOISE, TORCH, ICE = "#3FD6C1", "#F0A24A", "#9FD3FF"   # night blue #0A0F1C is the game's fog colour
LIGHTMAP_RANGE = 4.0  # light map stores radiance / LIGHTMAP_RANGE
UV0, UV1 = "UVMap", "Lightmap"

# ---------------------------------------------------------------- layout (Blender x, y in metres)
CAVE_A, CAVE_B, CAVE_EXP = 20.0, 11.8, 2.8          # super-ellipse half axes of the outline
OUTLINE_BUMPS = [                                   # (angle deg, width deg, metres; <0 = buttress)
    (-62, 9, -3.2), (118, 10, -3.0), (40, 8, -2.0), (78, 10, 1.3), (-150, 14, 0.8), (-20, 12, 0.8)]
SHAFT = (-8.0, 2.5)                                 # light shaft above the beach
BEACH = dict(c=(-10.5, -1.0), r=(7.0, 8.0))
POOLS = [
    dict(name="Pool_1", c=(-8.5, -6.8), r=(4.0, 2.6), rot=8, depth=0.9, power=470),
    dict(name="Pool_2", c=(10.5, 1.0), r=(5.2, 3.8), rot=20, depth=1.1, power=940),
    dict(name="Pool_3", c=(2.0, 8.0), r=(2.6, 2.0), rot=-15, depth=0.8, power=340),
]
TORCHES = [(-1.2, -5.6), (4.6, -6.6), (-4.2, -4.6), (5.2, 4.8)]
HERO = dict(pos=(-9.5, 0.5), heading=0.0)
# third-person shots: hero position + heading (deg); camera sits 6 m behind, 2.6 m up
SHOTS = [
    dict(hero=(-9.5, 0.5), heading=-4),     # 1 beach + light shaft
    dict(hero=(3.5, 0.8), heading=4),       # 2 glowing pools
    dict(hero=(-1.8, -3.4), heading=-58),   # 3 smuggler camp + torches
    dict(cam=(16.0, -2.0, 3.6), target=(0.0, 0.5, 0.6)),  # 4 wide establishing view
]
CAM_BACK, CAM_UP, CAM_FOV_Y = 6.0, 2.6, 50.0
ENEMY_GROUPS = [
    [(-4.5, 4.0), (-3.4, 5.4), (-5.6, 5.8)],
    [(-2.5, -0.5), (-1.2, 1.0)],
    [(0.6, -4.6), (2.2, -4.0), (3.6, -5.2), (1.6, -5.9)],
    [(-0.6, 5.4), (5.7, 6.5), (2.6, 4.4)],
    [(5.0, -4.3), (9.0, -4.6), (14.0, -3.8), (16.3, 3.6), (13.2, 6.0)],
]
CAMP_KEEPOUT = [((1.2, -7.9), 2.2), ((-5.6, -3.0), 2.6)]   # crates, boat: no boulders here


def hex_lin(h: str) -> tuple:
    """'#RRGGBB' (sRGB) -> linear RGB tuple."""
    c = np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)]) / 255.0
    return tuple(np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4))


def smoothstep(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def fbm(x, y, z=0.0, scale=1.0, octaves=3, seed=0.0):
    """Fractal Perlin noise, roughly -1..1, evaluated per element."""
    x, y, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float), np.asarray(z, float))
    pts = zip(x.ravel() / scale + seed * 17.13, y.ravel() / scale - seed * 9.71,
              z.ravel() / scale + seed * 3.37)
    out = np.fromiter((mnoise.fractal(Vector(p), 1.0, 2.0, octaves) for p in pts), float, x.size)
    return out.reshape(x.shape)


# ---------------------------------------------------------------- cave shape functions
def outline_r(theta):
    theta = np.asarray(theta, float)
    c, s = np.cos(theta), np.sin(theta)
    r = (np.abs(c / CAVE_A) ** CAVE_EXP + np.abs(s / CAVE_B) ** CAVE_EXP) ** (-1 / CAVE_EXP)
    r = r * (1 + 0.035 * np.sin(3 * theta + 1.3) + 0.025 * np.sin(7 * theta + 0.4)
             + 0.015 * np.sin(13 * theta + 2.1))
    for ang, width, amount in OUTLINE_BUMPS:
        d = np.angle(np.exp(1j * (theta - math.radians(ang))))
        r = r + amount * np.exp(-(d / math.radians(width)) ** 2)
    return r


def wall_t(x, y):
    """0 at the cave centre, 1 on the wall outline."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    return np.hypot(x, y) / outline_r(np.arctan2(y, x))


def rise(x):
    """The floor climbs 0.8 m from the beach to the pool chamber."""
    return 0.8 * smoothstep(-4.0, 6.0, x)


def ellipse_q(x, y, c, r, rot=0.0, wobble=0.0, phase=0.0):
    """Normalised distance to an ellipse centre (1 on the rim), optionally with a wobbly rim."""
    dx, dy = np.asarray(x, float) - c[0], np.asarray(y, float) - c[1]
    a = math.radians(rot)
    u, v = dx * math.cos(a) + dy * math.sin(a), -dx * math.sin(a) + dy * math.cos(a)
    q = np.hypot(u / r[0], v / r[1])
    if wobble:
        phi = np.arctan2(v, u)
        q = q / (1 + wobble * np.sin(3 * phi + phase) + 0.6 * wobble * np.sin(5 * phi + 2 * phase))
    return q


def pool_q(x, y, p):
    return ellipse_q(x, y, p["c"], p["r"], p["rot"], 0.11, p["c"][0])


def beach_q(x, y):
    return ellipse_q(x, y, BEACH["c"], BEACH["r"], 0.0, 0.06, 1.0)


def rock_floor(x, y):
    t, qb = wall_t(x, y), beach_q(x, y)
    calm = 1 - 0.7 * (1 - smoothstep(0.5, 1.0, qb))            # smoother rock under the sand
    z = rise(x) + calm * (0.22 * fbm(x, y, scale=6.0, seed=1) + 0.06 * fbm(x, y, scale=1.3, octaves=2, seed=2))
    z = z + 2.4 * smoothstep(0.80, 1.10, t) ** 1.5             # skirt climbing into the wall
    for p in POOLS:
        z = z - p["depth"] * (1 - smoothstep(0.5, 1.15, pool_q(x, y, p)))
    return z


def sand_height(x, y):
    qb = beach_q(x, y)
    z = 0.05 * fbm(x, y, scale=5.0, octaves=2, seed=3) + 0.32 * (1 - qb ** 2) - 0.03
    return z - POOLS[0]["depth"] * 0.8 * (1 - smoothstep(0.45, 1.2, pool_q(x, y, POOLS[0])))


def ground(x, y):
    """Walkable surface height: rock, or sand where the beach covers it."""
    rock, sand = rock_floor(x, y), sand_height(x, y)
    return np.where(beach_q(x, y) < 1.1, np.maximum(rock, sand), rock)


def ceiling(x, y, chimney=True):
    t = wall_t(x, y)
    z = 7.0 + rise(x) + 1.4 * fbm(x, y, scale=7.0, seed=4) + 0.45 * fbm(x, y, scale=2.0, octaves=2, seed=5)
    z = z - 3.2 * smoothstep(0.5, 1.05, t) ** 2
    if chimney:
        d = np.hypot(np.asarray(x, float) - SHAFT[0], np.asarray(y, float) - SHAFT[1])
        z = z + 5.0 * np.exp(-(d / 2.4) ** 2)
    return z


for _p in POOLS:
    _p["level"] = float(rise(_p["c"][0])) - 0.18              # water surface height
SHAFT_TOP = float(ceiling(*SHAFT))


# ---------------------------------------------------------------- mesh helpers
def new_object(name, verts, faces, smooth=True):
    me = bpy.data.meshes.new(name)
    me.from_pydata(np.asarray(verts, float).tolist(), [], [list(map(int, f)) for f in faces])
    me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def grid_mesh(X, Y, Z, drop, flip=False):
    """Quads of a height field; quads whose four corners are all in `drop` are left out."""
    nx, ny = X.shape
    idx = np.arange(nx * ny).reshape(nx, ny)
    keep = ~(drop[:-1, :-1] & drop[1:, :-1] & drop[1:, 1:] & drop[:-1, 1:])
    quads = np.stack([idx[:-1, :-1], idx[1:, :-1], idx[1:, 1:], idx[:-1, 1:]], -1)[keep]
    if flip:
        quads = quads[:, ::-1]
    used = np.unique(quads)
    remap = np.full(nx * ny, -1)
    remap[used] = np.arange(len(used))
    return np.stack([X, Y, Z], -1).reshape(-1, 3)[used], remap[quads]


def loop_vertex_index(me):
    li = np.zeros(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", li)
    return li


def vertex_co(me):
    co = np.zeros(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def set_uv(ob, name, per_vertex=None, per_loop=None):
    me = ob.data
    layer = me.uv_layers.get(name) or me.uv_layers.new(name=name)
    if per_loop is None:
        per_loop = np.asarray(per_vertex)[loop_vertex_index(me)]
    layer.data.foreach_set("uv", np.ascontiguousarray(per_loop, np.float32).ravel())


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    objs[0].name = objs[0].data.name = name
    return objs[0]


class MeshBuilder:
    """Collects transformed primitives into one mesh; optional box-projected tiling UVs."""

    def __init__(self):
        self.verts, self.faces, self.mats, self.smooth, self.uvs, self.count = [], [], [], [], [], 0

    def add(self, verts, faces, matrix=None, mat=0, smooth=True, tile=None, grain=0):
        verts = np.asarray(verts, float)
        if tile is not None:  # project along each face's dominant local axis, U along the grain
            for f in faces:
                p = verts[list(f)]
                n = np.cross(p[1] - p[0], p[2] - p[0])
                rest = [a for a in range(3) if a != int(np.abs(n).argmax())]
                ua, va = (grain, [a for a in rest if a != grain][0]) if grain in rest else rest
                self.uvs.append(p[:, [ua, va]] / tile)
        if matrix is not None:
            m = np.array(matrix)
            verts = verts @ m[:3, :3].T + m[:3, 3]
        self.verts.append(verts)
        self.faces += [[int(i) + self.count for i in f] for f in faces]
        self.mats += [mat] * len(faces)
        self.smooth += [smooth] * len(faces)
        self.count += len(verts)

    def build(self, name, materials, uv=True):
        ob = new_object(name, np.concatenate(self.verts), self.faces)
        ob.data.polygons.foreach_set("material_index", self.mats)
        ob.data.polygons.foreach_set("use_smooth", self.smooth)
        for m in materials:
            ob.data.materials.append(m)
        if uv:
            ob.data.uv_layers.new(name=UV0)                      # filled later when built without UVs
        if self.uvs:
            set_uv(ob, UV0, per_loop=np.concatenate(self.uvs))
        return ob


def prim_box(sx, sy, sz):
    h = np.array([sx, sy, sz]) / 2
    v = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]) * h
    return v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]


def add_lathe(b, profile, segs, matrix, mat, tile=None, caps=(False, False), cap_mat=None):
    """Surface of revolution around local Z from (radius, z) pairs, bottom to top."""
    ang = np.arange(segs) / segs * 2 * math.pi
    ring = np.stack([np.cos(ang), np.sin(ang)], 1)
    verts = np.concatenate([np.column_stack([ring * r, np.full(segs, z)]) for r, z in profile])
    faces = [(k * segs + s, k * segs + (s + 1) % segs, (k + 1) * segs + (s + 1) % segs, (k + 1) * segs + s)
             for k in range(len(profile) - 1) for s in range(segs)]
    b.add(verts, faces, matrix, mat, True, tile, grain=2)
    cap_mat = mat if cap_mat is None else cap_mat
    if caps[0]:
        b.add(verts[:segs], [list(range(segs))[::-1]], matrix, cap_mat, False, tile)
    if caps[1]:
        b.add(verts[-segs:], [list(range(segs))], matrix, cap_mat, False, tile)


def placed(x, y, dz=0.0, rot_z=0.0, tilt_x=0.0, tilt_y=0.0, scale=(1, 1, 1)):
    """Object matrix standing on the ground at (x, y)."""
    m = Matrix.Translation((x, y, float(ground(x, y)) + dz))
    m = m @ Matrix.Rotation(math.radians(rot_z), 4, "Z") @ Matrix.Rotation(math.radians(tilt_x), 4, "X")
    m = m @ Matrix.Rotation(math.radians(tilt_y), 4, "Y")
    return m @ Matrix.Diagonal((*scale, 1.0))


# ---------------------------------------------------------------- cave shell
def build_floor(mat_rock, mat_sand):
    xs, ys = np.arange(-22.0, 22.01, 0.4), np.arange(-13.6, 13.61, 0.4)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    Z, S, QB = rock_floor(X, Y), sand_height(X, Y), beach_q(X, Y)
    verts, faces = grid_mesh(X, Y, Z, (wall_t(X, Y) > 1.12) | ((QB < 1.0) & (Z < S - 0.15)))
    rock = new_object("FloorRock", verts, faces)
    rock.data.materials.append(mat_rock)
    set_uv(rock, UV0, verts[:, :2] / 3.0)
    set_uv(rock, UV1, verts[:, :2])

    c, r = BEACH["c"], BEACH["r"]
    xs = np.arange(c[0] - r[0] * 1.3, c[0] + r[0] * 1.3, 0.35)
    ys = np.arange(c[1] - r[1] * 1.3, c[1] + r[1] * 1.3, 0.35)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    S, Z = sand_height(X, Y), rock_floor(X, Y)
    verts, faces = grid_mesh(X, Y, S, (beach_q(X, Y) > 1.12) | (S < Z - 0.2) | (wall_t(X, Y) > 1.1))
    sand = new_object("FloorSand", verts, faces)
    sand.data.materials.append(mat_sand)
    set_uv(sand, UV0, verts[:, :2] / 2.0)
    set_uv(sand, UV1, verts[:, :2] + 100.0)   # separate light-map island
    return rock, sand


def build_walls(mat_rock, n=300, m=14):
    th = np.arange(n) / n * 2 * math.pi
    R = outline_r(th)
    cx, cy = np.cos(th), np.sin(th)
    zb = rise(R * cx) + 0.9
    ztop = ceiling((R - 2.5) * cx, (R - 2.5) * cy, chimney=False) + 0.6
    V = np.linspace(0, 1, m + 1)[None, :]
    Z = zb[:, None] + (ztop - zb)[:, None] * V
    Rg = R[:, None] - (0.3 + 2.4 * V ** 1.8)                     # lean inward towards the ceiling
    C, S = cx[:, None], cy[:, None]
    bulge = (0.9 * fbm(Rg * C, Rg * S, Z, scale=4.5, seed=11) + 0.3 * fbm(Rg * C, Rg * S, Z, scale=1.2, seed=12)
             + 0.5 * fbm(R[:, None] * C, R[:, None] * S, 0 * Z, scale=2.2, seed=13))   # vertical folds
    Rg = Rg - bulge
    verts = np.stack([Rg * C, Rg * S, Z], -1).reshape(-1, 3)
    # quads (a, d, c, b) so that normals face into the cave; per-corner (column, row) offsets
    I, J = np.meshgrid(np.arange(n), np.arange(m), indexing="ij")
    ci = np.stack([I, I, I + 1, I + 1], -1).reshape(-1, 4)
    cj = np.stack([J, J + 1, J + 1, J], -1).reshape(-1, 4)
    faces = (ci % n) * (m + 1) + cj
    walls = new_object("Walls", verts, faces)
    walls.data.materials.append(mat_rock)
    step = np.hypot(np.diff(R * cx, append=R[0] * cx[0]), np.diff(R * cy, append=R[0] * cy[0]))
    arc = np.concatenate([[0.0], np.cumsum(step)])               # n + 1 entries, last = perimeter
    tile_u = arc[-1] / round(arc[-1] / 3.0)                      # whole number of repeats
    zc = Z[ci % n, cj]
    set_uv(walls, UV0, per_loop=np.stack([arc[ci] / tile_u, zc / 3.0], -1).reshape(-1, 2))
    seg = n // 6                                                 # six light-map islands
    k = np.repeat(np.repeat(np.arange(n) // seg, m)[:, None], 4, 1)
    set_uv(walls, UV1, per_loop=np.stack([arc[ci] + 300.0 * k, zc], -1).reshape(-1, 2))
    return walls


def spike(b, x, y, z, length, radius, rng, down=True, segs=7):
    """Stalactite (down) or stalagmite; base sits at z, slightly crooked."""
    fr = [0.0, 0.22, 0.5, 0.78, 1.0]
    ang = np.arange(segs) / segs * 2 * math.pi + rng.uniform(0, 6.28)
    lean = np.array([rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12)]) * length
    rings = []
    for f in fr:
        r = radius * (1 - f) ** 0.75 * (1 + 0.18 * np.array([rng.uniform(-1, 1) for _ in range(segs)])) + 0.006
        zz = z - f * length if down else z + f * length
        rings.append(np.column_stack([x + lean[0] * f * f + r * np.cos(ang), y + lean[1] * f * f + r * np.sin(ang),
                                      np.full(segs, zz)]))
    faces = []
    for k in range(len(fr) - 1):
        for s in range(segs):
            q = (k * segs + s, k * segs + (s + 1) % segs, (k + 1) * segs + (s + 1) % segs, (k + 1) * segs + s)
            faces.append(q[::-1] if down else q)
    b.add(np.concatenate(rings), faces)


def camera_points():
    return [shot_frame(s)[0] for s in SHOTS]


def build_ceiling(mat_rock, mat_sky, rng):
    xs, ys = np.arange(-22.0, 22.01, 0.45), np.arange(-13.5, 13.51, 0.45)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    Z = ceiling(X, Y)
    hole = np.hypot(X - SHAFT[0], Y - SHAFT[1]) < 1.15
    verts, faces = grid_mesh(X, Y, Z, (wall_t(X, Y) > 1.02) | hole, flip=True)
    ceil = new_object("Ceiling", verts, faces)
    ceil.data.materials.append(mat_rock)
    set_uv(ceil, UV0, verts[:, :2] / 3.0)
    set_uv(ceil, UV1, verts[:, :2])

    b = MeshBuilder()
    cams = camera_points()
    count = 0
    while count < 60:
        cx, cy = rng.uniform(-18, 19), rng.uniform(-10.5, 10.5)
        for _ in range(rng.randint(2, 5)):                       # small clusters
            x, y = cx + rng.gauss(0, 0.9), cy + rng.gauss(0, 0.9)
            if wall_t(x, y) > 0.86 or math.hypot(x - SHAFT[0], y - SHAFT[1]) < 4.5:
                continue
            if any(math.hypot(x - c.x, y - c.y) < 2.5 for c in cams):
                continue
            top = float(ceiling(x, y))
            length = min(rng.uniform(0.5, 2.6) * (1.25 if x > 4 else 1.0), top - float(ground(x, y)) - 3.4)
            if length < 0.4:
                continue
            spike(b, x, y, top + 0.3, length + 0.3, rng.uniform(0.14, 0.2) + 0.1 * length, rng)
            count += 1
    stal = b.build("Stalactites", [mat_rock])

    ang = np.arange(16) / 16 * 2 * math.pi                       # glowing sky disc closing the shaft
    disc = np.column_stack([SHAFT[0] + 1.7 * np.cos(ang), SHAFT[1] + 1.7 * np.sin(ang), np.full(16, SHAFT_TOP + 0.25)])
    sky = new_object("SkyOpening", disc, [list(range(16))[::-1]], smooth=False)
    sky.data.materials.append(mat_sky)
    sky.visible_glossy = False     # no mirror image of the sky hole in the control renders
    return ceil, stal, sky


def build_pools(mat_water):
    pools = []
    for p in POOLS:
        ang = np.arange(40) / 40 * 2 * math.pi
        a = math.radians(p["rot"])
        rings, rad = [], [0.0, 0.3, 0.6, 0.9, 1.3]
        for f in rad:
            u, v = f * p["r"][0] * np.cos(ang), f * p["r"][1] * np.sin(ang)
            rings.append(np.column_stack([p["c"][0] + u * math.cos(a) - v * math.sin(a),
                                          p["c"][1] + u * math.sin(a) + v * math.cos(a), np.full(40, p["level"])]))
        verts = np.concatenate([rings[0][:1]] + rings[1:])
        faces = [(0, 1 + s, 1 + (s + 1) % 40) for s in range(40)]
        for k in range(len(rad) - 2):
            o = 1 + k * 40
            faces += [(o + s, o + 40 + s, o + 40 + (s + 1) % 40, o + (s + 1) % 40) for s in range(40)]
        ob = new_object(p["name"], verts, faces)
        ob.data.materials.append(mat_water)
        set_uv(ob, UV0, verts[:, :2] / 4.0)
        ob.visible_shadow = False
        pools.append(ob)
    return pools


# ---------------------------------------------------------------- Poly Haven boulders
ROCK_SOURCES = {"boulder_01": 2000, "namaqualand_boulder_02": 1800, "rock_moss_set_01": 2000,
                "coast_land_rocks_03": 6000}   # model id -> triangles per rock after decimation


def load_rock_prototypes():
    """Decimated scans as (verts, faces, is_cluster), origin at the bottom centre."""
    protos = []
    for model_id, tris in ROCK_SOURCES.items():
        before = set(bpy.data.objects)
        common.load_polyhaven_model(model_id)
        new = [o for o in bpy.data.objects if o not in before]
        for ob in [o for o in new if o.type == "MESH"]:
            bpy.ops.object.select_all(action="DESELECT")
            ob.select_set(True)
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            bm = bmesh.new()                                     # scans come unwelded: weld, or decimate stalls
            bm.from_mesh(ob.data)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
            bm.to_mesh(ob.data)
            bm.free()
            n_tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
            mod = ob.modifiers.new("decimate", "DECIMATE")
            mod.ratio = min(1.0, tris / n_tris)
            bpy.ops.object.modifier_apply(modifier=mod.name)
            co = vertex_co(ob.data).astype(float)
            lo, hi = co.min(0), co.max(0)
            co -= [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]]
            protos.append((co, [tuple(p.vertices) for p in ob.data.polygons], model_id.startswith("coast")))
        for ob in new:
            bpy.data.objects.remove(ob, do_unlink=True)
    return protos


def rock_placements(protos, rng):
    """(proto index, x, y, base z or None, scale xyz, rot z, sink fraction) for every boulder."""
    small = [i for i, p in enumerate(protos) if not p[2]]
    cluster = [i for i, p in enumerate(protos) if p[2]]
    keepout = ([(HERO["pos"], 2.0)] + [((c.x, c.y), 1.8) for c in camera_points()] + CAMP_KEEPOUT
               + [(t, 0.7) for t in TORCHES] + [(e, 0.9) for g in ENEMY_GROUPS for e in g])
    out = []

    def radius(i, s):
        return 0.5 * max(np.ptp(protos[i][0][:, 0]), np.ptp(protos[i][0][:, 1])) * s

    def free(i, x, y, s):
        return all(math.hypot(x - k[0], y - k[1]) > 0.7 * radius(i, s) + kr for k, kr in keepout)

    for k in range(26):                                          # ring of big blocks hugging the wall
        th = (k + rng.uniform(-0.3, 0.3)) / 26 * 2 * math.pi
        i, s = rng.choice(small), rng.uniform(1.7, 3.1)
        for t in (rng.uniform(0.84, 0.92), 0.96, 1.0):
            r = float(outline_r(th)) * t
            x, y = r * math.cos(th), r * math.sin(th)
            if free(i, x, y, s) and all(pool_q(x, y, p) > 1.25 for p in POOLS):
                out.append((i, x, y, None, (s, s, s * rng.uniform(1.1, 1.7)), rng.uniform(0, 360), 0.28))
                break
    for x, y, s in [(-15.5, 6.8, 1.15), (13.5, -6.6, 1.25), (-1.5, 9.6, 0.95)]:   # rock fields
        out.append((cluster[0], x, y, None, (s, s, s * 1.5), rng.uniform(0, 360), 0.12))
    rims = {"Pool_1": [200, 255, 300, 340], "Pool_2": [20, 75, 130, 170, 215, 265, 320], "Pool_3": [40, 110, 190, 300]}
    for p in POOLS:                                              # rim-light catchers around the pools
        a = math.radians(p["rot"])
        for deg in rims[p["name"]]:
            phi, q = math.radians(deg + rng.uniform(-12, 12)), rng.uniform(1.12, 1.32)
            u, v = q * p["r"][0] * math.cos(phi), q * p["r"][1] * math.sin(phi)
            x, y = p["c"][0] + u * math.cos(a) - v * math.sin(a), p["c"][1] + u * math.sin(a) + v * math.cos(a)
            i, s = rng.choice(small), rng.uniform(0.45, 1.05)
            if free(i, x, y, s) and beach_q(x, y) > 0.9 and wall_t(x, y) < 0.95:
                out.append((i, x, y, None, (s, s, s * rng.uniform(0.9, 1.4)), rng.uniform(0, 360), 0.22))
    big = POOLS[1]
    for dx, dy, s in [(-1.2, 0.6, 0.75), (1.6, -0.7, 0.5)]:      # islands in the large pool
        out.append((rng.choice(small), big["c"][0] + dx, big["c"][1] + dy, big["level"] - 0.45 * s,
                    (s, s, s * 1.3), rng.uniform(0, 360), 0.0))
    for x, y, s in [(-15.2, -3.4, 0.7), (-9.0, 5.2, 0.55), (-3.2, 2.6, 0.6), (6.4, -0.9, 0.5), (7.6, 5.6, 0.65)]:
        i = rng.choice(small)
        if free(i, x, y, s):
            out.append((i, x, y, None, (s, s, s * 1.2), rng.uniform(0, 360), 0.2))
    return out


def build_rocks(mat_rock, rng):
    protos = load_rock_prototypes()
    b = MeshBuilder()
    for i, x, y, z, scale, rot, sink in rock_placements(protos, rng):
        co, faces, _ = protos[i]
        height = np.ptp(co[:, 2]) * scale[2]
        z = float(ground(x, y)) - sink * height if z is None else z
        m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rot), 4, "Z")
             @ Matrix.Rotation(math.radians(rng.uniform(-8, 8)), 4, "X") @ Matrix.Diagonal((*scale, 1.0)))
        world = co @ np.array(m)[:3, :3].T + np.array(m)[:3, 3]
        # drop what nobody sees: the underside and everything below the ground. The open
        # bottom also lets each boulder unwrap as a single light-map island.
        buried = (world[:, 2] < ground(world[:, 0], world[:, 1]) - 0.12) | (co[:, 2] < 0.1 * np.ptp(co[:, 2]))
        faces = [f for f in faces if not all(buried[list(f)])]
        used = np.unique(np.concatenate(faces))
        remap = np.zeros(len(world), int)
        remap[used] = np.arange(len(used))
        b.add(world[used], [remap[list(f)] for f in faces])
    for _ in range(14):                                          # stalagmites near the walls
        th = rng.uniform(0, 2 * math.pi)
        r = float(outline_r(th)) * rng.uniform(0.7, 0.86)
        x, y = r * math.cos(th), r * math.sin(th)
        if beach_q(x, y) < 1.1 or any(pool_q(x, y, p) < 1.2 for p in POOLS) or \
                any(math.hypot(x - k[0], y - k[1]) < kr + 1.0 for k, kr in CAMP_KEEPOUT):
            continue
        length = rng.uniform(0.5, 1.5)
        spike(b, x, y, float(ground(x, y)) - 0.2, length + 0.2, 0.16 + 0.12 * length, rng, down=False)
    return b.build("Rocks", [mat_rock])


# ---------------------------------------------------------------- smugglers' remains
WOOD, METAL = 0, 1


def add_crate(b, m, s):
    b.add(*prim_box(s * 0.94, s * 0.94, s * 0.94), m, WOOD, False, 0.9, grain=0)
    t, e = s * 0.09, s / 2 - s * 0.045
    for axis in range(3):                                        # twelve edge beams
        size = [t, t, t]
        size[axis] = s
        for p in (-e, e):
            for q in (-e, e):
                off = [p, q]
                off.insert(axis, 0.0)
                b.add(*prim_box(*size), m @ Matrix.Translation(off), WOOD, False, 0.7, grain=axis)


def add_barrel(b, m, r=0.33, h=0.95):
    prof = [(r * (1 - 0.2 * (2 * f - 1) ** 2), f * h) for f in np.linspace(0, 1, 7)]
    add_lathe(b, prof, 12, m, WOOD, 0.8, caps=(True, True))
    for f in (0.12, 0.5, 0.88):
        rr = r * (1 - 0.2 * (2 * f - 1) ** 2) + 0.012
        add_lathe(b, [(rr, f * h - 0.035), (rr, f * h + 0.035)], 12, m, METAL, 0.5)


def add_chest(b, m):
    b.add(*prim_box(0.95, 0.55, 0.42), m @ Matrix.Translation((0, 0, 0.21)), WOOD, False, 0.8, grain=0)
    arc = [(0.29 * math.cos(a), 0.42 + 0.2 * math.sin(a)) for a in np.linspace(0, math.pi, 7)]
    for x0, x1, grow, mat in [(-0.49, 0.49, 1.0, WOOD), (-0.36, -0.28, 1.05, METAL), (0.28, 0.36, 1.05, METAL)]:
        verts = np.array([[x, y * grow, 0.42 + (z - 0.42) * grow] for x in (x0, x1) for y, z in arc])
        faces = [(k, k + 7, k + 8, k + 1) for k in range(6)] + [list(range(7)), list(range(7, 14))[::-1]]
        b.add(verts, faces, m, mat, False, 0.8, grain=0)


def add_boat(b, m, length=4.2, beam=0.78, depth=0.5):
    def shell(shrink):
        rows = []
        for s in np.linspace(0, 1, 11):
            w = (beam - shrink) * (0.62 + 0.38 * float(smoothstep(0, 0.35, s))) * (1 - s ** 2.5) ** 0.7
            d = (depth - shrink) * (1 - 0.4 * s * s)
            sheer = 0.22 * s * s
            for phi in np.linspace(-math.pi / 2, math.pi / 2, 9):
                rows.append([s * length - length / 2, w * math.copysign(abs(math.sin(phi)) ** 0.8, phi),
                             sheer - d * math.cos(phi) ** 0.8])
        return np.array(rows)

    outer, inner = shell(0.0), shell(0.05)
    quads = [(i * 9 + j, (i + 1) * 9 + j, (i + 1) * 9 + j + 1, i * 9 + j + 1) for i in range(10) for j in range(8)]
    b.add(outer, [q[::-1] for q in quads], m, WOOD, True, 0.9, grain=0)
    b.add(inner, quads, m, WOOD, True, 0.9, grain=0)
    both = np.concatenate([outer, inner])
    rim = [(i * 9 + j, (i + 1) * 9 + j, 99 + (i + 1) * 9 + j, 99 + i * 9 + j) for i in range(10) for j in (0, 8)]
    rim = [q if q[0] % 9 == 0 else q[::-1] for q in rim]
    b.add(both, rim + [list(range(9)), list(range(99, 108))[::-1]], m, WOOD, False, 0.9, grain=0)
    for x in (-0.9, 0.5):                                        # thwarts
        b.add(*prim_box(0.22, beam * 1.85, 0.04), m @ Matrix.Translation((x, 0, -0.1)), WOOD, False, 0.8, grain=1)


def add_oar(b, m):
    add_lathe(b, [(0.025, 0.0), (0.022, 2.1)], 6, m @ Matrix.Rotation(math.pi / 2, 4, "Y"), WOOD, 0.6)
    b.add(*prim_box(0.6, 0.16, 0.025), m @ Matrix.Translation((2.35, 0, 0)), WOOD, False, 0.6, grain=0)


def add_torch(b, flames, x, y, rng):
    m = placed(x, y, -0.25, rng.uniform(0, 360), rng.uniform(-5, 5), rng.uniform(-5, 5))
    add_lathe(b, [(0.04, 0.0), (0.032, 2.05)], 6, m, WOOD, 0.5, caps=(False, True))
    add_lathe(b, [(0.045, 1.98), (0.11, 2.04), (0.135, 2.2)], 8, m, METAL, 0.4, caps=(True, False))
    add_lathe(b, [(0.135, 2.2), (0.1, 2.06), (0.02, 2.02)], 8, m, METAL, 0.4)   # inside of the basket
    add_lathe(flames, [(0.005, 2.14), (0.07, 2.2), (0.075, 2.27), (0.04, 2.36), (0.005, 2.44)], 6, m, 0)
    return m @ Vector((0, 0, 2.32))


def build_props(mat_wood, mat_metal, mat_flame, rng):
    b, flames = MeshBuilder(), MeshBuilder()
    for x, y, s, rot, dz, tilt in [(1.0, -8.6, 1.0, 10, 0, 0), (2.15, -8.4, 0.9, -8, 0, 0), (1.5, -8.5, 0.8, 25, 0.98, 0),
                                   (-0.4, -8.2, 0.8, 4, 0, 0), (3.6, -7.4, 0.7, 40, 0, 0), (-2.2, -7.5, 0.6, 15, 0.06, 24),
                                   (-0.3, -8.25, 0.55, 30, 0.8, 0)]:
        add_crate(b, placed(x, y, dz + s / 2 - 0.04, rot, tilt), s)
    for x, y, rot in [(0.2, -6.9, 0), (0.95, -7.15, 50), (3.0, -8.9, 20), (4.3, -8.1, 80), (-4.7, -1.4, 10)]:
        add_barrel(b, placed(x, y, -0.04, rot))
    add_barrel(b, placed(-1.4, -6.4, 0.28, 35, 90))                                # one tipped over
    add_chest(b, placed(2.3, -6.3, -0.03, -20))
    add_boat(b, placed(-5.6, -3.0, 0.36, 205, 15))
    add_oar(b, placed(-6.3, -1.2, 0.05, 190, 0, -3))
    add_oar(b, placed(-4.3, -3.4, 0.5, 240, 0, 14))
    for x, y, rot, tilt in [(-0.9, -5.0, 70, 0), (-0.6, -5.3, 95, 0), (3.2, -6.6, 15, 0), (2.9, -9.3, 80, 62)]:
        b.add(*prim_box(1.7, 0.2, 0.035), placed(x, y, 0.04 + 0.6 * (tilt > 0), rot, 0, tilt), WOOD, False, 0.8, grain=0)
    torch_points = [add_torch(b, flames, x, y, rng) for x, y in TORCHES]
    props = b.build("Props", [mat_wood, mat_metal])
    return props, flames.build("Flames", [mat_flame], uv=False), torch_points


# ---------------------------------------------------------------- materials
def scale_roughness(mat, factor):
    nt = mat.node_tree
    sock = nt.nodes["Principled BSDF"].inputs["Roughness"]
    src = sock.links[0].from_socket
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = factor
    nt.links.new(src, mul.inputs[0])
    nt.links.new(mul.outputs[0], sock)


def plain_material(name, base, emission=None, strength=0.0, alpha=1.0, roughness=0.5):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*base, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Alpha"].default_value = alpha
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = strength
    if alpha < 1.0:
        mat.surface_render_method = "BLENDED"
    return mat


def build_materials():
    mats = dict(
        rock=common.make_pbr_material("WetRock", "Rock020", tint=(0.34, 0.42, 0.55)),
        sand=common.make_pbr_material("Sand", "Ground054", tint=(0.80, 0.76, 0.68)),
        wood=common.make_pbr_material("OldWood", "Wood036", tint=(0.80, 0.74, 0.66)),
        metal=common.make_pbr_material("RustyMetal", "Rust009", tint=(0.62, 0.56, 0.50)),
    )
    scale_roughness(mats["rock"], 0.5)                           # wet, glossy rock
    for m in mats.values():
        m.use_backface_culling = True
    mats["water"] = plain_material("Water", (0.0, 0.08, 0.075), hex_lin(TURQUOISE), 0.6, alpha=0.5, roughness=0.05)
    mats["flame"] = plain_material("Flame", (0.0, 0.0, 0.0), hex_lin(TORCH), 4.0)
    mats["sky"] = plain_material("SkyGlow", (0.0, 0.0, 0.0), hex_lin(ICE), 12.0)
    mats["flame"].use_backface_culling = mats["sky"].use_backface_culling = True
    return mats


def set_water_ripples(mat, on):
    """Procedural ripples for the Blender control renders only; removed again before export."""
    nt = mat.node_tree
    sock = nt.nodes["Principled BSDF"].inputs["Normal"]
    for link in list(sock.links):
        nt.links.remove(link)
    if on:
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 2.2
        noise.inputs["Detail"].default_value = 3.0
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.12
        nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], sock)


def set_normal_maps(mats, on):
    """Light is baked on the smooth surface; the normal maps come back for render and export."""
    for m in mats:
        nt = m.node_tree
        nmap = next((n for n in nt.nodes if n.type == "NORMAL_MAP"), None)
        sock = nt.nodes["Principled BSDF"].inputs["Normal"]
        if nmap is None:
            continue
        for link in list(sock.links):
            nt.links.remove(link)
        if on:
            nt.links.new(nmap.outputs["Normal"], sock)


# ---------------------------------------------------------------- empties, lights, cameras
def shot_frame(shot):
    """(camera position, forward, up) of a screenshot view."""
    if "cam" in shot:
        cam, target = Vector(shot["cam"]), Vector(shot["target"])
        cam.z += float(ground(cam.x, cam.y))
    else:
        h = math.radians(shot["heading"])
        d = Vector((math.cos(h), math.sin(h), 0.0))
        hero = Vector((*shot["hero"], float(ground(*shot["hero"]))))
        cam, target = hero - d * CAM_BACK + Vector((0, 0, CAM_UP)), hero + d * 4.0 + Vector((0, 0, 1.0))
    fwd = (target - cam).normalized()
    right = fwd.cross(Vector((0, 0, 1))).normalized()
    return cam, fwd, right.cross(fwd)


def empty(name, loc, forward=None, up=None, camera_style=True):
    """Empty whose exported glTF node looks along local -Z (camera_style) or +Z, with +Y up.

    The exporter maps Blender local (x, y, z) to glTF local (x, z, -y), so glTF -Z is Blender +Y.
    """
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_size = 0.4
    bpy.context.scene.collection.objects.link(ob)
    m = Matrix.Translation(loc)
    if forward is not None:
        f = forward.normalized()
        up = (up or Vector((0, 0, 1)))
        if abs(f.dot(up)) > 0.99:
            up = Vector((1, 0, 0))
        y = f if camera_style else -f
        x = y.cross(up).normalized()
        z = x.cross(y)
        m = m @ Matrix((x, y, z)).transposed().to_4x4()
    ob.matrix_world = m
    return ob


def build_empties(torch_points):
    out = [empty(f"Torch_{i + 1}", p) for i, p in enumerate(torch_points)]
    out.append(empty("LightShaft", (SHAFT[0], SHAFT[1], SHAFT_TOP), Vector((0, 0, -1))))
    h = math.radians(HERO["heading"])
    out.append(empty("HeroSpawn", (*HERO["pos"], float(ground(*HERO["pos"]))),
                     Vector((math.cos(h), math.sin(h), 0)), camera_style=False))
    k = 0
    for group in ENEMY_GROUPS:
        for x, y in group:
            k += 1
            if wall_t(x, y) > 0.82 or any(pool_q(x, y, p) < 1.25 for p in POOLS):
                raise ValueError(f"EnemySpawn_{k} at {(x, y)} is not on walkable floor")
            to_hero = Vector((HERO["pos"][0] - x, HERO["pos"][1] - y, 0))
            out.append(empty(f"EnemySpawn_{k}", (x, y, float(ground(x, y))), to_hero, camera_style=False))
    for i, shot in enumerate(SHOTS):
        cam, fwd, up = shot_frame(shot)
        if wall_t(cam.x, cam.y) > 0.86:
            raise ValueError(f"CameraShot_{i + 1} is too close to the wall")
        out.append(empty(f"CameraShot_{i + 1}", cam, fwd, up))
    return out


def add_light(name, kind, loc, color, energy, **props):
    data = bpy.data.lights.new(name, kind)
    data.color, data.energy = color, energy
    rot, glossy = props.pop("rotation", None), props.pop("glossy", True)
    for k, v in props.items():
        setattr(data, k, v)
    ob = bpy.data.objects.new(name, data)
    ob.location = loc
    if rot:
        ob.rotation_euler = rot
    ob.visible_camera = ob.visible_transmission = False
    ob.visible_glossy = glossy
    bpy.context.scene.collection.objects.link(ob)
    return ob


def build_lights(torch_points, pools):
    torch, turq, ice = hex_lin(TORCH), hex_lin(TURQUOISE), hex_lin(ICE)
    for i, p in enumerate(torch_points):
        add_light(f"TorchLight_{i + 1}", "POINT", p, torch, 450.0, shadow_soft_size=0.12)
    for p in POOLS:                                              # glow of the water
        c, lvl, a = p["c"], p["level"], math.radians(p["rot"])
        size = dict(shape="ELLIPSE", size=p["r"][0] * 1.6, size_y=p["r"][1] * 1.6)
        add_light(p["name"] + "_Glow", "AREA", (c[0], c[1], lvl + 0.03), turq, p["power"], rotation=(math.pi, 0, -a), **size)
        add_light(p["name"] + "_Basin", "AREA", (c[0], c[1], lvl - 0.03), turq, p["power"] * 0.3, rotation=(0, 0, a),
                  glossy=False, **size)
        n = 6 if p["r"][0] > 4.5 else 4
        for k in range(n):                                       # spill onto the shore; high up, so the
                                                                 # basin below gets no hot spots
            phi = (k + 0.5) / n * 2 * math.pi
            u, v = 0.78 * p["r"][0] * math.cos(phi), 0.78 * p["r"][1] * math.sin(phi)
            x, y = c[0] + u * math.cos(a) - v * math.sin(a), c[1] + u * math.sin(a) + v * math.cos(a)
            add_light(p["name"] + "_Rim", "POINT", (x, y, lvl + 1.8), turq, p["power"] * 1.1 / n,
                      shadow_soft_size=0.6, glossy=False)
    shaft_color = tuple(0.5 * a + 0.5 for a in ice)
    add_light("ShaftSun", "SPOT", (SHAFT[0] - 0.5, SHAFT[1] + 0.2, SHAFT_TOP - 0.2), shaft_color, 48000.0,
              spot_size=math.radians(27), spot_blend=0.8, shadow_soft_size=0.6,
              rotation=(math.radians(-3), math.radians(5), 0))
    sky = add_light("ShaftSky", "AREA", (SHAFT[0], SHAFT[1], SHAFT_TOP - 0.1), ice, 900.0, shape="DISK", size=2.2)
    unlit = bpy.data.collections.new("ShaftSkyExcluded")        # light linking: the pools ignore this light,
    sky.light_linking.receiver_collection = unlit                # else they mirror it as a stray white disc
    for ob in pools:
        unlit.objects.link(ob)
    for entry in unlit.collection_objects:
        entry.light_linking.link_state = "EXCLUDE"
    world = bpy.data.worlds.new("GrottoWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.012, 0.028, 0.085, 1.0)   # night-blue ambient
    bg.inputs["Strength"].default_value = 1.0
    world.cycles.sampling_method = "MANUAL"                      # sampled like a light: it reaches the
    world.cycles.sample_map_resolution = 64                      # cave through the shadow-less ceiling
    bpy.context.scene.world = world


def build_fog(name, density, shaft=False):
    """Haze for the Blender control renders only (the game adds its own fog and light shaft)."""
    if shaft:
        bpy.ops.mesh.primitive_cylinder_add(radius=2.8, depth=14, location=(SHAFT[0], SHAFT[1], 6))
    else:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 6))
        bpy.context.object.scale = (48, 32, 18)
    ob = bpy.context.object
    ob.name = name
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Color"].default_value = (0.55, 0.7, 0.9, 1.0)
    vol.inputs["Density"].default_value = density
    vol.inputs["Anisotropy"].default_value = 0.35
    nt.links.new(vol.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    ob.data.materials.append(mat)
    return ob


# ---------------------------------------------------------------- light map
def get_uv(ob, name):
    uv = np.zeros(len(ob.data.loops) * 2, np.float32)
    ob.data.uv_layers[name].data.foreach_get("uv", uv)
    return uv.reshape(-1, 2)


def polygon_areas(ob, name):
    """(UV area, 3D area) per polygon."""
    me, uv = ob.data, get_uv(ob, name).astype(np.float64)        # float32 would cancel on small faces
    start, area = np.zeros(len(me.polygons), np.int32), np.zeros(len(me.polygons), np.float32)
    me.polygons.foreach_get("loop_start", start)
    me.polygons.foreach_get("area", area)
    nxt = np.arange(1, len(uv) + 1)
    nxt[np.append(start[1:], len(uv)) - 1] = start               # last corner wraps to the first
    cross = uv[:, 0] * uv[nxt, 1] - uv[nxt, 0] * uv[:, 1]
    return 0.5 * np.abs(np.add.reduceat(cross, start)), area


def uv_per_metre(ob, name):
    """Average UV units per metre of surface (square root of the UV / 3D area ratio)."""
    uv_area, area = polygon_areas(ob, name)
    return math.sqrt(uv_area.sum() / area.sum())


def unwrap_lightmap(planar, smart, organic, texel_scale, island_tiles):
    """Second UV set for all static meshes, packed into one atlas (islands sized by area).

    planar objects bring their own layout, smart ones are box-like, organic ones are open blobs.
    Objects in island_tiles (object -> tile size in metres) also get their tiling UVs from
    the same islands, so the two UV sets share their seams (fewer split vertices)."""
    objs = planar + smart + organic
    for ob in objs:
        if UV1 not in ob.data.uv_layers:
            ob.data.uv_layers.new(name=UV1)
        ob.data.uv_layers.active = ob.data.uv_layers[UV1]
        ob.data.uv_layers[UV0].active_render = True

    def edit(selection):
        bpy.ops.object.select_all(action="DESELECT")
        for ob in selection:
            ob.select_set(True)
        bpy.context.view_layer.objects.active = selection[0]
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.select_all(action="SELECT")

    for ob in smart:
        edit([ob])
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0)
        bpy.ops.object.mode_set(mode="OBJECT")
    for ob in organic:                                           # open blobs: one island per connected part
        edit([ob])
        bpy.ops.uv.unwrap(method="MINIMUM_STRETCH", margin=0.0)
        bpy.ops.object.mode_set(mode="OBJECT")
    edit(objs)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    for ob in organic:                                           # closed or tangled parts come out crushed:
        uv_area, area = polygon_areas(ob, UV1)                   # give those faces a box projection instead
        density = np.sqrt(uv_area / np.maximum(area, 1e-12))
        crushed = (area > 1e-6) & (density < 0.3 * np.median(density))
        if crushed.any():
            me = ob.data
            for elems in (me.vertices, me.edges):
                elems.foreach_set("select", np.zeros(len(elems), bool))
            me.polygons.foreach_set("select", crushed)
            bpy.ops.object.select_all(action="DESELECT")
            ob.select_set(True)
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0)
            bpy.ops.object.mode_set(mode="OBJECT")
            print(f"{ob.name}: {int(crushed.sum())} crushed faces re-projected")
    edit(objs)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    for ob, tile in island_tiles.items():
        set_uv(ob, UV0, per_loop=get_uv(ob, UV1) / (uv_per_metre(ob, UV1) * tile))
    for ob in objs:                                              # fewer texels where nobody looks closely
        set_uv(ob, UV1, per_loop=get_uv(ob, UV1) * texel_scale.get(ob.name, 1.0))
    edit(objs)
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=0.0022, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    for ob in objs:
        print(f"light-map density {ob.name}: {uv_per_metre(ob, UV1):.4f} UV per metre")


def filter_lightmap(rgb, sigma=1.3, grow=10):
    """Denoise a baked (H, W, 3) light map and bleed its islands into the empty texels.

    Cycles ignores its denoiser when baking, so the grain is removed with a small Gaussian
    that only averages texels covered by geometry; the islands are then grown outwards so
    that mip-mapping and bilinear filtering never pick up black."""
    def blur(a, taps):
        for axis in (0, 1):
            a = sum(w * np.roll(a, k, axis) for k, w in taps)
        return a

    radius = int(3 * sigma)
    gauss = [(k, math.exp(-k * k / (2 * sigma * sigma))) for k in range(-radius, radius + 1)]
    covered = (rgb.max(2) > 0).astype(np.float32)[..., None]
    rgb = np.where(covered > 0, blur(rgb * covered, gauss) / np.maximum(blur(covered, gauss), 1e-6), 0.0)
    box = [(-1, 1.0), (0, 1.0), (1, 1.0)]
    for _ in range(grow):
        near = blur(covered, box)
        rgb = np.where((covered == 0) & (near > 0), blur(rgb, box) / np.maximum(near, 1e-6), rgb)
        covered = (near > 0).astype(np.float32)
    return rgb


def encode_lightmap(img, size, path):
    """Float bake -> 8-bit sRGB image holding radiance / LIGHTMAP_RANGE (soft-clipped highlights)."""
    px = np.empty(size * size * 4, np.float32)
    img.pixels.foreach_get(px)
    rgb = np.clip(px.reshape(size, size, 4)[:, :, :3], 0, None)
    rgb = filter_lightmap(rgb).reshape(-1, 3)
    peak = rgb.max(1, keepdims=True)
    rgb = rgb * (np.tanh(peak / LIGHTMAP_RANGE) / np.maximum(peak, 1e-6))
    lit = rgb[peak[:, 0] > 0] * LIGHTMAP_RANGE
    print(f"lightmap radiance: mean {lit.mean():.3f}, median {np.median(lit):.3f}, "
          f"p99 {np.percentile(lit, 99):.2f}, filled {len(lit) / len(rgb):.0%}")
    srgb = np.where(rgb <= 0.0031308, 12.92 * rgb, 1.055 * np.maximum(rgb, 1e-9) ** (1 / 2.4) - 0.055)
    out = bpy.data.images.new("GrottoLightmap", size, size, alpha=False)
    out.pixels.foreach_set(np.column_stack([srgb, np.ones(len(srgb))]).astype(np.float32).ravel())
    out.filepath_raw, out.file_format = str(path), "PNG"
    out.save()
    return out


def wire_lightmap(mats, lightmap):
    """Light map on the second UV set -> emission, which the glTF exporter writes as emissiveTexture."""
    for m in mats:
        nt = m.node_tree
        for n in [n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image and n.image.name.startswith("lightmap")]:
            nt.nodes.remove(n)                                   # float bake target is not exported
        uv = nt.nodes.new("ShaderNodeUVMap")
        uv.uv_map = UV1
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = lightmap
        nt.links.new(uv.outputs["UV"], tex.inputs["Vector"])
        bsdf = nt.nodes["Principled BSDF"]
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.0


def baked_preview_materials(mats, lightmap):
    """Emission-only look of the exported data (albedo x light map), to check the bake in Blender."""
    for m in mats:
        nt = m.node_tree
        bsdf = nt.nodes["Principled BSDF"]
        lm = bsdf.inputs["Emission Color"].links[0].from_socket
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        nt.links.new(bsdf.inputs["Base Color"].links[0].from_socket, mix.inputs["A"])
        nt.links.new(lm, mix.inputs["B"])
        emit = nt.nodes.new("ShaderNodeEmission")
        emit.inputs["Strength"].default_value = LIGHTMAP_RANGE
        nt.links.new(mix.outputs["Result"], emit.inputs["Color"])
        nt.links.new(emit.outputs["Emission"], nt.nodes["Material Output"].inputs["Surface"])


# ---------------------------------------------------------------- render, export
def render_shot(index, path, samples):
    scene = bpy.context.scene
    cam = bpy.data.objects.get("RenderCam")
    if cam is None:
        cam = bpy.data.objects.new("RenderCam", bpy.data.cameras.new("RenderCam"))
        scene.collection.objects.link(cam)
        cam.data.sensor_fit = "VERTICAL"
        cam.data.angle_y = math.radians(CAM_FOV_Y)
        cam.data.clip_start = 0.1
    pos, fwd, up = shot_frame(SHOTS[index])
    right = fwd.cross(up)
    cam.matrix_world = Matrix.Translation(pos) @ Matrix((right, up, -fwd)).transposed().to_4x4()
    scene.camera = cam
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces, scene.cycles.volume_bounces = 5, 0
    scene.cycles.sample_clamp_indirect = 4.0
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 960, 440, 100
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.view_settings.exposure = 0.0
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = str(path)
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    t = time.time()
    bpy.ops.render.render(write_still=True)
    print(f"rendered shot {index + 1} -> {path} in {time.time() - t:.0f} s")


def compress(raw, out):
    """meshopt geometry + WebP textures; the small prop textures shrink to 512 px."""
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = Path(raw).with_suffix("")
    gt = ["npx", "gltf-transform"]
    steps = [
        [*gt, "resize", str(raw), f"{tmp}_a.glb", "--width", "512", "--height", "512", "--pattern", "*{Wood036,Rust009}*"],
        [*gt, "webp", f"{tmp}_a.glb", f"{tmp}_b.glb", "--quality", "85"],
        [*gt, "meshopt", f"{tmp}_b.glb", str(out), "--quantize-texcoord", "16"],   # last, or the next step undoes it
    ]
    for cmd in steps:
        subprocess.run(cmd, check=True, cwd=ROOT, stdout=subprocess.DEVNULL)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--preview", action="store_true", help="skip light-map bake and export")
    ap.add_argument("--lm-size", type=int, default=2048)
    ap.add_argument("--samples", type=int, default=64, help="light-map bake samples")
    ap.add_argument("--render-samples", type=int, default=160)
    ap.add_argument("--shots", default="1", help="comma list of CameraShot numbers to render ('' = none)")
    ap.add_argument("--shots-dir", default=None,
                    help="folder for the extra renders (shots 2-4, baked previews, all preview renders)")
    ap.add_argument("--work-dir", default=None, help="keep intermediate files here (default: temp dir, removed)")
    ap.add_argument("--baked-preview", action="store_true", help="also render the baked (exported) look")
    args = ap.parse_args()
    shots = [int(s) - 1 for s in args.shots.split(",") if s]
    work = Path(args.work_dir or tempfile.mkdtemp(prefix="grotto_"))
    work.mkdir(parents=True, exist_ok=True)
    shots_dir = Path(args.shots_dir) if args.shots_dir else work
    rng = random.Random(7)
    t0 = time.time()

    common.reset_scene()
    mats = build_materials()
    baked_mats = [mats[k] for k in ("rock", "sand", "wood", "metal")]
    floor_rock, floor_sand = build_floor(mats["rock"], mats["sand"])
    walls = build_walls(mats["rock"])
    ceil, stalactites, sky = build_ceiling(mats["rock"], mats["sky"], rng)
    pools = build_pools(mats["water"])
    rocks = build_rocks(mats["rock"], rng)
    props, flames, torch_points = build_props(mats["wood"], mats["metal"], mats["flame"], rng)
    empties = build_empties(torch_points)
    build_lights(torch_points, pools)
    fog = [build_fog("FogVolume", 0.006), build_fog("ShaftHaze", 0.009, shaft=True)]
    print(f"scene built in {time.time() - t0:.0f} s")

    lightmap = None
    unwrap_lightmap([floor_rock, floor_sand, walls, ceil], [props], [stalactites, rocks],
                    {"FloorRock": 1.25, "FloorSand": 1.25, "Walls": 0.9, "Ceiling": 0.55, "Stalactites": 0.5,
                     "Rocks": 0.6}, {stalactites: 2.0, rocks: 2.5})
    floor = join([floor_rock, floor_sand], "Floor")
    ceil = join([ceil, stalactites], "Ceiling")
    ceil.visible_shadow = False        # lets the ambient sky light in from above: soft top-down fill with occlusion
    static = [floor, walls, ceil, rocks, props]
    if not args.preview:
        hidden = [*fog, flames, *pools]                           # lights only; no emissive meshes
        for ob in hidden:
            ob.hide_render = True
        set_normal_maps(baked_mats, False)
        scene = bpy.context.scene
        scene.cycles.max_bounces, scene.cycles.diffuse_bounces = 4, 3
        t = time.time()
        raw = common.bake_lightmap(static, args.lm_size, args.samples, bake_type="DIFFUSE",
                                   pass_filter={"DIRECT", "INDIRECT"}, margin=0)
        print(f"light map baked ({args.lm_size} px, {args.samples} samples) in {time.time() - t:.0f} s")
        lightmap = encode_lightmap(raw, args.lm_size, work / "GrottoLightmap.png")
        set_normal_maps(baked_mats, True)
        for ob in hidden:
            ob.hide_render = False

    set_water_ripples(mats["water"], True)
    for i in shots:
        final = i == 0 and not args.preview                      # only this one is kept in the repo
        render_shot(i, OUT_RENDER if final else shots_dir / f"shot{i + 1}.png", args.render_samples)

    set_water_ripples(mats["water"], False)
    if lightmap is not None:
        wire_lightmap(baked_mats, lightmap)
        raw_glb = work / "grotto_raw.glb"
        common.export_glb(str(raw_glb), [*static, *pools, flames, sky, *empties])
        compress(raw_glb, OUT_GLB)
        print(f"exported {OUT_GLB} ({OUT_GLB.stat().st_size / 1e6:.2f} MB)")
        if args.baked_preview:
            baked_preview_materials(baked_mats, lightmap)
            for ob in fog:
                ob.hide_render = True
            for ob in bpy.data.objects:
                if ob.type == "LIGHT":
                    ob.hide_render = True
            bpy.context.scene.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.0
            for i in shots:
                render_shot(i, shots_dir / f"baked{i + 1}.png", 16)
    if not args.work_dir:
        shutil.rmtree(work, ignore_errors=True)
    print(f"done in {time.time() - t0:.0f} s")


if __name__ == "__main__":
    main()
