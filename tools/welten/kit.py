"""Bausatz der vier neuen Welten: rendert jede Requisite einzeln aus dem Blickwinkel des Spiels (50 Grad, ohne Perspektive),
mit durchsichtigem Hintergrund und neutralem Licht. Das Dunkel und das Feuerlicht kommen spaeter im Spiel dazu.
Aufruf: blender -b -P kit.py -- <arbeitsordner mit tex/ und mod/> <zielordner> [name,name,...]
Ergebnis: <name>.png je Requisite und kit.json (Bildgroesse, Ankerpunkt, Masse in Metern)."""
import bpy, sys, os, math, json, random
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index('--') + 1:]; WORK, OUT = A[0], A[1]; PPM = 160; ELEV = math.radians(50)
NUR = A[2].split(',') if len(A) > 2 and A[2] else None
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 40; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4
sc.render.film_transparent = True; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
sc.view_settings.view_transform = 'Filmic'; sc.view_settings.look = 'Medium High Contrast'
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .6, .75, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .45
def sun(rot, col, st, ang):
    d = bpy.data.lights.new('s', 'SUN'); d.energy = st; d.color = col; d.angle = math.radians(ang); o = bpy.data.objects.new('s', d); sc.collection.objects.link(o); o.rotation_euler = Vector(rot).normalized().to_track_quat('Z', 'Y').to_euler()
sun((-3, -2.2, 4.2), (1, .95, .88), 3.0, 8); sun((3, 3, 2), (.6, .75, 1), 1.5, 14)
cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.clip_start = .1; cd.clip_end = 80; cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam

# ---------------------------------------------------------------- Materialien
MC = {}
def pbr(tex, scale, tint=(1, 1, 1), bump=1.3, rough_add=0.0):
    key = (tex, scale, tint, bump, rough_add)
    if key in MC: return MC[key]
    m = bpy.data.materials.new(tex); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; d = os.path.join(WORK, 'tex', tex)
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
    else: b.inputs['Roughness'].default_value = .8
    n = img('nor_gl.jpg', 'Non-Color')
    if n:
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = bump; nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    MC[key] = m; return m
def flat(name, col, rough=.7, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; return m
AUS = False   # gelöschte Fassung einer Lichtquelle: keine Flammen, kein Leuchten
def emis(name, col, strength):
    if AUS: return flat(name + '_aus', (.035, .03, .026), .85)
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (*col, 1); e.inputs[1].default_value = strength
    out = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0], out.inputs[0]); return m
EISEN = flat('eisen', (.09, .07, .055), .72, .6)

# ---------------------------------------------------------------- Formen
def box(loc, size, mat, rot=(0, 0, 0), bevel=.03):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o = bpy.context.object; o.scale = size; bpy.ops.object.transform_apply(scale=True)
    if bevel: m = o.modifiers.new('b', 'BEVEL'); m.width = bevel; m.segments = 2
    o.rotation_euler = rot; o.data.materials.append(mat); return o
def cyl(loc, r, h, mat, v=24, r2=None, rot=(0, 0, 0)):
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=h, location=(loc[0], loc[1], loc[2] + h / 2))
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=h, location=(loc[0], loc[1], loc[2] + h / 2))
    o = bpy.context.object; o.rotation_euler = rot; o.data.materials.append(mat)
    for p in o.data.polygons: p.use_smooth = True
    return o
def kugel(loc, r, mat, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=r, location=loc); o = bpy.context.object; o.scale = scale; o.data.materials.append(mat)
    for p in o.data.polygons: p.use_smooth = True
    return o
def bounds(objs):
    bpy.context.view_layer.update(); lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        if o.type != 'MESH': continue
        for c in o.bound_box:
            p = o.matrix_world @ Vector(c)
            for i in range(3): lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
    return lo, hi
