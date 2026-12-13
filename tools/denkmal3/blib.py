"""Blender helpers for the bronze group (Agent denkmal3): mesh from numpy, preview material, camera views like the photos.

Blender axes: x = Unity x (the horse's right), y = Unity z (forward), z = Unity y (up).
"""
import math

import bpy
import numpy as np
from mathutils import Vector


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def to_blender(V):
    V = np.asarray(V, np.float32)
    return np.stack([V[:, 0], V[:, 2], V[:, 1]], 1)


def mesh_object(name, V, F, colors=None, attrs=None, blender_axes=False):
    """V in Unity axes (unless blender_axes); swapping y and z mirrors, so the triangles are turned round."""
    Vb = V if blender_axes else to_blender(V)
    Fb = F if blender_axes else F[:, [0, 2, 1]]
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(Vb))
    me.vertices.foreach_set('co', np.ascontiguousarray(Vb, np.float32).reshape(-1))
    me.loops.add(Fb.size)
    me.loops.foreach_set('vertex_index', np.ascontiguousarray(Fb, np.int32).reshape(-1))
    me.polygons.add(len(Fb))
    me.polygons.foreach_set('loop_start', np.arange(0, Fb.size, 3, dtype=np.int32))
    me.polygons.foreach_set('loop_total', np.full(len(Fb), 3, np.int32))
    me.update(calc_edges=True)
    me.validate(clean_customdata=False)
    me.polygons.foreach_set('use_smooth', np.ones(len(Fb), bool))
    if colors is not None:
        ca = me.color_attributes.new('Patina', 'FLOAT_COLOR', 'POINT')
        rgba = np.concatenate([colors, np.ones((len(colors), 1), np.float32)], 1)
        ca.data.foreach_set('color', np.ascontiguousarray(rgba, np.float32).reshape(-1))
    for k, v in (attrs or {}).items():
        a = me.attributes.new(k, 'FLOAT', 'POINT')
        a.data.foreach_set('value', np.ascontiguousarray(v, np.float32))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def preview_material(name='Bronze'):
    """Colour, metal and smoothness from the vertex attributes (Patina, metal, smooth)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    col = nt.nodes.new('ShaderNodeAttribute'); col.attribute_name = 'Patina'
    met = nt.nodes.new('ShaderNodeAttribute'); met.attribute_name = 'metal'
    sm = nt.nodes.new('ShaderNodeAttribute'); sm.attribute_name = 'smooth'
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
    nt.links.new(col.outputs['Color'], b.inputs['Base Color'])
    nt.links.new(met.outputs['Fac'], b.inputs['Metallic'])
    nt.links.new(sm.outputs['Fac'], inv.inputs[1])
    nt.links.new(inv.outputs[0], b.inputs['Roughness'])
    return m


def texture_material(name, albedo, normal, mask):
    """The game material: albedo, tangent normal map, mask (R metal, A smoothness)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    ta = nt.nodes.new('ShaderNodeTexImage'); ta.image = albedo
    tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = normal; normal.colorspace_settings.name = 'Non-Color'
    tm = nt.nodes.new('ShaderNodeTexImage'); tm.image = mask; mask.colorspace_settings.name = 'Non-Color'
    nm = nt.nodes.new('ShaderNodeNormalMap')
    sep = nt.nodes.new('ShaderNodeSeparateColor')
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
    nt.links.new(ta.outputs['Color'], b.inputs['Base Color'])
    nt.links.new(tn.outputs['Color'], nm.inputs['Color'])
    nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    nt.links.new(tm.outputs['Color'], sep.inputs['Color'])
    nt.links.new(sep.outputs['Red'], b.inputs['Metallic'])
    nt.links.new(tm.outputs['Alpha'], inv.inputs[1])
    nt.links.new(inv.outputs[0], b.inputs['Roughness'])
    return m


def setup_render(samples=24, res=(900, 1100)):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    try:
        sc.cycles.denoiser = 'OPENIMAGEDENOISE'
    except Exception:
        pass
    sc.cycles.max_bounces = 4
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.image_settings.file_format = 'JPEG'
    sc.render.image_settings.quality = 90
    items = [x.identifier for x in sc.view_settings.bl_rna.properties['view_transform'].enum_items]
    sc.view_settings.view_transform = 'AgX' if 'AgX' in items else 'Filmic'
    world = bpy.data.worlds.new('Himmel')
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes['Background']
    bg.inputs['Color'].default_value = (0.55, 0.62, 0.72, 1.0)
    bg.inputs['Strength'].default_value = 1.1
    sun = bpy.data.lights.new('Sonne', 'SUN')
    sun.energy = 3.2
    sun.angle = math.radians(2.5)
    so = bpy.data.objects.new('Sonne', sun)
    so.rotation_euler = (math.radians(40), math.radians(10), math.radians(150))
    sc.collection.objects.link(so)
    # the light stone slab under the group (Blender axes)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-0.76, 0.25, -0.42))
    slab = bpy.context.active_object
    slab.name = 'Platte'
    slab.scale = (9.8, 13.0, 0.84)
    sm = bpy.data.materials.new('Stein'); sm.use_nodes = True
    sm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.42, 0.40, 0.37, 1)
    sm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.85
    slab.data.materials.append(sm)
    cam_data = bpy.data.cameras.new('K')
    cam = bpy.data.objects.new('K', cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


# views in Unity axes (camera position, target, vertical field of view in degrees); the group stands 25.8 m above the
# plaza, so the photos look up at it
VIEWS = {
    'vorn':        ((1.5, -4.0, 42.0), (-0.9, 7.0, 1.0), 22),       # deutsches_eck_00, dk_02
    'vorn_links':  ((-24.0, -6.0, 27.0), (-1.2, 7.0, 0.5), 25),     # dk_06, dk_00
    'seite_rechts': ((34.0, -4.0, 3.0), (0.0, 7.0, 0.0), 26),       # dk_01, deutsches_eck_03
    'hinten':      ((-3.0, -6.0, -38.0), (-1.0, 7.0, 0.0), 24),     # dk_04, dk_05
    'vorn_rechts': ((20.0, -10.0, 26.0), (-0.5, 7.0, 0.5), 27),     # dk_17
    'kopf_kaiser': ((2.5, 11.0, 9.5), (0.1, 12.3, 0.7), 14),        # dk_03 (the head)
    'kopf_pferd':  ((1.0, 8.5, 13.0), (-0.4, 9.4, 5.4), 18),
    'genius':      ((-10.0, 5.0, 14.0), (-3.0, 6.5, 2.6), 30),
    'seite_links': ((-34.0, -4.0, 2.0), (-1.0, 7.0, 0.0), 26),
}


def u2b(p):
    return Vector((p[0], p[2], p[1]))


def render_views(cam, out_dir, names=None, prefix=''):
    import os
    sc = bpy.context.scene
    os.makedirs(out_dir, exist_ok=True)
    files = []
    for name, (pos, aim, fov) in VIEWS.items():
        if names and name not in names:
            continue
        cam.location = u2b(pos)
        d = u2b(aim) - u2b(pos)
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        cam.data.angle = math.radians(fov)
        f = os.path.join(out_dir, prefix + name + '.jpg')
        sc.render.filepath = f
        bpy.ops.render.render(write_still=True)
        files.append(f)
        print('Bild', f, flush=True)
    return files
