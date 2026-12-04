"""Contact sheet of the character animations -> docs/lookdev/anim_sheet.png.

Run (after build_guardian.py and build_enemies_lookdev.py):
      .venv/bin/python -u tools/blender/render_anim_sheet.py
      .venv/bin/python -u tools/blender/render_anim_sheet.py --samples 8 --out /tmp/sheet.png
      .venv/bin/python -u tools/blender/render_anim_sheet.py --set demon_hunter --cols 6
          (after build_demon_hunter.py -> docs/lookdev/anim_sheet_demon_hunter.png)

Renders the shipped GLBs from src/assets/models (not the Blender scenes), so the sheet shows what
the game gets: the clips as exported, sampled at the given times. The meshopt compression is
stripped first with gltf-transform (Blender's importer needs a native library the pip bpy lacks).
Hero cells: one per clip at its impact / release time or a telling mid frame, seen from behind and
above like the game's follow camera. Enemy cells: attack impact, hit and the last death frame, seen
from the front and above (as the game camera sees an enemy that faces the hero). Each cell prints
the clip name, the sampled time and the clip's extras.events.

Engine: Cycles (CPU, few samples, denoised) - EEVEE needs an OpenGL/Vulkan device, which the
headless bpy module here does not have.
"""
from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import common  # noqa: E402

ROOT = common.ROOT
MODELS = ROOT / "src" / "assets" / "models"
OUT = ROOT / "docs" / "lookdev" / "anim_sheet.png"
FPS = 30
BEHIND = Vector((0.12, 1.0, 0.68))      # hero: game follow camera, behind and above
FRONT = Vector((-0.25, -1.0, 0.62))     # enemies: as the game camera sees them face the hero

# (glb, clip, seconds, view direction, camera distance)
CELLS = [
    ("hero_guardian", "idle", 1.0, BEHIND, 4.4),
    ("hero_guardian", "walk", 0.25, BEHIND, 4.4),
    ("hero_guardian", "run", 0.15, BEHIND, 4.4),
    ("hero_guardian", "attack", 0.35, BEHIND, 4.4),
    ("hero_guardian", "shield_bash", 0.25, BEHIND, 4.4),
    ("hero_guardian", "thunder_clap", 0.45, BEHIND, 4.4),
    ("hero_guardian", "shield_throw", 0.3, BEHIND, 4.4),
    ("hero_guardian", "shield_wall", 0.6, BEHIND, 4.4),
    ("hero_guardian", "block", 0.27, BEHIND, 4.4),
    ("hero_guardian", "roll", 0.2, BEHIND, 4.4),
    ("hero_guardian", "hit", 0.1, BEHIND, 4.4),
    ("hero_guardian", "death", 1.2, BEHIND, 5.4),
    ("hero_guardian", "drink", 0.45, BEHIND, 4.4),
    ("enemy_crab", "attack", 0.35, FRONT, 4.4),
    ("enemy_crab", "hit", 0.1, FRONT, 4.4),
    ("enemy_crab", "death", 1.2, FRONT, 5.4),
    ("enemy_thug", "attack", 0.35, FRONT, 4.4),
    ("enemy_thug", "hit", 0.1, FRONT, 4.4),
    ("enemy_thug", "death", 1.2, FRONT, 5.4),
]

# second hero (tools/blender/build_demon_hunter.py): every clip at its event or a telling frame
HUNTER_CELLS = [
    ("hero_demon_hunter", "idle", 1.0, BEHIND, 4.6),
    ("hero_demon_hunter", "idle", 1.0, FRONT, 4.6),
    ("hero_demon_hunter", "walk", 0.25, BEHIND, 4.6),
    ("hero_demon_hunter", "run", 0.15, BEHIND, 4.6),
    ("hero_demon_hunter", "attack_1", 0.13, BEHIND, 4.6),
    ("hero_demon_hunter", "attack_2", 0.13, BEHIND, 4.6),
    ("hero_demon_hunter", "attack_3", 0.17, BEHIND, 4.6),
    ("hero_demon_hunter", "spin", 0.3, BEHIND, 4.6),
    ("hero_demon_hunter", "dash", 0.13, BEHIND, 4.6),
    ("hero_demon_hunter", "leap_slam", 0.33, BEHIND, 5.4),
    ("hero_demon_hunter", "leap_slam", 0.5, BEHIND, 5.0),
    ("hero_demon_hunter", "throw_glaive", 0.17, BEHIND, 4.6),
    ("hero_demon_hunter", "throw_glaive", 0.3, BEHIND, 4.6),
    ("hero_demon_hunter", "beam", 0.75, FRONT, 4.6),
    ("hero_demon_hunter", "hit", 0.1, BEHIND, 4.6),
    ("hero_demon_hunter", "death", 0.7, BEHIND, 5.0),
    ("hero_demon_hunter", "death", 1.2, BEHIND, 5.0),
    ("hero_demon_hunter", "drink", 0.45, FRONT, 4.6),
]
SETS = {"default": (CELLS, OUT), "demon_hunter": (HUNTER_CELLS, OUT.with_name("anim_sheet_demon_hunter.png"))}
WHO = {"hero_guardian": "Waechter", "enemy_crab": "Krabbe", "enemy_thug": "Schlaeger",
       "hero_demon_hunter": "Jaegerin"}

