"""Stimmungsbilder fuer die neuen duesteren Welten (Blender, Cycles).
Baut je Welt einen Raum aus freien Oberflaechen und Requisiten (Poly Haven, CC0), stellt die Spielfiguren hinein
und beleuchtet nur mit Feuer, Mond und dem Lichtkreis des Helden. Blick wie im Spiel: von schraeg oben, 50 Grad.
Aufruf: blender -b -P stimmung.py -- <arbeitsordner> <glb-ordner> <ziel.png> welt=kathedrale|gruft|schlund|hain [w=1280] [h=720] [spp=64]"""
import bpy, sys, os, math, random
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index('--') + 1:]; WORK, GLB, OUT = A[0], A[1], A[2]
O = dict(a.split('=') for a in A[3:]); WELT = O.get('welt', 'kathedrale'); W, H, SPP = int(O.get('w', 1280)), int(O.get('h', 720)), int(O.get('spp', 64))
random.seed(7)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = SPP; sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = W, H; sc.cycles.max_bounces = 4; sc.cycles.volume_bounces = 0; sc.cycles.volume_step_rate = 4
sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'

def pbr(name, tex, scale, tint=(1, 1, 1), rough_add=0.0, bump=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; d = os.path.join(WORK, 'tex', tex)
    tc = nt.nodes.new('ShaderNodeNewGeometry'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (scale,) * 3; nt.links.new(tc.outputs['Position'], mp.inputs['Vector'])
    def img(f, cs):
        p = os.path.join(d, f)
        if not os.path.exists(p): return None
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(p); n.image.colorspace_settings.name = cs; n.projection = 'BOX'; n.projection_blend = .25; nt.links.new(mp.outputs['Vector'], n.inputs['Vector']); return n
    col = img('Diffuse.jpg', 'sRGB').outputs['Color']; ao = img('AO.jpg', 'Non-Color')
    if ao:
        m2 = nt.nodes.new('ShaderNodeMixRGB'); m2.blend_type = 'MULTIPLY'; m2.inputs[0].default_value = .8; nt.links.new(col, m2.inputs[1]); nt.links.new(ao.outputs['Color'], m2.inputs[2]); col = m2.outputs['Color']
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1; mix.inputs[2].default_value = (*tint, 1); nt.links.new(col, mix.inputs[1]); nt.links.new(mix.outputs['Color'], b.inputs['Base Color'])
    r = img('Rough.jpg', 'Non-Color')
    if r:
        ad = nt.nodes.new('ShaderNodeMath'); ad.operation = 'ADD'; ad.use_clamp = True; ad.inputs[1].default_value = rough_add; nt.links.new(r.outputs['Color'], ad.inputs[0]); nt.links.new(ad.outputs[0], b.inputs['Roughness'])
    else: b.inputs['Roughness'].default_value = min(1, .8 + rough_add)
    n = img('nor_gl.jpg', 'Non-Color')
    if n:
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = bump; nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    return m
def nass(m, scale=.16, amount=.5):
    """macht aus einem Bodenmaterial einen ueberfluteten Boden: unregelmaessige, spiegelnde Wasserflaechen"""
    nt = m.node_tree; b = nt.nodes['Principled BSDF']; out = nt.nodes['Material Output']
    w = nt.nodes.new('ShaderNodeBsdfPrincipled'); w.inputs['Base Color'].default_value = (.03, .045, .035, 1); w.inputs['Roughness'].default_value = .02
    tc = nt.nodes.new('ShaderNodeNewGeometry'); no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = scale; no.inputs['Detail'].default_value = 5; nt.links.new(tc.outputs['Position'], no.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB'); cr.color_ramp.elements[0].position = amount - .006; cr.color_ramp.elements[1].position = amount + .006; nt.links.new(no.outputs['Fac'], cr.inputs['Fac'])
    rp = nt.nodes.new('ShaderNodeTexNoise'); rp.inputs['Scale'].default_value = 4; bu = nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .05; nt.links.new(rp.outputs['Fac'], bu.inputs['Height']); nt.links.new(bu.outputs['Normal'], w.inputs['Normal'])
    mx = nt.nodes.new('ShaderNodeMixShader'); nt.links.new(cr.outputs['Color'], mx.inputs[0]); nt.links.new(b.outputs[0], mx.inputs[1]); nt.links.new(w.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs['Surface'])
    return m
def flat(name, col, rough=.7, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; return m
def emis(name, col, strength):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (*col, 1); e.inputs[1].default_value = strength
    out = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0], out.inputs[0]); return m
def box(name, loc, size, mat, rot=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o = bpy.context.object; o.name = name; o.scale = size; o.rotation_euler = (0, 0, rot); o.data.materials.append(mat); return o
def cyl(name, loc, r, h, mat, v=24, r2=None):
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=h, location=(loc[0], loc[1], loc[2] + h / 2))
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=h, location=(loc[0], loc[1], loc[2] + h / 2))
    o = bpy.context.object; o.name = name; o.data.materials.append(mat); return o
def gltf(path):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=path); new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new('root', None); sc.collection.objects.link(root)
    for o in new:
        if o.parent is None: o.parent = root
    return root, new
