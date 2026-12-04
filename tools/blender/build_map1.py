"""Build map 1 "Echo-Grotte" -> src/assets/models/map1.glb.

Run:  .venv/bin/python tools/blender/build_map1.py --props DIR            (full build, bake, export)
      .venv/bin/python tools/blender/build_map1.py --props DIR --preview  (no bake/export, top-down layout render)

DIR (or the environment variable MAP1_PROPS) holds the prop source files, which are not in the repo:
  longboat.glb crates.glb torch.glb crystals.glb pillar.glb arch.glb altar.glb statue.glb tent.glb
  campfire.glb   textured image-to-3D meshes (any scale; normalised here to metres and decimated)
  stone_floor.png  seamless flagstone texture (ruin hall and arena floors)
  runes.png        rune circle on black (arena floor decal; only its bright lines are kept)
The cave rock, sand and wood textures come from assets-src/ (tools/fetch_cc0.py), the boulders from
assets-src/polyhaven, as for the grotto.

LAYOUT (Blender x, y in metres; glTF x = x, glTF z = -y). The entrance wing of a larger complex:
sections on a path of about 110 m, joined by chokepoints so that encounters do not chain, with one
side loop. The game camera looks along +y (Blender), so walls on the -y side of the path are the
ones between camera and hero: they are kept lower. Sections (see SECTIONS, the module API):
  1 Strand      moonlit black-sand beach at the cave mouth (-x), wrecked longboat, glowing tide pools
  2 Lager       smugglers' camp: tents, crates, campfire, torch posts
  3 Versteck    side loop from the camp's north-west to the crystal cave, a hideout with a pack
  4 Stollen     narrow tunnel with a fel-green crystal cave in its middle
  5 Halle       flooded ruin hall: pillars in dark water, a stone causeway with an island, arch, statue
  6 Arena       circular boss arena (25 m), rune circle, altar at the back (+x), light shafts, and the
                sealed exit to the next wing in its north wall (WingExit_1)

CONVENTIONS FOR THE GAME (as tools/blender/build_grotto_lookdev.py)
---------------------------------
Light map: every baked mesh (Floor*, Walls*, Rocks, Props, Ruins) keeps its colour texture on
TEXCOORD_0 and carries ONE shared light map on TEXCOORD_1 in `emissiveTexture` (radiance of a white
diffuse surface / 4, sRGB). Not baked: `Water` (Sea, Pool_*, HallWater), materials named `Glow*`
(crystals, altar: their colour texture is their emission), `RuneGlow` (arena decal; draw additive).
Floor and Walls are cut into 16 m chunks (children of the `Floor` / `Walls` nodes) for culling.
There is no ceiling: the map is only ever seen from above.

Empties (plain nodes, world position + quaternion):
  HeroSpawn, EnemySpawn_N, BossSpawn   local +Z is the facing direction
  Torch_N                              flame base of a warm light source (torch posts, campfire);
                                       real-time light slots go to the nearest of these
  Flame_N                              extra flame without a light (the campfire is three flames)
  LightShaft_N                         local -Z is the light direction, at the top of the beam
  Zone_N                               centre of section N (1..6, see above)
  WingExit_N                           sealed gate to a later wing (local +Z points out of this wing);
                                       the door slab is part of `Ruins` and blocks the nav grid
"""
from __future__ import annotations

import argparse
import math
import os
import random
import shutil
import subprocess
import sys
import tempfile
import time
from dataclasses import dataclass, field
from pathlib import Path

import bpy
import bmesh  # noqa: I001  (needs bpy loaded first)
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import common  # noqa: E402
import build_grotto_lookdev as g  # noqa: E402  (shared mesh, light-map and material helpers)

ROOT = common.ROOT
OUT_GLB = ROOT / "src" / "assets" / "models" / "map1.glb"
UV0, UV1 = g.UV0, g.UV1
TURQUOISE, TORCH, ICE, FEL = "#3FD6C1", "#F0A24A", "#9FD3FF", "#5CFF3A"
GRID = 0.5            # terrain vertex spacing (m)
CHUNK = 16.0          # terrain chunk size (m)
DOMAIN = (-84.0, 60.0, -36.0, 42.0)   # x0, x1, y0, y1 of the terrain grid
BAND = 9.0            # terrain is kept up to this far outside the walkable region (m)

# ---------------------------------------------------------------- layout: sections (module API)
# A wing is a list of Sections. A section owns floor shapes (rooms and corridors in plan, each with its
# floor height), optional raised walkways in a flooded room, its enemy packs and its set dressing. All
# coordinates are Blender x, y in metres. To attach a further wing: add sections whose first corridor
# starts at a `WingExit_*` of this wing (see EXITS), extend DOMAIN to cover them, and append them to
# SECTIONS; everything below (terrain, walls, nav, light map) is built from the flattened lists.
@dataclass
class Section:
    name: str
    zone: tuple                                   # centre, exported as Zone_<n> (n = position in SECTIONS)
    shapes: list = field(default_factory=list)    # room()/corridor() results
    walkways: list = field(default_factory=list)  # raised paths inside a flooded room (rect()/disc())
    packs: list = field(default_factory=list)     # (group id, [(x, y) per member])
    tents: list = field(default_factory=list)     # (x, y, rot)
    crates: list = field(default_factory=list)    # (x, y, rot, height)
    campfires: list = field(default_factory=list)  # (x, y)
    torches: list = field(default_factory=list)   # torch posts (x, y)
    crystals: list = field(default_factory=list)  # (x, y, rot, height)
    pillars: list = field(default_factory=list)   # (x, y, rot, height, base z or None)
    arches: list = field(default_factory=list)    # (x, y, rot, height)
    statues: list = field(default_factory=list)   # (x, y, rot, height)
    altars: list = field(default_factory=list)    # (x, y, rot, length)
    boats: list = field(default_factory=list)     # (x, y, rot, length)
    shafts: list = field(default_factory=list)    # light shafts (x, y, top above floor, tilt to +x deg)
    pools: list = field(default_factory=list)     # glowing tide pools (see pool())
    exits: list = field(default_factory=list)     # sealed wing gates (name, x, y, facing deg)


def room(name, kind, h, **kw):
    """Open floor in plan: kind 'ellipse' (c, r=(rx, ry)), 'circle' (c, r), 'rect' (c, half, round)."""
    return dict(name=name, kind=kind, h=h, **kw)


def corridor(name, a, b, w, h0, h1=None):
    """Straight passage of width w from a to b; the floor ramps from h0 to h1."""
    return dict(name=name, kind="capsule", a=a, b=b, w=w, h=(h0, h0 if h1 is None else h1))


def rect(c, half, rnd=0.0):
    return dict(kind="rect", c=c, half=half, round=rnd)


def disc(c, r):
    return dict(kind="circle", c=c, r=r)


def pool(name, c, r, rot, depth):
    return dict(name=name, c=c, r=r, rot=rot, depth=depth)


HALL_DROP = 2.4                       # basin depth below the walkways
HALL_WATER = 0.75                     # water level in the hall
SEA_LEVEL = -0.3
ARENA = dict(c=(44.0, 14.0), r=12.5)
ISLAND = dict(c=(16.0, 14.0), r=4.6)
HERO = dict(pos=(-51.0, -12.0), heading=8.0)
BOSS = dict(pos=(44.0, 14.0), facing=(-1.0, 0.0))

