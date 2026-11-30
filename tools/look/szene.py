"""Vorschau "neuer 3D-Look": baut eine Dungeon-Szene mit den vorhandenen Figuren, freien Oberflächen und Requisiten
(Poly Haven, CC0) und rendert sie mit echtem Licht und Schatten.
Aufruf: blender -b -P szene.py -- <arbeitsordner> <glb-ordner> <ziel.png> [look=duester|modern] [w=1280] [h=720] [spp=64]"""
import bpy, sys, os, math
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]; WORK, GLB, OUT = A[0], A[1], A[2]
O = dict(a.split('=') for a in A[3:]); LOOK = O.get('look', 'duester'); W, H, SPP = int(O.get('w', 1280)), int(O.get('h', 720)), int(O.get('spp', 64))
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = SPP; sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = W, H; sc.render.film_transparent = False; sc.cycles.max_bounces = 5; sc.cycles.volume_bounces = 0
sc.view_settings.view_transform = 'Filmic' if 'Filmic' in [i.identifier for i in type(sc.view_settings).bl_rna.properties['view_transform'].enum_items] else 'AgX'
sc.view_settings.look = 'AgX - Medium High Contrast' if sc.view_settings.view_transform == 'AgX' else 'Medium High Contrast'
MODERN = LOOK == 'modern'

def pbr(name, tex, scale, tint=(1, 1, 1), rough_add=0.0, bump=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    tc = nt.nodes.new('ShaderNodeNewGeometry'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (scale, scale, scale); nt.links.new(tc.outputs['Position'], mp.inputs['Vector'])
    def img(f, cs):
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(os.path.join(WORK, 'tex', tex, f)); n.image.colorspace_settings.name = cs; n.projection = 'BOX'; n.projection_blend = .25; nt.links.new(mp.outputs['Vector'], n.inputs['Vector']); return n
    d = img('Diffuse.jpg', 'sRGB'); mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1; mix.inputs[2].default_value = (*tint, 1)
    ao = img('AO.jpg', 'Non-Color'); m2 = nt.nodes.new('ShaderNodeMixRGB'); m2.blend_type = 'MULTIPLY'; m2.inputs[0].default_value = .8
    nt.links.new(d.outputs['Color'], m2.inputs[1]); nt.links.new(ao.outputs['Color'], m2.inputs[2]); nt.links.new(m2.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs['Color'], b.inputs['Base Color'])
    r = img('Rough.jpg', 'Non-Color'); ad = nt.nodes.new('ShaderNodeMath'); ad.operation = 'ADD'; ad.use_clamp = True; ad.inputs[1].default_value = rough_add; nt.links.new(r.outputs['Color'], ad.inputs[0]); nt.links.new(ad.outputs[0], b.inputs['Roughness'])
    n = img('nor_gl.jpg', 'Non-Color'); nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = bump; nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    return m

def box(name, loc, size, mat):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o = bpy.context.object; o.name = name; o.scale = size; o.data.materials.append(mat); return o

FLOOR = pbr('boden', 'medieval_blocks_03', .42, (.5, .56, .74) if MODERN else (.55, .52, .5), -.34 if MODERN else -.22, 1.4)
WALL = pbr('wand', 'castle_wall_slates', .5, (.6, .64, .8) if MODERN else (.6, .56, .52), 0, 1.3)
PIL = pbr('pfeiler', 'medieval_blocks_03', .8, (.66, .68, .82) if MODERN else (.68, .63, .58), 0, 1.3)
bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0)); bpy.context.object.data.materials.append(FLOOR)
box('rueck', (0, 7.3, 1.8), (17, .8, 3.6), WALL); box('links', (-8.4, 1, 1.8), (.8, 13, 3.6), WALL); box('rechts', (8.4, 1, 1.8), (.8, 13, 3.6), WALL)
for x, y in [(-5.2, 3.6), (5.2, 3.6)]:
    box('pf', (x, y, 1.9), (1.0, 1.0, 3.8), PIL); box('pfs', (x, y, .22), (1.35, 1.35, .44), PIL); box('pfk', (x, y, 3.6), (1.3, 1.3, .4), PIL)
box('stufe', (0, 6.3, .12), (5.2, 1.4, .24), PIL)

def gltf(path):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=path); new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new('root', None); sc.collection.objects.link(root)
    for o in new:
        if o.parent is None: o.parent = root
    return root, new
def bounds(objs):
    bpy.context.view_layer.update(); lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    dg = bpy.context.evaluated_depsgraph_get()
    for o in objs:
        if o.type != 'MESH' or o.hide_render: continue
        e = o.evaluated_get(dg); me = e.to_mesh()
        for v in me.vertices:
            p = e.matrix_world @ v.co
            for i in range(3): lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
        e.to_mesh_clear()
    return lo, hi
def place(root, objs, loc, height=None, rot=0, scale=None):
    lo, hi = bounds(objs); k = scale or (height / max(1e-6, hi.z - lo.z)); root.scale = (k, k, k); root.rotation_euler = (0, 0, rot)
    lo, hi = bounds(objs); root.location = (loc[0] - (lo.x + hi.x) / 2, loc[1] - (lo.y + hi.y) / 2, loc[2] - lo.z); return root