def bounds(objs):
    bpy.context.view_layer.update(); lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        if o.type != 'MESH': continue
        for c in o.bound_box:
            p = o.matrix_world @ Vector(c)
            for i in range(3): lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
    return lo, hi
def place(root, objs, loc, height=None, rot=0, scale=None, tilt=(0, 0)):
    lo, hi = bounds(objs); k = scale or (height / max(1e-6, hi.z - lo.z)); root.scale = (k, k, k); root.rotation_euler = (tilt[0], tilt[1], rot)
    lo, hi = bounds(objs); root.location = (loc[0] - (lo.x + hi.x) / 2, loc[1] - (lo.y + hi.y) / 2, loc[2] - lo.z); return root
CACHE = {}
def prop(name, loc, height=None, rot=0, tilt=(0, 0), s=None):
    r, n = gltf(os.path.join(WORK, 'mod', name, name + '.gltf')); return place(r, n, loc, height, rot, s, tilt=tilt)
def ast(p, d, l, r, tiefe, mat, teile):
    """ein Ast als Kegel, danach zwei bis drei duennere Aeste, leicht nach oben und zur Seite gebogen"""
    q = p + d * l; bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=r, radius2=r * .62, depth=l, location=(p + q) / 2)
    o = bpy.context.object; o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); o.data.materials.append(mat); teile.append(o)
    if tiefe == 0 or r < .025: return
    for k in range(random.choice((2, 2, 3))):
        a = random.uniform(.35, .85); z = random.uniform(0, math.tau)
        nd = (Matrix.Rotation(z, 3, d) @ (Matrix.Rotation(a, 3, d.orthogonal()) @ d)).normalized(); nd = (nd + Vector((0, 0, random.uniform(-.1, .25)))).normalized()
        ast(q, nd, l * random.uniform(.55, .75), r * .62, tiefe - 1, mat, teile)
def baum(loc, h, mat, tiefe=4):
    """toter, knorriger Baum, aus Kegeln zusammengesetzt und zu einem Objekt verbunden"""
    teile = []; ast(Vector((loc[0], loc[1], -.2)), Vector((random.uniform(-.12, .12), random.uniform(-.12, .12), 1)).normalized(), h * .42, h * .055, tiefe, mat, teile)
    bpy.ops.object.select_all(action='DESELECT')
    for o in teile: o.select_set(True)
    bpy.context.view_layer.objects.active = teile[0]; bpy.ops.object.join(); o = bpy.context.object
    for pl in o.data.polygons: pl.use_smooth = True
    return o
