"""Game model of the bronze group from the high mesh of build.py (Agent denkmal3).

    <bpy-python> tools/denkmal3/export.py <dir with hoch.npz> [--tex 4096] [--lod0 140000] [--render <out dir>]

1. LOD0 by collapsing the high mesh (about 140 000 triangles), smooth shading, UVs (smart projection, packed)
2. bakes from the high mesh onto LOD0: tangent normal map (MikkTSpace, as Unity), colour (patina) and the mask
   (R metal, G occlusion, A smoothness)
3. LOD1 and LOD2 by collapsing LOD0 further (they keep its UVs and share the one material)
4. writes unity/FPVSim/Assets/FPVSim/Art/Denkmal/reiterstandbild.fbx (Reiterstandbild_L0..2, Achsmarke),
   reiterstandbild_farbe.png, _normal.png, _maske.png, reiterstandbild.json; the LOD file reiterstandbild_lod.blend
   next to hoch.npz; with --render control views of LOD0 with the baked textures (as in the game)
Axes as tools/seilbahn/export_unity.py: data turned 180 degrees about Blender z before the FBX export, so that Unity
(bakeAxisConversion) gets x right, y up, z forward; the axis marker checks it on import.
"""
import json
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import blib  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
UNITY_DIR = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Art', 'Denkmal')
LOD_HEIGHTS = [0.22, 0.06, 0.0015]


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def decimate(ob, target):
    n = tris(ob)
    if n <= target:
        return
    md = ob.modifiers.new('dec', 'DECIMATE')
    md.decimate_type = 'COLLAPSE'
    md.ratio = target / n
    md.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=md.name)


def copy_object(ob, name):
    c = ob.copy(); c.data = ob.data.copy(); c.name = name; c.data.name = name
    bpy.context.scene.collection.objects.link(c)
    return c


def select_only(*obs, active=None):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or obs[0]


def unwrap(ob):
    select_only(ob)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.0015, area_weight=0.0, scale_to_bounds=False)
    try:
        bpy.ops.uv.pack_islands(rotate=True, margin=0.0015)
    except TypeError:
        bpy.ops.uv.pack_islands(margin=0.0015)
    bpy.ops.object.mode_set(mode='OBJECT')


def emit_material(attr, channels=None):
    """Emission from a vertex attribute (for baking colour and mask from the high mesh)."""
    m = bpy.data.materials.new('emit_' + attr)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    em = nt.nodes.new('ShaderNodeEmission')
    nt.links.new(em.outputs[0], out.inputs['Surface'])
    if channels is None:
        a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_name = attr
        nt.links.new(a.outputs['Color'], em.inputs['Color'])
    else:
        comb = nt.nodes.new('ShaderNodeCombineColor')
        for i, ch in enumerate(channels):
            a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_name = ch
            nt.links.new(a.outputs['Fac'], comb.inputs[i])
        nt.links.new(comb.outputs[0], em.inputs['Color'])
    return m


def bake(high, low, kind, image, mat_high=None, extrusion=0.06, ray=0.12):
    sc = bpy.context.scene
    low.data.materials.clear()
    lm = bpy.data.materials.new('bake_target'); lm.use_nodes = True
    tn = lm.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = image
    lm.node_tree.nodes.active = tn
    low.data.materials.append(lm)
    if mat_high is not None:
        high.data.materials.clear(); high.data.materials.append(mat_high)
    select_only(high, low, active=low)
    sc.render.bake.use_selected_to_active = True
    sc.render.bake.cage_extrusion = extrusion
    sc.render.bake.max_ray_distance = ray
    sc.render.bake.margin = 8
    sc.render.bake.margin_type = 'EXTEND'
    if kind == 'NORMAL':
        sc.render.bake.normal_space = 'TANGENT'
        bpy.ops.object.bake(type='NORMAL')
    else:
        bpy.ops.object.bake(type='EMIT')


def new_image(name, size, alpha=False, non_color=False):
    img = bpy.data.images.new(name, size, size, alpha=alpha, float_buffer=False)
    if non_color:
        img.colorspace_settings.name = 'Non-Color'
    return img


def save_png(img, path, mode='RGB'):
    img.filepath_raw = path
    img.file_format = 'PNG'
    sc = bpy.context.scene
    s = sc.render.image_settings
    s.file_format = 'PNG'; s.color_mode = mode; s.color_depth = '8'; s.compression = 90
    img.save_render(path, scene=sc)


def axis_marker():
    """A small tetrahedron round (0.3 right, 0.7 up, 0.5 forward) in Unity axes."""
    c = np.array([0.3, 0.7, 0.5]); e = 0.05
    V = np.array([c + [e, 0, 0], c + [-e, e, 0], c + [-e, -e, e], c + [-e, -e, -e]], np.float32)
    F = np.array([[0, 1, 2], [0, 2, 3], [0, 3, 1], [1, 3, 2]], np.int32)
    return blib.mesh_object('Achsmarke', V, F)


