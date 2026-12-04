"""Shared building blocks for the character scripts: mesh helpers and the NLA animator.

Mesh helpers work on a bmesh in armature/world space (metres): `ring` + `loft` skin point rings,
`ellipsoid` and `box` are shortcuts, `orient` fixes the normals, `box_uv` gives tiling UVs.

`Animator` keys poses on an armature and stashes each action on an NLA track whose name becomes
the glTF animation name. With a human_base body it also drives Rigify's IK hands ("aim");
without one (base=None) it keys plain "loc" / "rot" poses on any script-built bone chain.
"""
from __future__ import annotations

import math

import bpy
import bmesh  # noqa: I001  (needs bpy loaded first)
from mathutils import Matrix, Vector

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def hex_lin(h: str) -> tuple:
    """'#RRGGBB' (sRGB) -> linear RGBA."""
    def lin(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (*(lin(int(h[i:i + 2], 16) / 255) for i in (1, 3, 5)), 1.0)


# --- mesh helpers ---------------------------------------------------------------------------

def ring(c, u, v, ru, rv, n, power=2.0, phase=0.0):
    """n points of a (super-)ellipse around c in the plane spanned by unit vectors u, v."""
    pts = []
    e = 2.0 / power
    for i in range(n):
        a = phase + 2 * math.pi * i / n
        ca, sa = math.cos(a), math.sin(a)
        pts.append(c + u * (ru * math.copysign(abs(ca) ** e, ca)) + v * (rv * math.copysign(abs(sa) ** e, sa)))
    return pts


def loft(bm, rings, *, caps=(False, False), smooth=True, skip=None, closed=True):
    """Skin consecutive point rings with quads; optional n-gon end caps (always flat, sharp rim)."""
    rows = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(rows[0])
    for i in range(len(rows) - 1):
        for k in range(n if closed else n - 1):
            if skip and skip(i, k):
                continue
            k2 = (k + 1) % n
            f = bm.faces.new((rows[i][k], rows[i][k2], rows[i + 1][k2], rows[i + 1][k]))
            f.smooth = smooth
    for flag, row in ((caps[0], rows[0][::-1]), (caps[1], rows[-1])):
        if flag:
            f = bm.faces.new(row)
            f.smooth = False
            for e in f.edges:
                e.smooth = False
    return rows


def ellipsoid(bm, c, ax, ay, az, radii, *, segs=12, lats=(-80, -45, -15, 15, 45, 80), smooth=True):
    """Ellipsoid (or a slice of it between the first and last latitude) with pole axis az."""
    rings = []
    for lat in lats:
        la = math.radians(lat)
        rings.append(ring(c + az * (radii[2] * math.sin(la)), ax, ay,
                          radii[0] * math.cos(la), radii[1] * math.cos(la), segs))
    return loft(bm, rings, caps=(lats[0] <= -79, lats[-1] >= 79), smooth=smooth)


def box(bm, a, b, u, v, wu, wv):
    """Flat-shaded box from a to b with cross-section wu x wv along unit vectors u, v."""
    h = math.sqrt(0.5)
    r = [ring(p, u, v, wu * h * 2 * h, wv * h * 2 * h, 4, power=2.0, phase=math.pi / 4) for p in (a, b)]
    return loft(bm, r, caps=(True, True), smooth=False)


def frame(d):
    """Two unit vectors perpendicular to d with u x v = d (rings then wind outwards along d)."""
    d = d.normalized()
    u = d.cross(Y if abs(d.dot(Y)) < 0.9 else X).normalized()
    return u, d.cross(u).normalized()


def orient(bm, outward_from=None, facing=None):
    """Make all normals consistent, pointing away from a point or along a direction."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if facing is not None:
        score = sum(f.normal.dot(facing) * f.calc_area() for f in bm.faces)
    else:
        if outward_from is None:
            outward_from = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        score = sum(f.normal.dot(f.calc_center_median() - outward_from) * f.calc_area() for f in bm.faces)
    if score < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])


def box_uv(bm, scale):
    """Box-projected UVs (tiling textures): each face is mapped along its dominant normal axis."""
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]
        for lp in f.loops:
            lp[uv].uv = (lp.vert.co[a] * scale, lp.vert.co[b] * scale)


# --- animation ------------------------------------------------------------------------------

def hand_axes(base, s):
    """Unit vectors of a hand: h along the fingers, k from little to index knuckle, b back of hand."""
    j = base.joint
    sx = 1.0 if s == "l" else -1.0
    h = (j(f"{s}-finger-3-1") - j(f"{s}-hand")).normalized()
    k = j(f"{s}-finger-2-1") - j(f"{s}-finger-5-1")
    k = (k - h * k.dot(h)).normalized()
    b = h.cross(k).normalized()
    if b.dot(Vector((sx, 0, 0.5))) < 0:
        b = -b
    return h, k, b


def aim_matrix(p_rest, s_rest, p_target, s_target):
    """Rotation taking the rest frame (primary, secondary axis) onto the target frame."""
    def basis(p, s):
        p = p.normalized()
        s = (s - p * s.dot(p)).normalized()
        return Matrix((p, s, p.cross(s))).transposed()
    return basis(Vector(p_target), Vector(s_target)) @ basis(p_rest, s_rest).transposed()


class Animator:
    """Keys Rigify controls from poses given in armature space (X = hero's left, -Y = forward).

    A pose is {control: spec}; a spec may hold
      "loc": (x, y, z)        offset from the rest position
      "pos": (x, y, z)        absolute position of the control (IK hands)
      "aim": (primary, secondary | None)   IK hands only. Right hand: sword blade direction,
                              left hand: shield normal; secondary is the forearm direction
                              (right) or the thumb side (left), None = pointing away from the shoulder
      "rot": [(axis, degrees), ...]   applied in order about "X", "Y", "Z" (after "aim"); an axis may
                              also be a Vector
    Legs and arms are IK (feet and hands are placed directly), the spine is FK.
    """

    def __init__(self, rig, base=None):
        self.rig = rig
        self.aim_rest, self.shoulder = {}, {}
        for s, side in (("l", "L"), ("r", "R")) if base is not None else ():
            h, k, _ = hand_axes(base, s)
            self.aim_rest[f"hand_ik.{side}"] = (k, h) if side == "R" else (h, k)
            self.shoulder[f"hand_ik.{side}"] = base.joint(f"{s}-shoulder")
            for limb in ("upper_arm_parent", "thigh_parent"):       # no rubber limbs
                rig.pose.bones[f"{limb}.{side}"]["IK_Stretch"] = 0.0
        rig.animation_data_create()
        self.controls = []

    def apply(self, pose):
        for name in self.controls:
            pb = self.rig.pose.bones[name]
            spec = pose.get(name, {})
            rest = pb.bone.matrix_local.to_3x3()
            q = Matrix.Identity(3)
            loc = Vector(spec.get("loc", (0, 0, 0)))
            if "pos" in spec:
                loc = Vector(spec["pos"]) - pb.bone.head_local
            if "aim" in spec:
                primary, secondary = spec["aim"]
                p_rest, s_rest = self.aim_rest[name]
                if secondary is None:
                    secondary = Vector(spec["pos"]) - self.shoulder[name]
                q = aim_matrix(p_rest, s_rest, primary, secondary)
            for axis, deg in spec.get("rot", ()):
                axis = axis if isinstance(axis, Vector) else {"X": X, "Y": Y, "Z": Z}[axis]
                q = Matrix.Rotation(math.radians(deg), 3, axis) @ q
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = (rest.inverted() @ q @ rest).to_quaternion()
            # Rigify's IK controls take their location in armature axes, other bones in their own
            pb.location = rest.inverted() @ loc if pb.bone.use_local_location else loc

    def action(self, name, length, keys, loop=False):
        """Create action `name` from [(frame, pose)] and stash it on an NLA track of that name."""
        anim = self.rig.animation_data
        act = bpy.data.actions.new(name)
        anim.action = act
        self.controls = sorted({c for _, pose in keys for c in pose})
        missing = [c for c in self.controls if c not in self.rig.pose.bones]
        if missing:
            raise KeyError(f"unknown rig controls: {missing}")
        frames = []
        for frame_no, pose in keys:
            frames.append((frame_no, pose))
            if loop:        # ghost keys one period before/after make the loop seam smooth
                frames += [(frame_no - length, pose), (frame_no + length, pose)]
        prev = {}
        for frame_no, pose in sorted(frames, key=lambda fp: fp[0]):
            self.apply(pose)
            for c in self.controls:
                pb = self.rig.pose.bones[c]
                if c in prev and prev[c].dot(pb.rotation_quaternion) < 0:
                    pb.rotation_quaternion.negate()
                prev[c] = pb.rotation_quaternion.copy()
                pb.keyframe_insert("rotation_quaternion", frame=frame_no)
                pb.keyframe_insert("location", frame=frame_no)
        slot = anim.action_slot
        anim.action = None
        track = anim.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 0, act)
        strip.action_frame_start, strip.action_frame_end = 0, length
        strip.frame_start, strip.frame_end = 0, length
        if slot is not None and strip.action_slot is None:
            strip.action_slot = slot
        track.mute = True
        return act

    def show(self, name, frame_no):
        """Pose the rig at a frame of one animation (for renders)."""
        for track in self.rig.animation_data.nla_tracks:
            track.mute = track.name != name
        bpy.context.scene.frame_set(frame_no)
        bpy.context.view_layer.update()

    def report(self, name, frame_no):
        """Print where the hands ended up (armature space) - handy when tuning poses."""
        bones = self.rig.pose.bones
        out = []
        for side in ("R", "L"):
            pb = bones[f"hand.{side}"]
            delta = pb.matrix.to_3x3() @ pb.bone.matrix_local.to_3x3().inverted()
            primary = delta @ self.aim_rest[f"hand_ik.{side}"][0]
            fore = (pb.head - bones[f"forearm.{side}"].head).normalized()
            out.append(f"hand.{side} at {tuple(round(c, 2) for c in pb.head)} "
                       f"{'blade' if side == 'R' else 'shield'} {tuple(round(c, 2) for c in primary)} "
                       f"forearm {tuple(round(c, 2) for c in fore)}")
        print(f"[{self.rig.name}] {name}:{frame_no}  " + " | ".join(out))

    def unmute_all(self):
        for track in self.rig.animation_data.nla_tracks:
            track.mute = False