SECTIONS = [
    Section(
        "Strand", (-49.0, -14.0),
        shapes=[room("beach", "ellipse", 0.3, c=(-49.0, -15.0), r=(11.5, 8.5)),
                room("sea", "ellipse", -2.2, c=(-68.0, -16.0), r=(14.0, 15.0)),
                corridor("corr1", (-40.0, -13.5), (-32.5, -11.0), 6.0, 0.3, 0.6)],
        packs=[("beach_crabs", [(-42.0, -17.6), (-43.8, -18.0), (-41.0, -19.4)])],
        crates=[(-52.6, -8.3, 35, 1.0)],
        boats=[(-45.6, -9.9, 8, 6.0)],
        shafts=[(-54.0, -13.0, 11.0, 18.0)],
        pools=[pool("Pool_1", (-43.5, -20.6), (3.2, 2.1), 12, 0.7), pool("Pool_2", (-48.5, -22.0), (2.2, 1.5), -20, 0.6),
               pool("Pool_3", (-55.4, -10.2), (2.0, 1.4), 30, 0.6)]),
    Section(
        "Lager", (-24.0, -9.0),
        shapes=[room("camp", "ellipse", 0.6, c=(-24.0, -9.0), r=(10.5, 7.5)),
                corridor("corr2", (-15.5, -6.0), (-10.0, -0.5), 5.6, 0.6, 1.0)],
        packs=[("camp_thugs_west", [(-29.5, -11.0), (-28.0, -12.6), (-30.6, -12.8)]),
               ("camp_thugs_east", [(-19.0, -7.6), (-20.8, -6.4), (-18.2, -9.6)])],
        tents=[(-26.4, -2.6, 185), (-20.6, -3.4, 200), (-34.6, -7.2, 120)],
        crates=[(-31.8, -14.6, 20, 1.5), (-27.0, -15.6, -15, 1.3), (-17.4, -12.8, 60, 1.4), (-21.0, -15.2, 100, 1.2),
                (-35.2, -11.2, 70, 1.1), (-11.6, -3.2, 140, 1.1)],
        campfires=[(-24.0, -9.6)],
        torches=[(-33.2, -14.0), (-30.4, -4.0), (-17.2, -4.4), (-16.4, -10.2), (-23.0, -15.4)]),
    Section(   # side path: a loop from the camp's north-west corner round to the crystal cave
        "Versteck", (-24.0, 7.5),
        shapes=[corridor("side1", (-31.0, -4.0), (-29.0, 5.0), 5.0, 0.6, 0.9),
                room("hideout", "ellipse", 0.9, c=(-24.0, 7.5), r=(6.0, 4.2)),
                corridor("side2", (-19.0, 7.2), (-12.0, 4.2), 5.0, 0.9, 1.1)],
        packs=[("hideout_thugs", [(-24.6, 8.4), (-22.6, 6.6), (-25.8, 6.4)])],
        crates=[(-28.4, 10.0, 30, 1.4), (-21.0, 10.6, -40, 1.2), (-26.0, 11.0, 80, 1.0)],
        torches=[(-27.4, 3.9)]),
    Section(
        "Stollen", (-8.0, 3.0),
        shapes=[room("cave", "ellipse", 1.1, c=(-8.0, 3.0), r=(5.2, 4.6)),
                corridor("tunnel", (-7.0, 6.0), (2.5, 12.5), 5.6, 1.1, 1.6)],
        packs=[("cave_thugs", [(-8.6, 3.8), (-6.8, 2.4), (-9.6, 1.8), (-7.2, 4.9)])],
        crystals=[(-11.6, -1.2, 30, 2.0), (-3.4, 1.4, 200, 2.4), (-12.6, 6.4, 80, 2.0), (-5.4, 7.2, 250, 1.8),
                  (-9.4, 7.6, 120, 1.8), (-1.6, 9.6, 300, 1.6), (-14.4, -4.8, 10, 1.5), (-4.0, -1.4, 160, 1.7)]),
    Section(
        "Halle", (15.0, 14.0),
        shapes=[room("hall", "rect", 1.6, c=(15.0, 14.0), half=(13.5, 9.5), round=3.0),
                corridor("gate", (27.0, 14.0), (33.0, 14.0), 6.0, 1.6)],
        walkways=[rect((2.5, 14.0), (6.0, 9.5)),                # west terrace x 1.5..8.5 (runs on into the tunnel)
                  rect((18.0, 14.0), (10.6, 3.0)),              # causeway y 11..17
                  disc(ISLAND["c"], ISLAND["r"]),               # island
                  rect((16.0, 22.6), (3.2, 1.4), 0.6)],         # statue ledge (not reachable)
        packs=[("terrace_crabs", [(4.2, 18.6), (5.8, 20.4), (3.0, 20.8)]),
               ("island_crabs", [(15.0, 13.0), (17.2, 15.0), (16.8, 12.4), (14.8, 15.4)])],
        torches=[(6.2, 9.7), (6.2, 18.3), (31.6, 10.4), (31.6, 17.6)],
        pillars=[(11.0, 8.4, 10, 4.6, None), (11.0, 19.6, 70, 4.0, None), (21.0, 7.8, 130, 4.8, None),
                 (21.6, 20.2, 200, 3.6, None), (25.4, 9.8, 40, 4.2, None), (25.2, 18.6, 300, 4.4, None),
                 (17.4, 6.4, 260, 3.2, None)],
        arches=[(8.0, 14.0, 90, 7.6), (30.0, 14.0, 90, 7.2)],
        statues=[(16.0, 22.9, 180, 5.6)],
        shafts=[(16.0, 18.5, 11.0, 0.0)]),
    Section(
        "Arena", ARENA["c"],
        shapes=[room("arena", "circle", 1.6, c=ARENA["c"], r=ARENA["r"]),
                corridor("exit1", (44.0, 25.0), (44.0, 33.0), 6.0, 1.6)],
        packs=[("arena_guard", [(33.2, 12.9), (34.2, 15.1), (35.0, 13.4), (32.6, 15.4)])],
        crystals=[(52.4, 21.6, 220, 2.2), (52.4, 6.4, 140, 2.2)],
        pillars=[(ARENA["c"][0] + 13.0 * math.cos(math.radians(a)), ARENA["c"][1] + 13.0 * math.sin(math.radians(a)),
                  a * 3, 3.4 + 0.4 * (k % 3), 1.4) for k, a in enumerate((28, 130, 230, 290, 332))],
        arches=[(44.0, 28.4, 0, 7.2)],
        altars=[(53.0, 14.0, 90, 3.4)],
        shafts=[(40.0, 17.5, 12.0, 0.0), (47.0, 9.5, 12.0, -8.0)],
        exits=[("WingExit_1", 44.0, 28.6, 90.0)]),
]


def _flat(attr):
    return [item for s in SECTIONS for item in getattr(s, attr)]


SHAPES = _flat("shapes")
WALKWAYS = _flat("walkways")
TIDE_POOLS = _flat("pools")
ENEMY_GROUPS = _flat("packs")      # spawns: one per member, numbered in this order (map1.ts indexes them 0-based)
ZONES = [s.zone for s in SECTIONS]
TENTS, CRATES, CAMPFIRES, TORCH_POSTS = _flat("tents"), _flat("crates"), _flat("campfires"), _flat("torches")
CRYSTALS, PILLARS, ARCHES, STATUES = _flat("crystals"), _flat("pillars"), _flat("arches"), _flat("statues")
ALTARS, BOATS, LIGHT_SHAFTS, EXITS = _flat("altars"), _flat("boats"), _flat("shafts"), _flat("exits")

# image-to-3D sources: file, target triangles, how `scale` is measured ('h' height, 'l' longest side)
PROPS = dict(
    longboat=("longboat.glb", 4000, "l"), crates=("crates.glb", 1800, "h"), torch=("torch.glb", 1100, "h"),
    crystals=("crystals.glb", 1100, "h"), pillar=("pillar.glb", 1400, "h"), arch=("arch.glb", 3500, "h"),
    altar=("altar.glb", 3000, "l"), statue=("statue.glb", 4500, "h"), tent=("tent.glb", 3000, "l"),
    campfire=("campfire.glb", 1600, "l"))