def fig(model, loc, height, rot, frame=None, scale=None):
    if O.get('karte'): return []   # Kartenbild: Ort ohne Figuren
    """Figur laden, in einer Bewegungsphase einfrieren und auf den Boden stellen."""
    r, n = gltf(os.path.join(GLB, model)); arm = next((o for o in n if o.type == 'ARMATURE'), None)
    skinned = [o for o in n if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)] or [o for o in n if o.type == 'MESH']
    if arm and arm.animation_data and arm.animation_data.action and frame is not None:
        a = arm.animation_data.action; f0, f1 = a.frame_range; sc.frame_set(int(f0 + (f1 - f0) * frame))
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); root = bpy.data.objects.new('figur', None); sc.collection.objects.link(root); fest = []
    for o in skinned:
        e = o.evaluated_get(dg); me = bpy.data.meshes.new_from_object(e, preserve_all_data_layers=True, depsgraph=dg); q = bpy.data.objects.new(o.name + '_fest', me); sc.collection.objects.link(q); q.matrix_world = o.matrix_world.copy(); q.parent = root; fest.append(q)
        for p in q.data.polygons: p.use_smooth = True
    for o in n: bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.objects.remove(r, do_unlink=True)
    lo, hi = bounds(fest); return place(root, fest, loc, height, rot, scale)
def light(name, kind, loc, col, power, size=.25, aim=None, spot=None):
    d = bpy.data.lights.new(name, kind); d.color = col; d.energy = power
    if kind in ('POINT', 'SPOT'): d.shadow_soft_size = size
    if kind == 'AREA': d.size = size
    if kind == 'SPOT': d.spot_size = spot or 1.0; d.spot_blend = .35
    o = bpy.data.objects.new(name, d); sc.collection.objects.link(o); o.location = loc; o.visible_camera = False
    if aim is not None: o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o
FL = {}
def flamme(loc, h, col=(1, .4, .06), lp=None, lc=(1, .5, .16), soft=.12):
    if 'a' not in FL: FL['a'] = emis('flamme_a', (1, .22, .02), 1.4); FL['b'] = emis('flamme_b', (1, .5, .1), 2.4)
    for r, hh, m in [(h * .28, h, FL['a']), (h * .14, h * .62, FL['b'])]:
        bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=r, radius2=0, depth=hh, location=(loc[0], loc[1], loc[2] + hh / 2)); o = bpy.context.object; o.data.materials.append(m); o.visible_shadow = False
    if lp: light('feuer', 'POINT', (loc[0], loc[1], loc[2] + h * .9), lc, lp, soft)
def kerze(loc, h=.32, lp=8):
    if 'wachs' not in FL: FL['wachs'] = flat('wachs', (.75, .68, .55), .5)
    cyl('kerze', loc, .045, h, FL['wachs'], 10); flamme((loc[0], loc[1], loc[2] + h), .1, lp=lp, soft=.03)
def fackel(loc, lp=160):
    """Wandfackel: Halter, Kopf, Flamme, warmes Licht."""
    if 'eisen' not in FL: FL['eisen'] = flat('eisen', (.08, .07, .06), .5, .8)
    cyl('halter', (loc[0], loc[1], loc[2] - .5), .05, .5, FL['eisen'], 8, .09); flamme(loc, .45, lp=lp, soft=.1)
def welt(amb, fog=0.0, fogc=(1, 1, 1), aniso=.4):
    w = bpy.data.worlds.new('welt'); sc.world = w; w.use_nodes = True; nt = w.node_tree; nt.nodes['Background'].inputs[0].default_value = (*amb, 1)
    if fog > 0:
        vs = nt.nodes.new('ShaderNodeVolumeScatter'); vs.inputs['Density'].default_value = fog; vs.inputs['Color'].default_value = (*fogc, 1); vs.inputs['Anisotropy'].default_value = aniso; nt.links.new(vs.outputs[0], nt.nodes['World Output'].inputs['Volume'])
def held(loc=(0, 0), power=260, col=(1, .86, .68)):
    """Der Lichtkreis des Helden: ein warmes Licht ueber ihm, dahinter wird es schnell dunkel."""
    light('heldenlicht', 'POINT', (loc[0], loc[1] - .4, 2.6), col, power * .35, .5).visible_glossy = False
    l = light('lichtkreis', 'SPOT', (loc[0], loc[1] - .6, 8), col, power * 9, 1.2, (loc[0], loc[1], 0), 1.15); l.data.spot_blend = 1.0; l.visible_glossy = False

