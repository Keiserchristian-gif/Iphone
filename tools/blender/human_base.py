"""Shared human body + Rigify skeleton builder for the character scripts (hero, humanoid enemies).

    base = build_human_base("guardian")      # MakeHuman body via the MPFB add-on, in metres
    rig = build_rig(base)                    # Rigify basic-human rig fitted to the body's joints
    skin_to_rig(base.mesh, rig)              # automatic (bone heat) weights on the deform bones

The body faces Blender -Y (= glTF +Z after export), stands on z = 0 and is in MakeHuman's rest
pose (arms about 40 degrees down, forearms angled forward).

MPFB (GPL) is only a tool here: it is loaded from assets-src/mpfb (see tools/fetch_cc0.py) and
never committed; the generated mesh is CC0 (MakeHuman). A body type is one entry in VARIANTS
(MakeHuman macro sliders): "guardian" for the hero, "thug" for the brutish smuggler,
"demon_hunter" for the second hero.
"""
from __future__ import annotations

from dataclasses import dataclass, field

import addon_utils
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import common

MPFB_REPO = "echo_assets_src"   # local extension repository that points at assets-src/

_RACE = {"asian": 0.33, "caucasian": 0.34, "african": 0.33}
# MakeHuman macro sliders, all 0..1 (gender 1 = male).
VARIANTS: dict[str, dict] = {
    "guardian": {"gender": 1.0, "age": 0.5, "muscle": 0.9, "weight": 0.6, "height": 0.6,
                 "proportions": 0.5, "cupsize": 0.5, "firmness": 0.5, "race": _RACE},
    # smuggler thug: heavy, brutish, a little older and shorter than the hero
    "thug": {"gender": 1.0, "age": 0.62, "muscle": 0.95, "weight": 0.85, "height": 0.52,
             "proportions": 0.35, "cupsize": 0.5, "firmness": 0.5, "race": _RACE},
    # demon hunter heroine: tall, lean and athletic
    "demon_hunter": {"gender": 0.0, "age": 0.45, "muscle": 0.7, "weight": 0.38, "height": 0.75,
                     "proportions": 0.75, "cupsize": 0.45, "firmness": 0.7, "race": _RACE},
}


@dataclass
class HumanBase:
    """A generated body: mesh object, MakeHuman joint positions and how it was made."""
    mesh: bpy.types.Object
    joints: dict[str, Vector]          # MakeHuman joint name without "joint-", e.g. "l-knee"
    variant: str
    source: str = "mpfb"
    height: float = 0.0
    points: np.ndarray = field(default=None, repr=False)   # (n, 3) body vertex positions

    def joint(self, name: str) -> Vector:
        return self.joints[name].copy()


def _enable_addon(module: str) -> None:
    """Enable an add-on in a headless session (it needs its preferences entry first)."""
    prefs = bpy.context.preferences
    if module not in prefs.addons:
        prefs.addons.new().module = module
    if addon_utils.enable(module) is None:
        raise RuntimeError(f"could not enable Blender add-on {module}")


def _load_mpfb():
    """Register assets-src/ as a local extension repository and enable MPFB from it."""
    if not (common.ASSETS / "mpfb" / "blender_manifest.toml").exists():
        raise FileNotFoundError("assets-src/mpfb missing - run tools/fetch_cc0.py first")
    repos = bpy.context.preferences.extensions.repos
    if MPFB_REPO not in [r.module for r in repos]:
        repos.new(name=MPFB_REPO, module=MPFB_REPO, custom_directory=str(common.ASSETS))
    module = f"bl_ext.{MPFB_REPO}.mpfb"
    _enable_addon(module)
    import importlib
    return importlib.import_module(f"{module}.services.humanservice").HumanService


def build_human_base(variant: str = "guardian", *, max_tris: int | None = 8000) -> HumanBase:
    """Create the body mesh for a variant (helpers removed, morphs applied, optionally decimated)."""
    if variant not in VARIANTS:
        raise ValueError(f"unknown human variant {variant!r}; known: {sorted(VARIANTS)}")
    human_service = _load_mpfb()
    ob = human_service.create_human(mask_helpers=False, detailed_helpers=True,
                                    extra_vertex_groups=True, feet_on_ground=True, scale=0.1,
                                    macro_detail_dict=dict(VARIANTS[variant]))
    ob.name = f"Body_{variant}"
    bpy.context.view_layer.objects.active = ob
    for mod in list(ob.modifiers):
        ob.modifiers.remove(mod)
    if ob.data.shape_keys:
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)

    names = {g.index: g.name for g in ob.vertex_groups}
    sums: dict[str, list] = {}
    body_idx = ob.vertex_groups["body"].index
    helpers = []
    for v in ob.data.vertices:
        groups = [g.group for g in v.groups]
        if body_idx not in groups:
            helpers.append(v.index)
        for g in groups:
            if names[g].startswith("joint-"):
                sums.setdefault(names[g][6:], []).append(v.co.copy())
    joints = {k: sum(pts, Vector()) / len(pts) for k, pts in sums.items()}

    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in helpers], context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    ob.vertex_groups.clear()
    ob.data.materials.clear()

    if max_tris:
        decimate_to(ob, max_tris)
    for poly in ob.data.polygons:
        poly.use_smooth = True
    pts = np.array([v.co[:] for v in ob.data.vertices])
    height = float(pts[:, 2].max())
    print(f"[human_base] variant={variant} source=mpfb verts={len(ob.data.vertices)} "
          f"tris={count_tris(ob)} height={height:.3f} m joints={len(joints)}")
    return HumanBase(mesh=ob, joints=joints, variant=variant, height=height, points=pts)