PROP_TEX = dict(longboat=1024, statue=1024, arch=1024, altar=1024, tent=1024)   # others 512


# ---------------------------------------------------------------- signed distances (negative inside)
def sd_ellipse(x, y, c, r):
    q = np.hypot((x - c[0]) / r[0], (y - c[1]) / r[1])
    return (q - 1.0) * min(r)


def sd_circle(x, y, c, r):
    return np.hypot(x - c[0], y - c[1]) - r


def sd_capsule(x, y, a, b, w):
    ax, ay = x - a[0], y - a[1]
    bx, by = b[0] - a[0], b[1] - a[1]
    t = np.clip((ax * bx + ay * by) / (bx * bx + by * by), 0, 1)
    return np.hypot(ax - t * bx, ay - t * by) - w / 2, t


def sd_rect(x, y, c, half, rnd=0.0):
    qx = np.abs(x - c[0]) - (half[0] - rnd)
    qy = np.abs(y - c[1]) - (half[1] - rnd)
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - rnd


def shape_sd(s, x, y):
    """(distance, floor height) of one shape."""
    k = s["kind"]
    if k == "ellipse":
        return sd_ellipse(x, y, s["c"], s["r"]), np.full(np.shape(x), s["h"], float)
    if k == "circle":
        return sd_circle(x, y, s["c"], s["r"]), np.full(np.shape(x), s["h"], float)
    if k == "rect":
        return sd_rect(x, y, s["c"], s["half"], s.get("round", 0.0)), np.full(np.shape(x), s["h"], float)
    d, t = sd_capsule(x, y, s["a"], s["b"], s["w"])
    return d, s["h"][0] + (s["h"][1] - s["h"][0]) * g.smoothstep(0, 1, t)


def walkway_sd(x, y):
    out = None
    for w in WALKWAYS:
        d = sd_circle(x, y, w["c"], w["r"]) if w["kind"] == "circle" else sd_rect(x, y, w["c"], w["half"], w["round"])
        out = d if out is None else np.minimum(out, d)
    return out


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def region(x, y):
    """(signed distance to the open cave floor, blended floor height, distances per shape)."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    ds, hs = zip(*(shape_sd(s, x, y) for s in SHAPES))
    d = ds[0]
    for e in ds[1:]:
        d = smin(d, e, 0.8)
    w = [np.exp(-2.5 * np.maximum(e + 0.6, 0)) + 1e-9 for e in ds]
    h = sum(wi * hi for wi, hi in zip(w, hs)) / sum(w)
    return d, h, dict(zip((s["name"] for s in SHAPES), ds))


def hall_basin(x, y, parts):
    """1 where the hall is flooded (outside the walkways), 0 on walkways and outside the hall."""
    inside = g.smoothstep(0.3, -0.3, parts["hall"])
    return inside * g.smoothstep(-0.25, 0.25, walkway_sd(x, y))


def pool_q(x, y, p):
    return g.ellipse_q(x, y, p["c"], p["r"], p["rot"], 0.1, p["c"][0])


def floor_height(x, y, d, h, parts):
    """Walkable floor level before the walls rise."""
    rock = 0.12 * g.fbm(x, y, scale=5.0, seed=21) + 0.05 * g.fbm(x, y, scale=1.4, octaves=2, seed=22)
    sandy = g.smoothstep(0.6, -0.6, np.minimum(parts["beach"], parts["sea"]))
    z = h + rock * (1 - 0.6 * sandy)
    # beach falls into the sea towards -x
    z = z - sandy * np.maximum(0, (-55.0 - x)) * 0.32
    z = np.where(x < -56.0, np.minimum(z, -0.25 - (-56.0 - x) * 0.3), z)
    for p in TIDE_POOLS:
        z = z - p["depth"] * (1 - g.smoothstep(0.55, 1.15, pool_q(x, y, p)))
    z = z - HALL_DROP * hall_basin(x, y, parts) * (1 + 0.15 * g.fbm(x, y, scale=3, seed=23))
    # arena: perfectly flat, the stone disc lies on top
    z = np.where(parts["arena"] < -0.3, h - 0.06, z)
    return z


def wall_height(x, y, d, gy):
    """Rock rising outside the region; south walls (between camera and path) stay lower."""
    tall = 3.6 + 5.2 * g.smoothstep(-0.5, 0.6, gy)
    noise = g.fbm(x, y, scale=4.0, seed=31)
    start = 0.15 + 0.5 * (noise + 0.5)
    t = g.smoothstep(start, start + 3.2, d)
    return tall * (1 + 0.25 * g.fbm(x, y, scale=7.0, seed=32)) * t ** 0.8 + 0.6 * g.fbm(x, y, scale=1.6, seed=33) * t


def ground(x, y):
    """Surface height (floor or rock) at any point."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    d, h, parts = region(x, y)
    return floor_height(x, y, d, h, parts) + np.where(d > 0, wall_height(x, y, d, 0.0), 0.0)


# ---------------------------------------------------------------- terrain
def build_terrain(mats):
    x0, x1, y0, y1 = DOMAIN
    xs, ys = np.arange(x0, x1 + 1e-6, GRID), np.arange(y0, y1 + 1e-6, GRID)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    # Grid points near the outline are moved onto it, so the floor/wall border follows the outline
    # instead of stepping from cell to cell.
    D0 = region(X, Y)[0]
    gx0, gy0 = np.gradient(D0, GRID)
    gl0 = np.hypot(gx0, gy0) + 1e-9
    near = np.abs(D0) < 0.3 * GRID / 0.5
    X = np.where(near, X - gx0 / gl0 * D0, X)
    Y = np.where(near, Y - gy0 / gl0 * D0, Y)
    D, H, P = region(X, Y)
    gx, gy = np.gradient(D, GRID)
    gl = np.hypot(gx, gy) + 1e-9
    gyn = gy / gl
    # smooth the facing a lot, so the wall height does not jump along the outline
    for _ in range(12):
        gyn = (gyn + np.roll(gyn, 1, 0) + np.roll(gyn, -1, 0) + np.roll(gyn, 1, 1) + np.roll(gyn, -1, 1)) / 5
    F = floor_height(X, Y, D, H, P)
    # outside: walls continue from the floor level at the outline
    Z = F + np.where(D > 0, wall_height(X, Y, D, gyn), 0.0)
    sea = P["sea"] < 0.5
    drop = (D > BAND) & ~sea
    t0 = time.time()
    verts, faces = g.grid_mesh(X, Y, Z, drop)
    print(f"terrain grid {X.shape}, {len(faces)} quads ({time.time() - t0:.1f} s)")
    # classify faces: floor (inside) or wall, and the floor material
    fc = verts[faces].mean(1)
    fd, fh, fparts = region(fc[:, 0], fc[:, 1])
    is_floor = fd < 0.0                         # the outline runs along snapped grid points
    sand = g.smoothstep(0.4, -0.4, np.minimum(fparts["beach"], fparts["sea"]) + 0.6 * g.fbm(fc[:, 0], fc[:, 1], scale=2.5, seed=41))
    stone = (walkway_sd(fc[:, 0], fc[:, 1]) < 0.05) & (fparts["hall"] < 0.0)
    stone |= fparts["gate"] < 0.0
    stone &= hall_basin(fc[:, 0], fc[:, 1], fparts) < 0.5
    mat = np.where(stone, 2, np.where(sand > 0.5, 1, 0))       # 0 rock, 1 sand, 2 stone
    # arena interior is covered by its own disc
    hidden = fparts["arena"] < -1.0
    floor_objs, wall_objs = [], []
    cx = np.floor((fc[:, 0] - x0) / CHUNK).astype(int)
    cy = np.floor((fc[:, 1] - y0) / CHUNK).astype(int)
    for (kind, sel_all, objs) in (("Floor", is_floor & ~hidden, floor_objs), ("Walls", ~is_floor, wall_objs)):
        for i in range(cx.max() + 1):
            for j in range(cy.max() + 1):
                sel = sel_all & (cx == i) & (cy == j)
                if not sel.any():
                    continue
                fsel = faces[sel]
                used = np.unique(fsel)
                remap = np.full(len(verts), -1)
                remap[used] = np.arange(len(used))
                ob = g.new_object(f"{kind}_{i:02d}_{j:02d}", verts[used], remap[fsel])
                v = verts[used]
                if kind == "Floor":
                    for m in (mats["rock"], mats["sand"], mats["stone"]):
                        ob.data.materials.append(m)
                    ob.data.polygons.foreach_set("material_index", mat[sel].astype(np.int32))
                    # tiling UVs: rock 3 m, sand 2.2 m, stone 4 m
                    li = g.loop_vertex_index(ob.data)
                    pm = np.repeat(mat[sel], 4)
                    tile = np.choose(pm, [3.0, 2.2, 4.0])
                    g.set_uv(ob, UV0, per_loop=v[li][:, :2] / tile[:, None])
                else:
                    ob.data.materials.append(mats["rock"])
                    set_box_uv(ob, 3.0)
                g.set_uv(ob, UV1, v[:, :2])           # planar: floor and walls never overlap in x, y
                objs.append(ob)
    return floor_objs, wall_objs


