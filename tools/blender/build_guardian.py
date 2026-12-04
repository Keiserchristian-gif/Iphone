"""Build the player hero "Waechter" (guardian) -> src/assets/models/hero_guardian.glb.

Run:  .venv/bin/python -u tools/blender/build_guardian.py
      .venv/bin/python -u tools/blender/build_guardian.py --no-export --preview attack:7,block:6 --preview-dir /tmp/g

CONVENTIONS FOR THE GAME (Task 7)
---------------------------------
* One skinned mesh `Guardian` (<= 6 primitives, one per material) on the armature `GuardianRig`.
  Height 1.9 m incl. helmet, feet on y = 0, origin between the feet, faces glTF +Z.
* Skeleton: only Rigify's 31 deform bones, named without the "DEF-" prefix: spine, spine.001 ..
  spine.006 (head), shoulder.L/R, upper_arm.L/R(.001), forearm.L/R(.001), hand.L/R, thigh.L/R(.001),
  shin.L/R(.001), foot.L/R, toe.L/R. `hand.R` carries the sword, `hand.L` the shield (both are
  part of the skinned mesh). three.js' GLTFLoader strips the dot: look the bones up as
  `handR` / `handL`.
* Animations (30 fps, sampled, in place - no root motion; the game moves the figure):
    loops     `idle` 2.0 s, `walk` 1.0 s, `run` 0.667 s (forward lean, flight phase)
    one-shots `attack` 0.8 s (impact 0.35 s), `shield_bash` 0.6 s (impact 0.25 s),
              `thunder_clap` 0.9 s (sword slammed into the ground, impact 0.45 s),
              `shield_throw` 0.7 s (release 0.3 s; the shield stays on hand.L - the flying
              shield is a VFX mesh), `block` 0.6 s, `roll` 0.5 s (forward dodge roll),
              `hit` 0.35 s, `drink` 0.8 s (sword hand to the visor)
    held      `shield_wall` 0.6 s and `death` 1.2 s end in a pose to hold (braced behind the
              shield / lying on his right side)
  Every clip except `shield_wall` and `death` starts and ends in the same combat stance, so they
  cross-fade cleanly. Event times are stored per animation as glTF `extras.events` (seconds), e.g.
  animations[i].extras = {"events": {"impact": 0.35}} ({} for clips without events); export()
  patches them into the GLB after Blender's export (common.set_animation_extras) and
  gltf-transform keeps them through compression. The source of truth is EVENTS below; poses are
  keyed relative to those times. `hit` is 10.5 frames: export() stretches its whole-frame samples
  to 0.35 s (common.set_animation_duration).
* Materials: SteelDark / SteelBright are metallic (0.6 / 0.75) on purpose below 1 so the armour
  still reads without an environment map; `Hem` is emissive (torch glow #F0A24A).

The body comes from human_base.build_human_base("guardian") (MakeHuman via MPFB); armour, sword
and shield are built here from lofted primitives fitted to the body's joints.
"""
from __future__ import annotations

import argparse
import math
import subprocess
import sys
import tempfile
from pathlib import Path

import bpy
import bmesh  # noqa: I001  (needs bpy loaded first)
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import common  # noqa: E402
import human_base  # noqa: E402
from mesh_kit import (X, Y, Z, Animator, box, box_uv, ellipsoid, frame, hand_axes,  # noqa: E402
                      hex_lin, loft, orient, ring)

ROOT = common.ROOT
OUT_GLB = ROOT / "src" / "assets" / "models" / "hero_guardian.glb"
OUT_RENDER = ROOT / "docs" / "lookdev" / "blender_guardian.png"

NIGHT, TORCH, TURQUOISE = "#0A0F1C", "#F0A24A", "#3FD6C1"
FPS = 30
ANIMATIONS = ("idle", "walk", "run", "attack", "shield_bash", "thunder_clap", "shield_throw", "shield_wall",
              "block", "roll", "hit", "death", "drink")


class Parts:
    """Collects the armour pieces: each is a mesh object plus the way it is skinned."""

    def __init__(self, materials):
        self.materials = materials
        self.items = []     # (object, rigid {bone: weight} | None, allowed bone prefixes | None)

    def add(self, name, bm, material, *, rigid=None, follow=None, uv_scale=2.0, outward_from=None,
            facing=None):
        """rigid: {bone: weight}; follow: bone-name prefixes taken over from the nearest body skin."""
        orient(bm, outward_from, facing)
        box_uv(bm, uv_scale)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        me.uv_layers[0].name = "UVMap"
        bm.free()
        me.materials.append(self.materials[material])
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        self.items.append((ob, rigid, follow))
        return ob


# --- measurements on the body ---------------------------------------------------------------

def limb_section(pts, a, b, t, reach=0.13, slab=0.035):
    """Centre and radius of the body's cross-section at fraction t of the limb axis a -> b."""
    d = (b - a)
    length = d.length
    d = d / length
    rel = pts - np.array(a)
    along = rel @ np.array(d)
    radial = rel - np.outer(along, np.array(d))
    dist = np.linalg.norm(radial, axis=1)
    sel = (np.abs(along - t * length) < slab) & (dist < reach)
    if sel.sum() < 4:
        return a.lerp(b, t), 0.05
    centre = radial[sel].mean(axis=0)
    radius = float(np.percentile(np.linalg.norm(radial[sel] - centre, axis=1), 90))
    return a.lerp(b, t) + Vector(centre), radius


def torso_section(pts, z, arm_x):
    """(centre y, half width, half depth) of the trunk at height z, arms excluded."""
    xlim = arm_x if z > 1.36 else arm_x + 0.045
    sel = pts[(np.abs(pts[:, 2] - z) < 0.035) & (np.abs(pts[:, 0]) < xlim)]
    mid = sel[np.abs(sel[:, 0]) < 0.10]
    y0, y1 = float(mid[:, 1].min()), float(mid[:, 1].max())
    return (y0 + y1) / 2, float(np.abs(sel[:, 0]).max()), (y1 - y0) / 2


# --- materials ------------------------------------------------------------------------------

def _save_png(px, w, h, path):
    img = bpy.data.images.new(Path(path).stem, w, h)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw, img.file_format = str(path), "PNG"
    img.save()
    bpy.data.images.remove(img)


_STEEL_MAPS: dict[tuple, tuple[Path, Path]] = {}


def steel_maps(work, rust):
    """Colour and roughness maps of worn steel, written to work once per run and rust amount.

    Always regenerated (no cache across runs): the old cache was keyed on the file name only and
    went stale when the parameters changed (Plan 1 follow-up). Both steel materials share one set.
    """
    key = (str(work), rust)
    if key in _STEEL_MAPS:
        return _STEEL_MAPS[key]
    tag = "" if not _STEEL_MAPS else f"_{len(_STEEL_MAPS)}"
    path, rough_path = work / f"steel_color{tag}.png", work / f"steel_rough{tag}.png"
    src = bpy.data.images.load(str(common.ASSETS / "ambientcg" / "Rust009" / "Rust009_1K-JPG_Color.jpg"))
    w, h = src.size
    px = np.empty(w * h * 4, dtype=np.float32)
    src.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    lum = px[:, :3] @ np.array([0.3, 0.55, 0.15], dtype=np.float32)
    grey = np.clip((lum[:, None] - 0.18) * 1.9 + 0.42, 0.05, 1.0)       # stretch the contrast
    px[:, :3] = grey * (1 - rust) + px[:, :3] * rust
    _save_png(px, w, h, path)
    bpy.data.images.remove(src)
    src = bpy.data.images.load(str(common.ASSETS / "ambientcg" / "Rust009" / "Rust009_1K-JPG_Roughness.jpg"))
    px = np.empty(w * h * 4, dtype=np.float32)
    src.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    px[:, :3] = np.clip(px[:, :3] * 0.62, 0.28, 0.70)                   # rust is rougher than steel
    _save_png(px, w, h, rough_path)
    bpy.data.images.remove(src)
    _STEEL_MAPS[key] = path, rough_path
    return path, rough_path


