"""Build the two look-dev enemies of the Versunkene Grotte:
src/assets/models/enemy_crab.glb (crab creature) and src/assets/models/enemy_thug.glb (smuggler thug).

Run:  .venv/bin/python -u tools/blender/build_enemies_lookdev.py
      .venv/bin/python -u tools/blender/build_enemies_lookdev.py --only crab --no-export \
          --preview attack:12,walk:6 --preview-dir /tmp/e

CONVENTIONS FOR THE GAME (Task 7) - the same as the hero's
-----------------------------------------------------------
* Each file holds one skinned mesh on one armature; underside / feet on y = 0, origin on the
  ground under the body, facing glTF +Z. Animations are separate glTF animations (30 fps, sampled,
  in place). three.js' GLTFLoader strips the dots from bone names (`claw.R` -> `clawR`).
* Crab `Crab` on `CrabRig` (3 primitives: CrabShell, CrabBelly, CrabGlow; about 1 m high, 2 m leg
  span). Script-built FK chains, 25 bones: `body` (root), `leg1..4_upper.L/R` + `leg1..4_lower.L/R`
  (1 = front pair), `claw_arm.L/R` > `claw_fore.L/R` > `claw.L/R` (pincer) > `claw_finger.L/R`
  (movable finger). The big right pincer `claw.R` is the attacking claw.
  Animations: `idle` 2.0 s loop, `walk` 0.8 s loop, `attack` 0.8 s (the right claw snaps shut at
  0.35 s), `hit` 0.35 s, `death` 1.2 s (legs splay, the shell drops to the sand; hold the last
  frame).
* Thug `Thug` on `ThugRig` (4 primitives: ThugSkin, ThugCloth, ThugLeather, ThugWood; 1.8 m).
  Rigify deform bones as for the hero (`spine` .. `spine.006`, `hand.R`, ...); the club is part of
  the mesh and rigid on `hand.R`. The cloth primitive carries vertex colours (COLOR_0) that tint
  one fabric texture into shirt, trousers and headscarf.
  Animations: `idle` 2.0 s loop, `walk` 1.0 s loop, `attack` 0.8 s (the club lands at 0.35 s),
  `hit` 0.35 s, `death` 1.2 s (falls on his back; hold the last frame).
* Both: `attack` carries glTF extras {"events": {"impact": 0.35}} (other clips {"events": {}}),
  written by build_guardian.export() from EVENTS below.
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
import build_guardian as guardian  # noqa: E402  (shared parts list, skinning, export chain)
import common  # noqa: E402
import human_base  # noqa: E402
from mesh_kit import (X, Y, Z, Animator, box, box_uv, ellipsoid, frame, hand_axes,  # noqa: E402
                      hex_lin, loft, ring)

ROOT = common.ROOT
ASSET_DIR = ROOT / "src" / "assets" / "models"
RENDER_DIR = ROOT / "docs" / "lookdev"

NIGHT, TORCH, TURQUOISE, ICE = "#0A0F1C", "#F0A24A", "#3FD6C1", "#9FD3FF"
FPS = 30
# glTF animation name -> extras.events in seconds (same for both enemies; written after export)
EVENTS = {"attack": {"impact": 0.35}}


# --- shared: stage, render, export ----------------------------------------------------------

def setup_stage():
    """Dark wet ground; torch key from the front left, turquoise rim from behind, cool fill."""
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
    for name, loc, target, color, power, size in (
            ("Key", (2.4, -3.0, 2.8), (0, 0, 0.8), TORCH, 260, 1.2),
            ("Rim", (-2.2, 2.8, 2.4), (0, 0, 0.9), TURQUOISE, 300, 1.5),
            ("Fill", (-3.2, -2.6, 2.6), (0, 0, 0.8), ICE, 70, 3.0)):
        data = bpy.data.lights.new(name, "AREA")
        data.color, data.energy, data.size = hex_lin(color)[:3], power, size
        ob = bpy.data.objects.new(name, data)
        ob.location = loc
        ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(ob)
        stage.append(ob)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    stage.append(cam)
    return stage


def render(path, pos, target, *, lens=50, samples=96, size=(1000, 1000)):
    scene = bpy.context.scene
    cam = scene.camera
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
    print(f"[enemies] render {path}")


def finish(tag, mesh, rig, anim, views, args, work, size=(1000, 1000)):
    """Preview renders, control render, export and compression of one enemy."""
    print(f"[{tag}] mesh: {human_base.count_tris(mesh)} tris, {len(mesh.data.materials)} materials, "
          f"{len(mesh.vertex_groups)} vertex groups, {len(rig.data.bones)} bones")
    stage = setup_stage()
    if args.preview:
        out_dir = Path(args.preview_dir or work)
        for item in args.preview.split(","):
            name, frame_no = item.split(":")
            anim.show(name, int(frame_no))
            for view in args.preview_views.split(","):
                pos, target = views[view]
                render(out_dir / f"{tag}_{name}_{int(frame_no):02d}_{view}.png", pos, target,
                       samples=20, size=(size[0] * 14 // 25, size[1] * 14 // 25))
    if not args.no_export:
        anim.show("idle", 0)
        render(RENDER_DIR / f"blender_{tag}.png", *views["front"], samples=args.render_samples, size=size)
        for ob in stage:
            ob.hide_set(True)
        raw = work / f"enemy_{tag}_raw.glb"
        out = ASSET_DIR / f"enemy_{tag}.glb"
        guardian.export(mesh, rig, anim, raw, EVENTS)
        guardian.compress(raw, out)
        print(f"[{tag}] wrote {out} ({out.stat().st_size / 1e6:.2f} MB)")


def glow_material(name, color, strength):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True    # as common.make_pbr_material; needed up to Blender 5.x
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*(c * 0.4 for c in hex_lin(color)[:3]), 1.0)
    bsdf.inputs["Emission Color"].default_value = hex_lin(color)
    bsdf.inputs["Emission Strength"].default_value = strength
    bsdf.inputs["Roughness"].default_value = 0.3
    return mat


def tube(bm, a, b, profile, *, flat=1.0, sides=8, caps=(False, False), up=None):
    """Tapered limb from a to b: profile = [(fraction, radius)], flat squashes the second axis."""
    d = b - a
    if up is None:
        u, v = frame(d)
    else:
        u = d.cross(up).normalized()
        v = u.cross(d).normalized()
    return loft(bm, [ring(a + d * t, u, v, r, r * flat, sides) for t, r in profile], caps=caps)


def spike(bm, base, direction, length, radius, sides=5):
    u, v = frame(direction)
    tip = base + direction.normalized() * length
    loft(bm, [ring(base, u, v, radius, radius, sides), ring(tip, u, v, radius * 0.06, radius * 0.06, sides)],
         caps=(False, True), smooth=False)


# --- crab -----------------------------------------------------------------------------------

CRAB_C = Vector((0, 0.02, 0.54))        # centre of the carapace
CRAB_R = (0.60, 0.46, 0.34)             # carapace half width, half depth, dome height
CRAB_LEGS = ((-40, 0.92), (-13, 1.0), (14, 1.0), (40, 0.90))    # yaw from the side axis, size
CLAW_SCALE = {"L": 1.0, "R": 1.32}      # the right pincer is the big crusher


def shell_point(az, lat, belly=False):
    """Point and outward normal of the carapace (az 0 = +X, -90 = front; lat 0 = rim, 90 = top)."""
    a, la = math.radians(az), math.radians(lat)
    ca, sa = math.cos(a), math.sin(a)
    e = 2 / 2.4
    rx, ry, rz = CRAB_R
    if belly:
        rz = 0.22
    x = rx * math.copysign(abs(ca) ** e, ca) * (1 + 0.16 * max(0.0, -sa))   # broad front
    y = ry * math.copysign(abs(sa) ** e, sa) * (0.88 if sa < 0 else 1.0)
    r = math.cos(la)
    p = CRAB_C + Vector((x * r, y * r, rz * math.sin(la)))
    n = Vector((x * r / rx ** 2, y * r / ry ** 2, math.sin(la) / rz)).normalized()
    return p, n


def crab_layout():
    """Joint positions of the crab's limbs in armature space (X = its left, -Y = forward)."""
    legs, claws = {}, {}
    for side, sx in (("L", 1.0), ("R", -1.0)):
        for i, (yaw, size) in enumerate(CRAB_LEGS):
            a = math.radians(yaw)
            d = Vector((sx * math.cos(a), math.sin(a), 0))
            hip = CRAB_C + Vector((d.x * 0.42, d.y * 0.31, -0.08))
            knee = hip + d * (0.36 * size) + Z * (0.27 * size)
            tip = Vector((hip.x + d.x * 0.64 * size, hip.y + d.y * 0.64 * size, 0.0))
            legs[f"leg{i + 1}", side] = (hip, knee, tip)
        s = CLAW_SCALE[side]
        shoulder = CRAB_C + Vector((sx * 0.34, -0.28, -0.04))
        elbow = shoulder + Vector((sx * 0.27, -0.13, 0.06)) * (0.9 + 0.1 * s)
        wrist = elbow + Vector((-sx * 0.05, -0.24, 0.13)) * (0.9 + 0.1 * s)
        p = Vector((-sx * 0.22, -0.86, 0.30)).normalized()        # pincer direction
        u = p.cross(Z).normalized()                                # hinge axis
        v = u.cross(p).normalized()                                # "up" of the pincer
        length = 0.44 * s
        hinge = wrist + p * (0.50 * length) + v * (0.055 * s)
        claws[side] = {"shoulder": shoulder, "elbow": elbow, "wrist": wrist, "p": p, "u": u, "v": v,
                       "length": length, "hinge": hinge, "s": s, "palm_end": wrist + p * (0.56 * length)}
    return legs, claws


