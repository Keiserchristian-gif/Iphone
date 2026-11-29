"""Rendert Figuren aus GLB-Dateien mit Blender (Cycles) zu Einzelbildern für die Sprite-Bögen.

Aufruf:  blender -b -P brender.py -- job.json
job.json: { "out": "<Ordner>", "samples": 24, "sets": [ {
    "name": "K_B_run",            Name des Satzes; Bilder landen in <out>/<name>/r<zeile>_c<spalte>.png
    "model": "knight_run.glb",    Figur (Netz und Skelett)
    "anim":  "knight_run.glb",    Datei, aus der die Bewegung kommt (gleiches Skelett), Standard: model
    "cell": 512, "ppm": 160, "times": [...], "dirs": [...],
    "mode": 0|1|2,                0 alles, 1 nur Kopf (Körper verdeckt nur), 2 nur Helmbusch
    "plume": true, "track": true, "rot": [1.5708, 0, 0],
    "tint": [r, g, b], "emis": [r, g, b, stärke], "scale": 1.0 } ] }
"""
import bpy, sys, json, math, os, struct, time
import numpy as np
from mathutils import Matrix, Vector, Euler

job = json.load(open(sys.argv[sys.argv.index('--') + 1]))
HERE = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--') + 1]))
OUT = job.get('out', os.path.join(HERE, 'out'))
GLB = job.get('glb', os.path.join(HERE, 'glb'))
ELEV = math.radians(50)
TARGET_Z = 0.9
CONV = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # glTF (Y oben) -> Blender (Z oben)

# ---------- Szene ----------
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.cycles.samples = job.get('samples', 24)
sc.cycles.use_denoising = True
sc.cycles.use_adaptive_sampling = True
sc.cycles.max_bounces = 3
sc.render.film_transparent = True
sc.render.use_persistent_data = True
sc.render.image_settings.file_format = 'PNG'
sc.render.image_settings.color_mode = 'RGBA'
sc.render.threads_mode = 'AUTO'
sc.view_settings.view_transform = job.get('view', 'Filmic')
sc.view_settings.look = job.get('look', 'Medium High Contrast')
sc.view_settings.exposure = job.get('exposure', 0.0)
sc.render.fps = 24

world = bpy.data.worlds.new('w'); sc.world = world; world.use_nodes = True
nt = world.node_tree; bg = nt.nodes['Background']
grad = nt.nodes.new('ShaderNodeTexGradient'); tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping'); ramp = nt.nodes.new('ShaderNodeValToRGB')
mp.inputs['Rotation'].default_value = (0, -math.pi / 2, 0)
nt.links.new(tc.outputs['Generated'], mp.inputs['Vector']); nt.links.new(mp.outputs['Vector'], grad.inputs['Vector']); nt.links.new(grad.outputs['Fac'], ramp.inputs['Fac'])
ramp.color_ramp.elements[0].color = (0.30, 0.24, 0.16, 1); ramp.color_ramp.elements[0].position = 0.42     # Boden: warmes Streulicht
ramp.color_ramp.elements[1].color = (0.62, 0.74, 1.0, 1); ramp.color_ramp.elements[1].position = 0.62      # Himmel
nt.links.new(ramp.outputs['Color'], bg.inputs['Color']); bg.inputs['Strength'].default_value = job.get('sky', 0.55)

def sun(name, rot, col, strength, angle):
    d = bpy.data.lights.new(name, 'SUN'); d.energy = strength; d.color = col; d.angle = math.radians(angle)
    o = bpy.data.objects.new(name, d); sc.collection.objects.link(o)
    v = Vector(rot).normalized(); o.rotation_euler = v.to_track_quat('Z', 'Y').to_euler()   # Lampe steht bei v und leuchtet zum Ursprung
    return o
sun('sun', (-3, -2.2, 4.2), (1.0, 0.86, 0.66), job.get('sun', 3.4), 6)
sun('rim', (3, 3, 2), (1.0, 0.72, 0.48), job.get('rim', 1.6), 12)