def set_box_uv(ob, tile):
    """Tiling UVs projected along each face's dominant axis (steep rock)."""
    me = ob.data
    co = g.vertex_co(me)
    li = g.loop_vertex_index(me)
    start = np.zeros(len(me.polygons), np.int32)
    total = np.zeros(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", start)
    me.polygons.foreach_get("loop_total", total)
    nrm = np.zeros(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("normal", nrm)
    ax = np.abs(nrm.reshape(-1, 3)).argmax(1)
    per_loop_ax = np.repeat(ax, total)
    p = co[li]
    u = np.where(per_loop_ax == 0, p[:, 1], p[:, 0])
    v = np.where(per_loop_ax == 2, p[:, 1], p[:, 2])
    g.set_uv(ob, UV0, per_loop=np.stack([u, v], 1) / tile)


def polar_disc(name, c, r, z, mat, tile, rings=14, segs=72, curb=None):
    """Flat disc (centre fan + rings); optional raised curb (width, height) on its rim."""
    b = g.MeshBuilder()
    radii = np.linspace(0, r, rings + 1)[1:]
    ang = np.arange(segs) / segs * 2 * math.pi
    verts = [[c[0], c[1], z]]
    for rr in radii:
        verts += [[c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), z] for a in ang]
    verts = np.array(verts)
    faces = [(0, 1 + s, 1 + (s + 1) % segs) for s in range(segs)]
    for k in range(rings - 1):
        o = 1 + k * segs
        faces += [(o + s, o + segs + s, o + segs + (s + 1) % segs, o + (s + 1) % segs) for s in range(segs)]
    b.add(verts, faces, None, 0, True, tile)
    if curb:
        w, hgt = curb
        prof = [(r - 0.02, z - 0.3), (r, z + hgt), (r + w, z + hgt), (r + w + 0.05, z - 0.4)]
        ring_v = np.concatenate([np.column_stack([c[0] + pr * np.cos(ang), c[1] + pr * np.sin(ang), np.full(segs, pz)])
                                 for pr, pz in prof])
        cf = [(k * segs + s, k * segs + (s + 1) % segs, (k + 1) * segs + (s + 1) % segs, (k + 1) * segs + s)
              for k in range(len(prof) - 1) for s in range(segs)]
        b.add(ring_v, [f[::-1] for f in cf], None, 0, False, tile)
    ob = b.build(name, [mat])
    return ob


def build_stonework(mats):
    """Arena disc with curb, island disc, causeway sides (arches) and terrace edge."""
    arena = polar_disc("FloorArena", ARENA["c"], ARENA["r"] - 0.2, 1.6, mats["stone"], 4.0, rings=16, segs=96)
    island = polar_disc("FloorIsland", ISLAND["c"], ISLAND["r"] - 0.1, 1.62, mats["stone"], 4.0, rings=6, segs=48,
                        curb=(0.35, 0.18))
    # causeway sides: arcaded walls from the water up to the deck, with a low parapet on top
    b = g.MeshBuilder()
    for side in (-1, 1):
        y = 14.0 + side * 3.0
        x = 8.5
        while x < 27.4:
            span = 3.4
            seg_end = min(x + span, 27.4)
            if abs((x + seg_end) / 2 - ISLAND["c"][0]) < ISLAND["r"] - 0.2:   # island: no arches
                x = seg_end
                continue
            m = Matrix.Translation(((x + seg_end) / 2, y + side * 0.18, 1.6 - 1.35))
            b.add(*g.prim_box(seg_end - x, 0.36, 2.7), m, 0, False, 2.0)
            # dark arch opening as an inset panel: a slightly recessed darker box
            pm = Matrix.Translation(((x + seg_end) / 2, y + side * 0.38, HALL_WATER + 0.55))
            b.add(*g.prim_box((seg_end - x) * 0.55, 0.06, 1.1), pm, 1, False, 2.0)
            x = seg_end
        # parapet: low wall with gaps above the island
        for x0_, x1_ in ((8.6, ISLAND["c"][0] - ISLAND["r"] + 0.4), (ISLAND["c"][0] + ISLAND["r"] - 0.4, 27.2)):
            m = Matrix.Translation(((x0_ + x1_) / 2, y + side * 0.16, 1.6 + 0.2))
            b.add(*g.prim_box(x1_ - x0_, 0.32, 0.44), m, 0, False, 2.0)
            for px in np.arange(x0_ + 0.3, x1_, 2.6):
                b.add(*g.prim_box(0.5, 0.5, 0.75), Matrix.Translation((px, y + side * 0.16, 1.6 + 0.36)), 0, False, 2.0)
    sides = b.build("BridgeSides", [mats["stone"], mats["rock"]])
    return [arena, island], sides


def build_water(mat_water):
    out = []
    # sea: a big sheet from the beach to the far edge
    xs = np.array([-84.0, -54.0])
    ys = np.array([-36.0, 4.0])
    verts = np.array([[xs[0], ys[0], SEA_LEVEL], [xs[1] + 0.5, ys[0], SEA_LEVEL], [xs[1] + 0.5, ys[1], SEA_LEVEL],
                      [xs[0], ys[1], SEA_LEVEL]])
    out.append(_water_grid("Sea", -84.0, -50.0, -36.0, 6.0, SEA_LEVEL, mat_water, 1.0))
    out.append(_water_grid("HallWater", 1.0, 29.0, 4.0, 24.0, HALL_WATER, mat_water, 0.5))
    for p in TIDE_POOLS:
        lvl = float(ground(*p["c"])) + p["depth"] * 0.75
        ang = np.arange(32) / 32 * 2 * math.pi
        a = math.radians(p["rot"])
        rings = []
        for f in [0.0, 0.45, 0.85, 1.25]:
            u, v = f * p["r"][0] * np.cos(ang), f * p["r"][1] * np.sin(ang)
            rings.append(np.column_stack([p["c"][0] + u * math.cos(a) - v * math.sin(a),
                                          p["c"][1] + u * math.sin(a) + v * math.cos(a), np.full(32, lvl)]))
        verts = np.concatenate([rings[0][:1]] + rings[1:])
        faces = [(0, 1 + s, 1 + (s + 1) % 32) for s in range(32)]
        for k in range(len(rings) - 2):
            o = 1 + k * 32
            faces += [(o + s, o + 32 + s, o + 32 + (s + 1) % 32, o + (s + 1) % 32) for s in range(32)]
        ob = g.new_object(p["name"], verts, faces)
        ob.data.materials.append(mat_water)
        g.set_uv(ob, UV0, verts[:, :2] / 4.0)
        p["level"] = lvl
        out.append(ob)
    for ob in out:
        ob.visible_shadow = False
    return out


def _water_grid(name, x0, x1, y0, y1, z, mat, step):
    xs, ys = np.arange(x0, x1 + 1e-6, step), np.arange(y0, y1 + 1e-6, step)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    Z = np.full(X.shape, z)
    G = ground(X, Y)
    drop = G > z + 0.12                         # the sheet ends where the floor comes up through it
    verts, faces = g.grid_mesh(X, Y, Z, drop)
    ob = g.new_object(name, verts, faces)
    ob.data.materials.append(mat)
    g.set_uv(ob, UV0, verts[:, :2] / 4.0)
    return ob


# ---------------------------------------------------------------- props
def load_prop(folder: Path, key: str):
    """Import a prop, join, decimate, put its origin at the bottom centre. Returns a hidden template."""
    fname, tris, _ = PROPS[key]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(folder / fname))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in new:
        if o is not ob and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(ob.data)
    bm.free()
    n = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if n > tris:
        mod = ob.modifiers.new("decimate", "DECIMATE")
        mod.ratio = tris / n
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    co = g.vertex_co(ob.data).astype(float)
    lo, hi = co.min(0), co.max(0)
    ob.data.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
    ob.data.update()
    size = hi - lo
    # material: name it, shrink its texture
    for slot in ob.material_slots:
        m = slot.material
        m.name = f"Prop_{key}"
        for node in m.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image:
                px = PROP_TEX.get(key, 512)
                node.image.name = f"prop_{key}"
                if node.image.size[0] > px:
                    node.image.scale(px, px)
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Roughness"].default_value = 0.8
        bsdf.inputs["Metallic"].default_value = 0.0
        m.use_backface_culling = False
    if UV0 not in ob.data.uv_layers:
        ob.data.uv_layers[0].name = UV0
    ob.hide_render = True
    ob.hide_set(True)
    ob.name = f"tpl_{key}"
    tri = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print(f"prop {key}: {n} -> {tri} tris, size {size.round(2)}")
    return dict(ob=ob, size=size, measure=PROPS[key][2])