# ---------------------------------------------------------------- Raumbau
def raum(floor, wall, pil, depth=(-6.5, 7.2), half=8.6, wh=4.2, fenster=False):
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0)); f = bpy.context.object; f.scale = (half * 2 + 6, 30, 1); f.data.materials.append(floor)
    y1 = depth[1]
    if fenster:
        xs = [-4.6, 0, 4.6]; ww = 1.3; edges = [-half - .4]
        for x in xs: edges += [x - ww / 2, x + ww / 2]
        edges += [half + .4]
        for i in range(0, len(edges), 2): a, b = edges[i], edges[i + 1]; box('rueck', ((a + b) / 2, y1, wh / 2), (b - a, .8, wh), wall)
        for x in xs:
            box('bruestung', (x, y1, .6), (ww, .8, 1.2), wall); box('sturz', (x, y1, wh - .35), (ww, .8, .7), wall)
            for s in (-1, 1): box('spitz', (x + s * ww * .26, y1, wh - .95), (ww * .62, .8, .3), wall, 0).rotation_euler = (0, s * .75, 0)
    else: box('rueck', (0, y1, wh / 2), (half * 2 + .8, .8, wh), wall)
    box('links', (-half, (depth[0] + y1) / 2, wh / 2), (.8, y1 - depth[0], wh), wall); box('rechts', (half, (depth[0] + y1) / 2, wh / 2), (.8, y1 - depth[0], wh), wall)
def pfeiler(x, y, mat, h=4.4, r=.5):
    box('pf', (x, y, h / 2), (r * 2, r * 2, h), mat); box('pfs', (x, y, .2), (r * 2.7, r * 2.7, .4), mat); box('pfk', (x, y, h - .2), (r * 2.6, r * 2.6, .4), mat)