DECODE_JS = """
import { NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';
import { MeshoptDecoder } from 'meshoptimizer';
await MeshoptDecoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS)
  .registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
const [src, dst] = process.argv.slice(1);
const doc = await io.read(src);
for (const ext of doc.getRoot().listExtensionsUsed()) {
  if (ext.extensionName === 'EXT_meshopt_compression') ext.dispose();
}
await io.write(dst, doc);
console.log(JSON.stringify(doc.getRoot().listAnimations().map((a) => [a.getName(), a.getExtras()])));
"""


def decode(name, work):
    """Copy of a shipped GLB without meshopt compression; returns (path, {clip: extras})."""
    dst = work / f"{name}.glb"
    res = subprocess.run(["node", "--input-type=module", "-e", DECODE_JS, str(MODELS / f"{name}.glb"), str(dst)],
                         cwd=ROOT, check=True, capture_output=True, text=True)
    return dst, dict(json.loads(res.stdout.strip().splitlines()[-1]))


def stage():
    scene = bpy.context.scene
    world = bpy.data.worlds.new("Grey")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.035, 0.035, 0.038, 1)
    bg.inputs["Strength"].default_value = 1.0
    scene.world = world
    bpy.ops.mesh.primitive_plane_add(size=40)
    ground = bpy.context.object
    mat = bpy.data.materials.new("Floor")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.045, 0.045, 0.048, 1)
    bsdf.inputs["Roughness"].default_value = 0.8
    ground.data.materials.append(mat)
    for name, loc, power, size, color in (("Key", (-3.0, 3.5, 5.0), 900, 2.5, (1.0, 0.86, 0.70)),
                                          ("Rim", (3.0, -3.5, 3.5), 500, 2.0, (0.55, 0.85, 1.0)),
                                          ("Fill", (4.0, 4.0, 4.0), 250, 4.0, (0.9, 0.9, 1.0))):
        data = bpy.data.lights.new(name, "AREA")
        data.energy, data.size, data.color = power, size, color
        ob = bpy.data.objects.new(name, data)
        ob.location = loc
        ob.rotation_euler = (Vector((0, 0, 1.0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(ob)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.lens = 50
    scene.collection.objects.link(cam)
    scene.camera = cam
    text = bpy.data.curves.new("Label", "FONT")
    label = bpy.data.objects.new("Label", text)
    tmat = bpy.data.materials.new("LabelMat")
    tmat.use_nodes = True
    nt = tmat.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs["Color"].default_value = (0.95, 0.95, 0.95, 1)
    emit.inputs["Strength"].default_value = 1.0
    nt.links.new(emit.outputs["Emission"], nt.nodes["Material Output"].inputs["Surface"])
    text.materials.append(tmat)
    label.visible_shadow = False
    label.parent = cam
    scene.collection.objects.link(label)
    return cam, label


def import_figure(path, clips):
    """Import one GLB; returns its objects, armature, mesh and {clip name: action}."""
    objs, acts = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in objs]
    rig = next(o for o in new if o.type == "ARMATURE")
    mesh = next(o for o in new if o.type == "MESH")
    actions = {}
    for act in (a for a in bpy.data.actions if a not in acts):
        base, _, num = act.name.rpartition(".")     # a later file's "attack" arrives as "attack.001"
        actions[base if num.isdigit() else act.name] = act
    missing = set(clips) - set(actions)
    if missing:
        raise KeyError(f"{path.name}: no actions for {sorted(missing)} (has {sorted(actions)})")
    return new, rig, mesh, actions


def pose(rig, act, seconds):
    anim = rig.animation_data
    for track in anim.nla_tracks:
        track.mute = True
    anim.action = act
    if getattr(act, "slots", None) and len(act.slots):
        anim.action_slot = act.slots[0]
    frame = seconds * FPS
    bpy.context.scene.frame_set(math.floor(frame), subframe=frame - math.floor(frame))
    bpy.context.view_layer.update()


def aim(cam, label, mesh, direction, distance, text, size):
    deps = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(deps)
    pts = np.array([ev.matrix_world @ v.co for v in ev.data.vertices])
    lo, hi = pts.min(axis=0), pts.max(axis=0)
    centre = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, max(0.45, (lo[2] + hi[2]) / 2)))
    cam.location = centre + direction.normalized() * distance
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    half_h = 0.5 * 36 / cam.data.lens          # sensor fit: the larger (vertical) side
    half_w = half_h * size[0] / size[1]
    label.data.body = text
    label.data.size = half_h * 0.075
    label.location = (-half_w * 0.93, half_h * 0.86, -1.0)