def prop(name, loc, height, rot=0):
    r, n = gltf(os.path.join(WORK, 'mod', name, name + '.gltf')); return place(r, n, loc, height, rot)
STAHL = None
def schwert(M, laenge=1.15):
    """einfaches Schwert an der Hand: Klinge, Parierstange, Griff. M = Lage der Hand in der Welt."""
    global STAHL
    if STAHL is None:
        STAHL = bpy.data.materials.new('stahl'); STAHL.use_nodes = True; bs = STAHL.node_tree.nodes['Principled BSDF']; bs.inputs['Base Color'].default_value = (.78, .8, .84, 1); bs.inputs['Metallic'].default_value = 1; bs.inputs['Roughness'].default_value = .28
    gold = bpy.data.materials.new('gold'); gold.use_nodes = True; g = gold.node_tree.nodes['Principled BSDF']; g.inputs['Base Color'].default_value = (.85, .6, .2, 1); g.inputs['Metallic'].default_value = 1; g.inputs['Roughness'].default_value = .35
    root = bpy.data.objects.new('schwert', None); sc.collection.objects.link(root)
    for nm, loc, size, mat in [('klinge', (0, laenge * .5 + .1, 0), (.075, laenge, .018), STAHL), ('parier', (0, .1, 0), (.34, .05, .05), gold), ('griff', (0, -.04, 0), (.045, .26, .045), gold), ('knauf', (0, -.19, 0), (.08, .08, .08), gold)]:
        o = box(nm, loc, size, mat); o.parent = root
    root.matrix_world = M; return root
def fig(model, loc, height, rot, frame=None, waffe=None, scale=None):
    """Figur laden, in der gewünschten Bewegungsphase einfrieren (eigene, feste Form je Figur) und auf den Boden stellen."""
    r, n = gltf(os.path.join(GLB, model)); arm = next((o for o in n if o.type == 'ARMATURE'), None)
    skinned = [o for o in n if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)]
    if arm and arm.animation_data and arm.animation_data.action and frame is not None:
        a = arm.animation_data.action; f0, f1 = a.frame_range; sc.frame_set(int(f0 + (f1 - f0) * frame))
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); root = bpy.data.objects.new('figur', None); sc.collection.objects.link(root); fest = []
    for o in skinned:
        e = o.evaluated_get(dg); me = bpy.data.meshes.new_from_object(e, preserve_all_data_layers=True, depsgraph=dg); q = bpy.data.objects.new(o.name + '_fest', me); sc.collection.objects.link(q); q.matrix_world = o.matrix_world.copy(); q.parent = root; fest.append(q)
        for p in q.data.polygons: p.use_smooth = True
    hand = None
    if arm and waffe:
        pb = next((b for b in arm.pose.bones if b.name.lower().replace('_', '').endswith('righthand')), None)
        if pb: hm = arm.matrix_world @ pb.matrix; from mathutils import Matrix as _M; hand = _M.Translation(hm.to_translation()) @ hm.to_quaternion().to_matrix().to_4x4()
    for o in n: bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.objects.remove(r, do_unlink=True)
    if hand is not None:
        from mathutils import Matrix
        sw = schwert(hand @ Matrix.Rotation(math.radians(waffe[0]), 4, 'X') @ Matrix.Rotation(math.radians(waffe[1]), 4, 'Z'), waffe[2] if len(waffe) > 2 else 1.15)
        k = 1 / max(1e-6, (hand.to_scale().x)); sw.scale = (sw.scale[0] * 1, sw.scale[1] * 1, sw.scale[2] * 1); bpy.context.view_layer.update()
        M = sw.matrix_world.copy(); sw.parent = root; sw.matrix_world = M
    lo, hi = bounds(fest); print('FIGUR', model, 'Höhe roh %.2f' % (hi.z - lo.z))
    place(root, fest, loc, height, rot, scale); return root

prop('treasure_chest', (-3.4, 5.6, 0), .95, .5); prop('wooden_barrels_01', (6.4, 5.4, 0), 1.9, -.4); prop('wooden_crate_01', (-6.6, 4.9, 0), .9, .3); prop('wooden_crate_01', (-6.3, 3.7, 0), .7, 1.1)
prop('stone_fire_pit', (-2.9, -1.6, 0), .55, 0); prop('gothic_statue', (0, 6.5, .24), 2.9, math.pi); prop('boulder_01', (6.6, -1.2, 0), 1.1, 1); prop('kite_shield', (7.75, 2.2, 1.2), 1.2, -math.pi / 2)
prop('brass_candleholders', (3.2, 6.2, .24), .9, 0)