def modell(name, height=None, rot=0, s=None, loc=(0, 0, 0), tilt=(0, 0)):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(WORK, 'mod', name, name + '.gltf')); new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new('root', None); sc.collection.objects.link(root)
    for o in new:
        if o.parent is None: o.parent = root
    lo, hi = bounds(new); k = s or height / (hi.z - lo.z); root.scale = (k, k, k); root.rotation_euler = (tilt[0], tilt[1], rot); lo, hi = bounds(new)
    root.location = (loc[0] - (lo.x + hi.x) / 2, loc[1] - (lo.y + hi.y) / 2, loc[2] - lo.z); return [root] + new
def flamme(loc, h):
    if AUS: return []
    a = emis('fa', (1, .32, .05), 4); b = emis('fb', (1, .72, .3), 9)
    return [cyl(loc, h * .28, h, a, 12, 0), cyl(loc, h * .14, h * .62, b, 12, 0)]
def ast(p, d, l, r, tiefe, mat, teile):
    q = p + d * l; bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=r, radius2=r * .62, depth=l, location=(p + q) / 2)
    o = bpy.context.object; o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); o.data.materials.append(mat); teile.append(o)
    if tiefe == 0 or r < .02: return
    for k in range(random.choice((2, 2, 3))):
        a = random.uniform(.35, .85); z = random.uniform(0, math.tau)
        nd = (Matrix.Rotation(z, 3, d) @ (Matrix.Rotation(a, 3, d.orthogonal()) @ d)).normalized(); nd = (nd + Vector((0, 0, random.uniform(-.1, .25)))).normalized()
        ast(q, nd, l * random.uniform(.55, .75), r * .62, tiefe - 1, mat, teile)
def baum(h, mat, seed, tiefe=4):
    random.seed(seed); teile = []; ast(Vector((0, 0, -.15)), Vector((random.uniform(-.1, .1), random.uniform(-.1, .1), 1)).normalized(), h * .4, h * .06, tiefe, mat, teile)
    # Wurzelansaetze am Fuss
    for k in range(4):
        a = k * 1.57 + random.uniform(-.3, .3); d = Vector((math.cos(a), math.sin(a), -.35)).normalized(); ast(Vector((0, 0, .35)), d, h * .14, h * .045, 0, mat, teile)
    bpy.ops.object.select_all(action='DESELECT')
    for o in teile: o.select_set(True)
    bpy.context.view_layer.objects.active = teile[0]; bpy.ops.object.join(); o = bpy.context.object
    for pl in o.data.polygons: pl.use_smooth = True
    return [o]
def nass_decal(name, mat_fn, sx, sy, seed):
    """unregelmaessige flache Form (Pfuetze, Lavariss, Grabhuegel) aus einer Ebene mit Rauschmaske als Durchsichtigkeit"""
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, .01)); o = bpy.context.object; o.scale = (sx, sy, 1); bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(mat_fn(seed)); return [o]
def maske(nt, seed, scale=1.6, rad=.5):
    """Alphamaske: Rauschen minus Abstand zur Mitte, ergibt eine ausgefranste Insel"""
    tc = nt.nodes.new('ShaderNodeTexCoord'); no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = scale; no.inputs['Detail'].default_value = 6; no.noise_dimensions = '4D'; no.inputs[1].default_value = seed
    nt.links.new(tc.outputs['Generated'], no.inputs['Vector'])
    vm = nt.nodes.new('ShaderNodeVectorMath'); vm.operation = 'DISTANCE'; vm.inputs[1].default_value = (.5, .5, .5); nt.links.new(tc.outputs['Generated'], vm.inputs[0])
    sub = nt.nodes.new('ShaderNodeMath'); sub.operation = 'SUBTRACT'; nt.links.new(no.outputs['Fac'], sub.inputs[0]); mu = nt.nodes.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'; mu.inputs[1].default_value = 1.1 / rad; nt.links.new(vm.outputs['Value'], mu.inputs[0]); nt.links.new(mu.outputs[0], sub.inputs[1])
    cr = nt.nodes.new('ShaderNodeValToRGB'); cr.color_ramp.elements[0].position = -.12; cr.color_ramp.elements[1].position = -.02; nt.links.new(sub.outputs[0], cr.inputs['Fac'])
    return cr.outputs['Color']