def export_fbx(objs, path):
    rot = Matrix.Rotation(math.pi, 4, 'Z')
    for o in objs:
        o.data.transform(rot); o.data.update()
    select_only(*objs)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             mesh_smooth_type='OFF', use_tspace=False, use_triangles=True, add_leaf_bones=False,
                             path_mode='STRIP', embed_textures=False, use_mesh_modifiers=True, bake_anim=False)
    for o in objs:
        o.data.transform(rot.inverted()); o.data.update()


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    src = a[0]
    tex = int(a[a.index('--tex') + 1]) if '--tex' in a else 4096
    lod0 = int(a[a.index('--lod0') + 1]) if '--lod0' in a else 140000
    rdir = a[a.index('--render') + 1] if '--render' in a else None
    unity = a[a.index('--unity') + 1] if '--unity' in a else UNITY_DIR
    t0 = time.time()
    d = np.load(os.path.join(src, 'hoch.npz'))
    blib.reset()
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 1
    mask_rgb = np.stack([d['metal'], d['ao'], d['smooth']], 1)
    high = blib.mesh_object('Hoch', d['V'], d['F'], colors=d['col'],
                            attrs=dict(metal=d['metal'], ao=d['ao'], smooth=d['smooth']))
    print(f'high mesh {tris(high)} triangles ({time.time() - t0:.0f} s)', flush=True)
    low = copy_object(high, 'Reiterstandbild_L0')
    decimate(low, lod0)
    for p in low.data.polygons:
        p.use_smooth = True
    print(f'LOD0 {tris(low)} triangles ({time.time() - t0:.0f} s)', flush=True)
    unwrap(low)
    print(f'UVs ({time.time() - t0:.0f} s)', flush=True)

    img_n = new_image('normal', tex, non_color=True)
    bake(high, low, 'NORMAL', img_n)
    print(f'normal map ({time.time() - t0:.0f} s)', flush=True)
    img_c = new_image('farbe', tex)
    bake(high, low, 'EMIT', img_c, emit_material('Patina'))
    img_m = new_image('maske', tex // 2, non_color=True)
    bake(high, low, 'EMIT', img_m, emit_material('mask', channels=('metal', 'ao', 'smooth')))
    print(f'colour and mask ({time.time() - t0:.0f} s)', flush=True)
    # mask: R metal, G occlusion, B 0, A smoothness (URP Lit's metallic map with smoothness in alpha)
    px = np.array(img_m.pixels[:], np.float32).reshape(-1, 4)
    rgba = np.stack([px[:, 0], px[:, 1], np.zeros(len(px), np.float32), px[:, 2]], 1)
    img_mask = new_image('maske_rgba', tex // 2, alpha=True, non_color=True)
    img_mask.pixels.foreach_set(rgba.reshape(-1))

    os.makedirs(unity, exist_ok=True)
    save_png(img_n, os.path.join(unity, 'reiterstandbild_normal.png'))
    save_png(img_c, os.path.join(unity, 'reiterstandbild_farbe.png'))
    save_png(img_mask, os.path.join(unity, 'reiterstandbild_maske.png'), mode='RGBA')

    # LOD1, LOD2 from LOD0 (same UVs, same material)
    low.data.materials.clear()
    lods = [low]
    for i, target in ((1, 36000), (2, 9000)):
        o = copy_object(low, 'Reiterstandbild_L%d' % i)
        decimate(o, target)
        lods.append(o)
    counts = [tris(o) for o in lods]
    print('LOD triangles', counts, flush=True)
    game = bpy.data.materials.new('Reiterstandbild')
    for o in lods:
        o.data.materials.append(game)
    bpy.data.objects.remove(high)
    marker = axis_marker()
    export_fbx(lods + [marker], os.path.join(unity, 'reiterstandbild.fbx'))
    with open(os.path.join(unity, 'reiterstandbild.json'), 'w') as f:
        json.dump(dict(lodHeights=LOD_HEIGHTS, triangles=counts, occlusion=0.6, texture=tex,
                       quelle='tools/denkmal3 (build.py, export.py)'), f, indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(src, 'reiterstandbild_lod.blend'), compress=True)
    print(f'exported ({time.time() - t0:.0f} s)', flush=True)

    if rdir:
        mat = blib.texture_material('Spiel', img_c, img_n, img_mask)
        for o in lods:
            o.data.materials.clear(); o.data.materials.append(mat)
        bpy.data.objects.remove(marker)
        cam = blib.setup_render(32, (900, 1100))
        for i, o in enumerate(lods):
            for p in lods:
                p.hide_render = p is not o
            names = None if i == 0 else ['vorn_links']
            blib.render_views(cam, rdir, names, prefix='L%d_' % i)


if __name__ == '__main__':
    main()