def place(tpl, x, y, rot, size, z=None, tilt=(0.0, 0.0), sink=0.0):
    """Copy of a prop template, scaled so its height ('h') or longest side ('l') is `size` metres."""
    s = tpl["size"]
    k = size / (s[2] if tpl["measure"] == "h" else max(s[0], s[1]))
    if z is None:
        # lowest ground point under the footprint, so nothing floats
        r = 0.35 * max(s[0], s[1]) * k
        pts = [(x + r * math.cos(a), y + r * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 8, endpoint=False)]
        z = min(float(ground(px, py)) for px, py in pts + [(x, y)])
    m = (Matrix.Translation((x, y, z - sink * s[2] * k)) @ Matrix.Rotation(math.radians(rot), 4, "Z")
         @ Matrix.Rotation(math.radians(tilt[0]), 4, "X") @ Matrix.Rotation(math.radians(tilt[1]), 4, "Y")
         @ Matrix.Diagonal((k, k, k, 1.0)))
    ob = tpl["ob"].copy()
    ob.data = tpl["ob"].data.copy()
    ob.data.transform(m)
    ob.matrix_world = Matrix.Identity(4)
    ob.hide_render = False
    bpy.context.scene.collection.objects.link(ob)
    ob.hide_set(False)
    return ob, (m @ Vector((0, 0, s[2]))).z, k


def build_props(folder: Path):
    tpl = {k: load_prop(folder, k) for k in PROPS}
    props, ruins, glow = [], [], []
    torches, flames, glow_points = [], [], []
    for x, y, rot in TENTS:
        props.append(place(tpl["tent"], x, y, rot, 4.2)[0])
    for x, y, rot, h in CRATES:
        props.append(place(tpl["crates"], x, y, rot, h)[0])
    for cx, cy in CAMPFIRES:
        props.append(place(tpl["campfire"], cx, cy, 0, 2.0)[0])
        cz = float(ground(cx, cy)) + 0.15
        torches.append(Vector((cx, cy, cz)))
        flames += [Vector((cx + 0.32, cy + 0.1, cz - 0.03)), Vector((cx - 0.3, cy - 0.15, cz - 0.03))]
    for x, y in TORCH_POSTS:
        ob, top, k = place(tpl["torch"], x, y, random.uniform(0, 360), 2.5)
        props.append(ob)
        torches.append(Vector((x, y, top - 0.12)))
    for bx, by, brot, blen in BOATS:
        props.append(place(tpl["longboat"], bx, by, brot, blen, tilt=(10.0, -6.0), sink=0.12)[0])
    for x, y, rot, h, z in PILLARS:
        ruins.append(place(tpl["pillar"], x, y, rot, h, z=float(ground(x, y)) - 0.2 if z is None else z)[0])
    for x, y, rot, h in ARCHES:
        ruins.append(place(tpl["arch"], x, y, rot, h, z=1.55)[0])
    for x, y, rot, h in STATUES:
        ruins.append(place(tpl["statue"], x, y, rot, h, z=1.58)[0])
    for x, y, rot, h in CRYSTALS:
        glow.append(place(tpl["crystals"], x, y, rot, h, sink=0.08)[0])
        glow_points.append(Vector((x, y, float(ground(x, y)) + 0.6 * h)))
    for ax, ay, arot, alen in ALTARS:
        altar, atop, _ = place(tpl["altar"], ax, ay, arot, alen, z=1.58)
        glow.append(altar)
        glow_points.append(Vector((ax, ay, atop + 0.8)))
    for t in tpl.values():
        bpy.data.objects.remove(t["ob"], do_unlink=True)
    return props, ruins, glow, torches, flames, glow_points


def build_exit_seals(mats):
    """A sealed stone door in every wing exit: blocks the way (Ruins) until a later wing opens it."""
    b = g.MeshBuilder()
    for name, x, y, facing in EXITS:
        z = float(ground(x, y))
        m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(facing - 90.0), 4, "Z")
        b.add(*g.prim_box(5.4, 0.7, 5.6), m @ Matrix.Translation((0, 0, 2.8)), 0, False, 2.0)
        for k in range(3):                                       # iron bands
            b.add(*g.prim_box(5.5, 0.8, 0.22), m @ Matrix.Translation((0, 0, 0.9 + 1.7 * k)), 1, False, 2.0)
    return b.build("ExitSeals", [mats["stone"], mats["rock"]])