def alpha_mix(m, shader_out, mask):
    nt = m.node_tree; tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mx = nt.nodes.new('ShaderNodeMixShader'); nt.links.new(mask, mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(shader_out, mx.inputs[2])
    out = nt.nodes['Material Output'] if 'Material Output' in nt.nodes else nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(mx.outputs[0], out.inputs['Surface']); m.blend_method = 'BLEND'

# ---------------------------------------------------------------- Aschenkathedrale
STEIN_K = lambda: pbr('castle_brick_broken_06', .9, (.62, .58, .55))
HOLZ = lambda: pbr('raw_plank_wall', 1.2, (.42, .28, .18), .8, .05)
def k_pillar():
    S = STEIN_K(); o = [box((0, 0, .22), (1.45, 1.45, .44), S), box((0, 0, .5), (1.2, 1.2, .14), S), box((0, 0, 2.2), (.86, .86, 3.3), S, bevel=.02)]
    for sx in (-1, 1):
        for sy in (-1, 1): o.append(cyl((sx * .44, sy * .44, .55), .13, 3.2, S, 12))
    o += [box((0, 0, 3.86), (1.25, 1.25, .2), S), box((0, 0, 4.06), (1.45, 1.45, .22), S)]
    return o
def bank(rotx=0):
    H_ = HOLZ(); o = []
    for loc, size in [((0, 0, .46), (2.2, .44, .07)), ((0, .2, .76), (2.2, .06, .56)), ((-1.08, 0, .5), (.08, .5, 1.0)), ((1.08, 0, .5), (.08, .5, 1.0)), ((0, -.1, .2), (2.0, .05, .06))]:
        o.append(box(loc, size, H_, bevel=.012))
    return o
def k_pew(): return bank()
def k_pew2():
    o = bank(); root = bpy.data.objects.new('r', None); sc.collection.objects.link(root)
    for q in o: q.parent = root
    root.rotation_euler = (1.42, 0, .25); root.location = (0, 0, .3); bpy.context.view_layer.update()
    lo, hi = bounds(o); root.location.z -= lo.z
    o.append(box((.6, -.55, .05), (.5, .3, .06), HOLZ(), (0, 0, .7), .01)); o.append(box((-.5, -.6, .04), (.35, .12, .06), HOLZ(), (0, 0, -.4), .01))
    return [root] + o
def k_altar():
    S = pbr('castle_brick_broken_06', 1.1, (.58, .55, .52)); o = [box((0, 0, .12), (3.0, 1.5, .24), S), box((0, 0, .72), (2.4, .95, .96), S)]
    TUCH = flat('tuch', (.11, .008, .012), .9); o.append(box((0, -.48, .8), (1.3, .02, .74), TUCH, bevel=0)); o.append(box((0, 0, 1.205), (2.5, 1.02, .02), TUCH, bevel=0))
    W = flat('wachs', (.8, .72, .6), .5)
    for i, (x, y, h) in enumerate([(-1.0, .2, .3), (-.75, -.1, .2), (-.45, .25, .38), (.5, .22, .34), (.8, -.05, .22), (1.05, .25, .28), (0, .3, .45)]):
        o.append(cyl((x, y, 1.22), .05, h, W, 10)); o += flamme((x, y, 1.22 + h), .1)
    o += modell('brass_goblets', s=1.4, loc=(.15, -.15, 1.22))
    return o
def k_statue():
    S = STEIN_K(); return [box((0, 0, .3), (1.3, 1.3, .6), S)] + modell('gothic_statue', 2.4, 0, loc=(0, 0, .6))
def k_candles():
    W = flat('wachs', (.8, .72, .6), .5); o = []
    for x, y, h in [(-.32, .1, 1.5), (.32, .14, 1.25), (0, -.22, 1.05)]:
        o += modell('wooden_candlestick', h, random.uniform(0, 3), loc=(x, y, 0)); o.append(cyl((x, y, h - .02), .045, .2, W, 10)); o += flamme((x, y, h + .18), .16)
    return o
def k_chand(): return modell('Chandelier_01', s=1.6, rot=.4, tilt=(.55, .25))
def k_shelf(): return modell('wooden_bookshelf_worn', 2.0, 0)
def truemmer(S, n, spread, seed, size=(.2, .45)):
    random.seed(seed); o = []
    for k in range(n):
        s = random.uniform(*size); x, y = random.uniform(-spread, spread), random.uniform(-spread * .6, spread * .6)
        o.append(box((x, y, s * .35), (s * 1.4, s, s * .7), S, (random.uniform(-.3, .3), random.uniform(-.3, .3), random.uniform(0, 3)), .03))
    return o
def k_rubble(): return truemmer(STEIN_K(), 9, .7, 3)
def k_rune():
    m = bpy.data.materials.new('rune'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); out = nt.nodes.new('ShaderNodeOutputMaterial'); e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (1, .12, .04, 1); e.inputs[1].default_value = 3
    nt.links.new(e.outputs[0], out.inputs[0]); o = []
    for r, w in [(1.9, .05), (1.55, .03), (.5, .03)]:
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=w, location=(0, 0, .01)); t = bpy.context.object; t.scale.z = .05; t.data.materials.append(m); o.append(t)
    for i in range(6):
        a = i / 6 * math.tau; o.append(box((math.cos(a) * 1.72, math.sin(a) * 1.72, .01), (.34, .06, .01), m, (0, 0, a), 0))
        b = i / 3 * math.pi; o.append(box((math.cos(b) * 1.0, math.sin(b) * 1.0, .01), (1.75, .04, .01), m, (0, 0, b + math.pi / 2), 0))
    return o