def light(name, kind, loc, col, power, size=.25, rot=None, spot=None):
    d = bpy.data.lights.new(name, kind); d.color = col; d.energy = power
    if kind == 'POINT': d.shadow_soft_size = size
    if kind == 'AREA': d.size = size
    if kind == 'SPOT': d.spot_size = spot or 1.0; d.spot_blend = .5; d.shadow_soft_size = size
    o = bpy.data.objects.new(name, d); sc.collection.objects.link(o); o.location = loc
    if rot is not None: o.rotation_euler = (Vector(rot) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o
def glow(loc, r, col, strength):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=r, location=loc); o = bpy.context.object; m = bpy.data.materials.new('glut'); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (*col, 1); e.inputs[1].default_value = strength; out = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0], out.inputs[0]); o.data.materials.append(m); return o

def flamme(loc, h, col):
    for r, hh, c, st in [(.2, h, col, 1.5), (.1, h * .65, (1, .55, .08), 2.6)]:
        bpy.ops.mesh.primitive_cone_add(vertices=20, radius1=r, radius2=0, depth=hh, location=(loc[0], loc[1], loc[2] + hh / 2)); o = bpy.context.object; m = bpy.data.materials.new('flamme'); m.use_nodes = True
        nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (*c, 1); e.inputs[1].default_value = st; out = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0], out.inputs[0]); o.data.materials.append(m)
# Figuren: Ritter im Vordergrund, Skelette greifen an, Oger als Boss, dahinter ein Nekromant
fig('knight_atk.glb', (-.6, -1.2, 0), 1.85, math.radians(205), .42, waffe=(0, 0))
fig('skel_atk.glb', (1.5, -.2, 0), 1.75, math.radians(65), .5); fig('skel_run.glb', (2.9, -2.2, 0), 1.75, math.radians(80), .3); fig('skel_idle.glb', (1.0, 2.2, 0), 1.75, math.radians(20), .2); fig('skel_die.glb', (-2.4, .7, 0), None, math.radians(-40), .8, scale=1.05)
fig('ogre.glb', (3.6, 3.2, 0), 3.3, math.radians(40), .3); fig('necro.glb', (-2.4, 4.4, 0), 1.9, math.radians(-25), .4)

if MODERN:
    light('feuer', 'POINT', (-2.9, -1.6, 1.35), (1, .5, .16), 520, .3); flamme((-2.9, -1.6, .25), .7, (1, .36, .05))
    light('zauber', 'POINT', (-2.1, 4.2, 1.9), (.25, .5, 1), 900, .2); glow((-2.05, 4.1, 2.0), .11, (.25, .5, 1), 30)
    light('haupt', 'AREA', (-5, -7, 11), (1, .93, .85), 5200, 2.2, (0, 1, 0))
    light('kante_l', 'AREA', (-7.5, 8, 6), (.1, .75, 1), 5200, 3, (0, 0, 1)); light('kante_r', 'AREA', (7.5, 8, 6), (1, .2, .7), 5200, 3, (0, 0, 1))
    light('boss', 'POINT', (4.6, 2.0, 3.8), (1, .25, .15), 420, .3)
    amb, fog = (.015, .02, .045), 0
else:
    light('feuer', 'POINT', (-2.9, -1.6, 1.35), (1, .48, .14), 520, .35); flamme((-2.9, -1.6, .25), .7, (1, .36, .05))
    light('fackel1', 'POINT', (-4.45, 3.2, 2.75), (1, .52, .18), 300, .12); flamme((-4.62, 3.6, 2.5), .32, (1, .4, .06))
    light('fackel2', 'POINT', (4.45, 3.2, 2.75), (1, .52, .18), 300, .12); flamme((4.62, 3.6, 2.5), .32, (1, .4, .06))
    light('zauber', 'POINT', (-2.1, 4.2, 1.9), (.35, 1, .45), 420, .2); glow((-2.05, 4.1, 2.0), .11, (.3, 1, .4), 40)
    light('mond', 'SPOT', (-6, -3, 13), (.45, .6, 1), 3800, .5, (1.2, 2.2, 0), 0.62)
    light('gegen', 'AREA', (2, 9.5, 5.5), (.4, .55, 1), 900, 5, (0, 0, 1))
    amb, fog = (.006, .009, .018), .011
w = bpy.data.worlds.new('welt'); sc.world = w; w.use_nodes = True; nt = w.node_tree; nt.nodes['Background'].inputs[0].default_value = (*amb, 1); nt.nodes['Background'].inputs[1].default_value = 1
if fog > 0:
    vs = nt.nodes.new('ShaderNodeVolumeScatter'); vs.inputs['Density'].default_value = fog; vs.inputs['Anisotropy'].default_value = .35; nt.links.new(vs.outputs[0], nt.nodes['World Output'].inputs['Volume'])
cd = bpy.data.cameras.new('kamera'); cd.lens = float(O.get('lens', 40)); cam = bpy.data.objects.new('kamera', cd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (0, -12.6, 11.4) if W >= H else (0, -15.5, 15.0); cam.rotation_euler = (Vector((0, 1.3, 1.0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
sc.view_settings.exposure = float(O.get('exp', 0)); sc.render.filepath = OUT; sc.render.image_settings.file_format = 'PNG'; bpy.ops.render.render(write_still=True); print('FERTIG', OUT)
