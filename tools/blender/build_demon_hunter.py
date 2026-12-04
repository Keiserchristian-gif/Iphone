"""Build the second hero "Jaegerin" (demon hunter) -> src/assets/models/hero_demon_hunter.glb.

Run:  .venv/bin/python -u tools/blender/build_demon_hunter.py      (GLB + docs/lookdev/demon_hunter_turnaround.png)
      .venv/bin/python -u tools/blender/render_anim_sheet.py --set demon_hunter --cols 6
          (contact sheet of the shipped GLB -> docs/lookdev/anim_sheet_demon_hunter.png)
      .venv/bin/python -u tools/blender/build_demon_hunter.py --no-export --preview attack_1:4,spin:9 \
          --preview-views game,side --preview-out /tmp/dh.png      (debug sheet, any clip:frame)

An original heroine in the demon-hunter archetype: tall, pale-skinned, long pointed ears, two
back-swept horns, pale blue-white hair, a glowing green blindfold, tattered dark-red bat wings,
dark spiked armour with bone-white spikes on shoulders, forearms and knees, bare midriff, and two
large crescent glaives whose blades glow neon green (#5CFF2A, emissive, blooms in the game).

CONVENTIONS FOR THE GAME (same as the guardian, see build_guardian.py)
----------------------------------------------------------------------
* One skinned mesh `DemonHunter` (6 primitives, one per material, about 12.2k triangles, 8
  WebP textures of 512 px) on the armature `DemonHunterRig`. About 1.87 m tall without the horns
  (2.1 m with them), feet on y = 0, origin between the feet, faces glTF +Z.
* Skeleton: Rigify's 31 deform bones named exactly like the guardian's (spine .. spine.006,
  shoulder/upper_arm(.001)/forearm(.001)/hand/thigh(.001)/shin(.001)/foot/toe .L/.R) plus
    `glaive.L` / `glaive.R`  children of hand.L / hand.R, the glaives are rigid on them
                             (head at the grip; three.js names: glaiveL / glaiveR)
    `wing.L` / `wing.R`      children of spine.003 (chest), root of the wing to its wrist
    `wing.L.001` / `wing.R.001`  children of wing.L / wing.R, the outer half of the membrane
  37 bones. The glaive bones are what lets the clips detach a glaive from the hand: in
  `throw_glaive` glaive.R is scaled to ~0 between the `release` and `catch` events (the flying
  glaive is a VFX mesh of the game), in `death` both glaives fall from the hands onto the ground.
* Animations (30 fps, sampled, in place - no root motion; the game moves the figure):
    loops     `idle` 2.0 s, `walk` 1.0 s, `run` 0.667 s, `beam` 1.5 s (channel pose for the
              eye beam; starts and ends in that pose, so it loops, cross-fade into it)
    one-shots `attack_1` 0.4 s, `attack_2` 0.4 s, `attack_3` 0.433 s (3-hit glaive combo),
              `spin` 0.6 s, `dash` 0.3 s, `leap_slam` 0.8 s, `throw_glaive` 0.5 s,
              `hit` 0.35 s, `drink` 0.8 s
    held      `death` 1.2 s ends lying face down (the game holds the last frame)
  Event times (seconds) are in each animation's glTF extras.events, see EVENTS below
  ({} for clips without events). Every one-shot starts and ends in the combat stance.
* Materials: HunterFlesh (skin, hair, horns, bone spikes - vertex coloured, untextured),
  HunterSteel (dark worn steel), HunterTrim (tarnished brass), HunterLeather (vertex coloured
  leather: suit, boots, belts, grips), HunterWing (vertex coloured leather, double sided: wing
  membranes and loincloth), GlaiveGlow (emissive green, strength 3: glaive blades, blindfold,
  belt gem).

The body comes from human_base.build_human_base("demon_hunter") (MakeHuman via MPFB, which is
only a tool loaded from assets-src/ and never committed); everything else is built here from
lofted primitives; textures are CC0 (ambientCG).
"""
from __future__ import annotations

import argparse
import math
import sys
import tempfile
from pathlib import Path

import bpy
import bmesh  # noqa: I001  (needs bpy loaded first)
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_guardian as guardian  # noqa: E402  (parts list, skinning, export chain, pose helpers)
import common  # noqa: E402
import human_base  # noqa: E402
from build_guardian import foot, merged, run_foot, turn_about, walk_foot  # noqa: E402
from mesh_kit import (X, Y, Z, Animator, box, box_uv, ellipsoid, frame, hand_axes,  # noqa: E402
                      hex_lin, loft, ring)

ROOT = common.ROOT
OUT_GLB = ROOT / "src" / "assets" / "models" / "hero_demon_hunter.glb"
OUT_TURNAROUND = ROOT / "docs" / "lookdev" / "demon_hunter_turnaround.png"

NIGHT, TORCH, TURQUOISE, ICE = "#0A0F1C", "#F0A24A", "#3FD6C1", "#9FD3FF"
GLAIVE_GREEN = "#5CFF2A"
FPS = 30
COLOR_LAYER = "Col"
WHITE = (1.0, 1.0, 1.0)

# vertex colours (linear multipliers)
SKIN = (0.25, 0.20, 0.27)
HAIR = (0.24, 0.37, 0.60)
BONE = (0.86, 0.80, 0.66)
HORN_BASE = (0.10, 0.08, 0.10)
SUIT = (0.16, 0.12, 0.17)
BOOT = (0.20, 0.15, 0.14)
STRAP = (0.42, 0.26, 0.18)
MEMBRANE_TOP, MEMBRANE_EDGE = (0.22, 0.045, 0.035), (0.36, 0.085, 0.055)
WING_BONE = (0.16, 0.09, 0.09)
LOINCLOTH = (0.42, 0.06, 0.05)

ANIMATIONS = ("idle", "walk", "run", "attack_1", "attack_2", "attack_3", "spin", "dash", "leap_slam",
              "throw_glaive", "beam", "hit", "death", "drink")

# glTF animation name -> extras.events (seconds from the clip start); written after export.
EVENTS = {
    "attack_1": {"impact": 0.13},
    "attack_2": {"impact": 0.13},
    "attack_3": {"impact": 0.17},
    "spin": {"impact": 0.3},
    "leap_slam": {"impact": 0.5},
    "throw_glaive": {"release": 0.17, "catch": 0.43},
}


def frames(seconds):
    return seconds * FPS


# --- materials ------------------------------------------------------------------------------

def vertex_colour_material(name, ambientcg_id=None, roughness=0.5):
    """Material whose base colour is the vertex colour (times a tiling texture if given)."""
    if ambientcg_id:
        mat = common.make_pbr_material(name, ambientcg_id)
    else:
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    attr = nt.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = COLOR_LAYER
    if ambientcg_id:
        tex = bsdf.inputs["Base Color"].links[0].from_node
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        nt.links.new(tex.outputs["Color"], mix.inputs["A"])
        nt.links.new(attr.outputs["Color"], mix.inputs["B"])
        nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    else:
        nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def make_materials(work):
    glow = bpy.data.materials.new("GlaiveGlow")
    glow.use_nodes = True
    bsdf = glow.node_tree.nodes["Principled BSDF"]
    green = hex_lin(GLAIVE_GREEN)
    bsdf.inputs["Base Color"].default_value = (*(c * 0.4 for c in green[:3]), 1.0)
    bsdf.inputs["Emission Color"].default_value = green
    bsdf.inputs["Emission Strength"].default_value = 3.0
    bsdf.inputs["Roughness"].default_value = 0.35
    mats = {
        "flesh": vertex_colour_material("HunterFlesh", roughness=0.5),
        "steel": guardian.steel_material("HunterSteel", work, (0.17, 0.18, 0.17), rust=0.15, metallic=0.6),
        "trim": guardian.steel_material("HunterTrim", work, (0.62, 0.50, 0.30), rust=0.1, metallic=0.75),
        "leather": vertex_colour_material("HunterLeather", "Leather037"),
        "wing": vertex_colour_material("HunterWing", "Leather037"),
        "glow": glow,
    }
    for key, mat in mats.items():       # only the single-sheet membranes are glTF doubleSided
        mat.use_backface_culling = key != "wing"
    return mats


def paint(ob, colour=WHITE):
    """Vertex colour layer for a part: a constant colour or a function of the vertex position."""
    attr = ob.data.color_attributes.new(COLOR_LAYER, "FLOAT_COLOR", "POINT")
    if callable(colour):
        cols = [(*colour(v.co), 1.0) for v in ob.data.vertices]
        attr.data.foreach_set("color", np.array(cols, dtype=np.float32).ravel())
    else:
        attr.data.foreach_set("color", np.tile((*colour, 1.0), len(ob.data.vertices)).astype(np.float32))
    return ob