def count_tris(ob: bpy.types.Object) -> int:
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def decimate_to(ob: bpy.types.Object, max_tris: int) -> None:
    """Collapse-decimate a mesh object down to about max_tris triangles."""
    tris = count_tris(ob)
    if tris <= max_tris:
        return
    mod = ob.modifiers.new("decimate", "DECIMATE")
    mod.ratio = max_tris / tris
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=mod.name)


# --- skeleton -------------------------------------------------------------------------------

def build_rig(base: HumanBase, name: str = "Rig") -> bpy.types.Object:
    """Fit Rigify's basic human meta-rig to the body's joints and generate the rig from it.

    Deform bones are renamed for the game: "DEF-hand.R" -> "hand.R" (see _game_bone_names).
    """
    _enable_addon("rigify")
    bpy.ops.object.armature_basic_human_metarig_add()
    meta = bpy.context.object
    j = base.joint
    top = Vector((0.0, j("head").y, base.height))
    mid_neck = (j("neck") + j("head")) / 2
    place = {
        "spine": (j("pelvis"), j("spine-3")),
        "spine.001": (j("spine-3"), j("spine-2")),
        "spine.002": (j("spine-2"), j("spine-1")),
        "spine.003": (j("spine-1"), j("neck")),
        "spine.004": (j("neck"), mid_neck),
        "spine.005": (mid_neck, j("head")),
        "spine.006": (j("head"), top),
    }
    for s, side in (("l", "L"), ("r", "R")):
        sx = 1.0 if side == "L" else -1.0
        ankle, ball = j(f"{s}-ankle"), j(f"{s}-foot-1")
        toe_tip = j(f"{s}-foot-2")
        heel = Vector((ankle.x, ankle.y + 0.055, 0.0))
        place.update({
            f"shoulder.{side}": (j(f"{s}-clavicle"), j(f"{s}-clavicle").lerp(j(f"{s}-shoulder"), 0.85)),
            f"upper_arm.{side}": (j(f"{s}-shoulder"), j(f"{s}-elbow")),
            f"forearm.{side}": (j(f"{s}-elbow"), j(f"{s}-hand")),
            f"hand.{side}": (j(f"{s}-hand"), j(f"{s}-finger-3-1")),
            f"thigh.{side}": (j(f"{s}-upper-leg"), j(f"{s}-knee")),
            f"shin.{side}": (j(f"{s}-knee"), ankle),
            f"foot.{side}": (ankle, ball),
            f"toe.{side}": (ball, toe_tip),
            f"heel.02.{side}": (heel - Vector((0.04 * sx, 0, 0)), heel + Vector((0.04 * sx, 0, 0))),
        })

    bpy.ops.object.mode_set(mode="EDIT")
    eb = meta.data.edit_bones
    for extra in ("breast.L", "breast.R", "pelvis.L", "pelvis.R"):   # not needed, saves bones
        eb.remove(eb[extra])
    for bone_name, (head, tail) in place.items():
        bone = eb[bone_name]
        z_axis = bone.z_axis.copy()        # keep the meta-rig's bend-axis convention
        bone.head, bone.tail = head, tail
        bone.align_roll(z_axis)
    bpy.ops.object.mode_set(mode="OBJECT")

    meta.data.rigify_rig_basename = name
    bpy.context.view_layer.objects.active = meta
    bpy.ops.pose.rigify_generate()
    rig = bpy.context.object
    if rig is meta or rig.type != "ARMATURE":
        raise RuntimeError("Rigify did not generate a rig")
    rig.name = name
    bpy.data.objects.remove(meta)
    for ob in list(bpy.data.objects):      # Rigify's control widget meshes are not exported
        if ob.name.startswith("WGT-"):
            bpy.data.objects.remove(ob)
    deform = _game_bone_names(rig)
    print(f"[human_base] rigify rig: {len(rig.data.bones)} bones, {len(deform)} deform")
    return rig


def _game_bone_names(rig: bpy.types.Object) -> list[str]:
    """Strip Rigify's "DEF-" prefix from the deform bones (the only ones that get exported).

    A control that already owns the plain name (shoulder.L/R) becomes "ctrl_<name>".
    """
    bones = rig.data.bones
    deform = [b for b in bones if b.use_deform]
    for bone in deform:
        plain = bone.name.removeprefix("DEF-")
        if plain in bones and bones[plain] is not bone:
            bones[plain].name = f"ctrl_{plain}"
    for bone in deform:
        bone.name = bone.name.removeprefix("DEF-")
    return [b.name for b in deform]


def skin_to_rig(mesh: bpy.types.Object, rig: bpy.types.Object) -> None:
    """Parent mesh to rig with automatic (bone heat) weights; raises if the heat solve failed."""
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    weighted = sum(1 for v in mesh.data.vertices if v.groups)
    if weighted < 0.99 * len(mesh.data.vertices):
        raise RuntimeError(f"automatic weights failed: {weighted}/{len(mesh.data.vertices)} vertices")
    print(f"[human_base] automatic weights: {weighted}/{len(mesh.data.vertices)} vertices")