def steel_material(name, work, tint, rust=0.22, metallic=0.6):
    """Worn steel from ambientCG Rust009: colour map desaturated towards grey, a little rust kept."""
    mat = common.make_pbr_material(name, "Rust009")
    path, rough_path = steel_maps(work, rust)
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = bsdf.inputs["Base Color"].links[0].from_node
    tex.image = bpy.data.images.load(str(path), check_existing=True)
    rough = bsdf.inputs["Roughness"].links[0].from_node
    rough.image = bpy.data.images.load(str(rough_path), check_existing=True)
    rough.image.colorspace_settings.name = "Non-Color"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    mix.inputs["B"].default_value = (*tint, 1.0)
    nt.links.new(tex.outputs["Color"], mix.inputs["A"])
    nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


def make_materials(work):
    hem = bpy.data.materials.new("Hem")
    hem.use_nodes = True    # as common.make_pbr_material; needed up to Blender 5.x
    bsdf = hem.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*(c * 0.5 for c in hex_lin(TORCH)[:3]), 1.0)
    bsdf.inputs["Emission Color"].default_value = hex_lin(TORCH)
    bsdf.inputs["Emission Strength"].default_value = 1.0
    bsdf.inputs["Roughness"].default_value = 0.7
    mats = {
        "steel": steel_material("SteelDark", work, (0.25, 0.28, 0.35)),
        "bright": steel_material("SteelBright", work, (1.0, 1.0, 1.0), metallic=0.75),
        "leather": common.make_pbr_material("Leather", "Leather037", tint=(0.36, 0.30, 0.27)),
        "cloth": common.make_pbr_material("Tabard", "Fabric030", tint=(0.16, 0.26, 0.62)),
        "hem": hem,
        "wood": common.make_pbr_material("ShieldWood", "Wood036", tint=(0.55, 0.47, 0.40)),
    }
    for key, mat in mats.items():       # only the single-sided cloth sheets are glTF doubleSided
        mat.use_backface_culling = key not in ("cloth", "hem")
    return mats


# --- armour ---------------------------------------------------------------------------------