# ---------------------------------------------------------------- Ertrunkene Gruft
STEIN_G = lambda: pbr('mossy_stone_wall', .8, (.55, .6, .52))
def g_pillar():
    S = STEIN_G(); o = [box((0, 0, .25), (1.4, 1.4, .5), S), box((0, 0, 2.0), (1.0, 1.0, 3.2), S, bevel=.04), box((0, 0, 3.7), (1.35, 1.35, .3), S)]
    o += modell('root_cluster_01', s=.45, rot=.6, loc=(.15, -.35, 1.6), tilt=(.3, 1.4)); return o
def sarg(offen=False):
    S = pbr('stacked_stone_wall', 1.2, (.5, .54, .48)); o = [box((0, 0, .1), (2.5, 1.2, .2), S), box((0, 0, .55), (2.3, 1.05, .8), S)]
    if offen:
        o.append(box((0, 0, .96), (2.1, .85, .04), flat('innen', (.012, .016, .012), .95), bevel=0)); o.append(box((.55, -.62, .5), (2.4, 1.15, .16), S, (-.2, .9, .25)))
    else:
        o.append(box((0, 0, 1.03), (2.45, 1.15, .16), S)); o.append(box((0, 0, 1.15), (1.4, .14, .06), S)); o.append(box((-.4, 0, 1.15), (.14, .6, .06), S))
    return o
def g_sarc(): return sarg()
def g_sarc_open(): return sarg(True)
def g_roots(): return modell('root_cluster_01', s=.55, rot=.3)
def g_barrel(): return modell('wine_barrel_01', s=1.15, rot=.5, loc=(-.4, 0, 0)) + modell('wooden_crate_01', s=1.0, rot=1.4, loc=(.55, .3, 0)) + modell('wine_barrel_01', s=1.0, rot=.2, loc=(.1, -.45, 0), tilt=(1.5, 0))
def g_cage():
    HOLZ = pbr('wood_trunk_wall', .6, (.55, .5, .45)); o = [box((0, 0, 1.3), (.16, .16, 2.6), HOLZ), box((0, 0, .15), (.55, .55, .3), STEIN_G()), box((.32, 0, 2.52), (.8, .12, .12), HOLZ)]
    o += modell('caged_hanging_light', .75, 0, loc=(.6, 0, 1.75)); o.append(kugel((.6, 0, 2.05), .11, emis('glimm', (.3, 1, .45), 5))); return o
