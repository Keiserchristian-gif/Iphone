"""Shared helpers for headless Blender (bpy) asset scripts. Run with .venv/bin/python."""
from __future__ import annotations

from pathlib import Path

import bpy

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "assets-src"


def reset_scene() -> None:
    """Empty the current file (factory settings, no startup scene objects)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load_polyhaven_model(model_id: str) -> bpy.types.Object:
    """Import assets-src/polyhaven/<id>/ (glTF, else .blend) and return the joined/parent object."""
    folder = ASSETS / "polyhaven" / model_id
    before = set(bpy.data.objects)
    gltf = next(iter(sorted(folder.glob("*.gltf"))), None)
    if gltf:
        bpy.ops.import_scene.gltf(filepath=str(gltf))
    else:
        blend = next(iter(sorted(folder.glob("*.blend"))), None)
        if blend is None:
            raise FileNotFoundError(f"no gltf/blend for Poly Haven model {model_id} in {folder}")
        with bpy.data.libraries.load(str(blend), link=False) as (src, dst):
            dst.objects = src.objects
        for ob in dst.objects:
            bpy.context.scene.collection.objects.link(ob)
    new = [o for o in bpy.data.objects if o not in before]
    if not new:
        raise RuntimeError(f"importing {model_id} created no objects")
    roots = [o for o in new if o.parent is None]
    return roots[0]


def make_pbr_material(name: str, ambientcg_id: str,
                      tint: tuple | None = None) -> bpy.types.Material:
    """Principled material from assets-src/ambientcg/<id>/ 1K-JPG maps; optional RGBA tint on color."""
    folder = ASSETS / "ambientcg" / ambientcg_id
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]

    def tex(suffix: str, colorspace: str) -> bpy.types.Node | None:
        path = folder / f"{ambientcg_id}_1K-JPG_{suffix}.jpg"
        if not path.exists():
            return None
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(str(path), check_existing=True)
        node.image.colorspace_settings.name = colorspace
        return node

    color = tex("Color", "sRGB")
    if color:
        out = color.outputs["Color"]
        if tint:
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            mix.inputs["B"].default_value = tuple(tint) if len(tint) == 4 else (*tint, 1.0)
            nt.links.new(out, mix.inputs["A"])
            out = mix.outputs["Result"]
        nt.links.new(out, bsdf.inputs["Base Color"])
    rough = tex("Roughness", "Non-Color")
    if rough:
        nt.links.new(rough.outputs["Color"], bsdf.inputs["Roughness"])
    normal = tex("NormalGL", "Non-Color")
    if normal:
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(normal.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def export_glb(path: str, objects: list | None = None, **options) -> None:
    """Export objects (default: whole scene) to a binary glTF; creates parent folders.

    options are passed on to bpy.ops.export_scene.gltf (e.g. animation or skinning settings).
    """
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    if objects is not None:
        bpy.ops.object.select_all(action="DESELECT")
        for o in objects:
            o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(path), export_format="GLB",
                              use_selection=objects is not None, export_apply=True, **options)


def bake_lightmap(objs: list, size: int = 512, samples: int = 16, *,
                  bake_type: str = "COMBINED", pass_filter: set | None = None,
                  margin: int | None = None) -> bpy.types.Image:
    """Bake lighting (Cycles, CPU) of objs into one float image via their active UV map.

    Objects need a non-overlapping UV layout (e.g. bpy.ops.uv.smart_project) beforehand.
    Defaults bake the combined result. For a pure light map pass bake_type="DIFFUSE" and
    pass_filter={"DIRECT", "INDIRECT"} (light without surface colour). margin is the island
    bleed in pixels. Cycles does not denoise bakes (use_denoising is ignored), so filter the
    result yourself if the sample count leaves grain.
    """
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    img = bpy.data.images.new("lightmap", size, size, float_buffer=True)
    for ob in objs:
        if not ob.material_slots:
            ob.data.materials.append(bpy.data.materials.new(f"{ob.name}_mat"))
        for slot in ob.material_slots:
            mat = slot.material
            mat.use_nodes = True
            nodes = mat.node_tree.nodes
            node = next((n for n in nodes if n.type == "TEX_IMAGE" and n.image == img), None)
            if node is None:  # materials shared between objects get one target node
                node = nodes.new("ShaderNodeTexImage")
                node.image = img
            nodes.active = node  # bake target
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    kwargs = {"type": bake_type}
    if pass_filter is not None:
        kwargs["pass_filter"] = pass_filter
    if margin is not None:
        kwargs["margin"] = margin
    bpy.ops.object.bake(**kwargs)
    return img
