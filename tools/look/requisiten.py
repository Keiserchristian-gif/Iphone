"""Rendert Requisiten für den düsteren Look als Einzelbilder aus dem Blickwinkel des Spiels (50 Grad, ohne Perspektive).
Aufruf: blender -b -P requisiten.py -- <arbeitsordner> <zielordner>     Ergebnis: n_*.png und requisiten.json (Breite, Ankerpunkt)"""
import bpy, sys, os, math, json
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]; WORK, OUT = A[0], A[1]; PPM = 160; ELEV = math.radians(50)
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4
sc.render.film_transparent = True; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
sc.view_settings.view_transform = 'Filmic'; sc.view_settings.look = 'Medium High Contrast'
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .62, .8, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .5
def sun(rot, col, st, ang):
    d = bpy.data.lights.new('s', 'SUN'); d.energy = st; d.color = col; d.angle = math.radians(ang); o = bpy.data.objects.new('s', d); sc.collection.objects.link(o); o.rotation_euler = Vector(rot).normalized().to_track_quat('Z', 'Y').to_euler()
sun((-3, -2.2, 4.2), (1, .95, .88), 3.0, 8); sun((3, 3, 2), (.6, .75, 1), 1.6, 14)      # Hauptlicht von links vorn oben, kühles Gegenlicht
cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.clip_start = .1; cd.clip_end = 80; cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
def pbr(tex, scale, tint):
    m = bpy.data.materials.new(tex); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    tc = nt.nodes.new('ShaderNodeNewGeometry'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (scale,) * 3; nt.links.new(tc.outputs['Position'], mp.inputs['Vector'])
    def img(f, cs):
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(os.path.join(WORK, 'tex', tex, f)); n.image.colorspace_settings.name = cs; n.projection = 'BOX'; n.projection_blend = .25; nt.links.new(mp.outputs['Vector'], n.inputs['Vector']); return n
    d = img('Diffuse.jpg', 'sRGB'); mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1; mix.inputs[2].default_value = (*tint, 1); nt.links.new(d.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs['Color'], b.inputs['Base Color'])
    r = img('Rough.jpg', 'Non-Color'); nt.links.new(r.outputs['Color'], b.inputs['Roughness']); n = img('nor_gl.jpg', 'Non-Color'); nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = 1.4; nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal']); return m
def bounds(objs):
    bpy.context.view_layer.update(); lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        if o.type != 'MESH': continue
        for c in o.bound_box:
            p = o.matrix_world @ Vector(c)
            for i in range(3): lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
    return lo, hi
def modell(name, height, rot=0):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(WORK, 'mod', name, name + '.gltf')); new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new('root', None); sc.collection.objects.link(root)
    for o in new:
        if o.parent is None: o.parent = root
    lo, hi = bounds(new); k = height / (hi.z - lo.z); root.scale = (k, k, k); root.rotation_euler = (0, 0, rot); lo, hi = bounds(new)
    root.location = (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z); return [root] + new
def kasten(loc, size, mat, bevel=.04):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o = bpy.context.object; o.scale = size; bpy.ops.object.transform_apply(scale=True); m = o.modifiers.new('b', 'BEVEL'); m.width = bevel; m.segments = 2; o.data.materials.append(mat); return o
STEIN = pbr('medieval_blocks_03', .9, (.8, .8, .86))
def pfeiler():
    return [kasten((0, 0, .2), (1.3, 1.3, .4), STEIN), kasten((0, 0, 1.6), (.95, .95, 2.6), STEIN, .03), kasten((0, 0, 3.0), (1.25, 1.25, .34), STEIN)]
def stumpf():   # abgebrochener Pfeiler mit Trümmern
    o = [kasten((0, 0, .2), (1.3, 1.3, .4), STEIN), kasten((0, 0, .85), (.95, .95, .95), STEIN, .03)]
    for x, y, s, r in [(.95, -.5, .42, .5), (-.9, -.7, .3, 1.1), (.5, -1.0, .24, .2)]:
        q = kasten((x, y, s / 2), (s * 1.3, s, s), STEIN, .05); q.rotation_euler = (.2, .1, r); o.append(q)
    return o
def faesser():   # drei Fässer als Gruppe
    o = []
    for nm, x, y, h, r in [('Barrel_01', -.42, .1, 1.05, .3), ('barrel_03', .45, .22, 1.0, 1.4), ('Barrel_01', .08, -.5, .9, 2.2)]:
        g = modell(nm, h, r); g[0].location.x += x; g[0].location.y += y; o += g
    return o
JOBS = [('n_pillar', pfeiler), ('n_stump', stumpf), ('n_crate', lambda: modell('wooden_crate_01', .95, .45)),
        ('n_statue', lambda: modell('gothic_statue', 2.7, 0)), ('n_boulder', lambda: modell('boulder_01', 1.25, .8)), ('n_chest', lambda: modell('treasure_chest', .85, math.pi + .35))]
NUR = A[2].split(',') if len(A) > 2 else None
meta = json.load(open(os.path.join(OUT, 'requisiten.json'))) if NUR and os.path.exists(os.path.join(OUT, 'requisiten.json')) else {}
for name, make in JOBS:
    if NUR and name not in NUR: continue
    objs = make(); lo, hi = bounds(objs)
    # Kamera: blickt mit 50 Grad auf die Mitte; Bildgröße so, dass alles hineinpasst
    cz = (lo.z + hi.z) / 2; hw = max(abs(lo.x), abs(hi.x)) + .15; depth = max(abs(lo.y), abs(hi.y)); hv = (hi.z - lo.z) / 2 * math.cos(ELEV) + depth * math.sin(ELEV) + .15
    F = 2 * max(hw, hv); res = int(math.ceil(F * PPM / 2) * 2); cd.ortho_scale = F; sc.render.resolution_x = sc.render.resolution_y = res
    cam.location = (0, -math.cos(ELEV) * 30, cz + math.sin(ELEV) * 30); cam.rotation_euler = (Vector((0, 0, cz)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(OUT, name + '.png'); bpy.ops.render.render(write_still=True)
    # Ankerpunkt: Mitte der Standfläche, in Bildpunkten von oben
    anker_y = res / 2 + (cz * math.cos(ELEV)) * PPM
    meta[name] = {'res': res, 'anker_y': anker_y, 'breite_m': hi.x - lo.x, 'tiefe_m': hi.y - lo.y, 'hoehe_m': hi.z - lo.z}; print('REQ', name, meta[name])
    for o in objs: bpy.data.objects.remove(o, do_unlink=True)
json.dump(meta, open(os.path.join(OUT, 'requisiten.json'), 'w'), indent=1)