def remove_hands(base):
    """The gauntlets replace the hands: delete the body's hand vertices."""
    ob = base.mesh
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    doomed = []
    for s in ("l", "r"):
        wrist = base.joint(f"{s}-hand")
        h, _, _ = hand_axes(base, s)
        doomed += [v for v in bm.verts if (v.co - wrist).dot(h) > 0.0 and (v.co - wrist).length < 0.26]
    bmesh.ops.delete(bm, geom=list(set(doomed)), context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    base.points = np.array([v.co[:] for v in ob.data.vertices])


def torso_rings_spec(base):
    """Trunk shell rings [(z, centre y, half width, half depth)] from the hips to the neck base."""
    pts = base.points
    arm_x = base.joints["l-shoulder"].x
    spec = []
    for z in (1.00, 1.06, 1.13, 1.21, 1.29, 1.37, 1.44, 1.50):
        cy, hw, hd = torso_section(pts, z, arm_x)
        if z > 1.40:
            hw = min(hw, arm_x - 0.015)
        spec.append((z, cy, hw + 0.022, hd + 0.022))
    neck = base.joints["neck"]
    z, cy, hw, hd = spec[-1]
    spec.append((1.545, (cy + neck.y) / 2, hw * 0.74, hd * 0.80))
    spec.append((1.580, neck.y + 0.005, 0.105, 0.105))
    return spec


def torso_at(spec, z):
    """Interpolated (centre y, half width, half depth) of the trunk shell at height z."""
    if z <= spec[0][0]:
        return spec[0][1:]
    for (z0, *a), (z1, *b) in zip(spec, spec[1:]):
        if z <= z1:
            t = (z - z0) / (z1 - z0)
            return tuple(p + (q - p) * t for p, q in zip(a, b))
    return spec[-1][1:]


TORSO_POWER = 2.6   # super-ellipse exponent of the trunk shell (boxier than an ellipse)


def shell_y(spec, z, x, front, gap):
    """y of the trunk shell surface at (x, z) on the front or back side, pushed out by gap."""
    cy, hw, hd = torso_at(spec, z)
    f = max(0.0, 1.0 - min(1.0, abs(x) / hw) ** TORSO_POWER) ** (1.0 / TORSO_POWER)
    return cy - (hd * f + gap) if front else cy + (hd * f + gap)


def build_torso(parts, base, spec):
    # cuirass (breast and back plate)
    bm = bmesh.new()
    rings = [ring(Vector((0, cy, z)), X, Y, hw, hd, 20, power=TORSO_POWER) for z, cy, hw, hd in spec]
    loft(bm, rings)
    parts.add("Cuirass", bm, "steel", follow=("spine",))

    # gorget
    neck = base.joint("neck")
    bm = bmesh.new()
    loft(bm, [ring(Vector((0, neck.y + 0.005, 1.565)), X, Y, 0.118, 0.118, 14),
              ring(Vector((0, neck.y - 0.005, 1.60)), X, Y, 0.088, 0.092, 14),
              ring(Vector((0, neck.y - 0.012, 1.655)), X, Y, 0.082, 0.088, 14)])
    parts.add("Gorget", bm, "steel", follow=("spine",))

    # tabard: front and back sheet from the collar to the knees, glowing hem
    rows = (1.535, 1.47, 1.39, 1.30, 1.20, 1.12, 1.05, 0.96, 0.86, 0.75, 0.64, 0.55, 0.50)
    hip_z = spec[0][0]
    for front in (True, False):
        cloth, hem = bmesh.new(), bmesh.new()
        grid = []
        for z in rows:
            half = 0.105 + 0.02 * min(1.0, max(0.0, (1.50 - z) / 0.3)) + 0.055 * max(0.0, (hip_z - z) / 0.5)
            row = []
            for c in range(7):
                x = half * (c / 3.0 - 1.0)
                zz = max(z, hip_z)
                y = shell_y(spec, zz, x, front, 0.014)
                drop = hip_z - z
                if drop > 0:        # the skirt hangs free: slight flare and a soft fold
                    y += (-1 if front else 1) * (0.05 * drop + 0.012 * math.cos(x / half * math.pi) * min(1, drop / 0.2))
                row.append(Vector((x, y, z)))
            grid.append(row)
        loft(cloth, grid[:-1], closed=False)
        loft(hem, grid[-2:], closed=False)
        side = "Front" if front else "Back"
        facing = -Y if front else Y
        parts.add(f"Tabard{side}", cloth, "cloth", follow=("spine", "thigh"), uv_scale=3.0, facing=facing)
        parts.add(f"Hem{side}", hem, "hem", follow=("spine", "thigh"), facing=facing)

    # belt over the tabard, with a buckle
    bm = bmesh.new()
    belt = []
    for z in (1.065, 1.125):
        cy, hw, hd = torso_at(spec, z)
        belt.append(ring(Vector((0, cy, z)), X, Y, hw + 0.02, hd + 0.02, 20, power=TORSO_POWER))
    loft(bm, belt)
    parts.add("Belt", bm, "leather", follow=("spine",), uv_scale=3.0)
    bm = bmesh.new()
    yb = shell_y(spec, 1.095, 0, True, 0.02)
    box(bm, Vector((0, yb + 0.004, 1.095)), Vector((0, yb - 0.014, 1.095)), X, Z, 0.085, 0.08)
    parts.add("Buckle", bm, "bright", follow=("spine",))


def build_helm(parts, base):
    pts = base.points
    head = pts[pts[:, 2] > 1.64]
    cx = 0.0
    cy = float(head[:, 1].min() + head[:, 1].max()) / 2
    rx = float(np.abs(head[:, 0]).max()) + 0.030
    ry = float(head[:, 1].max() - head[:, 1].min()) / 2 + 0.030
    top = base.height
    eye = base.joints["l-eye"].z
    slit0, slit1 = eye - 0.014, eye + 0.014
    segs = 20
    levels = [(1.615, 1.07), (1.66, 1.0), (slit0, 0.99), (slit1, 0.99), (top - 0.055, 0.97),
              (top - 0.005, 0.84), (top + 0.03, 0.60), (top + 0.045, 0.30)]
    rings = [ring(Vector((cx, cy, z)), X, Y, rx * s, ry * s, segs, power=2.25) for z, s in levels]

    def is_slit(i, k):      # leave the eye slit open on the front half
        a = 2 * math.pi * (k + 0.5) / segs
        return i == 2 and math.sin(a) < -0.45

    bm = bmesh.new()
    loft(bm, rings, caps=(False, True), skip=is_slit)
    rigid = {"spine.006": 1.0}
    parts.add("Helm", bm, "steel", rigid=rigid)

    bm = bmesh.new()    # brow band above the slit
    loft(bm, [ring(Vector((cx, cy, z)), X, Y, rx * 0.99 + g, ry * 0.99 + g, segs, power=2.25)
              for z, g in ((slit1, 0.004), (slit1 + 0.004, 0.012), (slit1 + 0.028, 0.012), (slit1 + 0.032, 0.004))])
    parts.add("HelmBrow", bm, "bright", rigid=rigid)

    bm = bmesh.new()    # nasal bar down the face plate
    yf = cy - ry
    box(bm, Vector((0, yf - 0.002, slit1 + 0.03)), Vector((0, yf - 0.012, 1.625)), X, Y, 0.032, 0.022)
    parts.add("HelmNasal", bm, "bright", rigid=rigid)

    bm = bmesh.new()    # crest fin from the brow over the top to the neck
    arc = []
    for deg in (-62, -35, -10, 15, 40, 65, 88):
        a = math.radians(deg)
        on = Vector((0, cy + math.sin(a) * ry * 0.93, top - 0.075 + math.cos(a) * 0.125))
        out = Vector((0, math.sin(a), math.cos(a)))
        lift = 0.050 * math.cos(math.radians(deg - 10) * 0.9)
        arc.append([on + X * 0.012 - out * 0.02, on + X * 0.004 + out * lift,
                    on - X * 0.004 + out * lift, on - X * 0.012 - out * 0.02])
    loft(bm, arc, caps=(True, True), smooth=False)
    parts.add("HelmCrest", bm, "bright", rigid=rigid)


def build_arm(parts, base, s):
    side = "L" if s == "l" else "R"
    sx = 1.0 if s == "l" else -1.0
    j = base.joint
    pts = base.points
    shoulder, elbow, wrist = j(f"{s}-shoulder"), j(f"{s}-elbow"), j(f"{s}-hand")
    arm = (elbow - shoulder).normalized()
    fore = (wrist - elbow).normalized()

    # pauldron: two overlapping lames
    out = Vector((sx, 0, 0))
    up1 = (Z * 0.80 + out * 0.60).normalized()
    a1 = Y
    b1 = up1.cross(a1).normalized()
    bm = bmesh.new()
    ellipsoid(bm, shoulder + up1 * 0.012 + out * 0.012, a1, b1, up1, (0.125, 0.135, 0.105), segs=14,
              lats=(-12, 10, 35, 60, 80))
    parts.add(f"Pauldron{side}", bm, "steel",
              rigid={f"shoulder.{side}": 0.55, f"upper_arm.{side}": 0.45})
    up2 = (Z * 0.35 + out * 0.94).normalized()
    b2 = up2.cross(a1).normalized()
    bm = bmesh.new()
    ellipsoid(bm, shoulder + arm * 0.085 + up2 * 0.005, a1, b2, up2, (0.105, 0.115, 0.085), segs=14,
              lats=(-15, 10, 35, 60, 80))
    parts.add(f"PauldronLow{side}", bm, "steel", rigid={f"upper_arm.{side}": 1.0})
    bm = bmesh.new()    # raised rim of the upper lame, catches the rim light
    c = shoulder + up1 * 0.012 + out * 0.012
    loft(bm, [ring(c + up1 * (0.105 * math.sin(math.radians(la))), a1, b1,
                   (0.125 + g) * math.cos(math.radians(la)), (0.135 + g) * math.cos(math.radians(la)), 14)
              for la, g in ((-14, 0.0), (-12, 0.012), (-4, 0.012), (-2, 0.0))])
    parts.add(f"PauldronRim{side}", bm, "bright",
              rigid={f"shoulder.{side}": 0.55, f"upper_arm.{side}": 0.45})

    # elbow cop
    u, v = frame(fore)
    bm = bmesh.new()
    _, r_el = limb_section(pts, elbow, wrist, 0.05)
    ellipsoid(bm, elbow, u, v, fore, (r_el + 0.028, r_el + 0.028, r_el + 0.035), segs=10,
              lats=(-80, -40, 0, 40, 80))
    parts.add(f"ElbowCop{side}", bm, "steel", rigid={f"forearm.{side}": 0.6, f"upper_arm.{side}.001": 0.4})

    # vambrace
    bm = bmesh.new()
    rings = []
    for t, extra in ((0.14, 0.022), (0.30, 0.016), (0.60, 0.014), (0.86, 0.013), (0.93, 0.024)):
        c, r = limb_section(pts, elbow, wrist, t)
        rings.append(ring(c, u, v, r + extra, r + extra, 12))
    loft(bm, rings)
    parts.add(f"Vambrace{side}", bm, "steel", follow=("forearm",))

    # gauntlet: flared cuff and a closed fist
    h, k, b = hand_axes(base, s)
    bm = bmesh.new()
    _, r_w = limb_section(pts, elbow, wrist, 0.92)
    loft(bm, [ring(wrist - fore * 0.085, u, v, r_w + 0.035, r_w + 0.035, 12),
              ring(wrist - fore * 0.02, u, v, r_w + 0.016, r_w + 0.016, 12),
              ring(wrist + h * 0.012, u, v, r_w + 0.012, r_w + 0.012, 12)], caps=(False, True))
    parts.add(f"Cuff{side}", bm, "bright", rigid={f"forearm.{side}.001": 1.0})
    bm = bmesh.new()
    fist = wrist + h * 0.062
    ellipsoid(bm, fist, k, b, h, (0.052, 0.040, 0.056), segs=10, lats=(-80, -45, -10, 25, 55, 80))
    parts.add(f"Fist{side}", bm, "steel", rigid={f"hand.{side}": 1.0})
    return fist, (h, k, b)


def build_leg(parts, base, s):
    side = "L" if s == "l" else "R"
    j = base.joint
    pts = base.points
    hip, knee, ankle = j(f"{s}-upper-leg"), j(f"{s}-knee"), j(f"{s}-ankle")
    ball, toe = j(f"{s}-foot-1"), j(f"{s}-foot-2")

    for name, a, b_, spans, bones in (
            ("Cuisse", hip, knee, ((0.34, 0.016), (0.55, 0.016), (0.78, 0.016), (0.90, 0.024)), ("thigh",)),
            ("Greave", knee, ankle, ((0.10, 0.026), (0.28, 0.018), (0.55, 0.016), (0.80, 0.016), (0.93, 0.026)),
             ("shin",))):
        u, v = frame(b_ - a)
        bm = bmesh.new()
        rings = []
        for t, extra in spans:
            c, r = limb_section(pts, a, b_, t)
            rings.append(ring(c, u, v, r + extra, r + extra, 12))
        loft(bm, rings)
        parts.add(f"{name}{side}", bm, "steel", follow=bones)

    # knee cop, pushed to the front
    bm = bmesh.new()
    _, r_k = limb_section(pts, knee, ankle, 0.03)
    ellipsoid(bm, knee - Y * 0.022, X, Z, -Y, (r_k + 0.022, r_k + 0.040, r_k + 0.030), segs=10,
              lats=(-25, 10, 45, 80))
    parts.add(f"KneeCop{side}", bm, "bright", rigid={f"shin.{side}": 0.65, f"thigh.{side}.001": 0.35})

    # sabaton: closed boot shell over the bare foot
    bm = bmesh.new()
    heel_y = ankle.y + 0.075
    stations = ((heel_y, 0.050, 0.150), (ankle.y + 0.03, 0.058, 0.165), (ankle.y - 0.045, 0.060, 0.125),
                (ball.y, 0.062, 0.085), (toe.y - 0.015, 0.052, 0.062), (toe.y - 0.045, 0.030, 0.040))
    rings = []
    for y, half_w, height in stations:
        t = (heel_y - y) / (heel_y - toe.y)
        x = ankle.x + (toe.x - ankle.x) * min(1.0, max(0.0, t))
        rings.append(ring(Vector((x, y, height / 2 - 0.004)), X, Z, half_w, height / 2, 10, power=2.6))
    loft(bm, rings, caps=(True, True))
    parts.add(f"Sabaton{side}", bm, "steel", follow=("foot", "toe", "shin"))


def build_sword(parts, fist, axes):
    h, k, b = axes
    rigid = {"hand.R": 1.0}
    guard = fist + k * 0.058
    bm = bmesh.new()    # blade: diamond cross-section, edges along the hand direction
    length = 0.98
    loft(bm, [ring(guard + k * s, h, b, w, t, 4) for s, w, t in
              ((0.0, 0.040, 0.0085), (length * 0.72, 0.033, 0.007), (length * 0.93, 0.022, 0.005),
               (length, 0.003, 0.002))], caps=(True, True), smooth=False)
    box(bm, guard - h * 0.125, guard + h * 0.125, k, b, 0.026, 0.032)       # cross-guard
    ellipsoid(bm, fist - k * 0.095, h, b, k, (0.030, 0.030, 0.026), segs=8, lats=(-80, -30, 30, 80))  # pommel
    parts.add("Sword", bm, "bright", rigid=rigid, uv_scale=3.0)
    bm = bmesh.new()
    loft(bm, [ring(fist + k * s, h, b, 0.017, 0.015, 8) for s in (-0.075, 0.05)])
    parts.add("SwordGrip", bm, "leather", rigid=rigid, uv_scale=4.0)


def build_shield(parts, base, fist, axes):
    h, k, b = axes
    rigid = {"hand.L": 1.0}
    radius, segs = 0.36, 24
    c = fist + h * 0.075        # centre grip: the fist sits behind the boss, the shield faces along the hand
    b = h
    e1, e2 = k, h.cross(k).normalized()

    def dome(r):
        return 0.055 * (1 - (r / radius) ** 2)

    bm = bmesh.new()    # wooden face and back
    front = [ring(c + b * dome(r), e1, e2, r, r, segs) for r in (0.085, 0.19, 0.28, 0.335)]
    loft(bm, front)
    back = [ring(c + b * (dome(r) - 0.022), e1, e2, r, r, segs) for r in (0.335, 0.20, 0.07)]
    loft(bm, back, caps=(False, True))
    parts.add("ShieldWood", bm, "wood", rigid=rigid, outward_from=c + b * 0.02)

    bm = bmesh.new()    # metal rim
    prof = ((0.325, 0.012), (0.345, 0.020), (radius, 0.010), (radius, -0.024), (0.345, -0.034), (0.325, -0.026))
    loft(bm, [ring(c + b * (dome(r) + d), e1, e2, r, r, segs) for r, d in (*prof, prof[0])])
    parts.add("ShieldRim", bm, "bright", rigid=rigid, outward_from=None)
    bm = bmesh.new()    # boss over the fist
    ellipsoid(bm, c + b * dome(0.09), e1, e2, b, (0.095, 0.095, 0.075), segs=12, lats=(0, 25, 50, 80))
    parts.add("ShieldBoss", bm, "bright", rigid=rigid)
    bm = bmesh.new()    # two iron bands across the face
    for ang in (math.radians(45), math.radians(135)):
        d = e1 * math.cos(ang) + e2 * math.sin(ang)
        p = d.cross(b)
        strip = []
        for r in (-0.33, -0.2, -0.09, 0.09, 0.2, 0.33):
            o = c + d * r + b * (dome(abs(r)) + 0.006)
            strip.append([o - p * 0.022, o + p * 0.022])
        loft(bm, strip[:3], closed=False)
        loft(bm, strip[3:], closed=False)
    parts.add("ShieldBands", bm, "steel", rigid=rigid, facing=b)


def build_armour(base, materials):
    parts = Parts(materials)
    spec = torso_rings_spec(base)
    build_torso(parts, base, spec)
    build_helm(parts, base)
    fists = {s: build_arm(parts, base, s) for s in ("l", "r")}
    for s in ("l", "r"):
        build_leg(parts, base, s)
    build_sword(parts, *fists["r"])
    build_shield(parts, base, *fists["l"])
    return parts


# --- skinning -------------------------------------------------------------------------------

def skin_parts(body, parts):
    """Rigid parts get fixed bone weights; the others copy the nearest body skin (filtered)."""
    names = [g.name for g in body.vertex_groups]
    tree = KDTree(len(body.data.vertices))
    for v in body.data.vertices:
        tree.insert(v.co, v.index)
    tree.balance()
    body_w = [{names[g.group]: g.weight for g in v.groups if g.weight > 0.001} for v in body.data.vertices]
    for ob, rigid, follow in parts.items:
        if rigid:
            for bone, w in rigid.items():
                if bone not in names:
                    raise KeyError(f"{ob.name}: unknown bone {bone}")
                ob.vertex_groups.new(name=bone).add(range(len(ob.data.vertices)), w, "REPLACE")
            continue
        groups = {}
        for v in ob.data.vertices:
            acc = {}
            for reach in (4, 16, 64, 256):      # widen until bones of the wanted kind turn up
                for _, idx, dist in tree.find_n(v.co, reach):
                    wd = 1.0 / (dist + 0.01) ** 2
                    for bone, w in body_w[idx].items():
                        if bone.startswith(follow):
                            acc[bone] = acc.get(bone, 0.0) + w * wd
                if acc:
                    break
            if not acc:
                raise RuntimeError(f"{ob.name}: no body weights for bones {follow}")
            top = sorted(acc.items(), key=lambda kv: -kv[1])[:4]
            total = sum(w for _, w in top)
            for bone, w in top:
                groups.setdefault(bone, []).append((v.index, w / total))
        for bone, pairs in groups.items():
            vg = ob.vertex_groups.new(name=bone)
            for idx, w in pairs:
                vg.add([idx], w, "REPLACE")


def join_character(body, parts, rig, name):
    bpy.ops.object.select_all(action="DESELECT")
    for ob, _, _ in parts.items:
        ob.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    body.name = body.data.name = name
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    for g in [g for g in body.vertex_groups if g.name not in rig.data.bones]:
        body.vertex_groups.remove(g)
    return body


# --- animation ------------------------------------------------------------------------------

def merged(base_pose, **over):
    """Copy of a pose with some controls replaced (keyword '__' stands for '.')."""
    pose = dict(base_pose)
    for key, value in over.items():
        pose[key.replace("__", ".")] = value
    return pose


def foot(dx, dy, dz, yaw=0.0, pitch=0.0):
    return {"loc": (dx, dy, dz), "rot": [("X", pitch), ("Z", yaw)]}


def sword(pos, blade, forearm=None, rot=()):
    return {"pos": pos, "aim": (blade, forearm), "rot": list(rot)}


def shield(pos, normal, thumb=(-0.15, 0, 1), rot=()):
    return {"pos": pos, "aim": (normal, thumb), "rot": list(rot)}


def turn_about(pivot, rot):
    """Spec for Rigify's `root` control: turn the whole figure by rot ([(axis, deg)]) about pivot.

    The root bone sits at the origin with its head as rotation centre, so the pivot is reached
    by the offset pivot - R @ pivot. Used for the roll and the fall of `death`.
    """
    q = Matrix.Identity(3)
    for axis, deg in rot:
        q = Matrix.Rotation(math.radians(deg), 3, {"X": X, "Y": Y, "Z": Z}[axis]) @ q
    p = Vector(pivot)
    return {"loc": tuple(p - q @ p), "rot": list(rot)}


def walk_foot(side_dx, phase, yaw, stride=0.24, lift=0.11):
    """IK foot of a walk cycle at phase 0..1: slides back on the ground, then swings forward."""
    if phase < 0.5:                      # stance phase: front -> back on the ground
        t = phase / 0.5
        y, z = -stride + 2 * stride * t, 0.0
        pitch = 8 * max(0.0, 1 - t * 4) - 22 * max(0.0, (t - 0.7) / 0.3)   # heel strike, toe-off
    else:                                # swing phase
        t = (phase - 0.5) / 0.5
        y = stride - 2 * stride * (0.5 - 0.5 * math.cos(math.pi * t))
        z = lift * math.sin(math.pi * t) ** 1.2
        pitch = -22 * (1 - t) ** 2 + 8 * t ** 3
    return foot(side_dx, y, z, yaw=yaw, pitch=pitch)


def run_foot(side_dx, phase, yaw, stride=0.36, lift=0.26, contact=0.38):
    """IK foot of a run cycle: short ground contact, then a high heel kick and a long reach."""
    if phase < contact:                  # on the ground, front -> back
        t = phase / contact
        y, z = -stride * 0.85 + 1.85 * stride * t, 0.0
        pitch = 6 * max(0.0, 1 - t * 3) - 30 * max(0.0, (t - 0.65) / 0.35)
    else:                                # flight: heel kicks up behind, knee drives forward
        t = (phase - contact) / (1 - contact)
        y = stride - 1.85 * stride * (0.5 - 0.5 * math.cos(math.pi * t))
        z = lift * math.sin(math.pi * t ** 0.8)
        pitch = -30 * (1 - t) ** 1.5 + 6 * t ** 3
    return foot(side_dx, y, z, yaw=yaw, pitch=pitch)


# Combat stance: shield side (left) leads, knees soft, sword held ready on the right. `root` is
# keyed (at rest) in every clip so the clips that turn the whole figure never leak into others.
STANCE = {
    "root": {},
    "torso": {"loc": (0, 0.0, -0.045), "rot": [("X", 4), ("Z", -12)]},
    "hips": {"rot": [("Z", -4)]},
    "chest": {"rot": [("X", 3), ("Z", -4)]},
    "head": {"rot": [("X", 2), ("Z", 16)]},
    "ctrl_shoulder.L": {"rot": []},
    "ctrl_shoulder.R": {"rot": []},
    "hand_ik.L": shield((0.37, -0.40, 1.17), (0.38, -0.90, 0.10)),
    "hand_ik.R": sword((-0.41, -0.20, 1.08), (-0.42, -0.30, 0.86)),
    "foot_ik.L": foot(-0.05, -0.13, 0, yaw=4),
    "foot_ik.R": foot(0.05, 0.13, 0, yaw=-24),
}

# glTF animation name -> extras.events (seconds from the clip start); written after export.
EVENTS = {
    "attack": {"impact": 0.35},
    "shield_bash": {"impact": 0.25},
    "thunder_clap": {"impact": 0.45},
    "shield_throw": {"release": 0.3},
}


def frames(seconds):
    return seconds * FPS


def make_animations(anim):
    s = STANCE
    # idle: breathing, 2 s loop
    breathe = merged(
        s,
        torso={"loc": (0, 0.0, -0.036), "rot": [("X", 3), ("Z", -12)]},
        chest={"rot": [("X", 0.5), ("Z", -4)]},
        head={"rot": [("X", 3.5), ("Z", 16)]},
        ctrl_shoulder__L={"rot": [("Y", -3)]},
        ctrl_shoulder__R={"rot": [("Y", 3)]},
        hand_ik__L=shield((0.375, -0.395, 1.185), (0.38, -0.90, 0.12)),
        hand_ik__R=sword((-0.415, -0.195, 1.095), (-0.44, -0.27, 0.86)),
    )
    anim.action("idle", 60, [(0, s), (28, breathe), (60, s)], loop=True)

    # walk: 1 s loop in place; each foot slides back on the ground, then swings forward
    keys = []
    for f in range(0, 31, 3):
        p = f / 30.0
        sway = math.sin(2 * math.pi * p)                 # +1: left foot furthest back
        bob = 0.022 * (0.5 - 0.5 * math.cos(4 * math.pi * p))
        keys.append((f, merged(
            s,
            torso={"loc": (0.012 * sway, -0.02, -0.055 + bob), "rot": [("X", 6), ("Z", -6)]},
            hips={"rot": [("Z", -7 * sway), ("Y", 2.5 * sway)]},
            chest={"rot": [("X", 3), ("Z", 9 * sway)]},
            head={"rot": [("X", 1), ("Z", 6 - 3 * sway)]},
            hand_ik__L=shield((0.37, -0.42 + 0.02 * sway, 1.15 + bob), (0.38, -0.90, 0.10)),
            hand_ik__R=sword((-0.40, -0.19 - 0.07 * sway, 1.05 + bob), (-0.42, -0.30 - 0.12 * sway, 0.86)),
            foot_ik__L=walk_foot(-0.07, p, 3),
            foot_ik__R=walk_foot(0.07, (p + 0.5) % 1.0, -6),
        )))
    anim.action("walk", 30, keys, loop=True)

    # run: 0.667 s loop in place (for about 4.5 m/s): forward lean, flight phase, long stride,
    # arms pump against the legs; sword carried low and back, shield held in front of the chest
    keys = []
    for f in range(0, 21, 2):
        p = f / 20.0
        sway = math.sin(2 * math.pi * p)                 # +1: right leg swinging forward
        bob = 0.045 * math.cos(4 * math.pi * (p - 0.19 - 0.25))     # high in flight, low on contact
        keys.append((f, merged(
            s,
            torso={"loc": (0.015 * sway, -0.09, -0.08 + bob), "rot": [("X", 24), ("Z", -4)]},
            hips={"rot": [("Z", 9 * sway), ("Y", 3 * sway)]},
            chest={"rot": [("X", 8), ("Z", -12 * sway)]},
            head={"rot": [("X", -18), ("Z", 4 + 4 * sway)]},
            hand_ik__L=shield((0.30, -0.42 - 0.10 * sway, 1.12 + bob), (0.30, -0.92, 0.22)),
            hand_ik__R=sword((-0.36, -0.08 + 0.20 * sway, 1.00 + bob + 0.05 * sway),
                             (-0.25, -0.55 + 0.25 * sway, 0.80), forearm=(-0.1, -0.5 - 0.4 * sway, 0.85)),
            foot_ik__L=run_foot(-0.06, (p + 0.5) % 1.0, 2),
            foot_ik__R=run_foot(0.06, p, -4),
        )))
    anim.action("run", 20, keys, loop=True)

    # attack: wind-up over the right shoulder, diagonal cut down to the left, recover (0.8 s,
    # the blade meets the target at 0.35 s)
    windup = merged(
        s,
        torso={"loc": (0, 0.03, -0.05), "rot": [("X", -2), ("Z", -34)]},
        chest={"rot": [("X", -4), ("Z", -14)]},
        head={"rot": [("X", 2), ("Z", 40)]},
        hand_ik__R=sword((-0.36, 0.14, 1.70), (-0.30, 0.62, 0.72), forearm=(-0.1, 0.1, 1)),
        hand_ik__L=shield((0.30, -0.46, 1.22), (0.15, -0.98, 0.10)),
        foot_ik__R=foot(0.05, 0.15, 0, yaw=-24),
    )
    strike = merged(
        s,
        torso={"loc": (0.02, -0.13, -0.10), "rot": [("X", 16), ("Z", 26)]},
        hips={"rot": [("Z", 6)]},
        chest={"rot": [("X", 8), ("Z", 16)]},
        head={"rot": [("X", -8), ("Z", -30)]},
        hand_ik__R=sword((0.02, -0.68, 1.18), (0.22, -0.88, -0.42)),
        hand_ik__L=shield((0.44, -0.16, 1.08), (0.80, -0.58, 0.0)),
        foot_ik__L=foot(-0.05, -0.27, 0, yaw=4),
        foot_ik__R=foot(0.05, 0.15, 0.015, yaw=-24, pitch=-16),
    )
    follow = merged(
        strike,
        torso={"loc": (0.02, -0.12, -0.11), "rot": [("X", 18), ("Z", 32)]},
        hand_ik__R=sword((0.14, -0.50, 1.02), (0.62, -0.52, -0.58)),
    )
    hit = frames(EVENTS["attack"]["impact"])
    anim.action("attack", 24, [(0, s), (hit - 4.5, windup), (hit - 2.5, windup), (hit, strike),
                               (hit + 3, follow), (24, s)])

    # shield_bash: shield drawn in, then punched forward with a lunge (0.6 s, impact 0.25 s)
    cock = merged(
        s,
        torso={"loc": (0, 0.05, -0.08), "rot": [("X", 2), ("Z", 6)]},
        chest={"rot": [("X", 0), ("Z", 4)]},
        head={"rot": [("X", 4), ("Z", 8)]},
        hand_ik__L=shield((0.22, -0.22, 1.20), (0.05, -0.98, 0.15)),
        hand_ik__R=sword((-0.40, 0.02, 1.04), (-0.40, -0.25, 0.88)),
    )
    bash = merged(
        s,
        torso={"loc": (0.04, -0.24, -0.16), "rot": [("X", 16), ("Z", -42)]},
        hips={"rot": [("Z", -10)]},
        chest={"rot": [("X", 6), ("Z", -16)]},
        head={"rot": [("X", 2), ("Z", 44)]},
        ctrl_shoulder__L={"rot": [("Z", 14)]},
        hand_ik__L=shield((0.10, -0.86, 1.22), (0.02, -0.99, 0.10)),
        hand_ik__R=sword((-0.40, 0.16, 1.00), (-0.40, -0.05, 0.90)),
        foot_ik__L=foot(-0.04, -0.44, 0, yaw=2),
        foot_ik__R=foot(0.05, 0.16, 0.01, yaw=-24, pitch=-14),
    )
    hit = frames(EVENTS["shield_bash"]["impact"])
    anim.action("shield_bash", 18, [(0, s), (4, cock), (hit, bash), (hit + 3, bash), (18, s)])

    # thunder_clap: sword raised high, then slammed point-first into the ground (0.9 s, impact
    # 0.45 s), deep crouch, held a moment
    raise_ = merged(
        s,
        torso={"loc": (0, 0.04, 0.0), "rot": [("X", -8), ("Z", -14)]},
        chest={"rot": [("X", -8), ("Z", -6)]},
        head={"rot": [("X", -10), ("Z", 14)]},
        ctrl_shoulder__R={"rot": [("Y", 12)]},
        hand_ik__R=sword((-0.20, -0.02, 2.02), (-0.10, 0.45, 0.89), forearm=(0.05, 0.1, 1)),
        hand_ik__L=shield((0.42, -0.30, 1.30), (0.55, -0.80, 0.25)),
        foot_ik__L=foot(-0.05, -0.15, 0, yaw=4),
    )
    slam = merged(
        s,
        torso={"loc": (0, -0.14, -0.34), "rot": [("X", 30), ("Z", -4)]},
        hips={"rot": [("Z", 0)]},
        chest={"rot": [("X", 14), ("Z", -2)]},
        head={"rot": [("X", -6), ("Z", 4)]},
        hand_ik__R=sword((-0.30, -0.60, 0.74), (-0.06, -0.66, -0.75)),
        hand_ik__L=shield((0.50, -0.30, 0.86), (0.75, -0.55, 0.30)),
        foot_ik__L=foot(-0.02, -0.26, 0, yaw=10),
        foot_ik__R=foot(0.02, 0.22, 0.0, yaw=-30),
    )
    hit = frames(EVENTS["thunder_clap"]["impact"])
    anim.action("thunder_clap", 27, [(0, s), (hit - 5.5, raise_), (hit - 3.5, raise_), (hit, slam),
                                     (hit + 4.5, slam), (27, s)])

    # shield_throw: backhand throw with the shield arm, the shield leaves the hand at 0.3 s
    # (it stays on hand.L in the clip; the flying shield is a separate VFX mesh) (0.7 s)
    coil = merged(
        s,
        torso={"loc": (0, 0.03, -0.07), "rot": [("X", 6), ("Z", 30)]},
        chest={"rot": [("X", 4), ("Z", 14)]},
        head={"rot": [("X", 4), ("Z", -14)]},
        hand_ik__L=shield((-0.20, -0.22, 1.24), (-0.55, -0.40, 0.75), thumb=(-0.2, -0.9, 0.1)),
        hand_ik__R=sword((-0.44, 0.12, 1.00), (-0.45, 0.10, 0.88)),
        foot_ik__R=foot(0.05, 0.14, 0, yaw=-30),
    )
    fling = merged(
        s,
        torso={"loc": (0.02, -0.10, -0.08), "rot": [("X", 10), ("Z", -32)]},
        hips={"rot": [("Z", -8)]},
        chest={"rot": [("X", 6), ("Z", -14)]},
        head={"rot": [("X", 2), ("Z", 30)]},
        ctrl_shoulder__L={"rot": [("Z", 8)]},
        hand_ik__L=shield((0.40, -0.70, 1.30), (0.25, -0.40, 0.88), thumb=(0.3, -0.9, 0.0)),
        hand_ik__R=sword((-0.46, 0.20, 1.02), (-0.45, 0.20, 0.85)),
        foot_ik__L=foot(-0.04, -0.30, 0, yaw=0),
        foot_ik__R=foot(0.05, 0.16, 0.01, yaw=-24, pitch=-14),
    )
    after = merged(fling, hand_ik__L=shield((0.62, -0.46, 1.20), (0.55, -0.25, 0.80), thumb=(0.6, -0.8, 0.0)))
    rel = frames(EVENTS["shield_throw"]["release"])
    anim.action("shield_throw", 21, [(0, s), (5, coil), (rel, fling), (rel + 3, after), (21, s)])

    # shield_wall: shield up in front, low braced stance, sword ready beside the shield; one-shot
    # of 0.6 s that ends in the held pose (the game holds the last frame)
    wall = merged(
        s,
        torso={"loc": (0, 0.0, -0.17), "rot": [("X", 12), ("Z", -16)]},
        hips={"rot": [("Z", -6)]},
        chest={"rot": [("X", 6), ("Z", -6)]},
        head={"rot": [("X", 8), ("Z", 20)]},
        ctrl_shoulder__L={"rot": [("Y", -6)]},
        hand_ik__L=shield((0.12, -0.52, 1.24), (0.02, -0.99, 0.12)),
        hand_ik__R=sword((-0.36, -0.34, 1.12), (-0.12, -0.95, 0.28)),
        foot_ik__L=foot(-0.02, -0.26, 0, yaw=10),
        foot_ik__R=foot(0.08, 0.22, 0, yaw=-30),
    )
    sink = merged(wall, torso={"loc": (0, 0.0, -0.20), "rot": [("X", 13), ("Z", -16)]},
                  hand_ik__L=shield((0.12, -0.52, 1.21), (0.02, -0.99, 0.12)))
    anim.action("shield_wall", 18, [(0, s), (6, wall), (9, sink), (18, wall)])

    # block: shield snaps up in front of head and chest, knees bend (0.6 s)
    guard = merged(
        s,
        torso={"loc": (0, 0.03, -0.10), "rot": [("X", 9), ("Z", -20)]},
        chest={"rot": [("X", 6), ("Z", -8)]},
        head={"rot": [("X", 6), ("Z", 26)]},
        ctrl_shoulder__L={"rot": [("Y", -8)]},
        hand_ik__L=shield((0.13, -0.48, 1.36), (0.05, -0.98, 0.16)),
        hand_ik__R=sword((-0.43, 0.0, 1.0), (-0.30, -0.52, 0.80)),
        foot_ik__R=foot(0.06, 0.17, 0, yaw=-28),
    )
    brace = merged(guard, torso={"loc": (0, 0.045, -0.115), "rot": [("X", 10), ("Z", -20)]},
                   hand_ik__L=shield((0.13, -0.45, 1.35), (0.05, -0.98, 0.16)))
    anim.action("block", 18, [(0, s), (5, guard), (8, brace), (12, guard), (18, s)])

    # roll: forward dodge roll in place (the game moves the figure), 0.5 s; the body tucks into
    # a ball and the root turns once about the ball's centre
    tuck = merged(
        s,
        torso={"loc": (0, -0.10, -0.52), "rot": [("X", 40), ("Z", -4)]},
        hips={"rot": [("X", -10)]},
        chest={"rot": [("X", 34), ("Z", 0)]},
        head={"rot": [("X", 40), ("Z", 0)]},
        hand_ik__L=shield((0.30, -0.42, 0.72), (0.70, -0.55, 0.45)),
        hand_ik__R=sword((-0.26, -0.38, 0.66), (-0.20, 0.55, 0.81), forearm=(0.1, -0.6, 0.6)),
        foot_ik__L=foot(-0.02, -0.02, 0.0, yaw=0),
        foot_ik__R=foot(0.02, 0.06, 0.0, yaw=0),
    )
    crouch = merged(
        s,
        torso={"loc": (0, -0.06, -0.30), "rot": [("X", 26), ("Z", -8)]},
        chest={"rot": [("X", 16), ("Z", -2)]},
        head={"rot": [("X", 16), ("Z", 6)]},
        hand_ik__L=shield((0.34, -0.48, 0.92), (0.55, -0.80, 0.25)),
        hand_ik__R=sword((-0.36, -0.30, 0.86), (-0.30, -0.30, 0.90)),
        foot_ik__L=foot(-0.04, -0.12, 0, yaw=2),
        foot_ik__R=foot(0.04, 0.10, 0, yaw=-14),
    )
    centre = (0, -0.12, 0.50)
    keys = [(0, s), (2, merged(crouch, root=turn_about((0, -0.25, 0.0), [("X", 22)])))]
    for f, deg in ((4, 100), (6, 180), (8, 255), (10, 330)):
        keys.append((f, merged(tuck, root=turn_about(centre, [("X", deg)]))))
    keys += [(12, merged(crouch, root=turn_about((0, 0.0, 0.0), [("X", 360)]))), (15, s)]
    anim.action("roll", 15, keys)

    # hit: short flinch, chest and head knocked back, shield pulled in (0.35 s)
    flinch = merged(
        s,
        torso={"loc": (0.03, 0.10, -0.10), "rot": [("X", -10), ("Z", -4), ("Y", -6)]},
        chest={"rot": [("X", -14), ("Z", 6), ("Y", -6)]},
        head={"rot": [("X", -24), ("Z", 2), ("Y", 8)]},
        hand_ik__L=shield((0.40, -0.26, 1.30), (0.45, -0.85, 0.30)),
        hand_ik__R=sword((-0.52, 0.02, 1.16), (-0.70, -0.05, 0.70)),
        foot_ik__R=foot(0.05, 0.15, 0, yaw=-24),
    )
    # 10.5 frames: Blender samples whole frames, so the clip is keyed back to the stance at frame 10
    # and export() stretches its keys to the full 0.35 s
    anim.action("hit", frames(0.35), [(0, s), (3, flinch), (10, s)])

    # death: knees buckle, the guardian sinks to his knees and topples onto his right side,
    # lies still from 1.0 s (1.2 s, the game holds the last frame)
    buckle = merged(
        s,
        torso={"loc": (0.02, 0.06, -0.20), "rot": [("X", -10), ("Z", -8)]},
        chest={"rot": [("X", -12), ("Z", 4)]},
        head={"rot": [("X", -22), ("Z", 6)]},
        hand_ik__L=shield((0.44, -0.24, 1.00), (0.60, -0.70, 0.30)),
        hand_ik__R=sword((-0.52, 0.0, 0.92), (-0.60, -0.20, 0.70)),
    )
    kneel = merged(
        s,
        torso={"loc": (0.0, 0.02, -0.48), "rot": [("X", 18), ("Z", -6)]},
        chest={"rot": [("X", 20), ("Z", 0)]},
        head={"rot": [("X", 30), ("Z", 4)]},
        hand_ik__L=shield((0.44, -0.30, 0.66), (0.75, -0.55, 0.20)),
        hand_ik__R=sword((-0.46, -0.20, 0.50), (-0.30, -0.40, -0.86)),
        foot_ik__L=foot(-0.05, -0.10, 0, yaw=4),
        foot_ik__R=foot(0.05, 0.20, 0.0, yaw=-24, pitch=40),
    )
    lying = merged(
        s,
        torso={"loc": (0.0, 0.0, -0.16), "rot": [("X", 8), ("Z", -4)]},
        hips={"rot": [("Z", 0)]},
        chest={"rot": [("X", 10), ("Z", 4)]},
        head={"rot": [("X", 12), ("Y", -14)]},
        # after the topple (-90 deg about Y) standing x becomes height: the shield hand stays low and
        # in front of the belly, the shield stands on its rim in the sand, face out, leaning on him
        hand_ik__L=shield((0.08, -0.40, 0.92), (-0.20, -0.98, 0.0)),
        hand_ik__R=sword((-0.40, -0.40, 1.00), (-0.10, -0.95, 0.20)),
        foot_ik__L=foot(-0.08, -0.20, 0.10, yaw=4),
        foot_ik__R=foot(0.04, 0.10, 0.0, yaw=-10),
    )
    side = (-0.30, 0.0, 0.0)            # outer edge of the right knee/foot: he tips over it
    anim.action("death", 36, [
        (0, s), (5, buckle), (12, kneel),
        (17, merged(kneel, root=turn_about(side, [("Y", -25)]))),
        (22, merged(lying, root=turn_about(side, [("Y", -65)]))),
        (26, merged(lying, root=turn_about(side, [("Y", -92)]))),
        (29, merged(lying, root=turn_about(side, [("Y", -86)]))),
        (32, merged(lying, root=turn_about(side, [("Y", -90)]))),
        (36, merged(lying, root=turn_about(side, [("Y", -90)]))),
    ])

    # drink: the sword hand comes up to the visor, head tips back, then back to the stance (0.8 s)
    sip = merged(
        s,
        torso={"loc": (0, 0.02, -0.05), "rot": [("X", -2), ("Z", -6)]},
        chest={"rot": [("X", -6), ("Z", -2)]},
        head={"rot": [("X", -22), ("Z", 4)]},
        hand_ik__R=sword((-0.06, -0.26, 1.60), (-0.35, 0.45, 0.82), forearm=(0.25, -0.35, 0.90)),
        hand_ik__L=shield((0.36, -0.36, 1.10), (0.40, -0.90, 0.10)),
    )
    gulp = merged(sip, head={"rot": [("X", -30), ("Z", 4)]},
                  hand_ik__R=sword((-0.06, -0.24, 1.64), (-0.35, 0.50, 0.79), forearm=(0.25, -0.30, 0.92)))
    anim.action("drink", 24, [(0, s), (7, sip), (16, gulp), (24, s)])


# --- render ---------------------------------------------------------------------------------

def setup_stage():
    """Dark ground, warm key from behind (camera side), turquoise rim from the front."""
    scene = bpy.context.scene
    world = bpy.data.worlds.new("Night")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = hex_lin(NIGHT)
    bg.inputs["Strength"].default_value = 0.6
    scene.world = world
    bpy.ops.mesh.primitive_plane_add(size=30)
    ground = bpy.context.object
    ground.name = "StageGround"
    ground.data.materials.append(common.make_pbr_material("StageRock", "Rock020", tint=(0.30, 0.38, 0.48)))
    for lp in ground.data.uv_layers.active.data:
        lp.uv = (lp.uv[0] * 12, lp.uv[1] * 12)
    stage = [ground]

    def light(name, kind, loc, target, color, power, size):
        data = bpy.data.lights.new(name, kind)
        data.color, data.energy = hex_lin(color)[:3], power
        if kind == "AREA":
            data.size = size
        else:
            data.shadow_soft_size = size
        ob = bpy.data.objects.new(name, data)
        ob.location = loc
        ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(ob)
        stage.append(ob)

    light("Key", "AREA", (-2.6, 2.4, 2.9), (0, 0, 1.2), TORCH, 170, 1.0)
    light("Rim", "AREA", (2.4, -2.6, 2.4), (0, 0, 1.3), TURQUOISE, 330, 1.5)
    light("Fill", "AREA", (1.2, 4.0, 3.2), (0, 0, 1.0), "#9FD3FF", 55, 3.0)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    stage.append(cam)
    return stage


def render(path, view="back", samples=96, size=(900, 1100)):
    scene = bpy.context.scene
    cam = scene.camera
    views = {     # camera position, look-at, focal length
        "back": ((0.45, 3.75, 2.55), (0.0, -0.1, 1.02), 50),      # like the game's follow camera
        "front": ((-1.9, -3.4, 1.7), (0.0, 0.0, 0.98), 50),
        "side": ((-4.0, 0.2, 1.4), (0.0, -0.1, 0.98), 50),
        # the end of `death`: he lies along -x
        "lying_back": ((-0.7, 3.6, 2.5), (-1.1, -0.1, 0.3), 50),
        "lying_front": ((-1.9, -3.3, 1.6), (-1.1, -0.2, 0.3), 50),
    }
    pos, target, lens = views[view]
    cam.location = pos
    cam.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"     # keeps the palette colours saturated
    scene.render.filepath = str(path)
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.render.render(write_still=True)
    print(f"[guardian] render {path}")


# --- export ---------------------------------------------------------------------------------

def compress(raw, out):
    """512 px textures as WebP, then meshopt (last: later steps would undo it)."""
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = Path(raw).with_suffix("")
    gt = ["npx", "gltf-transform"]
    steps = [
        [*gt, "resize", str(raw), f"{tmp}_a.glb", "--width", "512", "--height", "512"],
        [*gt, "webp", f"{tmp}_a.glb", f"{tmp}_b.glb", "--quality", "85"],
        [*gt, "meshopt", f"{tmp}_b.glb", str(out)],
    ]
    for cmd in steps:
        subprocess.run(cmd, check=True, cwd=ROOT, stdout=subprocess.DEVNULL)


def export(mesh, rig, anim, raw, events):
    """Export mesh + rig with every NLA track as a glTF animation, then write the clips' event
    times into the GLB as animations[i].extras.events (seconds, e.g. {"impact": 0.35}; {} for
    clips without events) - see common.set_animation_extras."""
    unknown = set(events) - {t.name for t in rig.animation_data.nla_tracks}
    if unknown:
        raise KeyError(f"events for unknown clips: {sorted(unknown)}")
    anim.unmute_all()
    bpy.context.scene.frame_set(0)
    common.export_glb(
        str(raw), [mesh, rig],
        export_def_bones=True, export_animations=True, export_animation_mode="NLA_TRACKS",
        export_force_sampling=True, export_frame_range=False, export_anim_slide_to_zero=True,
        export_optimize_animation_size=True, export_optimize_animation_keep_anim_armature=True,
        export_skins=True, export_influence_nb=4, export_morph=False, export_yup=True,
    )
    fps = bpy.context.scene.render.fps
    for track in rig.animation_data.nla_tracks:     # clips of a fractional frame count
        strip = track.strips[0]
        length = strip.action_frame_end - strip.action_frame_start
        if abs(length - round(length)) > 1e-6:
            common.set_animation_duration(raw, track.name, length / fps)
    common.set_animation_extras(raw, {t.name: {"events": dict(events.get(t.name, {}))}
                                      for t in rig.animation_data.nla_tracks})


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--no-export", action="store_true", help="skip GLB export and the control render")
    ap.add_argument("--preview", default="", help="debug renders, e.g. idle:0,attack:12")
    ap.add_argument("--preview-views", default="front,back")
    ap.add_argument("--preview-dir", default=None)
    ap.add_argument("--render-samples", type=int, default=160)
    ap.add_argument("--work-dir", default=None, help="keep intermediate files here (default: temp dir)")
    args = ap.parse_args()
    work = Path(args.work_dir or tempfile.mkdtemp(prefix="guardian_"))
    work.mkdir(parents=True, exist_ok=True)

    common.reset_scene()
    bpy.context.scene.render.fps = FPS
    base = human_base.build_human_base("guardian", max_tris=7000)
    print(f"[guardian] body path: {base.source} (MakeHuman base mesh generated headless by MPFB)")
    remove_hands(base)
    rig = human_base.build_rig(base, name="GuardianRig")
    human_base.skin_to_rig(base.mesh, rig)

    materials = make_materials(work)
    base.mesh.data.materials.append(materials["leather"])       # padded under-armour
    uv_layers = base.mesh.data.uv_layers       # one tiling UV set, named like the armour's
    for layer in list(uv_layers)[1:]:
        uv_layers.remove(layer)
    uv_layers[0].name = "UVMap"
    bm = bmesh.new()
    bm.from_mesh(base.mesh.data)
    box_uv(bm, 3.0)
    bm.to_mesh(base.mesh.data)
    bm.free()
    parts = build_armour(base, materials)
    skin_parts(base.mesh, parts)
    mesh = join_character(base.mesh, parts, rig, "Guardian")
    print(f"[guardian] mesh: {human_base.count_tris(mesh)} tris, {len(mesh.data.materials)} materials, "
          f"{len(mesh.vertex_groups)} vertex groups")

    anim = Animator(rig, base)
    make_animations(anim)
    stage = setup_stage()

    if args.preview:
        out_dir = Path(args.preview_dir or work)
        for item in args.preview.split(","):
            name, frame_no = item.split(":")
            anim.show(name, int(frame_no))
            anim.report(name, int(frame_no))
            for view in args.preview_views.split(","):
                render(out_dir / f"{name}_{int(frame_no):02d}_{view}.png", view, samples=24, size=(520, 640))

    if not args.no_export:
        anim.show("idle", 0)
        render(OUT_RENDER, "back", samples=args.render_samples)
        for ob in stage:
            ob.hide_set(True)
        raw = work / "hero_guardian_raw.glb"
        export(mesh, rig, anim, raw, EVENTS)
        compress(raw, OUT_GLB)
        print(f"[guardian] wrote {OUT_GLB} ({OUT_GLB.stat().st_size / 1e6:.2f} MB)")


if __name__ == "__main__":
    main()
