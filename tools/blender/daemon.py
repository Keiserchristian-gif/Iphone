# Dämonenjäger: baut aus der Schurkenfigur (rogue.glb, gleiches Skelett wie alle Bewegungen) eine neue Figur dh.glb.
# Kapuze und Maske werden dunkelviolett, dazu Hörner, leuchtende Augen und ein zerrissener Umhang. Alle Teile hängen am Skelett.
# Aufruf: blender -b -P daemon.py -- <rogue.glb> <dh.glb> [vorschau.png]
import bpy, sys, math, bmesh
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]; SRC, DST = args[0], args[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = next(o for o in bpy.data.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers))

# --- Stoff umfärben: rote Kapuze, Maske und Gürtel -> dunkles Violett ---
def recolor(img):
    w, h = img.size; px = np.array(img.pixels[:], np.float32).reshape(-1, 4); rgb = px[:, :3]
    mx = rgb.max(1); mn = rgb.min(1); d = mx - mn; s = np.where(mx > 1e-5, d / np.maximum(mx, 1e-5), 0)
    r, g, b = rgb[:, 0], rgb[:, 1], rgb[:, 2]
    red = (r >= g) & (r >= b) & (s > .38) & ((g - b) < d * .35) & (mx > .04)       # Rot bis leicht purpur
    lum = mx[red]
    rgb[red] = np.stack([lum * .42, lum * .2, lum * .62], 1)
    px[:, :3] = rgb; out = bpy.data.images.new(img.name + '_dh', w, h, alpha=True); out.pixels = px.ravel().tolist(); out.pack(); return out, int(red.sum())
mat = body.material_slots[0].material
for n in mat.node_tree.nodes:
    if n.type == 'TEX_IMAGE' and n.image and n.image.name in ('Image_0',):
        img, cnt = recolor(n.image); n.image = img; print('umgefärbt', cnt)

def skinned(o, bone):
    vg = o.vertex_groups.new(name=bone); vg.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
    o.parent = arm; o.matrix_parent_inverse = arm.matrix_world.inverted(); m = o.modifiers.new('arm', 'ARMATURE'); m.object = arm; return o

def M(name, col, rough=.5, emit=None, es=0.):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough
    if emit: b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = es
    return m

# --- Hörner: gebogene, spitz zulaufende Röhren aus den Seiten der Kapuze ---
horn_m = M('horn', (.07, .055, .05), .45)
def horn(sx):
    bm = bmesh.new(); ring = 10; n = 14; rows = []
    P = lambda t: Vector((sx * (.07 + .13 * t + .02 * math.sin(t * 3)), .0 + .17 * t ** 1.4, 1.74 + .15 * math.sin(t * 1.7) - .07 * t * t))
    for i in range(n + 1):
        t = i / n; c = P(t)
        tang = (P(min(1, t + .01)) - P(max(0, t - .01))).normalized()
        side = tang.cross(Vector((0, 1, 0))).normalized(); up = tang.cross(side).normalized(); r = .036 * (1 - t) ** .85 + .002
        rows.append([bm.verts.new(c + (side * math.cos(a) + up * math.sin(a)) * r) for a in [k / ring * math.tau for k in range(ring)]])
    for i in range(n):
        for k in range(ring): bm.faces.new((rows[i][k], rows[i][(k + 1) % ring], rows[i + 1][(k + 1) % ring], rows[i + 1][k]))
    me = bpy.data.meshes.new('horn'); bm.to_mesh(me); o = bpy.data.objects.new('horn', me); bpy.context.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    me.materials.append(horn_m); return skinned(o, 'Head')
horn(1); horn(-1)

# --- Augen: zwei grün leuchtende Scheiben vor den Augen ---
eye_m = M('auge', (.3, 1, .25), .3, (.35, 1, .2), 18)
for sx in (-1, 1):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=.011, location=(sx * .034, -.098, 1.648)); e = bpy.context.object
    e.scale = (1.5, .5, .7); bpy.ops.object.transform_apply(scale=True); e.data.materials.append(eye_m); skinned(e, 'Head')

# --- Umhang: Bahn hinter dem Rücken, unten ausgefranst ---
cape_m = M('umhang', (.05, .025, .07), .8)
bm = bmesh.new(); W, Hn = 9, 8; grid = []
for j in range(Hn + 1):
    t = j / Hn; z = 1.42 - .62 * t; half = .19 + .1 * t; y = .1 + .04 * t + .04 * t * t
    row = []
    for i in range(W + 1):
        u = i / W - .5; zz = z - (.06 * ((i % 2) * 2 - 1) * t ** 3 if j == Hn else 0)
        row.append(bm.verts.new((u * 2 * half, y + .04 * (1 - (2 * u) ** 2), zz)))
    grid.append(row)
for j in range(Hn):
    for i in range(W): bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
me = bpy.data.meshes.new('umhang'); bm.to_mesh(me); cape = bpy.data.objects.new('umhang', me); bpy.context.collection.objects.link(cape)
me.materials.append(cape_m); sol = cape.modifiers.new('dick', 'SOLIDIFY'); sol.thickness = .012
bpy.context.view_layer.objects.active = cape; bpy.ops.object.modifier_apply(modifier='dick')
for p in me.polygons: p.use_smooth = True
# oben am Oberkörper, unten zur Hüfte hin
g1 = cape.vertex_groups.new(name='Spine'); g2 = cape.vertex_groups.new(name='Hips')
for v in me.vertices:
    t = min(1, max(0, (1.42 - v.co.z) / .62)); g1.add([v.index], 1 - .6 * t, 'REPLACE'); g2.add([v.index], .6 * t, 'REPLACE')
cape.parent = arm; cape.matrix_parent_inverse = arm.matrix_world.inverted(); m = cape.modifiers.new('arm', 'ARMATURE'); m.object = arm

for o in bpy.data.objects:
    if o.type == 'MESH' and not any(m.type == 'ARMATURE' for m in o.modifiers): bpy.data.objects.remove(o)
bpy.ops.export_scene.gltf(filepath=DST, export_format='GLB', export_skins=True, export_animations=True, export_apply=False)
print('ARM', tuple(arm.matrix_world.to_scale()), tuple(arm.rotation_euler)); print('FERTIG', DST)