camd = bpy.data.cameras.new('cam'); camd.type = 'ORTHO'; camd.clip_start = 0.1; camd.clip_end = 60
cam = bpy.data.objects.new('cam', camd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (0, -math.cos(ELEV) * 10, TARGET_Z + math.sin(ELEV) * 10)
cam.rotation_euler = (Vector((0, 0, TARGET_Z)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

# ---------- GLB lesen: Ruhelage der Knochen im glTF-Raum (aus den inversen Bindematrizen) ----------
def gltf_rest(path):
    f = open(path, 'rb'); magic, ver, length = struct.unpack('<III', f.read(12))
    clen, ctype = struct.unpack('<II', f.read(8)); js = json.loads(f.read(clen))
    blen, btype = struct.unpack('<II', f.read(8)); binb = f.read(blen); f.close()
    skin = js['skins'][0]; acc = js['accessors'][skin['inverseBindMatrices']]; bv = js['bufferViews'][acc['bufferView']]
    off = bv.get('byteOffset', 0) + acc.get('byteOffset', 0)
    arr = np.frombuffer(binb, dtype='<f4', count=acc['count'] * 16, offset=off).reshape(-1, 4, 4)
    rest = {}
    for j, m in zip(skin['joints'], arr):
        M = Matrix(m.T.tolist()).inverted()            # glTF speichert spaltenweise
        loc, rot, scl = M.decompose(); rest[js['nodes'][j]['name']] = Matrix.Translation(loc) @ rot.to_matrix().to_4x4()
    return rest

class Fig:
    pass
cache = {}
def find(names, pat):
    import re
    for n in names:
        if re.search(pat, n, re.I): return n
    return None

def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    f = Fig(); f.objs = new
    f.arm = next(o for o in new if o.type == 'ARMATURE')
    f.meshes = [o for o in new if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)]
    for o in new:
        if o.type == 'MESH' and o not in f.meshes: o.hide_render = True; o['junk'] = 1
    f.action = f.arm.animation_data.action if f.arm.animation_data else None
    f.rest = gltf_rest(path)
    f.root = bpy.data.objects.new('root', None); sc.collection.objects.link(f.root)
    for o in new:
        if o.parent is None: o.parent = f.root
    return f

def split_head(f):
    """trennt den Kopf als eigenes Objekt ab, damit Helm und Körper getrennte Ebenen ergeben"""
    import bmesh, re
    f.head = []
    for o in list(f.meshes):
        hid = [g.index for g in o.vertex_groups if re.match(r'^(head|head_end|headfront)$', g.name, re.I)]
        if not hid: continue
        isHead = [sum(g.weight for g in v.groups if g.group in hid) > 0.5 for v in o.data.vertices]
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode='EDIT'); bm = bmesh.from_edit_mesh(o.data)
        for face in bm.faces: face.select = sum(isHead[v.index] for v in face.verts) * 2 > len(face.verts)
        bmesh.update_edit_mesh(o.data)
        before = set(bpy.data.objects)
        try: bpy.ops.mesh.separate(type='SELECTED')
        except Exception as e: print('split', e)
        bpy.ops.object.mode_set(mode='OBJECT')
        f.head += [x for x in bpy.data.objects if x not in before]
    f.body = [o for o in f.meshes if o not in f.head]

def mat_std(name, col, metal, rough, emis=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if emis: b.inputs['Emission Color'].default_value = (*emis[:3], 1); b.inputs['Emission Strength'].default_value = emis[3]
    return m

def make_plume(f):
    hair = mat_std('plume', (1, 1, 1), 0, 0.75); f.plume = []
    for (y, z, sx, sy, sz) in [(0.035, 0.01, 0.04, 0.05, 0.06), (0.045, -0.06, 0.045, 0.055, 0.07), (0.02, -0.125, 0.04, 0.05, 0.06)]:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=1)
        o = bpy.context.active_object; o.data.materials.append(hair); bpy.ops.object.shade_smooth()
        o['loc'] = (0, y, z); o['scl'] = (sx, sy, sz); f.plume.append(o)

def bone_world(f, name):
    """Weltmatrix des Knochens in glTF-Achsen (ohne Skalierung), so wie three.js sie liefert.
    Die Lage kommt direkt aus Blender, nur die Drehung aus der Bindematrix: das ist unabhängig davon, ob die Datei in Metern oder Zentimetern rechnet."""
    pb = f.arm.pose.bones[name]
    skin = f.arm.matrix_world @ pb.matrix @ pb.bone.matrix_local.inverted()
    rot = skin.to_quaternion().to_matrix() @ CONV.to_3x3() @ f.rest[name].to_3x3()
    return Matrix.Translation(f.arm.matrix_world @ pb.head) @ rot.to_4x4()

def tint_materials(f, tint, emis):
    for o in f.meshes:
        for m in o.data.materials:
            if not m or not m.use_nodes: continue
            b = m.node_tree.nodes.get('Principled BSDF')
            if not b: continue
            if tint:
                src = b.inputs['Base Color'].links[0].from_socket if b.inputs['Base Color'].links else None
                mix = m.node_tree.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
                if src: m.node_tree.links.new(src, mix.inputs[6])
                else: mix.inputs[6].default_value = b.inputs['Base Color'].default_value
                mix.inputs[7].default_value = (*tint, 1); m.node_tree.links.new(mix.outputs[2], b.inputs['Base Color'])
            if emis: b.inputs['Emission Color'].default_value = (*emis[:3], 1); b.inputs['Emission Strength'].default_value = emis[3]

def zone_materials(f, Z):
    """Färbt dunklen Stoff oberhalb einer Körperhöhe (Anteil 0..1 der Figur) ein; helle Haut bleibt, wie sie ist."""
    for o in f.meshes:
        for m in o.data.materials:
            if not m or not m.use_nodes: continue
            nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
            if not b or not b.inputs['Base Color'].links: continue
            src = b.inputs['Base Color'].links[0].from_socket; N = nt.nodes.new; L = nt.links.new
            tc = N('ShaderNodeTexCoord'); sx = N('ShaderNodeSeparateXYZ'); L(tc.outputs['Generated'], sx.inputs[0])
            mz = N('ShaderNodeMapRange'); L(sx.outputs[Z.get('axis', 'Z')], mz.inputs[0]); mz.inputs[1].default_value = Z['z'] - .015; mz.inputs[2].default_value = Z['z'] + .015
            hsv = N('ShaderNodeSeparateColor'); hsv.mode = 'HSV'; L(src, hsv.inputs[0])
            mv = N('ShaderNodeMapRange'); L(hsv.outputs[2], mv.inputs[0]); mv.inputs[1].default_value = Z.get('vmax', .5) + .06; mv.inputs[2].default_value = Z.get('vmax', .5) - .06
            fac = N('ShaderNodeMath'); fac.operation = 'MULTIPLY'; L(mz.outputs[0], fac.inputs[0]); L(mv.outputs[0], fac.inputs[1])
            val = N('ShaderNodeMath'); val.operation = 'MULTIPLY'; L(hsv.outputs[2], val.inputs[0]); val.inputs[1].default_value = Z.get('gain', 1.8)
            cc = N('ShaderNodeCombineColor'); cc.mode = 'HSV'; cc.inputs[0].default_value = Z['h']; cc.inputs[1].default_value = Z['s']; L(val.outputs[0], cc.inputs[2])
            mix = N('ShaderNodeMix'); mix.data_type = 'RGBA'; L(fac.outputs[0], mix.inputs[0]); L(src, mix.inputs[6]); L(cc.outputs[0], mix.inputs[7]); L(mix.outputs[2], b.inputs['Base Color'])

def figure(model, anim, tint, emis, zone=None):
    key = (model, anim, json.dumps(tint), json.dumps(emis), json.dumps(zone))
    if key in cache: return cache[key]
    f = load(os.path.join(GLB, model)); split_head(f); make_plume(f)
    if tint or emis: tint_materials(f, tint, emis)
    if zone: zone_materials(f, zone)
    f.hips = find([b.name for b in f.arm.pose.bones], r'hips$'); f.hand = find(f.rest.keys(), r'right.?hand$')
    f.spine = find(f.rest.keys(), r'^spine01$') or f.hips; f.top = find(f.rest.keys(), r'^head_end$') or find(f.rest.keys(), r'^head$')
    if anim and anim != model:
        a = load(os.path.join(GLB, anim)); act = a.action
        # Bewegung einer anderen Figur mit gleichem Skelett übernehmen; Höhe der Hüfte an die Körpergröße anpassen
        k = f.arm.data.bones[f.hips].head_local.length / max(1e-6, a.arm.data.bones[f.hips].head_local.length)
        act = act.copy()
        for fc in act.fcurves:
            if fc.data_path.endswith('location') and f.hips in fc.data_path:
                for kp in fc.keyframe_points: kp.co[1] *= k; kp.handle_left[1] *= k; kp.handle_right[1] *= k
        if not f.arm.animation_data: f.arm.animation_data_create()
        f.arm.animation_data.action = act; f.action = act
        for o in a.objs: bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.objects.remove(a.root, do_unlink=True)
    cache[key] = f; return f

def show(f, on):
    for o in f.objs + f.head + f.plume + [f.root]:
        try: o.hide_render = (not on) or bool(o.get('junk'))
        except ReferenceError: pass

def project(p, cell, F):
    v = cam.matrix_world.inverted() @ p
    return ((v.x / F + .5) * cell, (.5 - v.y / F) * cell, v.z)     # v.z: größer = näher an der Kamera

for s in job['sets']:
    t0 = time.time()
    f = figure(s['model'], s.get('anim'), s.get('tint'), s.get('emis'), s.get('zone'))
    for g in cache.values(): show(g, g is f)
    sc.render.fps = 24
    cell = s['cell']; ppm = s.get('ppm', 120); F = cell / ppm
    camd.ortho_scale = F; sc.render.resolution_x = sc.render.resolution_y = cell; sc.render.resolution_percentage = 100
    mode = s.get('mode', 0); k = s.get('scale', 1.0); f.root.scale = (k, k, k)
    sc.cycles.samples = s.get('samples', job.get('samples', 24))
    for o in f.body: o.is_holdout = mode in (1, 2); o.hide_render = mode == 3
    for o in f.head: o.is_holdout = mode == 2; o.hide_render = False
    for o in f.plume: o.hide_render = not (s.get('plume') and mode != 1); o.is_holdout = False
    rot = Euler(s.get('rot', [0, 0, 0]), 'XYZ').to_matrix().to_4x4()
    odir = os.path.join(OUT, s['name']); os.makedirs(odir, exist_ok=True)
    track = []
    for r, th in enumerate(s['dirs']):
        for c, t in enumerate(s['times']):
            fr = t * 24.0
            sc.frame_set(int(math.floor(fr)), subframe=fr - math.floor(fr))
            f.root.location = (0, 0, 0); f.root.rotation_euler = (0, 0, math.pi / 2 - th - s.get('off', 0)); bpy.context.view_layer.update()
            if s.get('center', True):
                h = f.arm.matrix_world @ f.arm.pose.bones[f.hips].head
                f.root.location = (-h.x, -h.y, 0); bpy.context.view_layer.update()
            if s.get('lift'):   # nur der Kopf: auf Bildmitte heben
                hb = f.arm.matrix_world @ f.arm.pose.bones[find([b.name for b in f.arm.pose.bones], r'^head$')].head
                f.root.location = (-hb.x, -hb.y, TARGET_Z - hb.z - 0.05 * k); bpy.context.view_layer.update()
            if f.plume and f.top:
                B = bone_world(f, f.top)
                for o in f.plume: o.matrix_world = B @ Matrix.Translation(Vector(o['loc']) * k) @ Matrix.Diagonal((*[v * k for v in o['scl']], 1))
            if s.get('track'):
                P = bone_world(f, find(f.rest.keys(), r'left.?hand$') if s.get('hand') == 'left' else f.hand) @ rot
                g = project(P @ Vector((0, 0, 0)), cell, F); tp = project(P @ Vector((0, 1, 0)), cell, F); sd = project(P @ Vector((1, .5, 0)), cell, F); mid = project(P @ Vector((0, .5, 0)), cell, F)
                sp = project(bone_world(f, f.spine).translation, cell, F)
                cross = (tp[0] - g[0]) * (sd[1] - g[1]) - (tp[1] - g[1]) * (sd[0] - g[0])
                track.append([round(g[0], 1), round(g[1], 1), round(tp[0], 1), round(tp[1], 1), 1 if mid[2] > sp[2] else 0, 1 if cross > 0 else -1])
            if mode in (1, 2) and f.top:   # Kopf und Helmbusch: nur den Bildausschnitt um den Kopf rechnen
                hp = project(bone_world(f, f.top).translation, cell, F); m = 0.62 * ppm * k / cell
                sc.render.use_border = True; sc.render.use_crop_to_border = False
                sc.render.border_min_x = max(0, hp[0] / cell - m); sc.render.border_max_x = min(1, hp[0] / cell + m)
                sc.render.border_min_y = max(0, 1 - hp[1] / cell - m); sc.render.border_max_y = min(1, 1 - hp[1] / cell + m)
            else: sc.render.use_border = False
            if not s.get('dry'):
                sc.render.filepath = os.path.join(odir, 'r%d_c%d.png' % (r, c)); bpy.ops.render.render(write_still=True)
    if track: json.dump(track, open(os.path.join(odir, 'track.json'), 'w'))
    json.dump({'cols': len(s['times']), 'rows': len(s['dirs']), 'cell': cell, 'ppm': ppm}, open(os.path.join(odir, 'set.json'), 'w'))
    print('SET %s %d Bilder %.1fs' % (s['name'], len(s['dirs']) * len(s['times']), time.time() - t0), flush=True)