def g_rubble(): return truemmer(STEIN_G(), 8, .7, 5) + modell('rock_moss_set_01', s=.12, rot=1, loc=(.3, .1, 0))
def wasser(seed):
    m = bpy.data.materials.new('wasser'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (.02, .035, .03, 1); b.inputs['Roughness'].default_value = .05
    rp = nt.nodes.new('ShaderNodeTexNoise'); rp.inputs['Scale'].default_value = 9; bu = nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .08; nt.links.new(rp.outputs['Fac'], bu.inputs['Height']); nt.links.new(bu.outputs['Normal'], b.inputs['Normal'])
    alpha_mix(m, b.outputs[0], maske(nt, seed)); return m
def g_puddle(): return nass_decal('p', wasser, 3.0, 2.0, 1.7)
def g_puddle2(): return nass_decal('p', wasser, 2.2, 1.6, 4.2)

# ---------------------------------------------------------------- Totenhain
def RINDE():
    m = bpy.data.materials.new('rinde'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .92
    g = nt.nodes.new('ShaderNodeNewGeometry'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (9, 9, 1.4); nt.links.new(g.outputs['Position'], mp.inputs['Vector'])
    no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = 3; no.inputs['Detail'].default_value = 8; no.inputs['Distortion'].default_value = .6; nt.links.new(mp.outputs['Vector'], no.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB'); e = cr.color_ramp.elements; e[0].position = .35; e[0].color = (.012, .01, .009, 1); e[1].position = .7; e[1].color = (.09, .08, .07, 1); nt.links.new(no.outputs['Fac'], cr.inputs['Fac']); nt.links.new(cr.outputs['Color'], b.inputs['Base Color'])
    bu = nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .9; nt.links.new(no.outputs['Fac'], bu.inputs['Height']); nt.links.new(bu.outputs['Normal'], b.inputs['Normal']); return m
GRAB = lambda: pbr('rock_wall_08', 1.3, (.5, .5, .5), 1.6)
def h_tree1(): return baum(5.5, RINDE(), 11)
def h_tree2(): return baum(4.6, RINDE(), 23)
def h_tree3(): return baum(6.2, RINDE(), 37, 5)
def huegel(S):
    return kugel((0, -.95, -.05), 1, pbr('forest_ground_04', .8, (.5, .45, .4)), (.5, .95, .16))
def h_grave1():
    S = GRAB(); o = [box((0, 0, .6), (.8, .22, 1.2), S, (0, .05, 0), .1), box((0, -.02, .05), (1.0, .4, .1), S)]; o.append(huegel(S)); return o
def h_grave2():
    S = GRAB(); o = [box((0, 0, .75), (.2, .2, 1.5), S), box((0, 0, 1.12), (.8, .2, .2), S), box((0, 0, .08), (.6, .45, .16), S), huegel(S)]
    for q in o[:3]: q.rotation_euler = (0, .12, 0)
    return o
def h_grave3():
    S = GRAB(); o = [box((0, 0, .3), (.8, .22, .6), S, (0, 0, .1), .03), box((.05, -.95, .2), (.95, 1.75, .14), S, (.05, .04, .06), .02), box((-.55, -1.9, .06), (.35, .25, .1), S, (0, 0, .8)), huegel(S)]; return o
def h_lantern():
    H_ = pbr('wood_trunk_wall', 2.5, (.4, .32, .26)); o = [box((0, 0, 1.2), (.14, .14, 2.4), H_, bevel=.01), box((.25, 0, 2.3), (.6, .1, .1), H_, bevel=.01)]
    o += modell('Lantern_01', s=2.2, loc=(.46, 0, 1.6)); o.append(kugel((.46, 0, 1.82), .07, emis('licht', (1, .6, .25), 22))); return o
def h_stump(): return modell('tree_stump_01', s=1.0, rot=.8)
def h_angel():
    S = pbr('rock_wall_08', 1.0, (.45, .48, .44)); return [box((0, 0, .35), (1.2, 1.2, .7), S)] + modell('gothic_statue', 2.2, .3, loc=(0, 0, .7))
def h_coffin():
    H_ = pbr('raw_plank_wall', 1.4, (.35, .25, .18), .8); bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=1, depth=.55, location=(0, 0, .3)); o = bpy.context.object
    o.scale = (1.15, .42, 1); bpy.ops.object.transform_apply(scale=True); o.data.materials.append(H_); m = o.modifiers.new('b', 'BEVEL'); m.width = .03
    return [o, box((0, 0, .6), (2.1, .66, .05), H_, (0, 0, 0), .01)]
def erde(seed):
    m = bpy.data.materials.new('erde'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (.07, .05, .035, 1); b.inputs['Roughness'].default_value = .95
    no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = 14; bu = nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .6; nt.links.new(no.outputs['Fac'], bu.inputs['Height']); nt.links.new(bu.outputs['Normal'], b.inputs['Normal'])
    alpha_mix(m, b.outputs[0], maske(nt, seed, 2.2, .55)); return m
def h_mound(): return nass_decal('e', erde, 1.4, 2.4, 2.9)

# ---------------------------------------------------------------- Schlackenschlund
FELS = lambda: pbr('dark_rock', .9, (.42, .36, .33), 1.8)
def s_pillar():
    S = pbr('volcanic_rock_tiles', .9, (.55, .48, .44), 1.6); o = []
    for x, y, h, r in [(0, 0, 3.6, .42), (.62, .2, 2.5, .36), (-.5, .3, 2.0, .34), (.2, -.48, 1.3, .32), (-.25, -.42, .7, .3)]:
        c = cyl((x, y, 0), r, h, S, 6); c.rotation_euler = (random.uniform(-.04, .04), random.uniform(-.04, .04), random.uniform(0, 1)); o.append(c)
    return o + truemmer(S, 4, .9, 8, (.15, .3))
def s_brazier():
    o = modell('stone_fire_pit', s=1.0); bpy.context.view_layer.update(); lo, hi = bounds(o); z = hi.z - .12; r = (hi.x - lo.x) * .3
    if not AUS: g = nass_decal('k', glut, r * 2.4, r * 2.4, 3.3)[0]; g.location.z = z - .02; o.append(g)
    K = flat('kohle2', (.03, .025, .02), .9)
    for k in range(6): a = k / 6 * math.tau + random.uniform(-.4, .4); d = random.uniform(r * .3, r * .75); o.append(box((math.cos(a) * d, math.sin(a) * d, z + .01), (.13, .1, .08), K, (random.random(), random.random(), random.random()), .02))
    a = emis('fa2', (1, .3, .04), 1.8); b = emis('fb2', (1, .55, .18), 3)
    for x, y, h in ([] if AUS else [(0, 0, .3), (.12, .06, .2)]): o += [cyl((x, y, z), h * .3, h, a, 12, 0), cyl((x, y, z), h * .14, h * .6, b, 12, 0)]
    return o
def s_rack():
    H_ = HOLZ(); o = [box((-.7, 0, .8), (.14, .14, 1.6), H_), box((.7, 0, .8), (.14, .14, 1.6), H_), box((0, 0, 1.45), (1.7, .12, .12), H_), box((0, 0, .5), (1.7, .1, .1), H_)]
    o += modell('kite_shield', s=1.0, loc=(-.35, -.12, .25), tilt=(-.25, 0)) + modell('kite_shield', s=1.0, loc=(.4, -.12, .25), tilt=(-.25, 0))
    o += modell('ornate_medieval_mace', s=1.3, loc=(.9, -.3, 0), tilt=(1.45, .2)); return o
def s_anvil():
    o = modell('tree_stump_01', s=.55); bpy.context.view_layer.update(); lo, hi = bounds(o[1:]); z = hi.z
    AM = flat('amboss', (.03, .028, .026), .45, .9); o += [box((0, 0, z + .12), (.75, .3, .24), AM), box((0, 0, z + .3), (1.1, .4, .14), AM), box((.6, 0, z + .32), (.3, .18, .08), AM)]; return o
def s_boulder(): return modell('namaqualand_boulder_02', s=.6, rot=.5)
def s_trophy():
    o = [box((0, 0, 1.2), (.18, .18, 2.4), HOLZ()), box((0, 0, .15), (.6, .6, .3), FELS())] + modell('bull_head', s=2.2, rot=math.pi, loc=(0, -.12, 1.9))
    for k in range(6):
        bpy.ops.mesh.primitive_torus_add(major_radius=.07, minor_radius=.018, location=(.1, -.05, 2.2 - k * .12)); t = bpy.context.object; t.rotation_euler = (0, 1.57 * (k % 2), 0); t.data.materials.append(EISEN); o.append(t)
    return o
def s_barrel(): return modell('wine_barrel_01', s=1.1, rot=2.2, loc=(.35, 0, 0)) + modell('wine_barrel_01', s=1.0, rot=.4, loc=(-.45, -.2, 0), tilt=(1.5, 0)) + modell('wooden_crate_01', s=.8, rot=.7, loc=(-.2, .55, 0))
def glut(seed):
    """Lavariss: duenne gluehende Adern zwischen dunkler Schlackenkruste, Rand ausgefranst"""
    m = bpy.data.materials.new('glut'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); out = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission')
    tc = nt.nodes.new('ShaderNodeNewGeometry'); no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = 1.2; no.inputs['Detail'].default_value = 3; nt.links.new(tc.outputs['Position'], no.inputs['Vector'])
    vm = nt.nodes.new('ShaderNodeVectorMath'); vm.operation = 'MULTIPLY_ADD'; vm.inputs[1].default_value = (.45, .45, .45); nt.links.new(no.outputs['Color'], vm.inputs[0]); nt.links.new(tc.outputs['Position'], vm.inputs[2])
    vo = nt.nodes.new('ShaderNodeTexVoronoi'); vo.feature = 'DISTANCE_TO_EDGE'; vo.inputs['Scale'].default_value = 3.4; nt.links.new(vm.outputs[0], vo.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB'); e = cr.color_ramp.elements; e[0].position = 0; e[0].color = (1, .6, .16, 1); e[1].position = .07; e[1].color = (.25, .02, 0, 1); x = e.new(.022); x.color = (1, .2, .02, 1)
    nt.links.new(vo.outputs['Distance'], cr.inputs['Fac']); nt.links.new(cr.outputs['Color'], em.inputs['Color']); em.inputs['Strength'].default_value = 2.6
    kr = nt.nodes.new('ShaderNodeBsdfPrincipled'); kr.inputs['Base Color'].default_value = (.035, .026, .022, 1); kr.inputs['Roughness'].default_value = .95
    n2 = nt.nodes.new('ShaderNodeTexNoise'); n2.inputs['Scale'].default_value = 9; n2.inputs['Detail'].default_value = 8; nt.links.new(tc.outputs['Position'], n2.inputs['Vector']); bu = nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .8; nt.links.new(n2.outputs['Fac'], bu.inputs['Height']); nt.links.new(bu.outputs['Normal'], kr.inputs['Normal'])
    r2 = nt.nodes.new('ShaderNodeMapRange'); r2.inputs['From Min'].default_value = .035; r2.inputs['From Max'].default_value = .075; nt.links.new(vo.outputs['Distance'], r2.inputs['Value'])
    m1 = nt.nodes.new('ShaderNodeMixShader'); nt.links.new(r2.outputs[0], m1.inputs[0]); nt.links.new(em.outputs[0], m1.inputs[1]); nt.links.new(kr.outputs[0], m1.inputs[2])
    tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mx = nt.nodes.new('ShaderNodeMixShader'); nt.links.new(maske(nt, seed, 1.8, .5), mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(m1.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs[0]); m.blend_method = 'BLEND'
    return m
def s_lava(): return nass_decal('l', glut, 3.2, 2.0, 6.1)
def s_lava2(): return nass_decal('l', glut, 2.4, 1.6, 8.3)

def aus(f):
    def g():
        global AUS
        AUS = True
        try: return f()
        finally: AUS = False
    return g
k_candles_aus, g_cage_aus, h_lantern_aus, s_brazier_aus = aus(k_candles), aus(g_cage), aus(h_lantern), aus(s_brazier)
def x_stairs():
    """Treppe in die Tiefe: Steinrahmen, Stufen fuehren in einen dunklen Schacht"""
    S = pbr('castle_brick_broken_06', 1.0, (.5, .48, .46)); D = flat('tiefe', (.004, .004, .005), 1.0); o = []
    bw, bl = 1.7, 2.6
    o += [box((0, bl / 2 + .2, .12), (bw + .8, .4, .24), S), box((-(bw / 2 + .2), 0, .12), (.4, bl + .8, .24), S), box((bw / 2 + .2, 0, .12), (.4, bl + .8, .24), S)]
    for k in range(9):
        z = -.18 * k; y = -bl / 2 + .15 + k * .28; d = .6 + k * .06
        o.append(box((0, y, z - .09), (bw, .3, .18), flat('stufe%d' % k, tuple(max(.006, .16 * (1 - k / 8.5) ** 1.6) for _ in range(3)), .9)))
        for sx in (-1, 1): o.append(box((sx * (bw / 2 + .05), y, z / 2 - .1), (.1, .3, -z + .2), D))
    o.append(box((0, bl / 2 + .05, -1.0), (bw, .1, 2.0), D)); o.append(box((0, .4, -1.75), (bw, bl, .1), D))
    return o
JOBS = {n: f for n, f in globals().items() if n[:2] in ('k_', 'g_', 'h_', 's_', 'x_') and callable(f)}
meta = json.load(open(os.path.join(OUT, 'kit.json'))) if os.path.exists(os.path.join(OUT, 'kit.json')) else {}
for name, make in JOBS.items():
    if NUR and name not in NUR: continue
    random.seed(hash(name) & 0xffff); objs = make(); lo, hi = bounds(objs)
    cz = (lo.z + hi.z) / 2; hw = max(abs(lo.x), abs(hi.x)) + .15; depth = max(abs(lo.y), abs(hi.y)); hv = (hi.z - lo.z) / 2 * math.cos(ELEV) + depth * math.sin(ELEV) + .15
    F = 2 * max(hw, hv); res = int(math.ceil(F * PPM / 2) * 2); cd.ortho_scale = F; sc.render.resolution_x = sc.render.resolution_y = res
    cam.location = (0, -math.cos(ELEV) * 30, cz + math.sin(ELEV) * 30); cam.rotation_euler = (Vector((0, 0, cz)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(OUT, name + '.png'); bpy.ops.render.render(write_still=True)
    meta[name] = {'res': res, 'anker_y': res / 2 + (cz * math.cos(ELEV)) * PPM, 'breite_m': hi.x - lo.x, 'tiefe_m': hi.y - lo.y, 'hoehe_m': hi.z - lo.z}; print('KIT', name, meta[name], flush=True)
    for o in list(sc.objects):
        if o.type != 'CAMERA' and o.type != 'LIGHT': bpy.data.objects.remove(o, do_unlink=True)
    json.dump(meta, open(os.path.join(OUT, 'kit.json'), 'w'), indent=1)
print('KIT_FERTIG')
