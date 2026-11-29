"""Giftschleim: ein vollständig in Blender erzeugtes Modell (kein Skelett), als Bildfolgen für die Sprite-Bögen.
Aufruf: blender -b -P bslime.py -- <ausgabeordner> [ppm] [zelle]"""
import bpy, sys, json, math, os
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]
OUT = args[0]; PPM = int(args[1]) if len(args) > 1 else 140; CELL = int(args[2]) if len(args) > 2 else 288
ELEV = math.radians(50); TARGET_Z = 0.9

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 6
sc.render.film_transparent = True; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
sc.view_settings.view_transform = 'Filmic'; sc.view_settings.look = 'Medium High Contrast'
sc.render.resolution_x = sc.render.resolution_y = CELL
world = bpy.data.worlds.new('w'); sc.world = world; world.use_nodes = True
world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.5, 0.6, 0.8, 1); world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.5

def sun(name, pos, col, strength, angle):
    d = bpy.data.lights.new(name, 'SUN'); d.energy = strength; d.color = col; d.angle = math.radians(angle)
    o = bpy.data.objects.new(name, d); sc.collection.objects.link(o); o.rotation_euler = Vector(pos).normalized().to_track_quat('Z', 'Y').to_euler()
sun('sun', (-1.4, -2.2, 4.2), (1.0, 0.9, 0.75), 3.2, 6); sun('rim', (2, 3, 2), (0.7, 1.0, 0.6), 1.8, 12)
camd = bpy.data.cameras.new('cam'); camd.type = 'ORTHO'; camd.ortho_scale = CELL / PPM
cam = bpy.data.objects.new('cam', camd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (0, -math.cos(ELEV) * 10, TARGET_Z + math.sin(ELEV) * 10)
cam.rotation_euler = (Vector((0, 0, TARGET_Z)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

def mat(name, col, rough, trans, emis=None, es=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Transmission Weight'].default_value = trans; b.inputs['IOR'].default_value = 1.35
    if emis: b.inputs['Emission Color'].default_value = (*emis, 1); b.inputs['Emission Strength'].default_value = es
    return m

R0 = 0.42
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=5, radius=R0); body = bpy.context.active_object; bpy.ops.object.shade_smooth()
body.data.materials.append(mat('slime', (0.16, 0.62, 0.10), 0.12, 0.72, (0.25, 0.9, 0.12), 0.25))
tex = bpy.data.textures.new('n', 'CLOUDS'); tex.noise_scale = 0.38
emp = bpy.data.objects.new('noiseO', None); sc.collection.objects.link(emp)
dm = body.modifiers.new('d', 'DISPLACE'); dm.texture = tex; dm.strength = 0.16; dm.mid_level = 0.5; dm.texture_coords = 'OBJECT'; dm.texture_coords_object = emp
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=0.15); core = bpy.context.active_object; bpy.ops.object.shade_smooth()
core.data.materials.append(mat('core', (0.9, 1.0, 0.3), 0.4, 0, (0.75, 1.0, 0.2), 9)); core.parent = body; core.location = (0.03, 0.02, 0.02)
bub = []
for i, (x, y, z, r) in enumerate([(0.2, -0.12, 0.12, 0.05), (-0.18, 0.1, 0.16, 0.04), (0.05, 0.2, -0.05, 0.035), (-0.1, -0.2, 0.02, 0.045), (0.22, 0.1, -0.08, 0.03)]):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=r); o = bpy.context.active_object; bpy.ops.object.shade_smooth()
    o.data.materials.append(mat('b%d' % i, (0.8, 1.0, 0.6), 0.05, 0.9, (0.6, 1.0, 0.3), 1.5)); o.parent = body; o.location = (x, y, z); bub.append(o)

def pose(sxy, sz, lift, phase):
    body.scale = (sxy, sxy, sz); body.location = (0, 0, R0 * sz * 0.86 + lift); emp.location = (phase * 0.35, phase * 0.2, phase * 0.5)

SETS = {
    'run': [(1 / math.sqrt(1 + .34 * math.sin(2 * math.pi * i / 8)), 1 + .34 * math.sin(2 * math.pi * i / 8), max(0, math.sin(2 * math.pi * i / 8)) * .22, i * .5) for i in range(8)],
    'idle': [(1 + .05 * math.cos(2 * math.pi * i / 4), 1 - .07 * math.cos(2 * math.pi * i / 4), 0, i * .4) for i in range(4)],
    'atk': [(1.0, 1.0, 0, 0), (0.86, 1.3, .04, .5), (0.8, 1.42, .1, 1), (1.3, .7, 0, 1.5), (1.55, .5, 0, 2), (1.2, .82, 0, 2.5)],
}
for an, frames in SETS.items():
    d = os.path.join(OUT, 'F_slime_' + an); os.makedirs(d, exist_ok=True)
    for c, f in enumerate(frames):
        pose(*f); sc.render.filepath = os.path.join(d, 'r0_c%d.png' % c); bpy.ops.render.render(write_still=True)
    json.dump({'cols': len(frames), 'rows': 1, 'cell': CELL, 'ppm': PPM}, open(os.path.join(d, 'set.json'), 'w'))
    json.dump([[0, 0, 0, 0, 0, 1]] * len(frames), open(os.path.join(d, 'track.json'), 'w'))
    print('SET slime', an, len(frames), flush=True)