def render_cell(path, size, samples):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 3
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def compose(paths, cols, out, gap=6):
    imgs = []
    for p in paths:
        im = bpy.data.images.load(str(p))
        w, h = im.size
        px = np.empty(w * h * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        imgs.append(px.reshape(h, w, 4))
    h, w = imgs[0].shape[:2]
    rows = -(-len(imgs) // cols)
    H, W = rows * h + (rows + 1) * gap, cols * w + (cols + 1) * gap
    sheet = np.full((H, W, 4), 0.0, dtype=np.float32)
    sheet[..., :3], sheet[..., 3] = 0.012, 1.0
    for i, px in enumerate(imgs):
        r, c = divmod(i, cols)
        y0 = H - (r + 1) * (h + gap)            # Blender images start at the bottom row
        x0 = gap + c * (w + gap)
        sheet[y0:y0 + h, x0:x0 + w] = px
    img = bpy.data.images.new("anim_sheet", W, H)
    img.pixels.foreach_set(sheet.ravel())
    img.filepath_raw, img.file_format = str(out), "PNG"
    img.save()


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--set", choices=sorted(SETS), default="default",
                    help="default: guardian and enemies; demon_hunter: the second hero's clips")
    ap.add_argument("--out", default=None, help="default: docs/lookdev/anim_sheet[_demon_hunter].png")
    ap.add_argument("--samples", type=int, default=24)
    ap.add_argument("--cols", type=int, default=5)
    ap.add_argument("--cell", default="360x430", help="cell size in pixels, WxH")
    args = ap.parse_args()
    cells_spec, default_out = SETS[args.set]
    out = Path(args.out or default_out)
    size = tuple(int(v) for v in args.cell.split("x"))
    work = Path(tempfile.mkdtemp(prefix="anim_sheet_"))

    common.reset_scene()
    bpy.context.scene.render.fps = FPS
    cam, label = stage()
    figures, extras = {}, {}
    for name in dict.fromkeys(c[0] for c in cells_spec):
        path, extras[name] = decode(name, work)
        figures[name] = import_figure(path, extras[name])
    cells = []
    for i, (name, clip, seconds, direction, distance) in enumerate(cells_spec):
        for other, (objs, *_) in figures.items():
            for ob in objs:
                ob.hide_render = other != name
        _, rig, mesh, actions = figures[name]
        pose(rig, actions[clip], seconds)
        events = extras[name][clip].get("events", {})
        ev = " ".join(f"{k} {v:g}s" for k, v in events.items())
        who = WHO[name]
        aim(cam, label, mesh, direction, distance, f"{who}: {clip} @ {seconds:g}s" + (f"\n{ev}" if ev else ""),
            size)
        path = work / f"cell_{i:02d}.png"
        render_cell(path, size, args.samples)
        cells.append(path)
        print(f"[sheet] {name} {clip} @ {seconds}s events={events}")
    compose(cells, args.cols, out)
    print(f"[sheet] wrote {out}")


if __name__ == "__main__":
    main()