def lerp3(a, b, t):
    t = min(1.0, max(0.0, t))
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def smoothstep(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


# --- parts ----------------------------------------------------------------------------------

class Parts(guardian.Parts):
    """guardian.Parts plus vertex colours and parts that bring their own per-vertex weights."""

    def __init__(self, materials):
        super().__init__(materials)
        self.weighted = []      # objects with vertex groups already filled in

    def add(self, name, bm, material, *, colour=WHITE, weights=None, **kw):
        if weights is not None:      # per-vertex weights: [{bone: w}] in bmesh vertex order
            ob = super().add(name, bm, material, rigid={"_": 1.0}, **kw)
            self.items.pop()
            ob.vertex_groups.clear()
            groups = {}
            for i, wd in enumerate(weights):
                total = sum(wd.values())
                for bone, w in wd.items():
                    if w > 1e-4:
                        groups.setdefault(bone, []).append((i, w / total))
            for bone, pairs in groups.items():
                vg = ob.vertex_groups.new(name=bone)
                for i, w in pairs:
                    vg.add([i], w, "REPLACE")
            self.weighted.append(ob)
        else:
            ob = super().add(name, bm, material, **kw)
        return paint(ob, colour)


def tube(bm, path, radii, sides=6, up=Z, flat=1.0):
    """Tube along a polyline with one radius per point (0 = closed tip); returns the rings."""
    rings = []
    for i, p in enumerate(path):
        a = path[max(0, i - 1)]
        b = path[min(len(path) - 1, i + 1)]
        d = (b - a).normalized()
        u = d.cross(up)
        if u.length < 1e-4:
            u = d.cross(X)
        u.normalize()
        v = d.cross(u).normalized()
        r = max(radii[i], 0.0015)
        rings.append(ring(p, u, v, r, r * flat, sides))
    loft(bm, rings, caps=(True, True))
    return rings


def bezier(points, n):
    """n+1 points on a Bezier curve through control points (De Casteljau)."""
    out = []
    for i in range(n + 1):
        t = i / n
        pts = [Vector(p) for p in points]
        while len(pts) > 1:
            pts = [a.lerp(b, t) for a, b in zip(pts, pts[1:])]
        out.append(pts[0])
    return out


def spike(parts, name, base, direction, length, radius, bend=Vector(), colour=None, material="flesh",
          rigid=None, follow=None, sides=6):
    """Curved, tapering spike (bone-white by default)."""
    d = direction.normalized()
    path = bezier([base, base + d * length * 0.5, base + d * length + bend], 4)
    radii = [radius * (1 - t) ** 1.1 for t in (0, 0.25, 0.5, 0.75, 1.0)]
    bm = bmesh.new()
    tube(bm, path, radii, sides=sides)
    if colour is None:
        def colour(co, b=base, ln=length):         # dark root, ivory tip
            return lerp3((0.30, 0.26, 0.24), BONE, ((co - b).length / ln) * 1.6)
    return parts.add(name, bm, material, colour=colour, rigid=rigid, follow=follow)


# --- body: skin regions ----------------------------------------------------------------------

def dress(base, materials, zones):
    """Turn regions of the skinned body into the suit: leggings, boots, top and gloves.

    As the thug's clothes (build_enemies_lookdev.dress): faces are assigned by their dominant bone
    and height, cut loose along the borders and pushed out along the normals.
    """
    ob = base.mesh
    for key in ("flesh", "leather"):
        ob.data.materials.append(materials[key])
    j = base.joint
    names = {g.index: g.name for g in ob.vertex_groups}
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    deform = bm.verts.layers.deform.verify()
    col = bm.verts.layers.float_color.new(COLOR_LAYER)
    ankle_z = j("l-ankle").z
    elbow, wrist = {}, {}
    for s, side in (("l", "L"), ("r", "R")):
        elbow[side], wrist[side] = j(f"{s}-elbow"), j(f"{s}-hand")

    def region(face):
        acc = {}
        for v in face.verts:
            for g, w in v[deform].items():
                acc[names[g]] = acc.get(names[g], 0.0) + w
        bone = max(acc, key=acc.get)
        c = face.calc_center_median()
        if bone.startswith(("foot", "toe")) or (bone.startswith("shin") and c.z < ankle_z + 0.20):
            return "boots"
        if bone.startswith(("thigh", "shin")):
            return "suit"
        if bone.startswith("forearm"):
            side = bone.split(".")[1]
            t = (c - elbow[side]).dot((wrist[side] - elbow[side]).normalized()) / (wrist[side] - elbow[side]).length
            return "suit" if t > 0.15 else "skin"
        if bone.startswith("spine") and bone not in ("spine.004", "spine.005", "spine.006"):
            return "suit" if c.z < zones["belt"] + 0.025 else "skin"     # the breast plate covers the top
        return "skin"

    style = {"skin": (0, 0.0, SKIN), "suit": (1, 0.006, SUIT), "boots": (1, 0.012, BOOT)}
    regions = {f: region(f) for f in bm.faces}
    border = [e for e in bm.edges if len({regions[f] for f in e.link_faces}) > 1]
    bmesh.ops.split_edges(bm, edges=border)
    bm.normal_update()
    regions = {f: region(f) for f in bm.faces}
    moved = set()
    for f, name in regions.items():
        slot, push, rgb = style[name]
        f.material_index = slot
        for v in f.verts:
            if v not in moved:
                moved.add(v)
                v[col] = (*rgb, 1.0)
                v.co += v.normal * (push * 0.2 if v.is_boundary else push)
    bm.to_mesh(ob.data)
    bm.free()
    print(f"[hunter] dressed body faces: { {n: sum(1 for r in regions.values() if r == n) for n in style} }")


# --- head -----------------------------------------------------------------------------------

def head_section(pts, z, slab=0.012):
    sel = pts[(np.abs(pts[:, 2] - z) < slab) & (np.abs(pts[:, 0]) < 0.14) & (pts[:, 1] > -0.25)]
    y0, y1 = float(sel[:, 1].min()), float(sel[:, 1].max())
    return (y0 + y1) / 2, float(np.abs(sel[:, 0]).max()), (y1 - y0) / 2


def build_head(parts, base):
    pts = base.points
    j = base.joint
    top = base.height
    eye = j("l-eye").z
    head = {"spine.006": 1.0}

    # hair cap: a dome over the skull, the hairline high on the forehead and low behind the ears
    def section(z):
        return head_section(pts, min(z, top - 0.014))

    segs = 18
    bm = bmesh.new()
    rings = []
    for f in (0.0, 0.18, 0.40, 0.62, 0.80, 0.92, 1.0):
        row = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            front = max(0.0, -math.sin(a)) ** 1.5
            z_low = eye + 0.062 * front - 0.035 * (1 - front)
            z = z_low + (top + 0.014 - z_low) * f
            cy, hw, hd = section(z)
            dome = math.sqrt(max(0.0, 1 - ((z - (top - 0.075)) / 0.092) ** 2)) if z > top - 0.075 else 1.0
            off = 0.014 + 0.006 * f
            row.append(Vector((math.cos(a) * (hw + off) * dome, cy + 0.006 + math.sin(a) * (hd + off) * dome, z)))
        rings.append(row)
    loft(bm, rings, caps=(False, True))
    parts.add("HairCap", bm, "flesh", colour=HAIR, rigid=head)
    # back of the head down to the nape (the cap's open front frames the face)
    bm = bmesh.new()
    rings = []
    for z in (eye + 0.03, eye - 0.03, eye - 0.09, eye - 0.14):
        cy, hw, hd = head_section(pts, max(z, 1.64))
        c = Vector((0, cy + hd * 0.45, z))
        rings.append(ring(c, X, Y, hw + 0.018, hd * 0.62 + 0.022, 12))
    loft(bm, rings, caps=(False, True))
    parts.add("HairBack", bm, "flesh", colour=HAIR, rigid=head)

    # mane down the back between the wing roots, ending in three ragged points
    cy, _, hd = head_section(pts, eye)
    start = Vector((0, cy + hd + 0.012, eye + 0.02))
    path = bezier([start, start + Vector((0, 0.06, -0.12)), Vector((0, 0.10, 1.44)), Vector((0, 0.10, 1.30))], 6)
    widths = (0.075, 0.080, 0.076, 0.068, 0.058, 0.046, 0.034)
    bm = bmesh.new()
    rings = []
    for i, (p, w) in enumerate(zip(path, widths)):
        r = ring(p, X, Y, w, w * 0.40, 8)
        if i == len(path) - 1:          # ragged ends: the side points hang lower than the middle
            r = [q - Z * (0.05 * abs(math.cos(2 * math.pi * k / 8)) - 0.02) for k, q in enumerate(r)]
        rings.append(r)
    loft(bm, rings, caps=(True, True))
    weights = []
    for p in path:
        wd = {"spine.006": smoothstep(1.50, 1.68, p.z), "spine.004": 0.0,
              "spine.003": 1 - smoothstep(1.36, 1.58, p.z)}
        wd["spine.004"] = max(0.0, 1.0 - wd["spine.006"] - wd["spine.003"])
        weights += [wd] * 8
    parts.add("HairTail", bm, "flesh", colour=HAIR, weights=weights)

    # two locks framing the face, in front of the ears down to the jaw
    for sx in (1, -1):
        cy, hw, hd = head_section(pts, eye + 0.02)
        a = Vector((sx * (hw + 0.004), cy - hd * 0.45, eye + 0.05))
        path = bezier([a, a + Vector((sx * 0.012, -0.012, -0.06)), a + Vector((sx * 0.004, -0.02, -0.13))], 4)
        bm = bmesh.new()
        tube(bm, path, (0.020, 0.018, 0.015, 0.010, 0.002), sides=6, flat=0.55, up=Y)
        parts.add(f"HairLock{'L' if sx > 0 else 'R'}", bm, "flesh", colour=HAIR, rigid=head)

    # long pointed ears, swept back and up
    for sx in (1, -1):
        cy, hw, hd = head_section(pts, eye - 0.012)
        root = Vector((sx * (hw - 0.006), cy + 0.012, eye - 0.012))
        d = Vector((sx * 0.80, 0.50, 0.33)).normalized()
        thin = d.cross(Z).normalized()
        wide = thin.cross(d).normalized()
        bm = bmesh.new()
        rings = []
        for t, w, th in ((0.0, 0.026, 0.010), (0.25, 0.028, 0.009), (0.55, 0.020, 0.007), (0.8, 0.011, 0.005),
                         (1.0, 0.002, 0.002)):
            rings.append(ring(root + d * (0.15 * t) + Z * (0.012 * t * t), wide, thin, w, th, 8))
        loft(bm, rings, caps=(True, True))
        parts.add(f"Ear{'L' if sx > 0 else 'R'}", bm, "flesh", colour=SKIN, rigid=head)

    # horns: from the hairline up, then swept back, slight outward curl; dark root, ivory tip
    for sx in (1, -1):
        cy, hw, hd = head_section(pts, top - 0.045)
        b = Vector((sx * 0.042, cy - hd * 0.62, top - 0.045))
        path = bezier([b, b + Vector((sx * 0.02, -0.03, 0.15)), b + Vector((sx * 0.07, 0.10, 0.25)),
                       b + Vector((sx * 0.10, 0.27, 0.22))], 7)
        radii = [0.026 * (1 - i / 7) ** 0.9 for i in range(8)]
        bm = bmesh.new()
        tube(bm, path, radii, sides=7)

        def horn_colour(co, b=b):
            return lerp3(HORN_BASE, BONE, (co - b).length / 0.36)
        parts.add(f"Horn{'L' if sx > 0 else 'R'}", bm, "flesh", colour=horn_colour, rigid=head)

    # glowing blindfold over the eyes, ear to ear
    bm = bmesh.new()
    rows = []
    for z, g in ((eye - 0.020, 0.010), (eye - 0.004, 0.013), (eye + 0.020, 0.010)):
        cy, hw, hd = head_section(pts, z)
        row = []
        for k in range(11):
            a = math.radians(-180 + 180 * k / 10)          # front half: -180 (left side) .. 0
            row.append(Vector((math.cos(a) * (hw + g), cy + math.sin(a) * (hd + g), z)))
        rows.append(row)
    loft(bm, rows, closed=False)
    parts.add("Blindfold", bm, "glow", rigid=head, facing=-Y)
    return eye


# --- torso, arms, legs ----------------------------------------------------------------------

def build_torso(parts, base, spec, zones):
    shell = guardian.shell_y
    # breast plate over the dark top
    bm = bmesh.new()
    rings = []
    for z, gap in ((zones["top_low"] + 0.005, 0.014), (zones["top_low"] + 0.03, 0.022), (1.36, 0.026),
                   (1.41, 0.024), (1.45, 0.016)):
        cy, hw, hd = guardian.torso_at(spec, z)
        rings.append(ring(Vector((0, cy, z)), X, Y, hw + gap * 0.6, hd + gap, 20, power=guardian.TORSO_POWER))
    loft(bm, rings)
    parts.add("BreastPlate", bm, "steel", follow=("spine",))
    bm = bmesh.new()       # brass rim under the plate
    cy, hw, hd = guardian.torso_at(spec, zones["top_low"] + 0.005)
    loft(bm, [ring(Vector((0, cy, z)), X, Y, hw + g * 0.6, hd + g, 20, power=guardian.TORSO_POWER)
              for z, g in ((zones["top_low"] - 0.004, 0.012), (zones["top_low"], 0.022),
                           (zones["top_low"] + 0.014, 0.026), (zones["top_low"] + 0.018, 0.016))])
    parts.add("BreastRim", bm, "trim", follow=("spine",))
    # sternum ridge: a short spine of bone plates down the middle of the plate
    for i, z in enumerate((1.43, 1.395, 1.36)):
        y = shell(spec, z, 0.0, True, 0.03)
        spike(parts, f"Sternum{i}", Vector((0, y + 0.012, z)), Vector((0, -0.6, -0.8)), 0.05, 0.016,
              follow=("spine",), sides=5)

    # collar: a high, open neck guard rising at the back
    neck = base.joint("neck")
    bm = bmesh.new()
    rows = []
    for z, r, back in ((1.50, 0.115, 0.03), (1.56, 0.100, 0.04), (1.62, 0.095, 0.06)):
        row = []
        for k in range(11):
            a = math.radians(-20 + 220 * k / 10)            # around the back (+y), open at the front
            y = neck.y + 0.005 + math.sin(a) * (r * 0.9) + back * max(0, math.sin(a))
            row.append(Vector((math.cos(a) * r, y, z)))
        rows.append(row)
    loft(bm, rows, closed=False)
    parts.add("Collar", bm, "steel", follow=("spine.003", "spine.004"), facing=Y)

    # belt with brass buckle and a green gem
    belt_z = zones["belt"]
    bm = bmesh.new()
    loft(bm, [ring(Vector((0, cy, z)), X, Y, hw + 0.016, hd + 0.016, 20, power=guardian.TORSO_POWER)
              for z in (belt_z - 0.02, belt_z + 0.03)
              for cy, hw, hd in [guardian.torso_at(spec, max(z, spec[0][0]))]])
    parts.add("Belt", bm, "leather", colour=STRAP, follow=("spine",))
    yb = shell(spec, max(belt_z, spec[0][0]), 0, True, 0.02)
    bm = bmesh.new()
    box(bm, Vector((0, yb + 0.004, belt_z + 0.005)), Vector((0, yb - 0.014, belt_z + 0.005)), X, Z, 0.075, 0.07)
    parts.add("Buckle", bm, "trim", follow=("spine",))
    bm = bmesh.new()
    ellipsoid(bm, Vector((0, yb - 0.016, belt_z + 0.005)), X, Z, -Y, (0.018, 0.022, 0.012), segs=6,
              lats=(-80, -30, 30, 80))
    parts.add("BeltGem", bm, "glow", follow=("spine",))

    # loincloth: front and back flap from the belt to the knees, tattered hem
    knee_z = base.joint("l-knee").z
    for front in (True, False):
        rows = (belt_z - 0.01, belt_z - 0.08, belt_z - 0.18, belt_z - 0.28, belt_z - 0.38, knee_z + 0.02)
        grid = []
        for i, z in enumerate(rows):
            half = 0.085 + 0.02 * i / len(rows)
            row = []
            for c in range(5):
                x = half * (c / 2.0 - 1.0)
                zz = z
                if i == len(rows) - 1:           # ragged hem
                    zz += (0.05, -0.02, 0.03, -0.04, 0.04)[c] * (1 if front else -1)
                zc = max(zz, spec[0][0])
                y = shell(spec, zc, x, front, 0.024)
                drop = spec[0][0] - zz
                if drop > 0:
                    y += (-1 if front else 1) * (0.06 * drop)
                row.append(Vector((x, y, zz)))
            grid.append(row)
        bm = bmesh.new()
        loft(bm, grid, closed=False)
        parts.add(f"Loincloth{'Front' if front else 'Back'}", bm, "wing", colour=LOINCLOTH,
                  follow=("spine", "thigh"), uv_scale=3.0, facing=-Y if front else Y)

    # tassets: a steel plate on each hip
    for sx in (1, -1):
        hip = base.joint("l-upper-leg" if sx > 0 else "r-upper-leg")
        c = Vector((hip.x + sx * 0.075, hip.y + 0.0, belt_z - 0.07))
        out = Vector((sx, 0, 0.0))
        bm = bmesh.new()
        ellipsoid(bm, c, Y, Z, out, (0.085, 0.10, 0.03), segs=10, lats=(0, 30, 60, 85))
        parts.add(f"Tasset{'L' if sx > 0 else 'R'}", bm, "steel", follow=("thigh", "spine"))


def build_arm(parts, base, s):
    side = "L" if s == "l" else "R"
    sx = 1.0 if s == "l" else -1.0
    j = base.joint
    pts = base.points
    shoulder, elbow, wrist = j(f"{s}-shoulder"), j(f"{s}-elbow"), j(f"{s}-hand")
    arm = (elbow - shoulder).normalized()
    fore = (wrist - elbow).normalized()
    out = Vector((sx, 0, 0))
    sh_rigid = {f"shoulder.{side}": 0.5, f"upper_arm.{side}": 0.5}

    # pauldron: layered dome with a brass rim and a crown of bone spikes
    up1 = (Z * 0.78 + out * 0.62).normalized()
    b1 = up1.cross(Y).normalized()
    centre = shoulder + up1 * 0.012 + out * 0.008
    bm = bmesh.new()
    ellipsoid(bm, centre, Y, b1, up1, (0.115, 0.115, 0.095), segs=14, lats=(-14, 12, 38, 62, 82))
    parts.add(f"Pauldron{side}", bm, "steel", rigid=sh_rigid)
    bm = bmesh.new()
    loft(bm, [ring(centre + up1 * (0.095 * math.sin(math.radians(la))), Y, b1,
                   (0.115 + g) * math.cos(math.radians(la)), (0.115 + g) * math.cos(math.radians(la)), 14)
              for la, g in ((-16, 0.0), (-14, 0.012), (-6, 0.012), (-4, 0.0))])
    parts.add(f"PauldronRim{side}", bm, "trim", rigid=sh_rigid)
    up2 = (Z * 0.3 + out * 0.95).normalized()
    bm = bmesh.new()
    ellipsoid(bm, shoulder + arm * 0.09, Y, up2.cross(Y).normalized(), up2, (0.085, 0.09, 0.07), segs=12,
              lats=(-15, 15, 45, 80))
    parts.add(f"PauldronLow{side}", bm, "steel", rigid={f"upper_arm.{side}": 1.0})
    for i, (dx, dy, dz, ln) in enumerate(((0.35, -0.55, 1.0, 0.17), (0.75, -0.05, 1.0, 0.24),
                                          (0.95, 0.40, 0.65, 0.20), (0.45, 0.55, 1.0, 0.19),
                                          (1.0, -0.35, 0.35, 0.14))):
        d = Vector((sx * dx, dy, dz)).normalized()
        base_pt = centre + d * 0.085
        bend = Vector((sx * 0.02, 0.05, 0.0)) * (ln / 0.2)
        spike(parts, f"ShoulderSpike{side}{i}", base_pt, d, ln, 0.03, bend=bend, rigid=sh_rigid)

    # bracer with two back-swept bone blades on the outer side
    u, v = frame(fore)
    bm = bmesh.new()
    rings = []
    for t, extra in ((0.22, 0.026), (0.40, 0.018), (0.65, 0.016), (0.88, 0.017), (0.96, 0.028)):
        c, r = guardian.limb_section(pts, elbow, wrist, t)
        rings.append(ring(c, u, v, r + extra, r + extra, 12))
    loft(bm, rings)
    parts.add(f"Bracer{side}", bm, "steel", follow=("forearm",))
    bm = bmesh.new()
    c, r = guardian.limb_section(pts, elbow, wrist, 0.25)
    loft(bm, [ring(c + fore * dz, u, v, r + g, r + g, 12) for dz, g in ((-0.012, 0.022), (-0.004, 0.032),
                                                                     (0.014, 0.032), (0.022, 0.022))])
    parts.add(f"BracerRim{side}", bm, "trim", follow=("forearm",))
    lateral = (out - fore * out.dot(fore)).normalized()
    for i, t in enumerate((0.45, 0.75)):
        c, r = guardian.limb_section(pts, elbow, wrist, t)
        d = (lateral * 0.85 - fore * 0.6 + Z * 0.15).normalized()
        spike(parts, f"BracerBlade{side}{i}", c + lateral * (r + 0.01), d, 0.11 - 0.02 * i, 0.022,
              bend=-fore * 0.03, follow=("forearm",), sides=5)

    # gloved fist with a steel knuckle plate
    h, k, b = hand_axes(base, s)
    fist = wrist + h * 0.058
    bm = bmesh.new()
    ellipsoid(bm, fist, k, b, h, (0.047, 0.036, 0.052), segs=10, lats=(-80, -45, -10, 25, 55, 80))
    parts.add(f"Fist{side}", bm, "leather", colour=SUIT, rigid={f"hand.{side}": 1.0})
    bm = bmesh.new()
    ellipsoid(bm, fist + b * 0.008 + h * 0.012, k, h, b, (0.050, 0.046, 0.032), segs=10, lats=(0, 30, 60, 85))
    parts.add(f"Knuckles{side}", bm, "steel", rigid={f"hand.{side}": 1.0})
    return fist, (h, k, b)


def build_leg(parts, base, s):
    side = "L" if s == "l" else "R"
    sx = 1.0 if s == "l" else -1.0
    j = base.joint
    pts = base.points
    hip, knee, ankle = j(f"{s}-upper-leg"), j(f"{s}-knee"), j(f"{s}-ankle")
    ball, toe = j(f"{s}-foot-1"), j(f"{s}-foot-2")

    # thigh plate on the outside of the thigh
    u, v = frame(knee - hip)
    bm = bmesh.new()
    rows = []
    for t in (0.40, 0.58, 0.76, 0.88):
        c, r = guardian.limb_section(pts, hip, knee, t)
        rows.append([c + (Vector((sx * math.cos(a), -math.sin(a), 0))) * (r + 0.016)
                     for a in (math.radians(d) for d in (-70, -35, 0, 35, 70, 105))])
    loft(bm, rows, closed=False)
    parts.add(f"ThighPlate{side}", bm, "steel", follow=("thigh",), outward_from=hip.lerp(knee, 0.6))

    # greave with a spiked knee cop
    u, v = frame(ankle - knee)
    bm = bmesh.new()
    rings = []
    for t, extra in ((0.08, 0.026), (0.25, 0.019), (0.50, 0.016), (0.72, 0.017), (0.80, 0.025)):
        c, r = guardian.limb_section(pts, knee, ankle, t)
        rings.append(ring(c, u, v, r + extra, r + extra, 12))
    loft(bm, rings)
    parts.add(f"Greave{side}", bm, "steel", follow=("shin",))
    bm = bmesh.new()
    _, r_k = guardian.limb_section(pts, knee, ankle, 0.03)
    ellipsoid(bm, knee - Y * 0.024, X, Z, -Y, (r_k + 0.020, r_k + 0.036, r_k + 0.026), segs=10,
              lats=(-25, 10, 45, 80))
    parts.add(f"KneeCop{side}", bm, "trim", rigid={f"shin.{side}": 0.65, f"thigh.{side}.001": 0.35})
    knee_rigid = {f"shin.{side}": 0.65, f"thigh.{side}.001": 0.35}
    spike(parts, f"KneeSpike{side}", knee - Y * (r_k + 0.05), Vector((0, -0.55, 0.85)), 0.12, 0.024,
          bend=Vector((0, 0.03, 0)), rigid=knee_rigid)
    # two fins down the outer side of the shin
    for i, t in enumerate((0.35, 0.6)):
        c, r = guardian.limb_section(pts, knee, ankle, t)
        spike(parts, f"ShinFin{side}{i}", c + Vector((sx * (r + 0.012), 0.01, 0)),
              Vector((sx * 0.8, 0.3, 0.55)), 0.09, 0.018, follow=("shin",), sides=5)

    # boot shell: pointed toe, steel
    bm = bmesh.new()
    heel_y = ankle.y + 0.07
    stations = ((heel_y, 0.045, 0.140), (ankle.y + 0.03, 0.052, 0.155), (ankle.y - 0.045, 0.054, 0.115),
                (ball.y, 0.054, 0.080), (toe.y - 0.01, 0.042, 0.055), (toe.y - 0.055, 0.010, 0.025))
    rings = []
    for y, half_w, height in stations:
        t = (heel_y - y) / (heel_y - toe.y)
        x = ankle.x + (toe.x - ankle.x) * min(1.0, max(0.0, t))
        rings.append(ring(Vector((x, y, height / 2 - 0.004)), X, Z, half_w, height / 2, 10, power=2.4))
    loft(bm, rings, caps=(True, True))
    parts.add(f"Boot{side}", bm, "steel", follow=("foot", "toe", "shin"))


# --- wings ----------------------------------------------------------------------------------

def back_y(pts, z, x=0.0):
    sel = pts[(np.abs(pts[:, 2] - z) < 0.02) & (np.abs(pts[:, 0] - x) < 0.05)]
    return float(sel[:, 1].max())


def wing_layout(base):
    """Joint positions of each wing at rest (half folded, hanging behind the back)."""
    pts = base.points
    layout = {}
    for side, sx in (("L", 1.0), ("R", -1.0)):
        by = back_y(pts, 1.40, sx * 0.08)
        root = Vector((sx * 0.085, by + 0.025, 1.40))
        wrist = root + Vector((sx * 0.30, 0.17, 0.55))
        inner = [root.lerp(wrist, 0.5) + Vector((0, 0.02, 0)), root,
                 Vector((sx * 0.095, back_y(pts, 1.28, sx * 0.08) + 0.035, 1.28)),
                 Vector((sx * 0.10, back_y(pts, 1.15, sx * 0.08) + 0.04, 1.15)),
                 Vector((sx * 0.11, back_y(pts, 1.02, sx * 0.09) + 0.05, 1.02))]
        tips = [Vector((sx * 0.20, by + 0.22, 0.46)), Vector((sx * 0.34, by + 0.26, 0.54)),
                Vector((sx * 0.47, by + 0.23, 0.80)), Vector((sx * 0.54, by + 0.14, 1.26))]
        layout[side] = {"sx": sx, "root": root, "wrist": wrist, "inner": inner, "tips": tips,
                        "tip_dir": (tips[2] - wrist).normalized()}
    return layout


def build_wings(parts, layout):
    rows_t = (0.0, 0.16, 0.36, 0.56, 0.78, 1.0)
    for side, w in layout.items():
        sx, wrist, root = w["sx"], w["wrist"], w["root"]
        bone, tipb = f"wing.{side}", f"wing.{side}.001"
        # struts: inner edge (wrist -> root -> down the back) and four fingers from the wrist
        struts = [[wrist] + w["inner"]]
        for tip in w["tips"]:
            pts = []
            for t in rows_t[1:]:
                p = wrist.lerp(tip, t)
                p += (Y * 0.06 + Vector((sx * 0.03, 0, 0))) * math.sin(math.pi * t)     # bowed backwards
                pts.append(p)
            struts.append([wrist] + pts)
        nrow = len(rows_t)
        # columns: struts and in-between columns (shorter at the hem: the scallops of a bat wing)
        cols = []
        jitter = (0.62, 0.70, 0.55, 0.74)
        for i, s in enumerate(struts):
            cols.append((s, float(i)))
            if i + 1 < len(struts):
                mid = [a.lerp(b, 0.5) + Y * 0.025 * math.sin(math.pi * r / (nrow - 1))
                       for r, (a, b) in enumerate(zip(s, struts[i + 1]))]
                mid[-1] = mid[-2].lerp(mid[-1], jitter[i])
                mid[-2] = mid[-3].lerp(mid[-2], 0.5 + 0.5 * jitter[i])
                cols.append((mid, i + 0.5))
        ncol = len(cols)
        amax = len(struts) - 1

        def weights_at(a, r, p):
            t = rows_t[r]
            frac = a / amax
            body = (1 - smoothstep(0.0, 0.32, frac)) * smoothstep(0.2, 0.5, t)
            tip = smoothstep(0.30, 0.85, frac) * smoothstep(0.05, 0.35, t) * (1 - body)
            wing = max(0.0, 1 - body - tip)
            chest = "spine.003" if p.z > 1.28 else ("spine.002" if p.z > 1.12 else "spine.001")
            return {bone: wing, tipb: tip, chest: body}

        def colour(co):
            return lerp3(MEMBRANE_TOP, MEMBRANE_EDGE, (wrist.z - co.z) / 1.3)

        bm = bmesh.new()
        centre = bm.verts.new(wrist)
        grid = [[centre] * ncol]
        weights = [weights_at(0, 0, wrist)]
        for r in range(1, nrow):
            row = []
            for c, (col, a) in enumerate(cols):
                row.append(bm.verts.new(col[r]))
                weights.append(weights_at(a, r, col[r]))
            grid.append(row)
        for c in range(ncol - 1):
            bm.faces.new((centre, grid[1][c], grid[1][c + 1]))
            for r in range(1, nrow - 1):
                bm.faces.new((grid[r][c], grid[r + 1][c], grid[r + 1][c + 1], grid[r][c + 1]))
        for f in bm.faces:
            f.smooth = True
        parts.add(f"WingMembrane{side}", bm, "wing", colour=colour, weights=weights, facing=Y, uv_scale=2.0)

        # bones of the wing: the arm (root -> wrist), the fingers and a claw on the wrist
        bm = bmesh.new()
        arm = bezier([root, root.lerp(wrist, 0.5) + Y * 0.03, wrist], 4)
        tube(bm, arm, (0.026, 0.024, 0.022, 0.020, 0.018), sides=6)
        wts = []
        for i in range(5):
            t = i / 4
            wts += [{"spine.003": 1 - smoothstep(0.0, 0.35, t), bone: smoothstep(0.0, 0.35, t)}] * 6
        for k, s in enumerate(struts[1:]):
            n0 = len(bm.verts)
            tube(bm, s, [0.014 * (1 - 0.8 * rows_t[r]) for r in range(nrow)], sides=5)
            a = k + 1
            for r in range(nrow):
                wts += [weights_at(a, r, s[r])] * 5
            assert len(bm.verts) == n0 + nrow * 5
        claw = bezier([wrist, wrist + Vector((sx * 0.03, 0.01, 0.10)), wrist + Vector((sx * 0.09, -0.03, 0.14))], 3)
        tube(bm, claw, (0.020, 0.014, 0.007, 0.001), sides=5)
        wts += [{bone: 1.0}] * 20
        parts.add(f"WingBones{side}", bm, "flesh", weights=wts,
                  colour=lambda co, w=wrist: lerp3(WING_BONE, BONE, (co.z - w.z) / 0.16))


# --- glaives --------------------------------------------------------------------------------

GLAIVE_R, GLAIVE_C = 0.32, 0.08     # crescent radius and how far its centre sits in front of the fist


def build_glaive(parts, fist, axes, side):
    """Crescent glaive in the hand frame: grip along k (across the fist), blade towards h."""
    h, k, b = axes
    g, o, n = k, h, b
    bone = {f"glaive.{side}": 1.0}

    def P(gg, oo, nn=0.0):
        return fist + g * gg + o * oo + n * nn

    centre = P(0.0, GLAIVE_C)
    a0, a1, segs = math.radians(130), math.radians(-130), 26

    def radial(a):
        return (g * math.sin(a) + o * math.cos(a)).normalized()

    # the blade: lens cross-section, sharp on the outside
    bm = bmesh.new()
    rings = []
    for i in range(segs + 1):
        s = i / segs
        a = a0 + (a1 - a0) * s
        w = 0.012 + 0.10 * math.sin(math.pi * s) ** 0.8
        t = 0.006 + 0.010 * math.sin(math.pi * s)
        r_in, r_out = GLAIVE_R - w * 0.35, GLAIVE_R + w * 0.65
        rd = radial(a)
        rm = (r_in + r_out) / 2
        prof = ((r_out, 0.0), (rm + w * 0.1, t * 0.7), (r_in + 0.004, t), (r_in, 0.0), (r_in + 0.004, -t),
                (rm + w * 0.1, -t * 0.7))
        rings.append([centre + rd * r + n * nn for r, nn in prof])
    loft(bm, rings, caps=(True, True))
    # barbs on the outer edge, sweeping towards the tips
    for s, sgn in ((0.27, 1), (0.73, -1)):
        a = a0 + (a1 - a0) * s
        rd = radial(a)
        tang = (g * math.cos(a) - o * math.sin(a)).normalized() * sgn
        w = 0.012 + 0.10 * math.sin(math.pi * s) ** 0.8
        p0 = centre + rd * (GLAIVE_R + w * 0.55)
        tip = p0 + rd * 0.09 - tang * 0.07
        base_a, base_b = p0 + tang * 0.05, p0 - tang * 0.035
        verts = [bm.verts.new(p) for p in (base_a + n * 0.006, base_b + n * 0.006, tip, base_a - n * 0.006,
                                           base_b - n * 0.006)]
        bm.faces.new((verts[0], verts[1], verts[2]))
        bm.faces.new((verts[4], verts[3], verts[2]))
        bm.faces.new((verts[1], verts[4], verts[2]))
        bm.faces.new((verts[3], verts[0], verts[2]))
    parts.add(f"GlaiveBlade{side}", bm, "glow", rigid=bone, outward_from=centre)

    # dark steel frame: two arms from the grip ends to the blade, a knuckle bow, end caps
    bm = bmesh.new()
    for sgn in (1, -1):
        a = math.radians(62) * sgn
        end = centre + radial(a) * (GLAIVE_R - 0.03)
        start = P(sgn * 0.105, 0.0)
        box(bm, start, end, n, (end - start).cross(n).normalized(), 0.026, 0.020)
    box(bm, P(-0.075, 0.075), P(0.075, 0.075), n, o, 0.022, 0.016)
    for sgn in (1, -1):
        box(bm, P(sgn * 0.09, 0.0), P(sgn * 0.09, 0.075), n, g, 0.020, 0.016)
    parts.add(f"GlaiveFrame{side}", bm, "steel", rigid=bone)
    bm = bmesh.new()
    for sgn in (1, -1):
        ellipsoid(bm, P(sgn * 0.115, 0.0), o, n, g * sgn, (0.024, 0.024, 0.03), segs=6, lats=(-80, -20, 30, 80))
    parts.add(f"GlaiveCaps{side}", bm, "trim", rigid=bone)
    bm = bmesh.new()
    loft(bm, [ring(P(s_, 0.0), o, n, 0.017, 0.017, 8) for s_ in (-0.10, 0.10)])
    parts.add(f"GlaiveGrip{side}", bm, "leather", colour=STRAP, rigid=bone, uv_scale=4.0)
    spike(parts, f"GlaiveSpike{side}", P(0.0, 0.085), o, 0.08, 0.016, rigid=bone, sides=5)


def build_character(base, materials, layout):
    parts = Parts(materials)
    spec = guardian.torso_rings_spec(base)
    zones = {"belt": base.joint("pelvis").z + 0.04, "top_low": 1.30}
    build_torso(parts, base, spec, zones)
    build_head(parts, base)
    fists = {s: build_arm(parts, base, s) for s in ("l", "r")}
    for s in ("l", "r"):
        build_leg(parts, base, s)
    build_wings(parts, layout)
    for s, side in (("l", "L"), ("r", "R")):
        build_glaive(parts, *fists[s], side)
        HAND_AXES[side] = fists[s][1]
    return parts, zones, fists


# --- rig extras -----------------------------------------------------------------------------

def add_bones(rig, layout, fists):
    """Wing and glaive bones on the generated rig (deform bones, exported with the skeleton)."""
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    for side, w in layout.items():
        b = eb.new(f"wing.{side}")
        b.head, b.tail = w["root"], w["wrist"]
        b.align_roll(Y)
        b.parent, b.use_deform = eb["spine.003"], True
        b2 = eb.new(f"wing.{side}.001")
        b2.head, b2.tail = w["wrist"], w["wrist"] + w["tip_dir"] * 0.45
        b2.align_roll(Y)
        b2.parent, b2.use_deform = b, True
    for s, side in (("l", "L"), ("r", "R")):
        fist, (h, k, bb) = fists[s]
        b = eb.new(f"glaive.{side}")
        b.head, b.tail = fist, fist + h * 0.25
        b.align_roll(bb)
        b.parent, b.use_deform = eb[f"hand.{side}"], True
    bpy.ops.object.mode_set(mode="OBJECT")


# --- animation ------------------------------------------------------------------------------

class HunterAnimator(Animator):
    """Animator that also keys scale (1 unless a spec has "scale"), so a glaive can vanish."""

    def apply(self, pose):
        super().apply(pose)
        for name in self.controls:
            self.rig.pose.bones[name].scale = pose.get(name, {}).get("scale", (1.0, 1.0, 1.0))

    def action(self, name, length, keys, loop=False):
        act = super().action(name, length, keys, loop)
        # second pass for scale keys, on the same action
        anim = self.rig.animation_data
        track = anim.nla_tracks[name]
        slot = track.strips[0].action_slot
        anim.action = act
        if slot is not None:
            anim.action_slot = slot
        frames_ = []
        for frame_no, pose in keys:
            frames_.append((frame_no, pose))
            if loop:
                frames_ += [(frame_no - length, pose), (frame_no + length, pose)]
        for frame_no, pose in frames_:
            for c in self.controls:
                pb = self.rig.pose.bones[c]
                pb.scale = pose.get(c, {}).get("scale", (1.0, 1.0, 1.0))
                pb.keyframe_insert("scale", frame=frame_no)
        anim.action = None
        return act

    def edit(self, name):
        """Context manager-ish: make a stashed clip the active action again; returns a closer."""
        anim = self.rig.animation_data
        for track in anim.nla_tracks:
            track.mute = True
        strip = anim.nla_tracks[name].strips[0]
        anim.action = strip.action
        if strip.action_slot is not None:
            anim.action_slot = strip.action_slot

        def close():
            anim.action = None
        return close


def glaive_r(pos, out, up, rot=(), scale=None):
    """Right fist at pos, knuckles (blade) towards out, thumb side (grip) towards up."""
    spec = {"pos": pos, "aim": (up, out), "rot": list(rot)}
    if scale is not None:
        spec["scale"] = scale
    return spec


def glaive_l(pos, out, up, rot=()):
    return {"pos": pos, "aim": (out, up), "rot": list(rot)}


def wings(spread=0.0, lift=0.0, sweep=0.0, tip=0.0, twist=0.0):
    """Both wings, mirrored (degrees). spread opens the wing: the arm swings out about the back
    axis and the fingers fan out the other way so the membrane opens instead of crossing under the
    wrist (negative folds it in); lift turns the hanging membrane backwards about the side axis;
    sweep turns the wrists back about the up axis; tip opens (+) or folds (-) the outer fingers
    alone; twist turns both wings the same way about the up axis."""
    out = {}
    for side, sx in (("L", 1), ("R", -1)):
        out[f"wing.{side}"] = {"rot": [("X", lift), ("Y", 0.45 * spread * sx), ("Z", sweep * sx + twist)]}
        out[f"wing.{side}.001"] = {"rot": [("Y", -(1.3 * spread + tip) * sx)]}
    return out


def pose_with(base, wing_spec=None, **over):
    p = merged(base, **over)
    if wing_spec:
        p.update(wing_spec)
    return p


# Combat stance: left foot forward, knees soft, both glaives held ready in front at hip height,
# blades turned out so the crescents show from the follow camera. Every control of every clip is
# keyed (root, glaive and wing bones included) so no clip leaks a pose into another.
STANCE = {
    "root": {},
    "torso": {"loc": (0, -0.01, -0.06), "rot": [("X", 7), ("Z", -8)]},
    "hips": {"rot": [("Z", -4)]},
    "chest": {"rot": [("X", 3), ("Z", 2)]},
    "head": {"rot": [("X", -4), ("Z", 6)]},
    "ctrl_shoulder.L": {"rot": []},
    "ctrl_shoulder.R": {"rot": []},
    "hand_ik.L": glaive_l((0.40, -0.18, 1.02), (0.85, -0.30, -0.42), (0.0, -0.6, 0.8)),
    "hand_ik.R": glaive_r((-0.40, -0.14, 1.04), (-0.85, -0.30, -0.42), (0.0, -0.6, 0.8)),
    "foot_ik.L": foot(-0.04, -0.12, 0, yaw=8),
    "foot_ik.R": foot(0.03, 0.14, 0, yaw=-22),
    "glaive.L": {},
    "glaive.R": {},
    **wings(),
}


def mirror_vec(v):
    return (-v[0], v[1], v[2])


def mirror_pose(pose):
    """Left/right mirror image of a pose (controls swapped, x flipped, Y/Z rotations negated)."""
    out = {}
    for name, spec in pose.items():
        if name.endswith((".L", ".R", ".L.001", ".R.001")):
            other = name.replace(".L", ".#").replace(".R", ".L").replace(".#", ".R")
        else:
            other = name
        m = {}
        for key, val in spec.items():
            if key in ("loc", "pos"):
                m[key] = mirror_vec(val)
            elif key == "rot":
                m[key] = [(ax, deg if ax == "X" else -deg) if isinstance(ax, str) else (Vector(mirror_vec(ax)), -deg)
                          for ax, deg in val]
            elif key == "aim":      # R: (grip, blade), L: (blade, grip)
                a, b = val
                m[key] = (mirror_vec(b), mirror_vec(a))
            else:
                m[key] = val
        out[other] = m
    return out


def gr(pos, out, up, rot=(), scale=None):
    return glaive_r(pos, out, up, rot, scale)


def gl(pos, out, up, rot=()):
    """Left hand given in mirror image (as if it were the right hand at -x)."""
    return mirror_pose({"hand_ik.R": glaive_r(pos, out, up, rot)})["hand_ik.L"]


def flat(angle, tilt=0.0, roll=0.0):
    """(out, up) of a right-hand glaive held flat: blade towards angle (deg, in the ground plane,
    0 = +x, -90 = forward), tilt lowers the blade (deg), roll tips the thumb up (deg)."""
    a, t, r = math.radians(angle), math.radians(tilt), math.radians(roll)
    out = Vector((math.cos(a) * math.cos(t), math.sin(a) * math.cos(t), -math.sin(t)))
    side = Vector((math.cos(a - math.pi / 2), math.sin(a - math.pi / 2), 0.0))
    up = (side * math.cos(r) + Z * math.sin(r)).normalized()
    return tuple(out), tuple(up)


def make_animations(anim):
    s = STANCE

    # idle: breathing, the wings rise and settle a little, 2 s loop
    breathe = pose_with(
        s, wings(spread=4, lift=-3, tip=4),
        torso={"loc": (0, -0.01, -0.052), "rot": [("X", 6), ("Z", -8)]},
        chest={"rot": [("X", 1), ("Z", 2)]},
        head={"rot": [("X", -2), ("Z", 4)]},
        ctrl_shoulder__L={"rot": [("Y", -3)]},
        ctrl_shoulder__R={"rot": [("Y", 3)]},
        hand_ik__L=glaive_l((0.40, -0.19, 1.035), (0.85, -0.32, -0.40), (0.0, -0.6, 0.8)),
        hand_ik__R=glaive_r((-0.40, -0.15, 1.055), (-0.85, -0.32, -0.40), (0.0, -0.6, 0.8)),
    )
    anim.action("idle", 60, [(0, s), (30, breathe), (60, s)], loop=True)

    # walk: 1 s loop in place, glaives carried low at the sides, swinging against the legs
    keys = []
    for f in range(0, 31, 3):
        p = f / 30.0
        sway = math.sin(2 * math.pi * p)                 # +1: left foot furthest back
        bob = 0.02 * (0.5 - 0.5 * math.cos(4 * math.pi * p))
        keys.append((f, pose_with(
            s, wings(spread=1.5 * sway, lift=2 - 2 * bob / 0.02, twist=2 * sway),
            torso={"loc": (0.012 * sway, -0.02, -0.05 + bob), "rot": [("X", 7), ("Z", -3)]},
            hips={"rot": [("Z", -8 * sway), ("Y", 2.5 * sway)]},
            chest={"rot": [("X", 3), ("Z", 8 * sway)]},
            head={"rot": [("X", -3), ("Z", 2 - 4 * sway)]},
            hand_ik__L=glaive_l((0.40, -0.12 - 0.07 * sway, 1.00 + bob), (0.85, -0.30 - 0.15 * sway, -0.45),
                                (0.0, -0.6, 0.8)),
            hand_ik__R=glaive_r((-0.40, -0.10 + 0.07 * sway, 1.02 + bob), (-0.85, -0.30 + 0.15 * sway, -0.45),
                                (0.0, -0.6, 0.8)),
            foot_ik__L=walk_foot(-0.07, p, 4),
            foot_ik__R=walk_foot(0.07, (p + 0.5) % 1.0, -6),
        )))
    anim.action("walk", 30, keys, loop=True)

    # run: 0.667 s loop, strong forward lean, glaives trailing low behind, wings swept back
    keys = []
    for f in range(0, 21, 2):
        p = f / 20.0
        sway = math.sin(2 * math.pi * p)                 # +1: right leg swinging forward
        bob = 0.045 * math.cos(4 * math.pi * (p - 0.19 - 0.25))
        keys.append((f, pose_with(
            s, wings(spread=-6, lift=30 + 4 * bob / 0.045, sweep=10, tip=-8),
            torso={"loc": (0.015 * sway, -0.10, -0.08 + bob), "rot": [("X", 26), ("Z", -2)]},
            hips={"rot": [("Z", 9 * sway), ("Y", 3 * sway)]},
            chest={"rot": [("X", 6), ("Z", -10 * sway)]},
            head={"rot": [("X", -22), ("Z", 3 * sway)]},
            hand_ik__L=glaive_l((0.33, 0.06 + 0.10 * sway, 0.98 + bob), (0.55, 0.65, -0.52), (-0.2, -0.55, 0.8)),
            hand_ik__R=glaive_r((-0.33, 0.06 - 0.10 * sway, 0.98 + bob), (-0.55, 0.65, -0.52), (0.2, -0.55, 0.8)),
            foot_ik__L=run_foot(-0.06, (p + 0.5) % 1.0, 2),
            foot_ik__R=run_foot(0.06, p, -4),
        )))
    anim.action("run", 20, keys, loop=True)

    # attack_1: right glaive, flat sweep from the right across the front to the left (0.4 s)
    wind = pose_with(
        s, wings(spread=6, sweep=6),
        torso={"loc": (0, 0.02, -0.07), "rot": [("X", 4), ("Z", -32)]},
        chest={"rot": [("X", 0), ("Z", -14)]},
        head={"rot": [("X", -4), ("Z", 34)]},
        hand_ik__R=gr((-0.44, 0.06, 1.14), *flat(150, 8)),
        hand_ik__L=glaive_l((0.34, -0.30, 1.12), (0.80, -0.50, -0.30), (0.0, -0.6, 0.8)),
    )
    strike = pose_with(
        s, wings(spread=4, sweep=-6),
        torso={"loc": (0.02, -0.10, -0.10), "rot": [("X", 12), ("Z", 26)]},
        hips={"rot": [("Z", 8)]},
        chest={"rot": [("X", 4), ("Z", 14)]},
        head={"rot": [("X", -6), ("Z", -24)]},
        hand_ik__R=gr((-0.02, -0.56, 1.14), *flat(-70, 4)),
        hand_ik__L=glaive_l((0.38, -0.10, 1.10), (0.85, 0.10, -0.50), (0.0, -0.6, 0.8)),
        foot_ik__L=foot(-0.04, -0.24, 0, yaw=8),
    )
    follow = pose_with(
        strike, wings(spread=4, sweep=-8),
        torso={"loc": (0.02, -0.09, -0.10), "rot": [("X", 12), ("Z", 34)]},
        hand_ik__R=gr((0.20, -0.36, 1.08), *flat(-20, 10)),
    )
    hit = frames(EVENTS["attack_1"]["impact"])
    anim.action("attack_1", 12, [(0, s), (hit - 2, wind), (hit, strike), (hit + 3, follow), (12, s)])

    # attack_2: the mirror image with the left glaive, sweeping from the left to the right (0.4 s)
    hit = frames(EVENTS["attack_2"]["impact"])
    wind2, strike2, follow2 = (pose_with(mirror_pose(p_), None, foot_ik__L=s["foot_ik.L"]) for p_ in
                               (wind, strike, follow))
    strike2 = merged(strike2, foot_ik__R=foot(0.03, 0.04, 0, yaw=-14))
    follow2 = merged(follow2, foot_ik__R=foot(0.03, 0.04, 0, yaw=-14))
    anim.action("attack_2", 12, [(0, s), (hit - 2, wind2), (hit, strike2), (hit + 3, follow2), (12, s)])

    # attack_3: arms crossed high in front, then both glaives scissor out and down to the sides
    # with a lunge (0.433 s, impact 0.17 s)
    raise_ = pose_with(
        s, wings(spread=16, lift=-6, tip=6),
        torso={"loc": (0, 0.03, -0.03), "rot": [("X", -4), ("Z", -4)]},
        chest={"rot": [("X", -6), ("Z", 0)]},
        head={"rot": [("X", -10), ("Z", 2)]},
        hand_ik__R=gr((0.10, -0.36, 1.62), (0.55, -0.35, 0.76), (0.6, 0.75, 0.1)),
        hand_ik__L=gl((0.10, -0.33, 1.58), (0.55, -0.35, 0.76), (0.6, 0.75, 0.1)),
    )
    chop = pose_with(
        s, wings(spread=-4, lift=24, tip=-4),
        torso={"loc": (0, -0.12, -0.20), "rot": [("X", 22), ("Z", -4)]},
        hips={"rot": [("Z", -2)]},
        chest={"rot": [("X", 8), ("Z", 0)]},
        head={"rot": [("X", -18), ("Z", 2)]},
        hand_ik__R=gr((-0.48, -0.30, 1.02), *flat(-150, 15, -35)),
        hand_ik__L=gl((-0.48, -0.30, 1.02), *flat(-150, 15, -35)),
        foot_ik__L=foot(-0.03, -0.30, 0, yaw=6),
        foot_ik__R=foot(0.03, 0.18, 0.01, yaw=-20, pitch=-14),
    )
    after = pose_with(chop, None,
                      hand_ik__R=gr((-0.46, -0.10, 0.92), *flat(-170, 25, -35)),
                      hand_ik__L=gl((-0.46, -0.10, 0.92), *flat(-170, 25, -35)))
    hit = frames(EVENTS["attack_3"]["impact"])
    anim.action("attack_3", 13, [(0, s), (hit - 2.5, raise_), (hit, chop), (hit + 3, after), (13, s)])

    # spin: one full whirl on the spot, arms out, glaives flat (0.6 s, impact 0.3 s)
    def whirl(deg, open_):
        arms = pose_with(
            s, wings(spread=-8, lift=12, sweep=14, tip=-10),
            torso={"loc": (0, 0, -0.14), "rot": [("X", 8), ("Z", 0)]},
            hips={"rot": [("Z", 0)]},
            chest={"rot": [("X", 2), ("Z", 0)]},
            head={"rot": [("X", -4), ("Z", 0)]},
            hand_ik__R=gr((-0.52, -0.16, 1.22), *flat(-160, 6, 10)),
            hand_ik__L=gl((-0.52, -0.16, 1.22), *flat(-160, 6, 10)),
            foot_ik__L=foot(-0.02, -0.06, 0, yaw=0),
            foot_ik__R=foot(0.02, 0.06, 0, yaw=0),
        )
        p_ = s if open_ == 0 else arms
        return merged(p_, root={"rot": [("Z", deg)]})
    hit = frames(EVENTS["spin"]["impact"])
    anim.action("spin", 18, [(0, s), (2, whirl(10, 1)), (4, whirl(70, 1)), (6, whirl(140, 1)),
                             (hit, whirl(200, 1)), (11, whirl(265, 1)), (13, whirl(320, 1)),
                             (15, whirl(352, 1)), (18, merged(s, root={"rot": [("Z", 360)]}))])

    # dash: a low lunge forward, glaives and wings swept back (0.3 s)
    lunge = pose_with(
        s, wings(spread=-8, lift=38, sweep=12, tip=-12),
        torso={"loc": (0, -0.14, -0.20), "rot": [("X", 34), ("Z", -4)]},
        chest={"rot": [("X", 6), ("Z", 0)]},
        head={"rot": [("X", -28), ("Z", 2)]},
        hand_ik__R=glaive_r((-0.33, 0.14, 0.92), (-0.50, 0.70, -0.50), (0.25, -0.5, 0.8)),
        hand_ik__L=glaive_l((0.33, 0.14, 0.92), (0.50, 0.70, -0.50), (-0.25, -0.5, 0.8)),
        foot_ik__L=foot(-0.04, -0.36, 0, yaw=4),
        foot_ik__R=foot(0.04, 0.34, 0.06, yaw=-8, pitch=-35),
    )
    glide = pose_with(lunge, wings(spread=-8, lift=42, sweep=14, tip=-14),
                      torso={"loc": (0, -0.15, -0.21), "rot": [("X", 36), ("Z", -4)]})
    anim.action("dash", 9, [(0, s), (2, lunge), (6, glide), (9, s)])

    # leap_slam: crouch, leap with wings spread, glaives overhead, slam into the ground (0.8 s,
    # impact 0.5 s)
    crouch = pose_with(
        s, wings(spread=24, lift=-4, tip=10),
        torso={"loc": (0, 0.02, -0.24), "rot": [("X", 22), ("Z", -4)]},
        chest={"rot": [("X", 6), ("Z", 0)]},
        head={"rot": [("X", -16), ("Z", 2)]},
        hand_ik__R=glaive_r((-0.36, 0.08, 0.86), (-0.55, 0.55, -0.62), (0.2, -0.6, 0.75)),
        hand_ik__L=glaive_l((0.36, 0.08, 0.86), (0.55, 0.55, -0.62), (-0.2, -0.6, 0.75)),
        foot_ik__L=foot(-0.03, -0.08, 0, yaw=6),
        foot_ik__R=foot(0.03, 0.08, 0, yaw=-10),
    )
    takeoff = pose_with(
        s, wings(spread=52, lift=-8, tip=30),
        root={"loc": (0, 0, 0.30)},
        torso={"loc": (0, 0.0, 0.0), "rot": [("X", -6), ("Z", 0)]},
        chest={"rot": [("X", -6), ("Z", 0)]},
        head={"rot": [("X", -10), ("Z", 0)]},
        hand_ik__R=gr((-0.26, -0.10, 1.80), (-0.35, 0.40, 0.85), (0.3, -0.9, 0.3)),
        hand_ik__L=gl((-0.26, -0.10, 1.80), (-0.35, 0.40, 0.85), (0.3, -0.9, 0.3)),
        foot_ik__L=foot(-0.03, -0.02, 0.0, yaw=4, pitch=-30),
        foot_ik__R=foot(0.03, 0.10, 0.04, yaw=-6, pitch=-35),
    )
    apex = pose_with(
        takeoff, wings(spread=68, lift=-12, tip=38),
        root={"loc": (0, 0, 0.55)},
        torso={"loc": (0, 0.0, -0.10), "rot": [("X", -10), ("Z", 0)]},
        hand_ik__R=gr((-0.24, 0.02, 1.80), (-0.30, 0.70, 0.65), (0.3, -0.75, 0.6)),
        hand_ik__L=gl((-0.24, 0.02, 1.80), (-0.30, 0.70, 0.65), (0.3, -0.75, 0.6)),
        foot_ik__L=foot(-0.03, -0.12, 0.26, yaw=4, pitch=-20),
        foot_ik__R=foot(0.03, 0.06, 0.22, yaw=-6, pitch=-30),
    )
    dive = pose_with(
        apex, wings(spread=74, lift=8, tip=30),
        root={"loc": (0, 0, 0.28)},
        torso={"loc": (0, -0.06, -0.08), "rot": [("X", 14), ("Z", 0)]},
        chest={"rot": [("X", 8), ("Z", 0)]},
        hand_ik__R=gr((-0.24, -0.42, 1.40), (-0.25, -0.75, 0.60), (0.25, -0.55, -0.8)),
        hand_ik__L=gl((-0.24, -0.42, 1.40), (-0.25, -0.75, 0.60), (0.25, -0.55, -0.8)),
        foot_ik__L=foot(-0.03, -0.14, 0.10, yaw=4),
        foot_ik__R=foot(0.03, 0.10, 0.10, yaw=-8),
    )
    slam = pose_with(
        s, wings(spread=48, lift=-18, tip=24),
        torso={"loc": (0, -0.08, -0.34), "rot": [("X", 30), ("Z", -2)]},
        hips={"rot": [("Z", 0)]},
        chest={"rot": [("X", 10), ("Z", 0)]},
        head={"rot": [("X", -24), ("Z", 0)]},
        hand_ik__R=gr((-0.24, -0.50, 0.66), (-0.15, -0.45, -0.88), (0.3, -0.85, 0.35)),
        hand_ik__L=gl((-0.24, -0.50, 0.66), (-0.15, -0.45, -0.88), (0.3, -0.85, 0.35)),
        foot_ik__L=foot(-0.02, -0.16, 0, yaw=8),
        foot_ik__R=foot(0.04, 0.16, 0, yaw=-16),
    )
    settle = pose_with(slam, wings(spread=36, lift=-10, tip=16),
                       torso={"loc": (0, -0.07, -0.30), "rot": [("X", 27), ("Z", -2)]})
    hit = frames(EVENTS["leap_slam"]["impact"])
    anim.action("leap_slam", 24, [(0, s), (4, crouch), (7, takeoff), (10, apex), (13, dive), (hit, slam),
                                  (19, settle), (24, s)])

    # throw_glaive: backhand throw of the right glaive, flat like a disc. glaive.R shrinks to
    # nothing right after the release and is back in the hand at the catch (0.5 s)
    gone = (0.001, 0.001, 0.001)
    coil = pose_with(
        s, wings(spread=4, sweep=-6),
        torso={"loc": (0, 0.02, -0.08), "rot": [("X", 6), ("Z", 34)]},
        chest={"rot": [("X", 2), ("Z", 14)]},
        head={"rot": [("X", -4), ("Z", -26)]},
        hand_ik__R=gr((0.14, -0.22, 1.20), *flat(20, 0, 6)),
        hand_ik__L=glaive_l((0.40, -0.02, 1.02), (0.80, 0.20, -0.55), (0.0, -0.6, 0.8)),
    )
    fling = pose_with(
        s, wings(spread=6, sweep=6),
        torso={"loc": (0.0, -0.08, -0.08), "rot": [("X", 10), ("Z", -24)]},
        hips={"rot": [("Z", -8)]},
        chest={"rot": [("X", 4), ("Z", -10)]},
        head={"rot": [("X", -4), ("Z", 22)]},
        hand_ik__R=gr((-0.30, -0.52, 1.24), *flat(-115, 0, 6)),
        hand_ik__L=glaive_l((0.40, -0.10, 1.04), (0.80, -0.20, -0.55), (0.0, -0.6, 0.8)),
        foot_ik__L=foot(-0.04, -0.22, 0, yaw=4),
    )
    rel = frames(EVENTS["throw_glaive"]["release"])
    catch = frames(EVENTS["throw_glaive"]["catch"])
    through = pose_with(fling, None, hand_ik__R=gr((-0.44, -0.30, 1.12), *flat(-160, 10, 6)),
                        torso={"loc": (0.0, -0.06, -0.08), "rot": [("X", 8), ("Z", -32)]},
                        glaive__R={"scale": gone})
    ready = pose_with(s, None, hand_ik__R=gr((-0.30, -0.40, 1.26), *flat(-100, 0, 20)), glaive__R={"scale": gone})
    caught = pose_with(s, None, hand_ik__R=gr((-0.32, -0.36, 1.22), *flat(-110, 4, 20)))
    thrown = merged(fling, glaive__R={"scale": gone})
    anim.action("throw_glaive", 15, [(0, s), (rel - 2, coil), (rel, fling), (rel + 1, thrown),
                                     (rel + 3.5, through), (catch - 1, ready), (catch, caught), (15, s)])

    # beam: channel pose, chest and head pushed forward, arms and glaives back, wings half open;
    # 1.5 s loop with a slight strain tremble
    def channel(k):
        return pose_with(
            s, wings(spread=15 + 3 * k, lift=-4 + 2 * k, tip=14 + 4 * k),
            torso={"loc": (0, -0.03, -0.10 - 0.01 * k), "rot": [("X", 9), ("Z", 0)]},
            hips={"rot": [("Z", 0)]},
            chest={"rot": [("X", 8 + 1.5 * k), ("Z", 0)]},
            head={"rot": [("X", -8 + 1.5 * k), ("Z", 0)]},
            ctrl_shoulder__L={"rot": [("Y", 6)]},
            ctrl_shoulder__R={"rot": [("Y", -6)]},
            hand_ik__R=glaive_r((-0.40, 0.10 + 0.01 * k, 0.98), (-0.60, 0.55, -0.58), (0.15, -0.6, 0.8)),
            hand_ik__L=glaive_l((0.40, 0.10 + 0.01 * k, 0.98), (0.60, 0.55, -0.58), (-0.15, -0.6, 0.8)),
            foot_ik__L=foot(-0.03, -0.14, 0, yaw=8),
            foot_ik__R=foot(0.03, 0.14, 0, yaw=-14),
        )
    anim.action("beam", 45, [(0, channel(0)), (11, channel(1)), (22, channel(-0.5)), (34, channel(0.8)),
                             (45, channel(0))], loop=True)

    # hit: short flinch, chest and head knocked back, wings jolt open (0.35 s)
    flinch = pose_with(
        s, wings(spread=16, lift=-8, tip=10),
        torso={"loc": (0.03, 0.10, -0.10), "rot": [("X", -8), ("Z", -6), ("Y", -6)]},
        chest={"rot": [("X", -14), ("Z", 4), ("Y", -6)]},
        head={"rot": [("X", -22), ("Z", 2), ("Y", 8)]},
        hand_ik__L=glaive_l((0.36, -0.12, 1.18), (0.80, -0.40, -0.20), (0.0, -0.6, 0.8)),
        hand_ik__R=glaive_r((-0.42, -0.02, 1.16), (-0.80, -0.30, -0.30), (0.0, -0.6, 0.8)),
        foot_ik__R=foot(0.03, 0.15, 0, yaw=-22),
    )
    anim.action("hit", frames(0.35), [(0, s), (3, flinch), (10, s)])

    # death: stagger, sink to the knees, topple forward onto the chest; wings fold over the back,
    # the glaives fall from the hands onto the ground (1.2 s, hold the last frame)
    stagger = pose_with(
        s, wings(spread=18, lift=-6, tip=10),
        torso={"loc": (0.02, 0.06, -0.14), "rot": [("X", -10), ("Z", -6)]},
        chest={"rot": [("X", -12), ("Z", 4)]},
        head={"rot": [("X", -24), ("Z", 6)]},
        hand_ik__L=glaive_l((0.42, -0.04, 1.00), (0.80, -0.10, -0.55), (0.0, -0.6, 0.8)),
        hand_ik__R=glaive_r((-0.44, -0.02, 0.98), (-0.80, -0.10, -0.55), (0.0, -0.6, 0.8)),
    )
    kneel = pose_with(
        s, wings(spread=-4, lift=6, tip=-6),
        torso={"loc": (0.0, 0.04, -0.46), "rot": [("X", 14), ("Z", -4)]},
        chest={"rot": [("X", 16), ("Z", 0)]},
        head={"rot": [("X", 26), ("Z", 4)]},
        hand_ik__L=glaive_l((0.40, -0.14, 0.62), (0.70, -0.30, -0.65), (0.0, -0.7, 0.7)),
        hand_ik__R=glaive_r((-0.40, -0.14, 0.60), (-0.70, -0.30, -0.65), (0.0, -0.7, 0.7)),
        foot_ik__L=foot(-0.04, 0.34, 0.04, yaw=4, pitch=60),
        foot_ik__R=foot(0.04, 0.38, 0.04, yaw=-6, pitch=60),
    )
    lying = pose_with(
        s, wings(spread=-10, lift=-8, tip=-10),
        torso={"loc": (0.0, 0.07, 0.0), "rot": [("X", 6), ("Z", 0)]},
        hips={"rot": [("Z", 0)]},
        chest={"rot": [("X", 4), ("Z", 0)]},
        head={"rot": [("X", 10), ("Z", 55)]},
        hand_ik__L=glaive_l((0.46, -0.03, 1.22), (0.75, 0.0, -0.66), (0.0, -1.0, 0.0)),
        hand_ik__R=glaive_r((-0.46, -0.03, 1.18), (-0.75, 0.0, -0.66), (0.0, -1.0, 0.0)),
        foot_ik__L=foot(-0.03, 0.07, 0.0, yaw=4, pitch=-45),
        foot_ik__R=foot(0.03, 0.07, 0.0, yaw=-8, pitch=-45),
    )
    pivot = (0, -0.10, 0.0)          # where the knees touch the ground
    anim.action("death", 36, [
        (0, s), (5, stagger), (12, kneel),
        (16, merged(kneel, root=turn_about(pivot, [("X", 25)]))),
        (20, merged(lying, root=turn_about(pivot, [("X", 64)]))),
        (24, merged(lying, root=turn_about(pivot, [("X", 92)]))),
        (27, merged(lying, root=turn_about(pivot, [("X", 88)]))),
        (30, merged(lying, root=turn_about(pivot, [("X", 90)]))),
        (36, merged(lying, root=turn_about(pivot, [("X", 90)]))),
    ])
    drop_glaives(anim, "death", start=19, land=24, end=36)

    # drink: the right fist comes up to the mouth knuckles up, the elbow low in front of the
    # chest, so the crescent stands in front of and above the face; head tips back (0.8 s)
    sip = pose_with(
        s, wings(spread=2),
        torso={"loc": (0, 0.0, -0.05), "rot": [("X", -2), ("Z", -6)]},
        chest={"rot": [("X", -6), ("Z", -2)]},
        head={"rot": [("X", -16), ("Z", 4)]},
        hand_ik__R=gr((-0.06, -0.27, 1.60), (-0.10, -0.25, 0.96), (1.0, 0.0, 0.1)),
        hand_ik__L=glaive_l((0.40, -0.16, 1.02), (0.85, -0.30, -0.42), (0.0, -0.6, 0.8)),
    )
    gulp = pose_with(sip, None, head={"rot": [("X", -26), ("Z", 4)]},
                     hand_ik__R=gr((-0.06, -0.25, 1.64), (-0.10, -0.15, 0.98), (1.0, 0.0, 0.1)))
    anim.action("drink", 24, [(0, s), (7, sip), (16, gulp), (24, s)])


HAND_AXES = {}


def drop_glaives(anim, clip, start, land, end):
    """Key both glaive bones so they leave the hands at `start` and lie flat on the ground beside
    them from `land` on (armature-space targets, converted per frame to the bones' local space)."""
    rig = anim.rig
    close = anim.edit(clip)
    scene = bpy.context.scene
    final = {}
    scene.frame_set(end)
    for side in ("L", "R"):
        pb = rig.pose.bones[f"glaive.{side}"]
        hand = rig.pose.bones[f"hand.{side}"]
        m = hand.matrix @ hand.bone.matrix_local.inverted() @ pb.bone.matrix_local
        loc = m.to_translation()
        sx = 1.0 if side == "L" else -1.0
        out = Vector((sx * 0.9, -0.2, 0.0)).normalized()
        # bone axes: y = blade direction, z = blade normal (up), x = y x z
        rot = Matrix((out.cross(Z), out, Z)).transposed().to_4x4()
        target = Matrix.Translation(Vector((loc.x + sx * 0.06, loc.y - 0.05, 0.022))) @ rot
        final[side] = target
    for f in range(start, end + 1):
        scene.frame_set(f)
        for side in ("L", "R"):
            pb = rig.pose.bones[f"glaive.{side}"]
            if f == start:              # still in the hand
                pb.location, pb.rotation_quaternion = (0, 0, 0), (1, 0, 0, 0)
            else:
                hand = rig.pose.bones[f"hand.{side}"]
                in_hand = hand.matrix @ hand.bone.matrix_local.inverted() @ pb.bone.matrix_local
                target = final[side]
                t = min(1.0, (f - start) / (land - start))
                if t < 1.0:
                    fall = t * t                            # accelerates towards the ground
                    loc = in_hand.to_translation().lerp(target.to_translation(), fall)
                    q = in_hand.to_quaternion().slerp(target.to_quaternion(), smoothstep(0.0, 1.0, t))
                    m = Matrix.Translation(loc) @ q.to_matrix().to_4x4()
                else:
                    m = target
                pb.matrix = m
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)
    close()