# ---------------------------------------------------------------- Welten
def kathedrale():
    """Aschenkathedrale: verfallene Kirche, kaltes Mondlicht durch Spitzfenster, Kerzen, ein glimmender Beschwoerungskreis."""
    FLO = pbr('boden', 'monastery_stone_floor', .42, (.5, .47, .45), -.1, 1.6); WA = pbr('wand', 'church_bricks_02', .45, (.55, .5, .47), 0, 1.4); PI = pbr('pfeiler', 'castle_brick_broken_06', .6, (.6, .56, .52), 0, 1.3)
    raum(FLO, WA, PI, fenster=True)
    for x in (-6.4, 6.4):
        for y in (.2, 4.2): pfeiler(x, y, PI)
    # Altar mit Kerzen
    ST = pbr('altar', 'castle_brick_broken_06', 1.1, (.5, .47, .45)); box('stufe', (0, 6.1, .12), (6.4, 1.8, .24), ST); box('altar', (0, 6.2, .75), (2.6, .9, 1.0), ST)
    TU = emis('tuch', (.25, .01, .015), 0) ; box('tuch', (0, 5.74, .85), (1.6, .02, .7), flat('rot', (.22, .02, .02), .9))
    for i in range(9): kerze((-1.15 + i * .29, 6.0 + (i % 2) * .25, 1.25), .18 + (i % 3) * .1, 6)
    for x in (-2.3, 2.3): prop('wooden_candlestick', (x, 5.6, .24), 1.5); kerze((x, 5.6, 1.74), .25, 30)
    prop('gothic_statue', (-6.4, 6.2, 0), 3.2, math.pi); prop('gothic_statue', (6.4, 6.2, 0), 3.2, math.pi)
    # Bankreihen, umgestuerzt und zerbrochen
    HO = pbr('holz', 'monastery_stone_floor', 1.4, (.2, .12, .07), .1, .5)
    for side in (-1, 1):
        for k in range(3):
            y = 2.4 - k * 1.7; r = random.uniform(-.12, .12) + (k == 1) * side * .35; root = bpy.data.objects.new('bank', None); sc.collection.objects.link(root)
            for nm, lc, sz in [('sitz', (0, 0, .45), (2.3, .42, .07)), ('lehne', (0, .2, .72), (2.3, .06, .5)), ('ende1', (-1.15, 0, .45), (.08, .48, .9)), ('ende2', (1.15, 0, .45), (.08, .48, .9))]:
                b = box(nm, lc, sz, HO); b.parent = root
            root.location = (side * 3.3, y, 0); root.rotation_euler = (0, 0, r)
            if k == 2 and side > 0: root.rotation_euler = (1.45, 0, .3); root.location = (3.3, y + .1, .25)
    # gestuerzter Kronleuchter, Gefaesse
    prop('Chandelier_01', (2.6, -1.4, 0), 1.0, .6, tilt=(.5, .2, )); prop('brass_goblets', (-1.0, 5.6, .24), .3)
    # Beschwoerungskreis
    RUNE = emis('rune', (.9, .05, .02), 1.1)
    for r, w in [(1.9, .03), (1.55, .018)]:
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=w, location=(0, .2, .012)); o = bpy.context.object; o.scale.z = .1; o.data.materials.append(RUNE)
    for i in range(6):
        a = i / 6 * math.tau; box('strich', (math.cos(a) * 1.72, .2 + math.sin(a) * 1.72, .012), (.32, .05, .01), RUNE, a)
    light('kreis', 'POINT', (0, .2, .5), (1, .18, .08), 50, .8)
    # Figuren
    fig('knight_idle.glb', (0, -.6, 0), 1.85, math.radians(190), .3)
    fig('skel_run.glb', (-4.6, 1.0, 0), 1.75, math.radians(-60), .3); fig('skel_atk.glb', (2.1, .9, 0), 1.75, math.radians(130), .45)
    fig('necro.glb', (0, 4.4, .24), 1.95, math.radians(180), .4); fig('skel_idle.glb', (-2.0, 3.2, 0), 1.75, math.radians(160), .2)
    # Licht: Mond durch die Fenster, Fackeln an den Pfeilern, der Held
    for x in (-4.6, 0, 4.6): light('mond', 'SPOT', (x - .8, 12, 4.9), (.42, .58, 1), 14000, .2, (x + .5, 1.0, 0), .2)
    for x in (-6.4, 6.4): fackel((x + (.6 if x < 0 else -.6), 4.2, 2.7), 160); fackel((x + (.6 if x < 0 else -.6), .2, 2.7), 160)
    held(); welt((.003, .004, .008), .009, (.8, .85, 1), .6)