def build_crab_rig(legs, claws):
    arm = bpy.data.armatures.new("CrabRig")
    rig = bpy.data.objects.new("CrabRig", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.edit_bones

    def bone(name, head, tail, parent, connect=False):
        b = eb.new(name)
        b.head, b.tail = head, tail
        b.parent = eb[parent] if parent else None
        b.use_connect = connect
        return b

    bone("body", CRAB_C - Z * 0.12, CRAB_C + Z * 0.10, None)
    for (leg, side), (hip, knee, tip) in legs.items():
        bone(f"{leg}_upper.{side}", hip, knee, "body")
        bone(f"{leg}_lower.{side}", knee, tip, f"{leg}_upper.{side}", connect=True)
    for side, c in claws.items():
        bone(f"claw_arm.{side}", c["shoulder"], c["elbow"], "body")
        bone(f"claw_fore.{side}", c["elbow"], c["wrist"], f"claw_arm.{side}", connect=True)
        bone(f"claw.{side}", c["wrist"], c["palm_end"], f"claw_fore.{side}", connect=True)
        bone(f"claw_finger.{side}", c["hinge"], c["hinge"] + c["p"] * (0.5 * c["length"]), f"claw.{side}")
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def crab_materials():
    shell = common.make_pbr_material("CrabShell", "Rock020", tint=(0.34, 0.13, 0.22))
    belly = common.make_pbr_material("CrabBelly", "Rock020", tint=(0.80, 0.52, 0.42))
    for mat, roughness in ((shell, 0.2), (belly, 0.38)):       # wet: constant low roughness
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        for link in list(bsdf.inputs["Roughness"].links):
            mat.node_tree.nodes.remove(link.from_node)
        bsdf.inputs["Roughness"].default_value = roughness
        nmap = bsdf.inputs["Normal"].links[0].from_node
        nmap.inputs["Strength"].default_value = 0.7
    mats = {"shell": shell, "belly": belly, "glow": glow_material("CrabGlow", TURQUOISE, 3.0)}
    for mat in mats.values():
        mat.use_backface_culling = True
    return mats


def build_crab_body(parts):
    rigid = {"body": 1.0}
    n = 28
    az = [360.0 * i / n for i in range(n)]

    bm = bmesh.new()        # carapace dome with a toothed rim
    rings = []
    for lat in (-16, 0, 13, 30, 50, 68, 82):
        row = []
        for i, a in enumerate(az):
            p, nrm = shell_point(a, max(lat, 0))
            if lat < 0:                              # lip curling under the rim
                p = CRAB_C + (p - CRAB_C) * 0.93 - Z * 0.045
            elif lat == 0 and i % 2 == 1:            # rim teeth, longer towards the front
                front = max(0.0, -math.sin(math.radians(a)))
                p = p + Vector((nrm.x, nrm.y, 0)).normalized() * (0.025 + 0.045 * front) - Z * 0.012
            row.append(p)
        rings.append(row)
    loft(bm, rings, caps=(False, True))
    parts.add("Carapace", bm, "shell", rigid=rigid, uv_scale=1.6, outward_from=CRAB_C)

    bm = bmesh.new()        # underside
    rings = []
    for lat in (-84, -62, -38, -14):
        rings.append([CRAB_C + (shell_point(a, lat, belly=True)[0] - CRAB_C) * 0.95 for a in az])
    loft(bm, rings, caps=(True, False))
    parts.add("Belly", bm, "belly", rigid=rigid, uv_scale=1.6, outward_from=CRAB_C)

    bm = bmesh.new()        # spikes: a ridge down the back and two flanking rows
    for a, lat, h in ((90, 62, 0.11), (90, 36, 0.14), (90, 12, 0.10), (-90, 58, 0.07),
                      (38, 44, 0.10), (142, 44, 0.10), (20, 18, 0.09), (160, 18, 0.09),
                      (-35, 40, 0.08), (-145, 40, 0.08), (62, 20, 0.08), (118, 20, 0.08)):
        p, nrm = shell_point(a, lat)
        spike(bm, p - nrm * 0.01, nrm + Z * 0.25, h, 0.034)
    parts.add("Spikes", bm, "shell", rigid=rigid, uv_scale=3.0, outward_from=CRAB_C)

    bm = bmesh.new()        # glowing spots (mirrored pairs), eyes
    for a, lat, r in ((-58, 30, 0.036), (-22, 46, 0.048), (22, 58, 0.040), (58, 34, 0.052),
                      (8, 28, 0.030), (-40, 62, 0.028), (72, 60, 0.030), (40, 16, 0.026),
                      (-8, 12, 0.024), (-70, 12, 0.022)):
        for mirror in (a, 180 - a):
            p, nrm = shell_point(mirror, lat)
            u, v = frame(nrm)
            ellipsoid(bm, p - nrm * 0.004, u, v, nrm, (r, r, 0.016), segs=8, lats=(10, 45, 80))
    eye_tips = []
    for sx in (1.0, -1.0):
        base, _ = shell_point(-90 + sx * 22, 26)
        tip = base + Vector((sx * 0.05, -0.10, 0.17))
        eye_tips.append((base, tip))
        ellipsoid(bm, tip, X, Y, Z, (0.036, 0.036, 0.040), segs=8, lats=(-80, -35, 0, 35, 80))
    parts.add("Glow", bm, "glow", rigid=rigid, outward_from=None)

    bm = bmesh.new()        # eye stalks and mouth parts
    for base, tip in eye_tips:
        tube(bm, base - Z * 0.02, tip, ((0, 0.030), (0.6, 0.020), (0.95, 0.026)), sides=6)
    parts.add("EyeStalks", bm, "shell", rigid=rigid, uv_scale=3.0)
    bm = bmesh.new()
    for x in (-0.11, -0.04, 0.04, 0.11):
        top, _ = shell_point(-90 + x * 160, -1)
        spike(bm, top + Vector((0, 0.05, -0.03)), Vector((-x * 0.6, -0.25, -1)), 0.13 - abs(x) * 0.3, 0.030, sides=4)
    parts.add("Mouth", bm, "belly", rigid=rigid, uv_scale=3.0)


def build_crab_legs(parts, legs):
    for (leg, side), (hip, knee, tip) in legs.items():
        upper, lower = f"{leg}_upper.{side}", f"{leg}_lower.{side}"
        d = (knee - hip).normalized()
        bm = bmesh.new()
        tube(bm, hip - d * 0.06, knee, ((0, 0.060), (0.25, 0.090), (0.6, 0.080), (1.0, 0.056)),
             flat=0.72, up=Z, caps=(True, False))
        out = Vector((d.x, d.y, 0)).normalized()
        for t in (0.35, 0.7):                       # thorns on the upper segment
            spike(bm, hip.lerp(knee, t) + Z * 0.03, Z * 0.8 + out * 0.5, 0.075, 0.022, sides=4)
        parts.add(f"{leg}Upper{side}", bm, "shell", rigid={upper: 1.0}, uv_scale=3.0)
        bm = bmesh.new()
        ellipsoid(bm, knee, X, Y, Z, (0.068, 0.068, 0.068), segs=8, lats=(-80, -30, 30, 80))
        parts.add(f"{leg}Knee{side}", bm, "belly", rigid={upper: 0.5, lower: 0.5}, uv_scale=3.0)
        bm = bmesh.new()
        tube(bm, knee, tip, ((0, 0.056), (0.2, 0.074), (0.55, 0.050), (0.9, 0.018), (1.0, 0.004)),
             flat=0.7, up=out, caps=(False, True))
        parts.add(f"{leg}Lower{side}", bm, "shell", rigid={lower: 1.0}, uv_scale=3.0)


def build_crab_claws(parts, claws):
    for side, c in claws.items():
        s, p, u, v, length = c["s"], c["p"], c["u"], c["v"], c["length"]
        shoulder, elbow, wrist, hinge = c["shoulder"], c["elbow"], c["wrist"], c["hinge"]
        arm, fore, palm, finger = (f"{n}.{side}" for n in ("claw_arm", "claw_fore", "claw", "claw_finger"))

        bm = bmesh.new()
        tube(bm, shoulder - (elbow - shoulder).normalized() * 0.06, elbow,
             ((0, 0.055), (0.4, 0.075 * s), (1.0, 0.058 * s)), flat=0.8, up=Z, caps=(True, False))
        parts.add(f"ClawArm{side}", bm, "shell", rigid={arm: 1.0}, uv_scale=3.0)
        bm = bmesh.new()
        tube(bm, elbow, wrist, ((0, 0.058 * s), (0.5, 0.078 * s), (1.0, 0.060 * s)), flat=0.85, up=Z)
        parts.add(f"ClawFore{side}", bm, "shell", rigid={fore: 1.0}, uv_scale=3.0)
        bm = bmesh.new()
        ellipsoid(bm, elbow, X, Y, Z, (0.066 * s,) * 3, segs=8, lats=(-80, -30, 30, 80))
        ellipsoid(bm, wrist, X, Y, Z, (0.064 * s,) * 3, segs=8, lats=(-80, -30, 30, 80))
        parts.add(f"ClawJoints{side}", bm, "belly", rigid={fore: 1.0}, uv_scale=3.0)

        # pincer: fat palm that runs out into the fixed lower finger
        bm = bmesh.new()
        spine = [(0.00, 0.000, 0.050, 0.060), (0.10, 0.004, 0.078, 0.105), (0.30, 0.008, 0.092, 0.135),
                 (0.50, 0.000, 0.086, 0.125), (0.60, -0.030, 0.066, 0.078), (0.76, -0.040, 0.046, 0.050),
                 (0.90, -0.028, 0.028, 0.032), (1.00, 0.000, 0.004, 0.005)]
        loft(bm, [ring(wrist + p * (t * length) + v * (dv * s), u, v, ru * s, rv * s, 10)
                  for t, dv, ru, rv in spine], caps=(True, True))
        for t in (0.66, 0.78, 0.88):                # teeth on the cutting edge
            spike(bm, wrist + p * (t * length) + v * ((-0.026 + (t - 0.66) * 0.09) * s), v, 0.034 * s, 0.016 * s,
                  sides=4)
        parts.add(f"Pincer{side}", bm, "shell", rigid={palm: 1.0}, uv_scale=2.4)

        # movable finger, drawn open by 24 degrees in the rest pose
        rot = Matrix.Rotation(math.radians(24 if u.cross(p).dot(v) > 0 else -24), 3, u)
        f, fv = rot @ p, rot @ v
        flen = 0.52 * length
        bm = bmesh.new()
        curve = [(-0.08, 0.000, 0.040, 0.046), (0.15, 0.012, 0.050, 0.060), (0.45, 0.012, 0.042, 0.050),
                 (0.75, -0.004, 0.028, 0.032), (0.92, -0.030, 0.016, 0.018), (1.00, -0.052, 0.004, 0.004)]
        loft(bm, [ring(hinge + f * (t * flen) + fv * (dv * s), u, fv, ru * s, rv * s, 10)
                  for t, dv, ru, rv in curve], caps=(True, True))
        for t in (0.35, 0.55, 0.72):
            spike(bm, hinge + f * (t * flen) - fv * (0.030 * s), -fv, 0.030 * s, 0.015 * s, sides=4)
        parts.add(f"Finger{side}", bm, "shell", rigid={finger: 1.0}, uv_scale=2.4)

        bm = bmesh.new()        # a glowing spot on the outside of each pincer
        outer = u if u.x * (1 if side == "L" else -1) > 0 else -u
        centre = wrist + p * (0.30 * length) + v * (0.02 * s)
        a, b = frame(outer)
        ellipsoid(bm, centre + outer * (0.082 * s), a, b, outer, (0.040 * s, 0.040 * s, 0.016), segs=8,
                  lats=(10, 45, 80))
        parts.add(f"ClawGlow{side}", bm, "glow", rigid={palm: 1.0})


def skin_rigid(parts, rig):
    """Join rigid parts into one mesh bound to rig (each part carries fixed bone weights)."""
    for ob, rigid, _ in parts.items:
        for bone_name, w in rigid.items():
            if bone_name not in rig.data.bones:
                raise KeyError(f"{ob.name}: unknown bone {bone_name}")
            ob.vertex_groups.new(name=bone_name).add(range(len(ob.data.vertices)), w, "REPLACE")
    body = parts.items[0][0]
    mesh = guardian.join_character(body, parts, rig, "Crab")
    mesh.parent = rig
    mesh.modifiers.new("Armature", "ARMATURE").object = rig
    return mesh


class CrabPoser:
    """Turns a body move plus foot targets into FK rotations, so the feet stay where they are put.

    pose(loc, rot, feet, **claws): the body bone is moved by loc and turned by rot ([(axis, deg)]
    about its head); every leg is then solved (two-bone, knee up) so that its tip sits at the rest
    position plus feet[(leg, side)] in armature space. Claw bones are passed through as FK.
    """

    def __init__(self, legs):
        self.legs = legs
        self.pivot = CRAB_C - Z * 0.12

    def pose(self, loc=(0, 0, 0), rot=(), feet=None, **claws):
        feet = feet or {}
        body = Matrix.Identity(3)
        for axis, deg in rot:
            axis = axis if isinstance(axis, Vector) else {"X": X, "Y": Y, "Z": Z}[axis]
            body = Matrix.Rotation(math.radians(deg), 3, axis) @ body
        inv = body.inverted()
        out = {"body": {"loc": loc, "rot": list(rot)}}
        for (leg, side), (hip, knee, tip) in self.legs.items():
            world = tip + Vector(feet.get((leg, side), (0, 0, 0)))
            target = inv @ (world - self.pivot - Vector(loc)) + self.pivot     # in the body's frame
            l1, l2 = (knee - hip).length, (tip - knee).length
            reach = target - hip
            dist = min(reach.length, (l1 + l2) * 0.995)
            along = reach.normalized()
            cos_a = max(-1.0, min(1.0, (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)))
            up = (Z - along * Z.dot(along)).normalized()
            knee1 = hip + (along * cos_a + up * math.sqrt(1 - cos_a * cos_a)) * l1
            tip1 = hip + along * dist
            q_up = (knee - hip).rotation_difference(knee1 - hip)
            q_low = (tip - knee).rotation_difference(q_up.inverted() @ (tip1 - knee1))
            for bone_name, q in ((f"{leg}_upper.{side}", q_up), (f"{leg}_lower.{side}", q_low)):
                axis, angle = q.to_axis_angle()
                out[bone_name] = {"rot": [(Vector(axis), math.degrees(angle))]}
        for key, spec in claws.items():
            out[key.replace("__", ".")] = {"rot": list(spec)}
        return out


def crab_animations(anim, legs, claws):
    poser = CrabPoser(legs)
    ul, ur = claws["L"]["u"], claws["R"]["u"]

    def claw_pose(raise_l=0.0, raise_r=0.0, open_l=0.0, open_r=0.0, reach_r=0.0, swing_r=0.0, swing_l=0.0):
        """Claw FK: raise lifts the arm, reach stretches the right arm forward, open moves the finger."""
        return {
            "claw_arm__L": [("X", -raise_l), ("Z", swing_l)],
            "claw_arm__R": [("X", -raise_r), ("Z", swing_r)],
            "claw_fore__L": [("X", -raise_l * 0.5)],
            "claw_fore__R": [("X", -raise_r * 0.5 + reach_r)],
            "claw__L": [("X", raise_l * 0.4)],
            "claw__R": [("X", raise_r * 0.4 + reach_r * 0.6)],
            "claw_finger__L": [(ul, FINGER_SIGN["L"] * open_l)],
            "claw_finger__R": [(ur, FINGER_SIGN["R"] * open_r)],
        }

    # idle: the body breathes on planted feet, the claws weigh and click, 2 s loop
    rest = poser.pose(rot=[("X", -4)], **claw_pose())
    low = poser.pose(loc=(0, 0.0, -0.03), rot=[("X", -6.5), ("Y", 1.5)],
                     **claw_pose(raise_l=7, raise_r=4, open_l=-14, open_r=10, swing_l=-4))
    mid = poser.pose(loc=(0, 0.0, -0.012), rot=[("X", -5), ("Y", -1.0)],
                     **claw_pose(raise_l=2, raise_r=7, open_l=6, open_r=-12, swing_r=3))
    anim.action("idle", 60, [(0, rest), (22, low), (42, mid), (60, rest)], loop=True)

    # walk: scuttle in place, two alternating groups of four legs, 0.8 s loop
    def foot(phase):
        stride, lift = 0.11, 0.09
        if phase < 0.5:                         # on the ground, front -> back
            return (0, -stride + 4 * stride * phase, 0)
        t = (phase - 0.5) / 0.5
        return (0, stride - 2 * stride * (0.5 - 0.5 * math.cos(math.pi * t)), lift * math.sin(math.pi * t))

    keys = []
    for f in range(0, 25, 2):
        ph = f / 24.0
        sway = math.sin(2 * math.pi * ph)
        feet = {}
        for (leg, side) in legs:
            group = (int(leg[3]) + (side == "R")) % 2
            feet[leg, side] = foot((ph + 0.5 * group) % 1.0)
        bob = 0.012 * math.cos(4 * math.pi * ph)
        keys.append((f, poser.pose(loc=(0.012 * sway, 0, -0.01 + bob), rot=[("X", -6), ("Y", 2.5 * sway)],
                                   feet=feet,
                                   **claw_pose(raise_l=6 + 4 * sway, raise_r=6 - 4 * sway, open_l=4, open_r=4,
                                               swing_l=3 * sway, swing_r=3 * sway))))
    anim.action("walk", 24, keys, loop=True)

    # attack: rear up with the big right claw wide open, lunge, snap shut, settle (0.9 s)
    rear = poser.pose(loc=(0, 0.07, 0.03), rot=[("X", -17), ("Z", -8)],
                      **claw_pose(raise_l=16, raise_r=42, open_l=12, open_r=34, swing_r=-12))
    lunge = poser.pose(loc=(0, -0.16, -0.05), rot=[("X", 7), ("Z", 9)],
                       **claw_pose(raise_l=4, raise_r=10, open_l=-10, open_r=30, reach_r=-24, swing_r=20))
    snap = poser.pose(loc=(0, -0.17, -0.055), rot=[("X", 8), ("Z", 10)],
                      **claw_pose(raise_l=4, raise_r=8, open_l=-10, open_r=-22, reach_r=-26, swing_r=22))
    hit = guardian.frames(EVENTS["attack"]["impact"])        # the pincer shuts at 0.35 s
    anim.action("attack", 24, [(0, rest), (hit - 5.5, rear), (hit - 3.5, rear), (hit - 1, lunge), (hit, snap),
                               (hit + 3.5, snap), (24, rest)])

    # hit: knocked back and up, claws jerk up and shut, 0.35 s (keyed back to rest at frame 10,
    # export stretches the 10 sampled frames to 10.5)
    jolt = poser.pose(loc=(0, 0.08, 0.04), rot=[("X", -12), ("Y", 4)],
                      **claw_pose(raise_l=24, raise_r=20, open_l=-12, open_r=-12, swing_l=-8, swing_r=8))
    anim.action("hit", guardian.frames(0.35), [(0, rest), (3, jolt), (10, rest)])

    # death: a last spasm with the pincers wide, the legs give way and splay flat, the shell drops
    # onto the sand tilted to one side, claws slump open (1.2 s, lying still from 0.87 s)
    def splay(amount):
        out = {}
        for (leg, side), (hip, _, tip) in legs.items():
            d = Vector((tip.x - hip.x, tip.y - hip.y, 0)).normalized()
            out[leg, side] = tuple(d * amount)
        return out

    spasm = poser.pose(loc=(0, 0.05, 0.06), rot=[("X", -15), ("Y", 4)],
                       **claw_pose(raise_l=34, raise_r=30, open_l=26, open_r=30, swing_l=-10, swing_r=10))
    buckle = poser.pose(loc=(0.02, 0.02, -0.14), rot=[("X", 3), ("Y", -7)], feet=splay(0.10),
                        **claw_pose(raise_l=4, raise_r=2, open_l=10, open_r=12))
    down = poser.pose(loc=(0.03, 0.0, -0.30), rot=[("X", 5), ("Y", -11)], feet=splay(0.24),
                      **claw_pose(raise_l=-16, raise_r=-14, open_l=24, open_r=28, swing_l=8, swing_r=-6))
    bounce = poser.pose(loc=(0.03, 0.0, -0.26), rot=[("X", 4), ("Y", -9)], feet=splay(0.22),
                        **claw_pose(raise_l=-10, raise_r=-8, open_l=20, open_r=24, swing_l=8, swing_r=-6))
    anim.action("death", 36, [(0, rest), (4, spasm), (12, buckle), (19, down), (23, bounce), (26, down),
                              (36, down)])


FINGER_SIGN = {"L": 1.0, "R": 1.0}      # set in build_crab: positive "open" lifts the finger


def build_crab(args, work):
    common.reset_scene()
    bpy.context.scene.render.fps = FPS
    legs, claws = crab_layout()
    for side, c in claws.items():       # rotation sense about the hinge axis that opens the pincer
        FINGER_SIGN[side] = 1.0 if c["u"].cross(c["p"]).dot(c["v"]) > 0 else -1.0
    rig = build_crab_rig(legs, claws)
    parts = guardian.Parts(crab_materials())
    build_crab_body(parts)
    build_crab_legs(parts, legs)
    build_crab_claws(parts, claws)
    mesh = skin_rigid(parts, rig)
    anim = Animator(rig)
    crab_animations(anim, legs, claws)
    views = {"front": ((-1.85, -2.75, 1.9), (0.05, -0.22, 0.42)),
             "side": ((-3.3, -0.2, 0.8), (0.0, -0.25, 0.48)),
             "top": ((0.0, -0.5, 4.0), (0.0, -0.3, 0.4)),
             "back": ((1.0, 2.9, 1.8), (0.0, -0.1, 0.45))}
    finish("crab", mesh, rig, anim, views, args, work)


# --- thug -----------------------------------------------------------------------------------

SHIRT, TROUSERS, SCARF = (0.42, 0.44, 0.38), (0.20, 0.15, 0.12), (0.80, 0.08, 0.06)   # cloth tints
WHITE = (1.0, 1.0, 1.0)
COLOR_LAYER = "Col"


def thug_materials():
    skin = bpy.data.materials.new("ThugSkin")
    skin.use_nodes = True   # as common.make_pbr_material; needed up to Blender 5.x
    bsdf = skin.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.34, 0.17, 0.11, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.55
    cloth = common.make_pbr_material("ThugCloth", "Fabric030")
    nt = cloth.node_tree       # one fabric, tinted per vertex into shirt, trousers and scarf
    bsdf = nt.nodes["Principled BSDF"]
    tex = bsdf.inputs["Base Color"].links[0].from_node
    attr = nt.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = COLOR_LAYER
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    nt.links.new(tex.outputs["Color"], mix.inputs["A"])
    nt.links.new(attr.outputs["Color"], mix.inputs["B"])
    nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    mats = {
        "skin": skin,
        "cloth": cloth,
        "leather": common.make_pbr_material("ThugLeather", "Leather037", tint=(0.20, 0.15, 0.13)),
        "wood": common.make_pbr_material("ThugWood", "Wood036", tint=(0.50, 0.40, 0.33)),
    }
    for key, mat in mats.items():       # the torn cloth is open at its edges
        mat.use_backface_culling = key != "cloth"
    return mats


def paint(ob, rgb=WHITE):
    """Give a part the vertex colour layer (every part needs it before the meshes are joined)."""
    attr = ob.data.color_attributes.new(COLOR_LAYER, "FLOAT_COLOR", "POINT")
    attr.data.foreach_set("color", np.tile((*rgb, 1.0), len(ob.data.vertices)).astype(np.float32))
    return ob


def dress(base, materials):
    """Turn regions of the skinned body into torn clothes: shirt, trousers and boots.

    Faces are assigned by their dominant bone and height (with a jagged noise on every hem), cut
    loose along the region borders and pushed out along the normals, so the cloth sits on the skin
    and deforms exactly like it.
    """
    ob = base.mesh
    for key in ("skin", "cloth", "leather"):
        ob.data.materials.append(materials[key])
    j = base.joint
    knee_z, ankle_z, neck_z = j("l-knee").z, j("l-ankle").z, j("neck").z
    waist_z = j("pelvis").z + 0.10
    shoulder, elbow = {}, {}
    for s_, side in (("l", "L"), ("r", "R")):
        shoulder[side], elbow[side] = j(f"{s_}-shoulder"), j(f"{s_}-elbow")
    names = {g.index: g.name for g in ob.vertex_groups}
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    deform = bm.verts.layers.deform.verify()
    col = bm.verts.layers.float_color.new(COLOR_LAYER)
    mid_y = float(np.median(base.points[np.abs(base.points[:, 2] - (waist_z + 0.25)) < 0.05][:, 1]))

    def noise(c):
        return 0.5 * math.sin(41 * c.x + 13 * c.z) + 0.5 * math.sin(47 * c.y - 23 * c.z + 1.3)

    def region(face):
        acc = {}
        for v in face.verts:
            for g, w in v[deform].items():
                acc[names[g]] = acc.get(names[g], 0.0) + w
        bone = max(acc, key=acc.get)
        c = face.calc_center_median()
        n = noise(c)
        if bone.startswith(("foot", "toe")) or (bone.startswith("shin") and c.z < ankle_z + 0.17 + 0.012 * n):
            return "boots"
        if bone.startswith("thigh") or (bone.startswith("shin") and c.z > knee_z - 0.21 + 0.06 * n):
            return "trousers"
        if bone.startswith("upper_arm"):
            side = bone.split(".")[1]
            t = (c - shoulder[side]).dot((elbow[side] - shoulder[side]).normalized())
            return "shirt" if t < 0.07 + 0.045 * n else "skin"
        if bone.startswith("shoulder") or bone in ("spine", "spine.001", "spine.002", "spine.003"):
            if c.z < waist_z - 0.07 + 0.035 * n:
                return "trousers"
            front = c.y < mid_y
            if c.z > neck_z - 0.055 + 0.01 * n:
                return "skin"
            if front and abs(c.x) < 0.42 * (c.z - (neck_z - 0.27)) + 0.012 * n:      # torn-open collar
                return "skin"
            if front and (c - Vector((0.13, c.y, waist_z + 0.12))).length < 0.055 + 0.02 * n:   # a rip
                return "skin"
            return "shirt"
        return "skin"

    style = {"skin": (0, 0.0, WHITE), "shirt": (1, 0.016, SHIRT), "trousers": (1, 0.009, TROUSERS),
             "boots": (2, 0.013, WHITE)}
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
                # hems (open edges) stay close to the skin so no gap shows under the cloth
                v.co += v.normal * (push * 0.2 if v.is_boundary else push)
    bm.to_mesh(ob.data)
    bm.free()
    count = {name: sum(1 for r in regions.values() if r == name) for name in style}
    print(f"[thug] dressed body faces: {count}")


def build_thug_gear(base, materials):
    parts = guardian.Parts(materials)
    j = base.joint
    pts = base.points
    head_bone = {"spine.006": 1.0}

    def add(name, bm, material, rgb=WHITE, **kw):
        return paint(parts.add(name, bm, material, **kw), rgb)

    # headscarf: a cap over the skull from the brow up, knotted at the back with two tails
    brow = j("l-eye").z + 0.038
    top = base.height

    def head_section(z):
        sel = pts[(np.abs(pts[:, 2] - z) < 0.016) & (np.abs(pts[:, 0]) < 0.14)]
        y0, y1 = float(sel[:, 1].min()), float(sel[:, 1].max())
        return (y0 + y1) / 2, float(np.abs(sel[:, 0]).max()), (y1 - y0) / 2

    cy, rx, ry = head_section(brow)
    rings = []
    for t, pad in ((-0.10, 0.006), (-0.04, 0.016), (0.10, 0.016), (0.32, 0.013), (0.55, 0.012), (0.76, 0.012)):
        z = brow + t * (top - brow)
        cy_t, rx_t, ry_t = head_section(max(z, brow))
        row = ring(Vector((0, cy_t, z)), X, Y, rx_t + pad, ry_t + pad, 16)
        for p in row:                               # worn low over the nape
            p.z -= 0.045 * max(0.0, (p.y - cy_t) / ry_t) * (1 - max(0.0, t))
        rings.append(row)
    cy_t, rx_t, ry_t = head_section(brow + 0.76 * (top - brow))
    rings.append(ring(Vector((0, cy_t, top + 0.004)), X, Y, rx_t * 0.62, ry_t * 0.62, 16))
    rings.append(ring(Vector((0, cy_t, top + 0.014)), X, Y, rx_t * 0.25, ry_t * 0.25, 16))
    bm = bmesh.new()
    loft(bm, rings, caps=(False, True))
    add("Scarf", bm, "cloth", SCARF, rigid=head_bone, uv_scale=4.0)
    knot = Vector((-0.055, cy + ry * 0.90 + 0.022, brow - 0.040))     # behind the right ear
    bm = bmesh.new()
    ellipsoid(bm, knot, X, Z, Y, (0.034, 0.030, 0.026), segs=8, lats=(-80, -30, 30, 80))
    for dx, length in ((-0.075, 0.27), (0.02, 0.20)):
        end = knot + Vector((dx, 0.06, -length))
        tube(bm, knot, end, ((0, 0.018), (0.3, 0.034), (0.85, 0.040), (1.0, 0.030)), flat=0.12, sides=6,
             caps=(False, True), up=Y)
    add("ScarfKnot", bm, "cloth", SCARF, rigid=head_bone, uv_scale=4.0)

    # sash with a hanging end, and a leather belt with a buckle over it
    waist_z = j("pelvis").z + 0.10
    arm_x = base.joints["l-shoulder"].x
    power = guardian.TORSO_POWER

    def waist_ring(z, pad):
        cy_w, hw, hd = guardian.torso_section(pts, z, arm_x)
        return ring(Vector((0, cy_w, z)), X, Y, hw + pad, hd + pad, 18, power=power), (cy_w, hw, hd)

    bm = bmesh.new()
    loft(bm, [waist_ring(waist_z + dz, pad)[0] for dz, pad in
              ((-0.105, 0.020), (-0.085, 0.032), (0.0, 0.034), (0.05, 0.032), (0.065, 0.020))])
    add("Sash", bm, "cloth", SCARF, follow=("spine",), uv_scale=4.0)
    _, (cy_w, hw, hd) = waist_ring(waist_z - 0.05, 0.0)
    bm = bmesh.new()
    start = Vector((hw * 0.78, cy_w - hd * 0.72, waist_z - 0.06))
    tube(bm, start, start + Vector((0.035, -0.03, -0.34)), ((0, 0.045), (0.5, 0.060), (0.9, 0.070), (1.0, 0.045)),
         flat=0.14, sides=6, caps=(False, True), up=Y)
    add("SashEnd", bm, "cloth", SCARF, follow=("spine", "thigh.L"), uv_scale=4.0)
    bm = bmesh.new()
    loft(bm, [waist_ring(waist_z + dz, pad)[0] for dz, pad in
              ((-0.048, 0.034), (-0.044, 0.043), (-0.002, 0.043), (0.002, 0.034))])
    yf = cy_w - hd - 0.043
    box(bm, Vector((0, yf + 0.006, waist_z - 0.023)), Vector((0, yf - 0.010, waist_z - 0.023)), X, Z, 0.07, 0.066)
    add("Belt", bm, "leather", follow=("spine",), uv_scale=4.0)

    # leather bracers, wrapped fists, club
    fists = {}
    for s_, side in (("l", "L"), ("r", "R")):
        elbow, wrist = j(f"{s_}-elbow"), j(f"{s_}-hand")
        fore = (wrist - elbow).normalized()
        u, v = frame(fore)
        bm = bmesh.new()
        rings = []
        for t, extra in ((0.42, 0.006), (0.46, 0.014), (0.70, 0.012), (0.92, 0.011), (0.97, 0.004)):
            c, r = guardian.limb_section(pts, elbow, wrist, t)
            rings.append(ring(c, u, v, r + extra, r + extra, 10))
        loft(bm, rings)
        add(f"Bracer{side}", bm, "leather", follow=("forearm",), uv_scale=4.0)
        h, k, b = hand_axes(base, s_)
        _, r_w = guardian.limb_section(pts, elbow, wrist, 0.92)
        fist = wrist + h * 0.058
        bm = bmesh.new()
        loft(bm, [ring(wrist - fore * 0.03, u, v, r_w + 0.004, r_w + 0.004, 10),
                  ring(wrist + h * 0.01, u, v, r_w + 0.004, r_w + 0.004, 10)], caps=(False, True))
        ellipsoid(bm, fist, k, b, h, (0.050, 0.040, 0.054), segs=10, lats=(-80, -45, -10, 25, 55, 80))
        add(f"Fist{side}", bm, "leather", rigid={f"hand.{side}": 1.0}, uv_scale=4.0)
        fists[side] = (fist, (h, k, b))

    # boots: a toe cap and a sole over the body's feet (the shafts are dressed body faces)
    for s_, side in (("l", "L"), ("r", "R")):
        ankle, ball, toe = j(f"{s_}-ankle"), j(f"{s_}-foot-1"), j(f"{s_}-foot-2")
        along = Vector((toe.x - ankle.x, toe.y - ankle.y, 0)).normalized()
        across = along.cross(Z)
        heel = Vector((ankle.x, ankle.y, 0)) - along * 0.075
        tip = Vector((toe.x, toe.y, 0)) + along * 0.03
        bm = bmesh.new()
        profile = ((0.0, 0.030, 0.050), (0.12, 0.048, 0.085), (0.45, 0.052, 0.095), (0.70, 0.060, 0.070),
                   (0.90, 0.052, 0.058), (1.0, 0.030, 0.036))
        loft(bm, [ring(heel.lerp(tip, t) + Z * (h_ / 2 - 0.004), across, Z, w, h_ / 2 + 0.006, 10, power=2.6)
                  for t, w, h_ in profile], caps=(True, True))
        add(f"Boot{side}", bm, "leather", follow=(f"foot.{side}", f"toe.{side}"), uv_scale=4.0)

    fist, (h, k, b) = fists["R"]
    rigid = {"hand.R": 1.0}
    bm = bmesh.new()        # club: knob, grip, heavy gnarled head
    loft(bm, [ring(fist + k * s_ + h * dh, h, b, r, r * 0.92, 8, phase=ph) for s_, r, dh, ph in
              ((-0.115, 0.012, 0, 0), (-0.105, 0.027, 0, 0), (-0.075, 0.020, 0, 0), (0.10, 0.021, 0, 0),
               (0.28, 0.034, 0.004, 0.2), (0.44, 0.052, -0.004, 0.4), (0.58, 0.064, 0.005, 0.5),
               (0.68, 0.058, 0, 0.6), (0.715, 0.030, 0, 0.6))], caps=(True, True))
    add("Club", bm, "wood", rigid=rigid, uv_scale=3.0)
    bm = bmesh.new()        # iron bands and nails (dark leather material)
    for s_, r in ((0.36, 0.047), (0.62, 0.066)):
        loft(bm, [ring(fist + k * (s_ + ds), h, b, r + dr, (r + dr) * 0.92, 8) for ds, dr in
                  ((-0.016, 0.0), (-0.012, 0.007), (0.012, 0.007), (0.016, 0.0))])
    for s_, n, r in ((0.47, 5, 0.052), (0.55, 5, 0.060)):
        for i in range(n):
            a = 2 * math.pi * (i + (0.5 if s_ > 0.5 else 0)) / n
            out = h * math.cos(a) + b * math.sin(a)
            spike(bm, fist + k * s_ + out * (r - 0.008), out, 0.05, 0.014, sides=4)
    add("ClubIron", bm, "leather", rigid=rigid, uv_scale=4.0)
    return parts


def club(pos, direction, forearm=None, rot=()):
    return {"pos": pos, "aim": (direction, forearm), "rot": list(rot)}


def left_fist(pos, fingers, thumb=(-0.4, 0, 1)):
    return {"pos": pos, "aim": (fingers, thumb)}


def thug_animations(anim):
    merged, foot, turn_about = guardian.merged, guardian.foot, guardian.turn_about
    # brawler stance: hunched, left fist up, club ready on the right
    s = {
        "torso": {"loc": (0, 0.0, -0.06), "rot": [("X", 9), ("Z", -12)]},
        "hips": {"rot": [("Z", -4)]},
        "chest": {"rot": [("X", 7), ("Z", -4)]},
        "head": {"rot": [("X", -8), ("Z", 14)]},
        "ctrl_shoulder.L": {"rot": []},
        "ctrl_shoulder.R": {"rot": []},
        "hand_ik.L": left_fist((0.24, -0.38, 1.12), (-0.25, -0.60, 0.75)),
        "hand_ik.R": club((-0.42, -0.20, 0.98), (-0.40, -0.10, 0.90)),
        "foot_ik.L": foot(0.03, -0.14, 0, yaw=6),
        "foot_ik.R": foot(-0.04, 0.14, 0, yaw=-26),
        "root": {},         # keyed in every clip, turned in `death`
    }
    breathe = merged(
        s,
        torso={"loc": (0, 0.0, -0.048), "rot": [("X", 7.5), ("Z", -12)]},
        chest={"rot": [("X", 4), ("Z", -4)]},
        head={"rot": [("X", -6), ("Z", 14)]},
        ctrl_shoulder__L={"rot": [("Y", -4)]},
        ctrl_shoulder__R={"rot": [("Y", 4)]},
        hand_ik__L=left_fist((0.245, -0.375, 1.14), (-0.25, -0.60, 0.75)),
        hand_ik__R=club((-0.425, -0.19, 1.0), (-0.46, -0.04, 0.88)),
    )
    anim.action("idle", 60, [(0, s), (28, breathe), (60, s)], loop=True)

    # attack: heave the club up over the right shoulder, smash it down in front, recover (0.9 s)
    windup = merged(
        s,
        torso={"loc": (0, 0.04, -0.05), "rot": [("X", -5), ("Z", -30)]},
        chest={"rot": [("X", -6), ("Z", -12)]},
        head={"rot": [("X", 0), ("Z", 34)]},
        hand_ik__R=club((-0.34, 0.12, 1.66), (-0.20, 0.72, 0.66), forearm=(-0.1, 0.1, 1)),
        hand_ik__L=left_fist((0.28, -0.44, 1.20), (-0.1, -0.8, 0.6)),
    )
    strike = merged(
        s,
        torso={"loc": (0.02, -0.15, -0.13), "rot": [("X", 24), ("Z", 20)]},
        hips={"rot": [("Z", 6)]},
        chest={"rot": [("X", 12), ("Z", 12)]},
        head={"rot": [("X", -16), ("Z", -22)]},
        hand_ik__R=club((-0.04, -0.66, 1.00), (0.12, -0.86, -0.50)),
        hand_ik__L=left_fist((0.42, -0.14, 1.02), (0.3, -0.5, 0.2)),
        foot_ik__L=foot(0.03, -0.30, 0, yaw=6),
        foot_ik__R=foot(-0.04, 0.16, 0.015, yaw=-26, pitch=-16),
    )
    follow = merged(
        strike,
        torso={"loc": (0.02, -0.14, -0.15), "rot": [("X", 27), ("Z", 24)]},
        hand_ik__R=club((0.04, -0.58, 0.84), (0.22, -0.80, -0.56)),
    )
    hit = guardian.frames(EVENTS["attack"]["impact"])        # the club lands at 0.35 s
    anim.action("attack", 24, [(0, s), (hit - 4.5, windup), (hit - 2.5, windup), (hit, strike),
                               (hit + 3, follow), (24, s)])

    # walk: heavy lumbering 1 s loop in place, shoulders rolling, club swinging low
    keys = []
    for f in range(0, 31, 3):
        p = f / 30.0
        sway = math.sin(2 * math.pi * p)
        bob = 0.03 * (0.5 - 0.5 * math.cos(4 * math.pi * p))
        keys.append((f, merged(
            s,
            torso={"loc": (0.02 * sway, -0.02, -0.07 + bob), "rot": [("X", 10), ("Z", -6)]},
            hips={"rot": [("Z", -8 * sway), ("Y", 3 * sway)]},
            chest={"rot": [("X", 7), ("Z", 10 * sway)]},
            head={"rot": [("X", -8), ("Z", 8 - 3 * sway)]},
            hand_ik__L=left_fist((0.24, -0.38 + 0.04 * sway, 1.10 + bob), (-0.25, -0.60, 0.75)),
            hand_ik__R=club((-0.42, -0.17 - 0.09 * sway, 0.96 + bob), (-0.40, -0.10 - 0.14 * sway, 0.90)),
            foot_ik__L=guardian.walk_foot(0.02, p, 6, stride=0.26, lift=0.12),
            foot_ik__R=guardian.walk_foot(-0.02, (p + 0.5) % 1.0, -12, stride=0.26, lift=0.12),
        )))
    anim.action("walk", 30, keys, loop=True)

    # hit: head and chest snap back, arms fly out, 0.35 s (keyed back at frame 10, see the hero)
    flinch = merged(
        s,
        torso={"loc": (0.02, 0.09, -0.10), "rot": [("X", -6), ("Z", -10), ("Y", -5)]},
        chest={"rot": [("X", -12), ("Z", 0), ("Y", -5)]},
        head={"rot": [("X", -28), ("Z", 6), ("Y", 8)]},
        hand_ik__L=left_fist((0.36, -0.22, 1.24), (0.2, -0.6, 0.75)),
        hand_ik__R=club((-0.52, 0.02, 1.08), (-0.65, 0.05, 0.75)),
        foot_ik__R=foot(-0.04, 0.17, 0, yaw=-26),
    )
    anim.action("hit", guardian.frames(0.35), [(0, s), (3, flinch), (10, s)])

    # death: staggers back, knees give, falls flat on his back with the arms flung out
    # (1.2 s, lying still from 0.87 s; the game holds the last frame)
    reel = merged(
        s,
        torso={"loc": (0.0, 0.10, -0.08), "rot": [("X", -10), ("Z", -14)]},
        chest={"rot": [("X", -12), ("Z", -2)]},
        head={"rot": [("X", -26), ("Z", 10)]},
        hand_ik__L=left_fist((0.42, -0.10, 1.20), (0.4, -0.5, 0.6)),
        hand_ik__R=club((-0.50, 0.05, 1.02), (-0.70, 0.10, 0.70)),
        foot_ik__R=foot(-0.04, 0.22, 0, yaw=-26),
    )
    sag = merged(
        reel,
        torso={"loc": (0.0, 0.14, -0.30), "rot": [("X", -14), ("Z", -10)]},
        head={"rot": [("X", -30), ("Z", 8)]},
        hand_ik__L=left_fist((0.46, 0.02, 1.00), (0.5, -0.3, 0.6)),
        hand_ik__R=club((-0.52, 0.10, 0.84), (-0.75, 0.10, 0.60)),
    )
    flat = merged(
        s,
        torso={"loc": (0.0, 0.02, -0.08), "rot": [("X", -2), ("Z", -4)]},
        hips={"rot": [("Z", 0)]},
        chest={"rot": [("X", -4), ("Z", 2)]},
        head={"rot": [("X", -6), ("Y", 18)]},
        hand_ik__L=left_fist((0.66, 0.06, 1.38), (0.6, 0.2, 0.75)),
        hand_ik__R=club((-0.66, 0.08, 1.30), (-0.80, -0.30, 0.50)),
        foot_ik__L=foot(0.06, -0.16, 0.18, yaw=10),
        foot_ik__R=foot(-0.08, 0.04, 0.0, yaw=-20),
    )
    heels = (0.0, 0.24, 0.0)             # just behind the heels: he tips over backwards
    anim.action("death", 36, [
        (0, s), (4, reel), (11, sag),
        (16, merged(sag, root=turn_about(heels, [("X", -28)]))),
        (21, merged(flat, root=turn_about(heels, [("X", -72), ("Z", 10)]))),
        (25, merged(flat, root=turn_about(heels, [("X", -93), ("Z", 14)]))),
        (28, merged(flat, root=turn_about(heels, [("X", -87), ("Z", 14)]))),
        (31, merged(flat, root=turn_about(heels, [("X", -90), ("Z", 14)]))),
        (36, merged(flat, root=turn_about(heels, [("X", -90), ("Z", 14)]))),
    ])


def build_thug(args, work):
    common.reset_scene()
    bpy.context.scene.render.fps = FPS
    base = human_base.build_human_base("thug", max_tris=6500)
    guardian.remove_hands(base)         # leather-wrapped fists replace them
    rig = human_base.build_rig(base, name="ThugRig")
    human_base.skin_to_rig(base.mesh, rig)

    materials = thug_materials()
    uv_layers = base.mesh.data.uv_layers       # one tiling UV set, named like the gear's
    for layer in list(uv_layers)[1:]:
        uv_layers.remove(layer)
    uv_layers[0].name = "UVMap"
    bm = bmesh.new()
    bm.from_mesh(base.mesh.data)
    box_uv(bm, 4.0)
    bm.to_mesh(base.mesh.data)
    bm.free()
    parts = build_thug_gear(base, materials)    # measured on the bare body
    guardian.skin_parts(base.mesh, parts)
    dress(base, materials)
    mesh = guardian.join_character(base.mesh, parts, rig, "Thug")
    mesh.data.color_attributes.active_color = mesh.data.color_attributes[COLOR_LAYER]
    mesh.data.color_attributes.render_color_index = mesh.data.color_attributes.find(COLOR_LAYER)

    anim = Animator(rig, base)
    thug_animations(anim)
    views = {"front": ((-1.5, -2.9, 1.75), (0.0, -0.05, 0.92)),
             "side": ((-4.2, 0.0, 1.3), (0.0, -0.1, 0.95)),
             "back": ((1.4, 3.6, 1.9), (0.0, 0.0, 0.95)),
             "face": ((-0.45, -1.3, 1.75), (0.0, 0.0, 1.62))}
    finish("thug", mesh, rig, anim, views, args, work, size=(900, 1100))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--only", choices=("crab", "thug"), help="build just one enemy")
    ap.add_argument("--no-export", action="store_true", help="skip GLB export and the control render")
    ap.add_argument("--preview", default="", help="debug renders, e.g. idle:0,attack:12")
    ap.add_argument("--preview-views", default="front,side")
    ap.add_argument("--preview-dir", default=None)
    ap.add_argument("--render-samples", type=int, default=160)
    ap.add_argument("--work-dir", default=None, help="keep intermediate files here (default: temp dir)")
    args = ap.parse_args()
    work = Path(args.work_dir or tempfile.mkdtemp(prefix="enemies_"))
    work.mkdir(parents=True, exist_ok=True)
    if args.only in (None, "crab"):
        build_crab(args, work)
    if args.only in (None, "thug"):
        build_thug(args, work)


if __name__ == "__main__":
    main()