def glow_materials(objs):
    """Crystals and altar shine by themselves: their colour texture is also their emission."""
    for ob in objs:
        for slot in ob.material_slots:
            m = slot.material
            if m.name.startswith("Glow"):
                continue
            m.name = "Glow" + m.name.removeprefix("Prop_").capitalize()
            nt = m.node_tree
            bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
            tex = bsdf.inputs["Base Color"].links[0].from_socket
            nt.links.new(tex, bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.0


# ---------------------------------------------------------------- boulders and spikes
def build_rocks(mat_rock, rng, keepout):
    g.ROCK_SOURCES = {"boulder_01": 520, "namaqualand_boulder_02": 480, "rock_moss_set_01": 420}   # wall dressing
    protos = g.load_rock_prototypes()
    small = [i for i, p in enumerate(protos) if not p[2]]
    b = g.MeshBuilder()
    # candidate points along the wall foot
    xs, ys = np.arange(DOMAIN[0], DOMAIN[1], 1.0), np.arange(DOMAIN[2], DOMAIN[3], 1.0)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    D, _, P = region(X, Y)
    cand = np.column_stack([X[(D > 0.6) & (D < 1.6)], Y[(D > 0.6) & (D < 1.6)]])
    rng_np = np.random.default_rng(5)
    rng_np.shuffle(cand)
    chosen = []
    for x, y in cand:
        if P["sea"][int((x - DOMAIN[0]) / 1.0), int((y - DOMAIN[2]) / 1.0)] < 1.0:
            continue
        if any(math.hypot(x - cx, y - cy) < 3.2 for cx, cy, _ in chosen):
            continue
        if any(math.hypot(x - kx, y - ky) < kr for (kx, ky), kr in keepout):
            continue
        chosen.append((x, y, rng.uniform(0.9, 2.1)))
    # a few islands of rock in the hall water and around the arena
    for x, y, s in [(9.0, 6.0, 1.3), (27.0, 21.5, 1.6), (13.0, 9.4, 0.7), (23.4, 18.0, 0.8), (19.5, 21.0, 1.0)]:
        chosen.append((x, y, s))
    for i_, (x, y, s) in enumerate(chosen):
        i = small[i_ % len(small)]
        co, faces, _ = protos[i]
        z = float(ground(x, y)) - 0.3 * np.ptp(co[:, 2]) * s
        m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(rng.uniform(0, 360)), 4, "Z")
             @ Matrix.Rotation(math.radians(rng.uniform(-10, 10)), 4, "X")
             @ Matrix.Diagonal((s, s * rng.uniform(0.8, 1.2), s * rng.uniform(0.9, 1.5), 1.0)))
        world = co @ np.array(m)[:3, :3].T + np.array(m)[:3, 3]
        buried = (world[:, 2] < ground(world[:, 0], world[:, 1]) - 0.15) | (co[:, 2] < 0.1 * np.ptp(co[:, 2]))
        faces = [f for f in faces if not all(buried[list(f)])]
        if not faces:
            continue
        used = np.unique(np.concatenate(faces))
        remap = np.zeros(len(world), int)
        remap[used] = np.arange(len(used))
        b.add(world[used], [remap[list(f)] for f in faces])
    # spiky rocks ringing the arena and standing in the hall water
    for k in range(22):
        a = (k + rng.uniform(-0.3, 0.3)) / 22 * 2 * math.pi
        if min(abs(math.atan2(math.sin(a - o), math.cos(a - o))) for o in (math.pi, math.pi / 2)) < 0.4:
            continue                                             # keep the gate and the wing exit open
        r = ARENA["r"] + rng.uniform(0.6, 2.0)
        x, y = ARENA["c"][0] + r * math.cos(a), ARENA["c"][1] + r * math.sin(a)
        length = rng.uniform(1.8, 4.2)
        g.spike(b, x, y, float(ground(x, y)) - 0.3, length, 0.35 + 0.18 * length, rng, down=False)
    for x, y in [(3.0, 5.5), (27.5, 6.0), (6.5, 23.0), (26.5, 22.8), (-30.0, 1.0), (-62.0, -4.0), (-60.0, -27.0)]:
        length = rng.uniform(2.0, 4.0)
        g.spike(b, x, y, float(ground(x, y)) - 0.3, length, 0.4 + 0.15 * length, rng, down=False)
    print(f"boulders: {len(chosen)}")
    return b.build("Rocks", [mat_rock])