def gruft():
    """Ertrunkene Gruft: halb ueberflutete Grabkammer, Wurzeln, Sarkophage, krankes gruenes Licht."""
    FLO = pbr('boden', 'mossy_brick_floor', .5, (.36, .4, .34), -.1, 1.6); WA = pbr('wand', 'mossy_stone_wall', .45, (.48, .52, .45), 0, 1.4); PI = pbr('pf', 'stacked_stone_wall', .6, (.5, .5, .46))
    nass(FLO, .22, .53); raum(FLO, WA, PI)
    for x in (-7.6, 7.6):
        for y in (-1.0, 4.0): pfeiler(x, y, PI, r=.55)
    # Sarkophage
    SA = pbr('sarg', 'stacked_stone_wall', 1.2, (.45, .47, .42))
    for (x, y, r, open_) in [(-3.2, 4.6, 0, False), (0, 5.2, 0, True), (3.2, 4.6, 0, False), (-4.6, 1.0, 1.2, False)]:
        box('sarg', (x, y, .45), (1.1, 2.3, .9), SA, r); l = box('deckel', (x, y, .98), (1.25, 2.45, .16), SA, r)
        if open_: l.location = (x + 1.0, y - .5, .55); l.rotation_euler = (0, -.45, .35)
    light('sarglicht', 'POINT', (0, 5.2, .75), (.3, 1, .4), 120, .3)
    prop('root_cluster_01', (-7.7, 2.2, 1.0), s=1.0, rot=1.57, tilt=(0, 1.2)); prop('root_cluster_01', (7.6, 2.0, 1.2), s=1.0, rot=-1.4, tilt=(0, -1.1))
    prop('wine_barrel_01', (6.4, 6.0, 0), s=1.1, rot=.6, tilt=(1.4, 0)); prop('wine_barrel_01', (5.6, 6.2, 0), s=1.1); prop('Barrel_01', (6.1, -3.0, 0), s=1.1)
    prop('caged_hanging_light', (-2.6, 1.0, 2.6), .8); light('kaefig', 'POINT', (-2.6, 1.0, 2.9), (.35, 1, .45), 140, .15); bpy.ops.mesh.primitive_uv_sphere_add(radius=.1, location=(-2.6, 1.0, 2.95)); bpy.context.object.data.materials.append(emis('glimm', (.4, 1, .5), 30))
    fig('knight_run.glb', (0, -.4, 0), 1.85, math.radians(200), .5)
    fig('ghoul.glb', (-3.6, -2.6, 0), 1.6, math.radians(-50), .3); fig('ghoul.glb', (1.2, 3.6, 0), 1.6, math.radians(160), .6); fig('skel_die.glb', (3.6, -1.2, 0), None, math.radians(20), .85, scale=1.0)
    for x in (-7.6, 7.6): fackel((x + (.62 if x < 0 else -.62), 4.0, 2.6), 160); fackel((x + (.62 if x < 0 else -.62), -1.0, 2.6), 160)
    held(power=240); welt((.003, .006, .005), .012, (.6, .9, .7), .3)