# --- render ---------------------------------------------------------------------------------

def setup_stage():
    """The game's cave mood: night-blue world, dark wet rock, warm torch key, turquoise rim."""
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
    ground.data.materials.append(common.make_pbr_material("StageRock", "Rock020", tint=(0.22, 0.28, 0.36)))
    for lp in ground.data.uv_layers.active.data:
        lp.uv = (lp.uv[0] * 12, lp.uv[1] * 12)
    stage = [ground]
    for name, loc, color, power, size in (("Key", (-2.6, -2.8, 3.0), TORCH, 300, 1.2),
                                          ("Rim", (2.4, 2.8, 2.6), TURQUOISE, 420, 1.5),
                                          ("Back", (-1.8, 3.2, 3.4), TORCH, 160, 1.5),
                                          ("Fill", (3.0, -3.0, 2.6), ICE, 80, 3.0)):
        data = bpy.data.lights.new(name, "AREA")
        data.color, data.energy, data.size = hex_lin(color)[:3], power, size
        ob = bpy.data.objects.new(name, data)
        ob.location = loc
        ob.rotation_euler = (Vector((0, 0, 1.1)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        bpy.context.scene.collection.objects.link(ob)
        stage.append(ob)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    stage.append(cam)
    text = bpy.data.curves.new("Label", "FONT")
    label = bpy.data.objects.new("Label", text)
    tmat = bpy.data.materials.new("LabelMat")
    tmat.use_nodes = True
    nt = tmat.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = (0.9, 0.9, 0.9, 1)
    nt.links.new(emit.outputs["Emission"], nt.nodes["Material Output"].inputs["Surface"])
    text.materials.append(tmat)
    label.visible_shadow = False
    label.parent = cam
    scene.collection.objects.link(label)
    stage.append(label)
    return stage


VIEWS = {     # direction from the target to the camera, look-at height, distance
    "front": (Vector((0.0, -1.0, 0.16)), 1.05, 4.5),
    "three_quarter": (Vector((-0.75, -0.75, 0.20)), 1.05, 4.5),
    "side": (Vector((-1.0, 0.0, 0.14)), 1.05, 4.5),
    "back": (Vector((0.0, 1.0, 0.16)), 1.05, 4.5),
    "game": (Vector((0.12, 1.0, 0.68)), 0.9, 5.2),       # like the follow camera, behind and above
    "game_far": (Vector((0.12, 1.0, 0.95)), 0.9, 10.0),
    "top": (Vector((0.05, 0.3, 1.0)), 0.6, 6.0),
    "front_high": (Vector((-0.3, -1.0, 0.6)), 0.9, 5.4),
    "close_front": (Vector((-0.25, -1.0, 0.12)), 1.25, 2.6),
    "close_back": (Vector((0.2, 1.0, 0.25)), 1.25, 2.6),
    "face": (Vector((-0.35, -1.0, 0.05)), 1.72, 1.1),
    "hand": (Vector((-0.6, -0.8, 0.5)), 1.0, 1.4),
}


def place_camera(view, centre=Vector((0, 0, 0)), text=""):
    scene = bpy.context.scene
    cam = scene.camera
    direction, height, dist = VIEWS[view]
    target = Vector((centre.x, centre.y, height + centre.z))
    cam.location = target + direction.normalized() * dist
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 50
    label = bpy.data.objects["Label"]
    res = scene.render
    half_h = 0.5 * 36 / cam.data.lens
    half_w = half_h * res.resolution_x / res.resolution_y if res.resolution_x < res.resolution_y else half_h
    if res.resolution_x >= res.resolution_y:
        half_h = half_w * res.resolution_y / res.resolution_x
    label.data.body = text
    label.data.size = half_h * 0.07
    label.location = (-half_w * 0.92, half_h * 0.84, -1.0)


def srgb(lin):
    lin = np.clip(lin, 0.0, 1.0)
    return np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(lin, 1 / 2.4) - 0.055)


def blur(img, radius):
    """Three box blurs ~ a gaussian, separable, on an (h, w, c) float image."""
    out = img
    for _ in range(3):
        for axis in (0, 1):
            pad = [(0, 0)] * 3
            pad[axis] = (radius + 1, radius)
            c = np.cumsum(np.pad(out, pad, mode="edge"), axis=axis)
            n = out.shape[axis]
            hi = np.take(c, np.arange(2 * radius + 1, 2 * radius + 1 + n), axis=axis)
            lo = np.take(c, np.arange(0, n), axis=axis)
            out = (hi - lo) / (2 * radius + 1)
    return out


def render(path, view, *, samples=64, size=(600, 860), text="", centre=Vector((0, 0, 0)), bloom=True):
    """Cycles render; with bloom the HDR result gets the game's bloom (threshold 1.0) before sRGB."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Standard"
    place_camera(view, centre, text)
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    exr = Path(path).with_suffix(".exr")
    scene.render.image_settings.file_format = "OPEN_EXR"
    scene.render.filepath = str(exr)
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(str(exr))
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    exr.unlink()
    px = px.reshape(h, w, 4)
    rgb = px[..., :3]
    if bloom:
        bright = np.clip(rgb - 1.0, 0.0, 4.0)
        glow = blur(bright, max(2, w // 120)) * 0.9 + blur(bright, max(4, w // 40)) * 0.6
        rgb = rgb + glow
    px[..., :3] = srgb(rgb)
    px[..., 3] = 1.0
    save_png(px, path)
    print(f"[hunter] render {path}")
    return px


def save_png(px, path):
    h, w = px.shape[:2]
    img = bpy.data.images.new(Path(path).stem, w, h)
    img.pixels.foreach_set(px.astype(np.float32).ravel())
    img.filepath_raw, img.file_format = str(path), "PNG"
    img.save()
    bpy.data.images.remove(img)


def compose(cells, cols, path, gap=6):
    h, w = cells[0].shape[:2]
    rows = -(-len(cells) // cols)
    H, W = rows * h + (rows + 1) * gap, cols * w + (cols + 1) * gap
    sheet = np.zeros((H, W, 4), dtype=np.float32)
    sheet[..., :3], sheet[..., 3] = 0.012, 1.0
    for i, px in enumerate(cells):
        r, c = divmod(i, cols)
        y0 = H - (r + 1) * (h + gap)            # Blender images start at the bottom row
        x0 = gap + c * (w + gap)
        sheet[y0:y0 + h, x0:x0 + w] = px
    save_png(sheet, path)
    print(f"[hunter] sheet {path}")


def turnaround(path, anim, samples):
    anim.show("idle", 0)
    cells = []
    for view, title in (("front", "front"), ("three_quarter", "3/4"), ("side", "side"), ("back", "back")):
        cells.append(render(Path(path).with_name(f"_turn_{view}.png"), view, samples=samples, size=(560, 860),
                            text=f"Jaegerin - {title}"))
        Path(path).with_name(f"_turn_{view}.png").unlink()
    compose(cells, 4, path)


def preview(anim, items, views, out, samples=20, cols=None):
    """Debug sheet: items "clip:frame" (frame may be fractional), one cell per item and view."""
    cells = []
    work = Path(tempfile.mkdtemp(prefix="hunter_prev_"))
    for item in items:
        name, frame_no = item.split(":")
        f = float(frame_no)
        anim.show(name, math.floor(f))
        if f != math.floor(f):
            bpy.context.scene.frame_set(math.floor(f), subframe=f - math.floor(f))
        root = anim.rig.pose.bones["torso"]
        centre = anim.rig.matrix_world @ root.head
        centre = Vector((centre.x, centre.y, 0.0))
        for view in views:
            cells.append(render(work / f"{name}_{frame_no}_{view}.png", view, samples=samples, size=(420, 520),
                                text=f"{name} f{frame_no} {view}", centre=centre))
    compose(cells, cols or min(len(cells), 6), out)


# --- main -----------------------------------------------------------------------------------

def build(work):
    common.reset_scene()
    bpy.context.scene.render.fps = FPS
    base = human_base.build_human_base("demon_hunter", max_tris=7000)
    print(f"[hunter] body path: {base.source} (MakeHuman base mesh generated headless by MPFB)")
    guardian.remove_hands(base)
    rig = human_base.build_rig(base, name="DemonHunterRig")
    human_base.skin_to_rig(base.mesh, rig)
    materials = make_materials(work)
    uv_layers = base.mesh.data.uv_layers
    for layer in list(uv_layers)[1:]:
        uv_layers.remove(layer)
    uv_layers[0].name = "UVMap"
    bm = bmesh.new()
    bm.from_mesh(base.mesh.data)
    box_uv(bm, 4.0)
    bm.to_mesh(base.mesh.data)
    bm.free()
    layout = wing_layout(base)
    parts, zones, fists = build_character(base, materials, layout)     # measured on the bare body
    add_bones(rig, layout, fists)
    for name in ("glaive.L", "glaive.R", "wing.L", "wing.R", "wing.L.001", "wing.R.001"):
        base.mesh.vertex_groups.new(name=name)      # (empty) so rigid parts may name the new bones
    guardian.skin_parts(base.mesh, parts)
    dress(base, materials, zones)
    for ob in parts.weighted:
        parts.items.append((ob, None, None))
    mesh = guardian.join_character(base.mesh, parts, rig, "DemonHunter")
    mesh.data.color_attributes.active_color = mesh.data.color_attributes[COLOR_LAYER]
    mesh.data.color_attributes.render_color_index = mesh.data.color_attributes.find(COLOR_LAYER)
    print(f"[hunter] mesh: {human_base.count_tris(mesh)} tris, {len(mesh.data.materials)} materials "
          f"({', '.join(m.name for m in mesh.data.materials)}), {len(mesh.vertex_groups)} vertex groups")
    anim = HunterAnimator(rig, base)
    make_animations(anim)
    return base, rig, mesh, anim


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--no-export", action="store_true", help="skip GLB export and the turnaround")
    ap.add_argument("--preview", default="", help="debug sheet, e.g. idle:0,attack_1:4")
    ap.add_argument("--preview-views", default="game,front")
    ap.add_argument("--preview-out", default=None)
    ap.add_argument("--preview-cols", type=int, default=None)
    ap.add_argument("--render-samples", type=int, default=128)
    ap.add_argument("--turnaround-only", action="store_true")
    ap.add_argument("--work-dir", default=None, help="keep intermediate files here (default: temp dir)")
    args = ap.parse_args()
    work = Path(args.work_dir or tempfile.mkdtemp(prefix="hunter_"))
    work.mkdir(parents=True, exist_ok=True)

    base, rig, mesh, anim = build(work)
    stage = setup_stage()
    if args.preview:
        preview(anim, args.preview.split(","), args.preview_views.split(","),
                Path(args.preview_out or work / "preview.png"), cols=args.preview_cols)
    if args.turnaround_only:
        turnaround(OUT_TURNAROUND, anim, args.render_samples)
    if not args.no_export:
        turnaround(OUT_TURNAROUND, anim, args.render_samples)
        for ob in stage:
            ob.hide_set(True)
        raw = work / "hero_demon_hunter_raw.glb"
        guardian.export(mesh, rig, anim, raw, EVENTS)
        guardian.compress(raw, OUT_GLB)
        print(f"[hunter] wrote {OUT_GLB} ({OUT_GLB.stat().st_size / 1e6:.2f} MB)")


if __name__ == "__main__":
    main()