# ---------------------------------------------------------------- materials
def image_material(name, path, work: Path, tile_normal_strength=1.0):
    """Colour texture plus a normal map derived from its luminance (seamless flagstones)."""
    img = bpy.data.images.load(str(path), check_existing=True)
    img.name = name.lower()
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    lum = px[..., :3] @ np.array([0.3, 0.55, 0.15], np.float32)
    lum = (lum + np.roll(lum, 1, 0) + np.roll(lum, -1, 0) + np.roll(lum, 1, 1) + np.roll(lum, -1, 1)) / 5
    dx = (np.roll(lum, -1, 1) - np.roll(lum, 1, 1)) * tile_normal_strength * w / 256
    dy = (np.roll(lum, -1, 0) - np.roll(lum, 1, 0)) * tile_normal_strength * h / 256
    n = np.stack([-dx, -dy, np.ones_like(dx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    nimg = bpy.data.images.new(f"{name.lower()}_normal", w, h, alpha=False)
    nimg.pixels.foreach_set(np.concatenate([n * 0.5 + 0.5, np.ones((h, w, 1), np.float32)], -1).ravel())
    nimg.filepath_raw, nimg.file_format = str(work / f"{name.lower()}_normal.png"), "PNG"
    nimg.save()
    nimg.reload()
    nimg.colorspace_settings.name = "Non-Color"
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = img
    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = nimg
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.62
    return mat


def rune_material(path, work: Path):
    """Keeps only the bright lines of the rune circle (the source has a green haze between them)."""
    img = bpy.data.images.load(str(path))
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    gch = px[..., 1]

    def box(a, k):
        for ax in (0, 1):
            pad = [(k + 1, k) if i == ax else (0, 0) for i in range(2)]
            c = np.cumsum(np.pad(a, pad, mode="edge"), axis=ax)
            n = c.shape[ax]
            a = (np.take(c, range(2 * k + 1, n), axis=ax) - np.take(c, range(0, n - 2 * k - 1), axis=ax)) / (2 * k + 1)
        return a

    k = max(2, w // 100)
    v = np.clip((gch - box(box(gch, k), k) - 0.03) / 0.3, 0, 1)
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.hypot(xx - (w - 1) / 2, yy - (h - 1) / 2) / (w / 2)
    v *= np.clip((1.0 - r) / 0.04, 0, 1)
    out = bpy.data.images.new("runes", w, h, alpha=False)
    out.pixels.foreach_set(np.stack([v * 0.3, v, v * 0.38, np.ones_like(v)], -1).astype(np.float32).ravel())
    out.filepath_raw, out.file_format = str(work / "runes.png"), "PNG"
    out.save()
    mat = bpy.data.materials.new("RuneGlow")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0, 0, 0, 1)
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = out
    nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.0
    return mat


def build_materials(folder: Path, work: Path):
    mats = dict(
        rock=common.make_pbr_material("WetRock", "Rock020", tint=(0.30, 0.37, 0.48)),
        sand=common.make_pbr_material("Sand", "Ground054", tint=(0.30, 0.31, 0.34)),   # black volcanic sand
        stone=image_material("AncientStone", folder / "stone_floor.png", work),
    )
    g.scale_roughness(mats["rock"], 0.5)
    for m in mats.values():
        m.use_backface_culling = True
    mats["water"] = g.plain_material("Water", (0.0, 0.08, 0.075), g.hex_lin(TURQUOISE), 0.6, alpha=0.5, roughness=0.05)
    mats["runes"] = rune_material(folder / "runes.png", work)
    return mats


# ---------------------------------------------------------------- lights, empties
def build_lights(torch_points, glow_points):
    torch, turq, ice, fel = g.hex_lin(TORCH), g.hex_lin(TURQUOISE), g.hex_lin(ICE), g.hex_lin(FEL)
    for i, p in enumerate(torch_points):
        g.add_light(f"TorchLight_{i + 1}", "POINT", p + Vector((0, 0, 0.15)), torch, 520.0, shadow_soft_size=0.15)
    for cx, cy in CAMPFIRES:
        g.add_light("CampfireLight", "POINT", (cx, cy, float(ground(cx, cy)) + 0.75), torch, 2600.0, shadow_soft_size=0.4)
    # moonlight through the cave mouth: a big cool area light out at sea
    moon = tuple(0.55 * a + 0.3 for a in ice)
    g.add_light("Moon", "AREA", (-80.0, -14.0, 14.0), moon, 360000.0, shape="DISK", size=14.0,
                rotation=(0.0, math.radians(-62), 0.0))
    for x, y, top, tilt in LIGHT_SHAFTS:
        z = float(ground(x, y)) + top
        g.add_light(f"ShaftSpot_{x:.0f}", "SPOT", (x - math.tan(math.radians(tilt)) * top, y, z),
                    tuple(0.5 * a + 0.5 for a in ice), 26000.0, spot_size=math.radians(24), spot_blend=0.8,
                    shadow_soft_size=0.6, rotation=(0.0, math.radians(-tilt), 0.0))
    for p in TIDE_POOLS:
        c, lvl, a = p["c"], p["level"], math.radians(p["rot"])
        size = dict(shape="ELLIPSE", size=p["r"][0] * 1.6, size_y=p["r"][1] * 1.6)
        g.add_light(p["name"] + "_Glow", "AREA", (c[0], c[1], lvl + 0.03), turq, 380.0 * p["r"][0] / 3,
                    rotation=(math.pi, 0, -a), **size)
        g.add_light(p["name"] + "_Rim", "POINT", (c[0], c[1], lvl + 1.6), turq, 160.0 * p["r"][0] / 3,
                    shadow_soft_size=1.0, glossy=False)
    for i, p in enumerate(glow_points):
        g.add_light(f"Glow_{i}", "POINT", p, fel, 280.0, shadow_soft_size=0.5)
    # hall: dim turquoise from the water, brighter around the island
    for x, y, pw in [(5.0, 6.5, 300), (12.0, 21.0, 300), (22.0, 7.0, 300), (25.0, 21.0, 300), (16.0, 9.2, 220),
                     (16.0, 18.8, 220)]:
        g.add_light(f"HallGlow_{x:.0f}_{y:.0f}", "POINT", (x, y, HALL_WATER + 0.4), turq, pw, shadow_soft_size=1.2)
    for x, y, rot, h in STATUES:      # a cool spot from the front and above
        g.add_light("StatueSpot", "SPOT", (x, y - 8.0, 9.5), tuple(0.4 * a + 0.6 for a in ice), 9000.0,
                    spot_size=math.radians(30), spot_blend=0.7, rotation=(math.radians(55), 0, 0))
    # arena: green from the rune circle and the altar
    c = ARENA["c"]
    g.add_light("RuneGlow", "AREA", (c[0], c[1], 4.2), fel, 1300.0, shape="DISK", size=16.0)
    for name, x, y, facing in EXITS:  # the rune seal on the wing exit
        a = math.radians(facing)
        g.add_light(f"SealGlow_{name}", "POINT", (x - 1.4 * math.cos(a), y - 1.4 * math.sin(a), float(ground(x, y)) + 2.6),
                    fel, 260.0, shadow_soft_size=1.0)
    world = bpy.data.worlds.new("Map1World")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.010, 0.022, 0.065, 1.0)
    bg.inputs["Strength"].default_value = 1.0
    world.cycles.sampling_method = "MANUAL"
    world.cycles.sample_map_resolution = 64
    bpy.context.scene.world = world


def build_empties(torches, flames):
    out = [g.empty(f"Torch_{i + 1}", p) for i, p in enumerate(torches)]
    out += [g.empty(f"Flame_{i + 1}", p) for i, p in enumerate(flames)]
    for i, (x, y, top, tilt) in enumerate(LIGHT_SHAFTS):
        z = float(ground(x, y)) + top
        d = Vector((math.sin(math.radians(tilt)), 0.0, -math.cos(math.radians(tilt))))
        out.append(g.empty(f"LightShaft_{i + 1}", (x - math.tan(math.radians(tilt)) * top, y, z), d))
    h = math.radians(HERO["heading"])
    out.append(g.empty("HeroSpawn", (*HERO["pos"], float(ground(*HERO["pos"]))), Vector((math.cos(h), math.sin(h), 0)),
                       camera_style=False))
    bx, by = BOSS["pos"]
    out.append(g.empty("BossSpawn", (bx, by, 1.6), Vector((*BOSS["facing"], 0.0)), camera_style=False))
    k = 0
    for _, members in ENEMY_GROUPS:
        cx = sum(p[0] for p in members) / len(members)
        cy = sum(p[1] for p in members) / len(members)
        for x, y in members:
            k += 1
            d, _, _ = region(x, y)
            if d > -0.6:
                raise ValueError(f"EnemySpawn_{k} at {(x, y)} is not on open floor")
            to_hero = Vector((HERO["pos"][0] - cx, HERO["pos"][1] - cy, 0))
            out.append(g.empty(f"EnemySpawn_{k}", (x, y, float(ground(x, y))), to_hero, camera_style=False))
    for name, x, y, facing in EXITS:
        f = Vector((math.cos(math.radians(facing)), math.sin(math.radians(facing)), 0.0))
        out.append(g.empty(name, (x, y, float(ground(x, y))), f, camera_style=False))
    for i, (x, y) in enumerate(ZONES):
        out.append(g.empty(f"Zone_{i + 1}", (x, y, float(ground(x, y)))))
    return out


# ---------------------------------------------------------------- render / export
def render_topdown(path, samples=8):
    """Orthographic layout view (Cycles, a few samples, with a temporary sun)."""
    scene = bpy.context.scene
    cam = bpy.data.objects.new("TopCam", bpy.data.cameras.new("TopCam"))
    scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 150.0
    cam.location = (-12.0, 2.0, 60.0)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = 1800, 900
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    sun = g.add_light("LayoutSun", "SUN", (0, 0, 50), (1, 1, 1), 2.5, rotation=(math.radians(25), 0, math.radians(30)))
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.objects.remove(sun, do_unlink=True)
    print(f"rendered {path}")


def compress(raw, out):
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = Path(raw).with_suffix("")
    gt = ["npx", "gltf-transform"]
    steps = [
        [*gt, "webp", str(raw), f"{tmp}_b.glb", "--quality", "84"],
        [*gt, "meshopt", f"{tmp}_b.glb", str(out), "--quantize-texcoord", "16"],
    ]
    for cmd in steps:
        subprocess.run(cmd, check=True, cwd=ROOT, stdout=subprocess.DEVNULL)


def wire_lightmap(mats, lightmap):
    for m in mats:
        nt = m.node_tree
        for n in [n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image and n.image.name.startswith("lightmap")]:
            nt.nodes.remove(n)
        uv = nt.nodes.new("ShaderNodeUVMap")
        uv.uv_map = UV1
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = lightmap
        nt.links.new(uv.outputs["UV"], tex.inputs["Vector"])
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.0


VERTEX_LIGHT = "Light"


def bake_vertex_light(objs, samples):
    """Props and ruins: baked light per vertex (colour attribute `Light`, exported as COLOR_0), encoded as
    the light map (radiance of a white surface / LIGHTMAP_RANGE, soft-clipped), stored as its square root.

    Their image-to-3D UVs are hundreds of small charts: in the shared atlas they would take most of the
    texels, so they get vertex light instead (the game turns it into emission, see bakedLight.ts)."""
    for ob in objs:
        attr = ob.data.color_attributes.get(VERTEX_LIGHT) or ob.data.color_attributes.new(VERTEX_LIGHT, "FLOAT_COLOR", "POINT")
        ob.data.color_attributes.active_color = attr
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = samples
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.bake(type="DIFFUSE", pass_filter={"DIRECT", "INDIRECT"}, target="VERTEX_COLORS")
    for ob in objs:
        attr = ob.data.color_attributes[VERTEX_LIGHT]
        col = np.zeros(len(attr.data) * 4, np.float32)
        attr.data.foreach_get("color", col)
        rgb = np.clip(col.reshape(-1, 4)[:, :3], 0, None)
        # average with the neighbours once: single dark vertices in creases otherwise show as dots
        me = ob.data
        ev = np.zeros(len(me.edges) * 2, np.int32)
        me.edges.foreach_get("vertices", ev)
        ev = ev.reshape(-1, 2)
        acc, cnt = rgb.copy(), np.ones(len(rgb))
        np.add.at(acc, ev[:, 0], rgb[ev[:, 1]])
        np.add.at(acc, ev[:, 1], rgb[ev[:, 0]])
        np.add.at(cnt, ev[:, 0], 1)
        np.add.at(cnt, ev[:, 1], 1)
        rgb = 0.5 * rgb + 0.5 * acc / cnt[:, None]
        peak = rgb.max(1, keepdims=True)
        rgb = rgb * (np.tanh(peak / g.LIGHTMAP_RANGE) / np.maximum(peak, 1e-6))
        print(f"vertex light {ob.name}: mean radiance {rgb.mean() * g.LIGHTMAP_RANGE:.3f}")
        rgb = np.sqrt(rgb)   # stored as 8 bits: the square root keeps the dark end apart
        attr.data.foreach_set("color", np.column_stack([rgb, np.ones(len(rgb))]).astype(np.float32).ravel())


def parent_all(name, objs):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for ob in objs:
        ob.parent = root
    return root


def count_tris(objs):
    total = 0
    for ob in objs:
        if ob.type == "MESH":
            total += sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return total


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--props", default=os.environ.get("MAP1_PROPS"), help="folder with the prop sources (see docstring)")
    ap.add_argument("--preview", action="store_true", help="skip light-map bake and export")
    ap.add_argument("--lm-size", type=int, default=2048)
    ap.add_argument("--samples", type=int, default=48, help="light-map bake samples")
    ap.add_argument("--work-dir", default=None, help="keep intermediate files here (default: temp dir, removed)")
    ap.add_argument("--render", default=None, help="also write a top-down layout render to this PNG")
    args = ap.parse_args()
    if not args.props:
        ap.error("--props DIR (or MAP1_PROPS) is required")
    folder = Path(args.props)
    work = Path(args.work_dir or tempfile.mkdtemp(prefix="map1_"))
    work.mkdir(parents=True, exist_ok=True)
    random.seed(11)
    rng = random.Random(7)
    t0 = time.time()

    common.reset_scene()
    mats = build_materials(folder, work)
    floors, walls = build_terrain(mats)
    discs, bridge_sides = build_stonework(mats)
    waters = build_water(mats["water"])
    props, ruins, glow, torches, flames, glow_points = build_props(folder)
    seals = build_exit_seals(mats)
    glow_materials(glow)
    keepout = ([(HERO["pos"], 2.5), (BOSS["pos"], 3.0)] + [(c, 3.0) for c in CAMPFIRES]
               + [((x, y), 1.5) for x, y in TORCH_POSTS] + [((x, y), 3.0) for x, y, _ in TENTS]
               + [((x, y), 2.0) for x, y, _, _ in CRATES] + [((x, y), 2.4) for x, y, _, _ in CRYSTALS]
               + [((p[0], p[1]), 1.6) for _, ms in ENEMY_GROUPS for p in ms]
               + [((b[0], b[1]), 4.0) for b in BOATS] + [((b[0], b[1]), 2.5) for b in STATUES]
               + [((b[0], b[1]), 3.0) for b in ALTARS] + [((b[1], b[2]), 4.0) for b in EXITS]
               + [((x, y), 4.2) for x, y, _, _ in ARCHES])
    rocks = build_rocks(mats["rock"], rng, keepout)
    rune_disc = polar_disc("Runes", ARENA["c"], 8.5, 1.63, mats["runes"], None, rings=2, segs=64)
    ruv = g.vertex_co(rune_disc.data)[:, :2]
    g.set_uv(rune_disc, UV0, (ruv - np.array(ARENA["c"])) / 17.0 * np.array([1, -1]) + 0.5)
    seal_runes = []
    for name, x, y, facing in EXITS:   # a glowing rune circle on every sealed wing exit, facing the way in
        seal = polar_disc(f"SealRunes_{name}", (0.0, 0.0), 2.1, 0.0, mats["runes"], None, rings=2, segs=48)
        g.set_uv(seal, UV0, g.vertex_co(seal.data)[:, :2] / 4.2 * np.array([1, -1]) + 0.5)
        seal.data.transform(Matrix.Translation((x, y, float(ground(x, y)) + 2.8))
                            @ Matrix.Rotation(math.radians(facing - 90.0), 4, "Z")
                            @ Matrix.Translation((0.0, -0.38, 0.0)) @ Matrix.Rotation(math.radians(90.0), 4, "X"))
        seal_runes.append(seal)
    rune_disc = g.join([rune_disc, *seal_runes], "Runes")
    rune_disc.visible_shadow = False
    empties = build_empties(torches, flames)
    build_lights(torches, glow_points)
    print(f"scene built in {time.time() - t0:.0f} s")

    props_ob = g.join(props, "Props")
    ruins_ob = g.join(ruins, "Ruins")
    rocks = g.join([rocks, bridge_sides, seals], "Rocks")
    glow_ob = g.join(glow, "Glow")
    floor_extra = discs
    statics = floors + floor_extra + walls + [rocks, props_ob, ruins_ob]   # noqa: F841 (kept for counting)
    print("triangles:", {n: count_tris(o) for n, o in [("floor", floors + discs), ("walls", walls), ("rocks", [rocks]),
                                                       ("props", [props_ob]), ("ruins", [ruins_ob]), ("glow", [glow_ob]),
                                                       ("water", waters)]},
          "total", count_tris(statics + [glow_ob] + waters + [rune_disc]))

    if args.render:
        render_topdown(args.render)
    if args.preview:
        print(f"preview done in {time.time() - t0:.0f} s")
        return

    texel = {**{o.name: 1.0 for o in floors}, **{o.name: 0.65 for o in walls}, "FloorArena": 1.0, "FloorIsland": 1.0,
             "Rocks": 0.5}
    atlas = floors + discs + walls + [rocks]
    g.unwrap_lightmap(floors + walls, discs, [rocks], texel, {rocks: 2.5})
    baked_mats = [mats["rock"], mats["sand"], mats["stone"]]
    hidden = [*waters, rune_disc]
    for ob in hidden:
        ob.hide_render = True
    g.set_normal_maps(baked_mats, False)
    scene = bpy.context.scene
    scene.cycles.max_bounces, scene.cycles.diffuse_bounces = 4, 3
    t = time.time()
    raw = common.bake_lightmap(atlas, args.lm_size, args.samples, bake_type="DIFFUSE",
                               pass_filter={"DIRECT", "INDIRECT"}, margin=0)
    print(f"light map baked ({args.lm_size} px, {args.samples} samples) in {time.time() - t:.0f} s")
    lightmap = g.encode_lightmap(raw, args.lm_size, work / "Map1Lightmap.png")
    t = time.time()
    bake_vertex_light([props_ob, ruins_ob], args.samples * 2)
    print(f"vertex light baked in {time.time() - t:.0f} s")
    g.set_normal_maps(baked_mats, True)
    for ob in hidden:
        ob.hide_render = False
    wire_lightmap(baked_mats, lightmap)
    floor_root = parent_all("Floor", floors + discs)
    walls_root = parent_all("Walls", walls)
    raw_glb = work / "map1_raw.glb"
    common.export_glb(str(raw_glb), [floor_root, walls_root, *floors, *discs, *walls, rocks, props_ob, ruins_ob, glow_ob,
                                     rune_disc, *waters, *empties],
                      export_vertex_color="NAME", export_vertex_color_name=VERTEX_LIGHT)
    compress(raw_glb, OUT_GLB)
    print(f"exported {OUT_GLB} ({OUT_GLB.stat().st_size / 1e6:.2f} MB)")
    if not args.work_dir:
        shutil.rmtree(work, ignore_errors=True)
    print(f"done in {time.time() - t0:.0f} s")


if __name__ == "__main__":
    main()