def schlund():
    """Schlackenschlund: Hoehle unter einer Schmiede, ein Strom aus Glut, Ketten, Rauch, alles rot von unten."""
    FLO = pbr('boden', 'volcanic_rock_tiles', .45, (.34, .3, .28), -.05, 1.8); WA = pbr('wand', 'rock_wall_08', .35, (.45, .38, .34), 0, 1.6); PI = pbr('pf', 'dark_rock', .5, (.45, .4, .38))
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, -.6)); f = bpy.context.object; f.scale = (40, 40, 1)
    # Glut: Rauschen -> Farbverlauf -> Leuchten
    lm = bpy.data.materials.new('glut'); lm.use_nodes = True; nt = lm.node_tree; nt.nodes.clear(); out = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission')
    tc = nt.nodes.new('ShaderNodeNewGeometry'); vo = nt.nodes.new('ShaderNodeTexVoronoi'); vo.feature = 'DISTANCE_TO_EDGE'; vo.inputs['Scale'].default_value = 1.3
    no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = .8; no.inputs['Detail'].default_value = 4; ad = nt.nodes.new('ShaderNodeVectorMath'); ad.operation = 'ADD'
    nt.links.new(tc.outputs['Position'], no.inputs['Vector']); nt.links.new(tc.outputs['Position'], ad.inputs[0]); nt.links.new(no.outputs['Color'], ad.inputs[1]); nt.links.new(ad.outputs[0], vo.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB'); e = cr.color_ramp.elements; e[0].position = 0; e[0].color = (1, .45, .08, 1); e[1].position = .09; e[1].color = (.01, .001, 0, 1); m = e.new(.025); m.color = (.8, .08, .01, 1)
    nt.links.new(vo.outputs['Distance'], cr.inputs['Fac']); nt.links.new(cr.outputs['Color'], em.inputs['Color']); em.inputs['Strength'].default_value = 3; nt.links.new(em.outputs[0], out.inputs[0])
    f.data.materials.append(lm)
    # Felsufer links und rechts des Stroms, Steinbruecke in der Mitte
    for (x, y, sx, sy, r) in [(0, 4.4, 20, 6.4, .04), (-5.6, -3.2, 7.6, 5.2, -.08), (5.8, -3.6, 7.2, 5.4, .1)]:
        o = box('ufer', (x, y, -.3), (sx, sy, .62), FLO, r)
    BR = pbr('bruecke', 'castle_brick_broken_06', .7, (.42, .38, .36)); box('bruecke', (0, -1.0, -.05), (2.8, 5.4, .22), BR); box('bruecke2', (0, -3.5, -.25), (2.8, 1.2, .6), BR)
    for s in (-1, 1): box('gelaender', (s * 1.3, -1.0, .2), (.18, 5.4, .3), BR)
    box('rueck', (0, 7.6, 2.4), (21, .8, 5.6), WA); box('links', (-9.6, 2, 2.4), (.8, 12, 5.6), WA); box('rechts', (9.6, 2, 2.4), (.8, 12, 5.6), WA)
    for (x, y) in [(-6.5, 5.6), (6.5, 5.6)]: pfeiler(x, y, PI, 5.2, .6)
    # Schmiede: Gestelle, Ketten, Trophaeenschaedel, Amboss
    prop('worn_metal_rack', (-3.6, 6.6, 0), s=1.1); prop('worn_metal_rack', (-4.8, 6.6, 0), s=1.1); prop('bull_head', (0, 7.05, 2.8), s=3.0, rot=math.pi); prop('ornate_medieval_mace', (2.9, 4.5, .62), s=1.4, rot=.3, tilt=(1.5, 0))
    EI = flat('eisen', (.06, .05, .05), .45, .9); box('amboss', (2.2, 4.2, .45), (1.1, .5, .3), EI); box('ambossfuss', (2.2, 4.2, .15), (.5, .4, .3), EI)
    for cx in (-2, 2.6):
        for k in range(9):
            bpy.ops.mesh.primitive_torus_add(major_radius=.12, minor_radius=.03, location=(cx, 6.8 - k * .02, 5.0 - k * .2)); o = bpy.context.object; o.rotation_euler = (0, 1.57 * (k % 2), 0); o.data.materials.append(EI)
    prop('namaqualand_boulder_02', (-7.6, 3.2, 0), s=1.2, rot=.5); prop('namaqualand_boulder_02', (7.8, -1.2, 0), s=1.0, rot=2.1)
    for x in (-6.5, 6.5):
        cyl('schale', (x, 4.4, 0), .12, 1.0, EI, 8); cyl('schale2', (x, 4.4, 1.0), .25, .3, EI, 16, .55); flamme((x, 4.4, 1.2), .6, lp=260)
    for x in (-7, -4, -1.8, 1.8, 4.5, 7.2): light('glut', 'POINT', (x, .1 + random.uniform(-.4, .4), -.25), (1, .3, .05), 260, 1.2)
    fig('knight_atk.glb', (0, -1.2, .06), 1.85, math.radians(200), .4)
    fig('ogre.glb', (-1.6, 3.6, 0), 3.4, math.radians(-20), .3); fig('skel_run.glb', (5.0, -2.6, 0), 1.75, math.radians(110), .4); fig('skel_atk.glb', (1.5, .4, .06), 1.75, math.radians(150), .55)
    held(power=260); welt((.004, .0015, .001), .004, (.5, .4, .38), .2)

def hain():
    """Totenhain: Friedhof in einem toten Wald, Nebel, kaltes Mondlicht, eine Laterne am Tor."""
    FLO = pbr('boden', 'leaves_forest_ground', .3, (.42, .42, .4), 0, 1.4); WA = pbr('mauer', 'stacked_stone_wall', .6, (.45, .46, .44), 0, 1.3)
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0)); f = bpy.context.object; f.scale = (40, 40, 1); f.data.materials.append(FLO)
    for (x, y, sx, sy) in [(-4.5, 6.4, 9, .6), (6.4, 6.4, 5, .6), (-8.6, 1, .6, 11)]: box('mauer', (x, y, .6), (sx, sy, 1.2), WA)
    prop('large_iron_gate', (2.4, 6.4, 0), 3.0, 0)
    GS = pbr('grab', 'rock_wall_08', 1.0, (.42, .42, .42), 0, 1.5)
    for i in range(11):
        x = -6.6 + (i % 6) * 2.4 + random.uniform(-.3, .3); y = 1.8 + (i // 6) * 2.6 + random.uniform(-.3, .3)
        if abs(x) < 1.4 and y < 3: continue
        h = random.uniform(.8, 1.3); r = random.uniform(-.2, .2); t = random.uniform(-.18, .18)
        o = box('stein', (x, y, h / 2), (.7, .18, h), GS, r); o.rotation_euler[1] = t
        cyl('rund', (x, y, h - .02), .35, .18, GS, 16).rotation_euler = (1.5708, t, r); bpy.context.object.location = (x, y, h - .02)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, location=(x, y - .95, -.05)); o = bpy.context.object; o.scale = (.45, .9, .09); o.data.materials.append(FLO)
    RI = pbr('rinde', 'dark_rock', 1.5, (.32, .3, .28), 0, 2)
    for (x, y, h) in [(-6.4, -1.6, 6.5), (6.6, 2.4, 7.5), (5.6, -4.4, 5.5), (-5.2, 5.4, 6)]: baum((x, y), h, RI)
    prop('dead_tree_trunk', (-2.2, -4.2, 0), s=1.2, rot=.4); prop('dead_tree_trunk_02', (7.4, -1.4, 0), s=.9, rot=2.2)
    prop('dry_branches_medium_01', (-3.4, -1.0, 0), s=1.2, rot=.3); prop('tree_stump_01', (3.6, -1.4, 0), s=.9, rot=1.2)
    prop('Lantern_01', (4.0, 5.8, 1.2), s=1.8); light('laterne', 'POINT', (4.0, 5.7, 1.5), (1, .6, .25), 70, .1)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.07, location=(4.0, 5.8, 1.45)); bpy.context.object.data.materials.append(emis('l', (1, .55, .2), 6))
    # offenes Grab mit Irrlicht
    box('grube', (-1.2, 3.8, -.02), (1.0, 2.0, .05), flat('schwarz', (0.005, .005, .005), 1)); bpy.ops.mesh.primitive_uv_sphere_add(radius=.12, location=(-1.2, 3.7, 1.1)); bpy.context.object.data.materials.append(emis('irr', (.3, 1, .8), 2))
    light('irrlicht', 'POINT', (-1.2, 3.7, 1.1), (.3, 1, .8), 110, .2)
    fig('knight_idle.glb', (0, -.4, 0), 1.85, math.radians(170), .5)
    fig('skel_run.glb', (-3.2, 2.6, 0), 1.75, math.radians(210), .2); fig('skel_idle.glb', (2.4, 3.4, 0), 1.75, math.radians(190), .5); fig('ghoul.glb', (-4.6, -1.2, 0), 1.6, math.radians(-80), .4)
    light('mond', 'SUN', (0, 0, 10), (.5, .62, 1), 1.6); sc.objects['mond'].rotation_euler = (math.radians(50), 0, math.radians(150))
    held(power=260); welt((.005, .007, .012), .018, (.75, .82, 1), .2)

{'kathedrale': kathedrale, 'gruft': gruft, 'schlund': schlund, 'hain': hain}[WELT]()
# Kamera wie im Spiel: orthografisch, 50 Grad
cd = bpy.data.cameras.new('kamera'); cd.type = 'ORTHO'; cd.ortho_scale = float(O.get('zoom', 17.5)); cam = bpy.data.objects.new('kamera', cd); sc.collection.objects.link(cam); sc.camera = cam
el = math.radians(50); tgt = Vector((0, float(O.get('ty', 1.4)), 0)); cam.location = tgt + Vector((0, -math.cos(el), math.sin(el))) * 40; cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = 100
sc.view_settings.exposure = float(O.get('exp', 0)); sc.render.filepath = OUT; sc.render.image_settings.file_format = 'PNG'; bpy.ops.render.render(write_still=True); print('FERTIG', OUT)
