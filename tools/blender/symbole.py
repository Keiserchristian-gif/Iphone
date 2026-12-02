# Fähigkeitssymbole als kleine Blender-Szenen. Format wie die vorhandenen: 192x192, randlos, kräftige Farben, Schweife und Funken.
# Aufruf: blender -b -P symbole.py -- <ausgabeordner> [name,name,...]   (danach tools/blender/symbole_fertig.py)
import bpy, sys, math, os, random
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]; OUT = args[0]; ONLY = args[1].split(',') if len(args) > 1 else None

def reset(seed=1):
    random.seed(seed)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 64; sc.cycles.device = 'CPU'
    sc.render.resolution_x = sc.render.resolution_y = 384; sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'Medium Contrast'
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; N = w.node_tree.nodes
    sky = N.new('ShaderNodeTexGradient'); tc = N.new('ShaderNodeTexCoord'); cr = N.new('ShaderNodeValToRGB')
    cr.color_ramp.elements[0].color = (.02, .02, .03, 1); cr.color_ramp.elements[1].color = (1.4, 1.3, 1.2, 1)
    w.node_tree.links.new(tc.outputs['Generated'], sky.inputs['Vector']); w.node_tree.links.new(sky.outputs['Fac'], cr.inputs['Fac'])
    w.node_tree.links.new(cr.outputs['Color'], N['Background'].inputs['Color']); N['Background'].inputs['Strength'].default_value = 1.0
    bpy.ops.object.camera_add(location=(0, -9, 0), rotation=(math.pi / 2, 0, 0)); c = bpy.context.object; c.data.lens = 75; sc.camera = c
    light((-3, -5, 4), 1100, 3, (1, .95, .9)); light((4, -2, -1), 500, 2, (1, .9, .8)); light((0, 3, 3), 900, 2, (1, 1, 1))
    sc.render.use_freestyle = True; sc.render.line_thickness_mode = 'ABSOLUTE'; sc.render.line_thickness = 2.2
    vl = sc.view_layers[0]; vl.use_freestyle = True; fs = vl.freestyle_settings
    ls = fs.linesets[0] if len(fs.linesets) else fs.linesets.new('l'); ls.select_by_visibility = True; ls.select_silhouette = True; ls.select_border = True; ls.select_crease = True
    if ls.linestyle is None: ls.linestyle = bpy.data.linestyles.new('ls')
    ls.linestyle.color = (.06, .03, .02); ls.linestyle.thickness = 2.2
    col = bpy.data.collections.new('linien'); sc.collection.children.link(col); ls.select_by_collection = True; ls.collection = col
    return sc

def light(loc, e, size, col):
    bpy.ops.object.light_add(type='AREA', location=loc); L = bpy.context.object; L.data.energy = e; L.data.size = size; L.data.color = col
    d = Vector((0, 0, 0)) - Vector(loc); L.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler(); return L

def M(name, col, metal=0., rough=.4, emit=None, es=0.):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if emit: b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = es
    return m

def E(name, col, s):
    m = bpy.data.materials.new(name); m.use_nodes = True; N = m.node_tree.nodes; N.remove(N['Principled BSDF'])
    e = N.new('ShaderNodeEmission'); e.inputs['Color'].default_value = (*col, 1); e.inputs['Strength'].default_value = s
    m.node_tree.links.new(e.outputs[0], N['Material Output'].inputs[0]); return m

def backdrop(hi, lo, center=(0, 0), scale=.27, noise=1.6):
    # Hintergrund: heller Kern, dunkle Ecken, Nebelschwaden aus Rauschen
    bpy.ops.mesh.primitive_plane_add(size=14, location=(0, 4, 0), rotation=(math.pi / 2, 0, 0)); p = bpy.context.object
    m = bpy.data.materials.new('bg'); m.use_nodes = True; nt = m.node_tree; N = nt.nodes; N.remove(N['Principled BSDF']); L = nt.links
    tc = N.new('ShaderNodeTexCoord'); mp = N.new('ShaderNodeMapping'); mp.inputs['Location'].default_value = (-center[0] * scale, -center[1] * scale, 0); mp.inputs['Scale'].default_value = (scale, scale, scale)
    gr = N.new('ShaderNodeTexGradient'); gr.gradient_type = 'SPHERICAL'
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = noise; nz.inputs['Detail'].default_value = 3; nz.inputs['Distortion'].default_value = .6
    mx = N.new('ShaderNodeMath'); mx.operation = 'MULTIPLY_ADD'; mx.inputs[1].default_value = .3
    L.new(tc.outputs['Object'], mp.inputs['Vector']); L.new(mp.outputs['Vector'], gr.inputs['Vector']); L.new(tc.outputs['Object'], nz.inputs['Vector'])
    L.new(nz.outputs['Fac'], mx.inputs[0]); L.new(gr.outputs['Fac'], mx.inputs[2])
    cr = N.new('ShaderNodeValToRGB'); r = cr.color_ramp; r.elements[0].color = (0, 0, 0, 1); r.elements[0].position = .05
    r.elements[1].color = (*hi, 1); r.elements[1].position = .95; e = r.elements.new(.6); e.color = (*lo, 1)
    em = N.new('ShaderNodeEmission'); em.inputs['Strength'].default_value = 1.0
    L.new(mx.outputs[0], cr.inputs['Fac']); L.new(cr.outputs['Color'], em.inputs['Color']); L.new(em.outputs[0], N['Material Output'].inputs[0]); p.data.materials.append(m)

def obj(o, m): o.data.materials.append(m); return o
def cyl(a, b, r, m, v=16, r2=None):
    a, b = Vector(a), Vector(b); d = b - a
    if r2 is None: bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(a + b) / 2)
    else: bpy.ops.mesh.primitive_cone_add(vertices=v, radius1=r, radius2=r2, depth=d.length, location=(a + b) / 2)
    o = bpy.context.object; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized()); bpy.ops.object.shade_smooth(); return obj(o, m)

def slab(pts, th, m, name='klinge', bev=.6):
    me = bpy.data.meshes.new(name); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    n = len(pts); verts = [(x, -th, z) for x, z in pts] + [(x, th, z) for x, z in pts]
    faces = [list(range(n)), list(range(2 * n - 1, n - 1, -1))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    me.from_pydata(verts, [], faces); me.update()
    md = o.modifiers.new('b', 'BEVEL'); md.width = th * bev; md.segments = 3; md.limit_method = 'ANGLE'
    return obj(o, m)

def edge(pts, th, m, name='schneide'):
    # schmaler leuchtender Streifen entlang einer Schneide (offene Linie -> dünnes Band)
    return streak([(x, -th * 2, z) for x, z in pts], .018, m, taper=False)

def group(objs, loc=(0, 0, 0), rot=(0, 0, 0), scale=1., tilt=.18):
    bpy.ops.object.empty_add(location=(0, 0, 0)); g = bpy.context.object
    col = bpy.data.collections['linien']
    for o in objs:
        o.parent = g; col.objects.link(o)
    g.location = loc; g.rotation_euler = (rot[0] + tilt, rot[1], rot[2] + tilt * (1 if (scale if isinstance(scale, (int, float)) else scale[0]) > 0 else -1)); g.scale = (scale, scale, scale) if isinstance(scale, (int, float)) else scale; return g

def streak(pts, r, m, taper=True, both=True):
    # Schweif: Kurve durch Punkte, Dicke zu den Enden hin auslaufend
    cu = bpy.data.curves.new('s', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = r; cu.bevel_resolution = 3; cu.use_fill_caps = True
    sp = cu.splines.new('NURBS'); sp.points.add(len(pts) - 1); sp.use_endpoint_u = True; sp.order_u = 3
    n = len(pts)
    for i, p in enumerate(pts):
        sp.points[i].co = (*p, 1); t = i / (n - 1)
        sp.points[i].radius = (math.sin(t * math.pi) if both else t) ** .7 if taper else 1
    o = bpy.data.objects.new('s', cu); bpy.context.collection.objects.link(o); cu.materials.append(m); return o

def arcpts(cx, cz, r, a0, a1, y=-.5, n=24, wob=0.):
    return [(cx + math.cos(a0 + (a1 - a0) * i / (n - 1)) * (r + wob * math.sin(i * .9)), y, cz + math.sin(a0 + (a1 - a0) * i / (n - 1)) * (r + wob * math.sin(i * .9))) for i in range(n)]

def sparks(n, cx, cz, rad, cols, size=(.012, .035), y=(-1.5, -.3)):
    mats = [E('f%d' % i, c, 9) for i, c in enumerate(cols)]
    for i in range(n):
        a = random.random() * math.tau; d = rad * random.random() ** .6
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=random.uniform(*size), location=(cx + math.cos(a) * d, random.uniform(*y), cz + math.sin(a) * d))
        obj(bpy.context.object, random.choice(mats))

def finish(sc, name, fog=7, streaks=False):
    sc.use_nodes = True; nt = sc.node_tree; N = nt.nodes; rl = N['Render Layers']; cp = N['Composite']; L = nt.links
    g = N.new('CompositorNodeGlare'); g.glare_type = 'FOG_GLOW'; g.size = fog; g.threshold = 2.0; g.mix = -.55
    L.new(rl.outputs['Image'], g.inputs['Image']); last = g
    if streaks:
        s = N.new('CompositorNodeGlare'); s.glare_type = 'STREAKS'; s.streaks = 4; s.angle_offset = .5; s.threshold = 6; s.fade = .85; s.mix = .55
        L.new(g.outputs['Image'], s.inputs['Image']); last = s
    L.new(last.outputs['Image'], cp.inputs['Image'])
    sc.render.filepath = os.path.join(OUT, name + '.png'); sc.render.image_settings.file_format = 'PNG'; bpy.ops.render.render(write_still=True)

STEEL = lambda: M('stahl', (.62, .65, .72), .35, .38); DSTEEL = lambda: M('dstahl', (.2, .21, .25), .4, .4)
WOOD = lambda: M('holz', (.09, .035, .012), 0, .5); LEATHER = lambda: M('leder', (.12, .05, .03), 0, .7); GOLD = lambda: M('gold', (1, .66, .2), .6, .3)

def axe(st, wd, gd, glow=None, k=1.):
    o = [cyl((0, 0, -1.9), (0, 0, 1.25), .075, wd), cyl((0, 0, -1.9), (0, 0, -1.75), .1, gd), cyl((0, 0, .45), (0, 0, .6), .1, gd), cyl((0, 0, 1.2), (0, 0, 1.38), .09, gd, 8, .02)]
    for z in (-1.6, -1.45, -1.3, -1.15): o.append(cyl((0, 0, z), (0, 0, z + .08), .085, LEATHER()))
    bl = [(.06, .7), (.3, .78), (.6, .98), (.95, 1.42), (1.08, 1.0), (1.1, .55), (1.06, .1), (.92, -.3), (.6, -.05), (.3, .25), (.06, .35)]
    o.append(slab([(x * k, z) for x, z in bl], .05, st))
    o.append(slab([(x * k * 1.04 + .02, z) for x, z in [(.95, 1.42), (1.08, 1.0), (1.1, .55), (1.06, .1), (.92, -.3), (.86, -.18), (.98, .1), (1.02, .55), (1.0, 1.0), (.9, 1.3)]], .056, gd if glow is None else glow, 'rand'))
    o.append(slab([(x * k * .72 + .1, z * .72 + .12) for x, z in bl[1:-1]], .056, DSTEEL(), 'fuge'))
    o.append(slab([(-x, z) for x, z in [(.06, .78), (.3, .72), (.5, .55), (.3, .42), (.06, .36)]], .05, st, 'sporn'))
    return o

# ---------------- Krieger ----------------
def s_doppel():
    sc = reset(3); backdrop((1, .55, .1), (.55, .08, .02), (.0, .2))
    st, wd, gd = STEEL(), WOOD(), GOLD()
    group(axe(st, wd, gd), (.55, 0, -.45), (0, math.radians(-30), 0), (-1.15, 1.15, 1.15))
    group(axe(st, wd, gd), (-.55, -.15, -.45), (0, math.radians(30), 0), 1.15)
    hot = E('glut', (1, .55, .15), 7.3); white = E('weiss', (1, .9, .7), 10.0)
    streak(arcpts(-1.4, -1.4, 3.1, math.radians(18), math.radians(80), -.9), .07, hot); streak(arcpts(-1.4, -1.4, 3.0, math.radians(22), math.radians(74), -.95), .025, white)
    streak(arcpts(1.4, -1.4, 3.1, math.radians(100), math.radians(162), -.9), .07, hot); streak(arcpts(1.4, -1.4, 3.0, math.radians(106), math.radians(158), -.95), .025, white)
    sparks(18, 0, .9, 1.6, [(1, .6, .2), (1, .85, .5)])
    finish(sc, 'i_doppel')

def s_rausch():
    sc = reset(5); backdrop((.95, .08, .05), (.35, .0, .02), (.2, .3))
    st = M('blutstahl', (.75, .6, .6), 1, .2); wd, gd = WOOD(), GOLD(); red = E('rot', (1, .08, .04), 4.7)
    group(axe(st, wd, gd, red), (-.2, 0, -.55), (0, math.radians(-32), 0), 1.4)
    blood = M('blut', (.25, 0, .005), 0, .08, (.35, 0, 0), .5)
    for i in range(6):
        x, z = random.uniform(.6, 1.8), random.uniform(-1.8, .2); r = random.uniform(.07, .13)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=(x, -1.2, z)); d = bpy.context.object; d.scale = (1, 1, 1.6); d.rotation_euler = (0, math.radians(-30), 0); bpy.ops.object.shade_smooth(); obj(d, blood)
    for i in range(7):
        a0 = math.radians(150 + i * 25); streak(arcpts(.3, .2, 1.6 + i * .16, a0, a0 + math.radians(70), -1.0 + i * .05), .03 + .01 * (i % 2), E('s%d' % i, (1, .12 + .05 * (i % 3), .05), 4))
    sparks(14, .3, .2, 2, [(1, .2, .1), (1, .5, .3)])
    finish(sc, 'i_rausch')

def s_ruf():
    sc = reset(7); backdrop((1, .7, .2), (.6, .15, .02), (.5, .5))
    horn = M('horn', (.9, .78, .55), 0, .35); gd = GOLD(); dk = M('dunkelhorn', (.25, .15, .08), 0, .4)
    parts = []
    pts = [(-1.6 + t * 2.4, 0, -1.3 + t * 1.7 + math.sin(t * math.pi) * -.35) for t in [i / 10 for i in range(11)]]
    for k in range(10):
        r0 = .09 + .5 * (k / 10) ** 1.8; r1 = .09 + .5 * ((k + 1) / 10) ** 1.8
        parts.append(cyl(pts[k], pts[k + 1], r0, dk if k < 2 else horn, 24, r1))
    for k in (3, 6, 9): parts.append(cyl(pts[k], Vector(pts[k]) + (Vector(pts[k + 1]) - Vector(pts[k])) * .25, .1 + .5 * (k / 10) ** 1.8 + .03, gd, 24))
    group(parts, (-.1, 0, -.1), (0, 0, 0), 1)
    for i in range(5):
        r = .7 + i * .48; a = math.radians(38)
        streak(arcpts(.8, .5, r, a - math.radians(55), a + math.radians(55), -1.0), .06 - i * .006, E('w%d' % i, (1, .75 - i * .08, .3), (18 - i * 2)/3))
    sparks(16, 1.5, 1.2, 1.4, [(1, .8, .4), (1, .55, .2)])
    finish(sc, 'i_ruf')

def s_trotz():
    sc = reset(9); backdrop((1, .35, .05), (.45, .05, .0), (0, 0))
    st, wd, gd = STEEL(), WOOD(), GOLD()
    group(axe(st, wd, gd), (.5, -.8, -.4), (0, math.radians(-28), 0), (-1.0, 1.0, 1.0))
    group(axe(st, wd, gd), (-.5, -.7, -.4), (0, math.radians(28), 0), 1.0)
    # Schutzkuppel: Glanz am Rand, innen fast durchsichtig, dazu Risse aus Licht
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=2.0, location=(0, 1.2, -.05)); s = bpy.context.object; bpy.ops.object.shade_smooth()
    m = bpy.data.materials.new('kuppel'); m.use_nodes = True; N = m.node_tree.nodes; N.remove(N['Principled BSDF']); L = m.node_tree.links
    lw = N.new('ShaderNodeLayerWeight'); lw.inputs['Blend'].default_value = .35; pw = N.new('ShaderNodeMath'); pw.operation = 'POWER'; pw.inputs[1].default_value = 1.6
    vo = N.new('ShaderNodeTexVoronoi'); vo.feature = 'DISTANCE_TO_EDGE'; vo.inputs['Scale'].default_value = 3.5
    st2 = N.new('ShaderNodeMath'); st2.operation = 'LESS_THAN'; st2.inputs[1].default_value = .02
    ad = N.new('ShaderNodeMath'); ad.operation = 'ADD'; ad.use_clamp = True
    em = N.new('ShaderNodeEmission'); em.inputs['Color'].default_value = (1, .45, .1, 1); em.inputs['Strength'].default_value = 3
    tr = N.new('ShaderNodeBsdfTransparent'); mx = N.new('ShaderNodeMixShader')
    L.new(lw.outputs['Facing'], pw.inputs[0]); L.new(vo.outputs['Distance'], st2.inputs[0]); L.new(pw.outputs[0], ad.inputs[0]); m2 = N.new('ShaderNodeMath'); m2.operation = 'MULTIPLY'; m2.inputs[1].default_value = .15
    L.new(st2.outputs[0], m2.inputs[0]); L.new(m2.outputs[0], ad.inputs[1])
    L.new(ad.outputs[0], mx.inputs['Fac']); L.new(tr.outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2]); L.new(mx.outputs[0], N['Material Output'].inputs[0]); s.data.materials.append(m)
    # abprallende Funken außen
    for i in range(10):
        a = random.uniform(0, math.tau); r = 1.95
        streak([(math.cos(a) * r, -1.2, math.sin(a) * r), (math.cos(a + .12) * (r + .35), -1.2, math.sin(a + .12) * (r + .35)), (math.cos(a + .3) * (r + .55), -1.2, math.sin(a + .3) * (r + .55))], .025, E('k%d' % i, (1, .7, .3), 8.3), both=False)
    sparks(14, 0, 0, 2.4, [(1, .6, .2), (1, .9, .6)])
    finish(sc, 'i_trotz')


# ---------------- Dämonenjäger ----------------
def quad(p0, c, p2, n=10): return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t * t * p2[0], (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t * t * p2[1]) for t in [i / n for i in range(n + 1)]]
def cslab(pts, th, m, name='k'):
    # flache Form aus einem Umriss als gefüllte Kurve (sauber auch bei Einbuchtungen), zur Kamera gedreht
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '2D'; cu.fill_mode = 'BOTH'; cu.extrude = th; cu.bevel_depth = th * .6; cu.bevel_resolution = 2
    sp = cu.splines.new('POLY'); sp.points.add(len(pts) - 1); sp.use_cyclic_u = True
    for p, (x, y) in zip(sp.points, pts): p.co = (x, y, 0, 1)
    o = bpy.data.objects.new(name, cu); bpy.context.collection.objects.link(o); o.rotation_euler = (math.pi / 2, 0, 0); cu.materials.append(m); return o
OUTER = quad((.14, -.07), (.66, -.1), (.66, .48)); INNER = quad((.66, .48), (.4, .06), (.14, .1))
GBLADE = OUTER[:4] + [(.4, -.17)] + OUTER[4:] + INNER[1:]
GEDGE = OUTER[2:] + [(x - .045 * (1 - i / 8), y + .02) for i, (x, y) in enumerate(reversed(OUTER[2:]))]
def glaive(glow, k=2.4):
    st = M('gstahl', (.26, .28, .33), .5, .35); lea = LEATHER(); gd = GOLD(); g = E('gk', glow, 1.3); o = []
    for sx in (1, -1):
        sg = lambda P: [(sx * x * k, sx * y * k) for x, y in P]
        o.append(cslab(sg(GBLADE), .035, st)); e = cslab(sg(GEDGE), .045, g); e.location.y = -.02; o.append(e)
    o.append(cyl((-.32, 0, 0), (.32, 0, 0), .07, lea)); o += [cyl((x - .03, 0, 0), (x + .03, 0, 0), .085, gd) for x in (-.32, -.1, .1, .32)]
    return o
FEL = (.35, 1, .25)
def s_gleve():
    sc = reset(11); backdrop((.3, .95, .2), (.03, .25, .04), (.1, 0))
    group(glaive(FEL, 1.75), (0, 0, 0), (0, math.radians(-28), 0), 1.0)
    for i in range(6): streak(arcpts(.15, .1, 1.75 + i * .1, math.radians(100 + i * 25), math.radians(190 + i * 25), -1.0), .035 - i * .003, E('t%d' % i, (.45, 1, .3), 1.8 - i * .15))
    streak([(-2.2, -1.1, -1.3), (-1.4, -1.1, -.75), (-.6, -1.1, -.25)], .05, E('spur', (.5, 1, .35), 1.6), both=False)
    sparks(18, .2, .1, 2, [(.5, 1, .3), (.8, 1, .5)])
    finish(sc, 'i_gleve')
def s_dwirbel():
    sc = reset(13); backdrop((.2, .85, .3), (.02, .2, .06), (0, 0))
    group(glaive(FEL, 1.7), (0, 0, 0), (0, math.radians(35), 0), 1.0); group(glaive(FEL, 1.7), (0, .3, 0), (0, math.radians(-55), 0), .9)
    for i in range(3):
        a0 = i * math.tau / 3
        streak(arcpts(0, 0, 1.75, a0, a0 + math.radians(100), -1.0), .06, E('w%d' % i, (.45, 1, .35), 1.8)); streak(arcpts(0, 0, 1.55, a0 + .3, a0 + math.radians(80), -1.05), .025, E('v%d' % i, (.7, 1, .6), 2.2))
    sparks(18, 0, 0, 2.1, [(.5, 1, .3), (.8, 1, .5)])
    finish(sc, 'i_dwirbel')
def s_dsprung():
    sc = reset(15); backdrop((.6, .25, 1), (.12, .03, .25), (.4, .4))
    for i in range(3):
        g = group(glaive(FEL, 1.2), (-1.25 + i * .6, .6, -1.0 + i * .55), (0, math.radians(-30 - i * 40), 0), .8)
        gm = E('geist%d' % i, (.45, .25, .8), .5 + i * .25)
        for c in g.children: c.data.materials[0] = gm
    group(glaive(FEL, 1.25), (.75, -.2, .75), (0, math.radians(-150), 0), 1.0)
    for i in range(4): streak([(-2.2, -1.0, -1.7 + i * .2), (-.9, -1.0, -.75 + i * .14), (.45, -1.0, .35 + i * .1)], .045 - i * .008, E('a%d' % i, (.7, .4, 1), 1.8), both=False)
    sparks(16, .3, .2, 2, [(.7, .5, 1), (.5, 1, .35)])
    finish(sc, 'i_dsprung')
def s_seele():
    sc = reset(17); backdrop((.15, .8, .65), (.02, .18, .16), (0, 0))
    for i in range(7):
        a = i / 7 * math.tau; pts = [(math.cos(a + t * 2.2) * (1.9 - t * 1.6), -1.0, math.sin(a + t * 2.2) * (1.9 - t * 1.6)) for t in [j / 14 for j in range(15)]]
        streak(pts, .06, E('s%d' % i, (.35, 1, .75), 1.6), both=False)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.42, location=(0, -1.1, 0)); obj(bpy.context.object, E('kern', (.6, 1, .85), 3))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.62, location=(0, -1.0, 0)); obj(bpy.context.object, E('hof', (.3, 1, .7), 1.2))
    sparks(22, 0, 0, 2.1, [(.6, 1, .85), (.9, 1, .95)])
    finish(sc, 'i_seele')
def s_gestalt():
    sc = reset(19); backdrop((.45, .95, .15), (.1, .2, .0), (0, .1))
    skin = E('haut', (.06, .03, .08), .25); horn = M('horn', (.06, .045, .04), 0, .45); eye = E('auge', (.5, 1, .3), 6)
    parts = []
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.85, location=(0, 0, -.1)); h = bpy.context.object; h.scale = (1, .9, 1.12); bpy.ops.object.shade_smooth(); parts.append(obj(h, skin))
    for sx in (-1, 1):
        P = lambda t: (sx * (.5 + .75 * t), -.1 + .3 * t, .5 + .8 * math.sin(t * 1.5) - .2 * t * t)
        for k in range(10): parts.append(cyl(P(k / 10), P((k + 1) / 10), .22 * (1 - k / 10) ** .9 + .02, horn, 14, .22 * (1 - (k + 1) / 10) ** .9 + .02))
        bpy.ops.mesh.primitive_uv_sphere_add(radius=.13, location=(sx * .33, -.78, .05)); e = bpy.context.object; e.scale = (1.5, .6, .7); parts.append(obj(e, eye))
    group(parts, (0, 0, -.35), (0, 0, 0), 1.0, tilt=0)
    for i in range(9):
        x = random.uniform(-1.7, 1.7); streak([(x, .8, -2.1), (x + random.uniform(-.25, .25), .8, -1.0), (x + random.uniform(-.3, .3), .8, .2 + random.random() * 1.2)], .09, E('f%d' % i, (.4, 1, .2), 1.7), both=False)
    sparks(18, 0, .3, 2.1, [(.6, 1, .3), (.9, 1, .5)])
    finish(sc, 'i_gestalt')
def s_schleier():
    sc = reset(21); backdrop((.55, .25, .9), (.1, .02, .2), (0, 0))
    for i in range(16):
        x = -1.9 + i * .25; ph = random.random() * 6
        streak([(x + .18 * math.sin(ph + z * 1.7), -.8 - (i % 3) * .1, z) for z in [-2.2 + j * .3 for j in range(16)]], .09 + .04 * (i % 2), E('v%d' % i, (.5, .3, .9), .5 + .35 * (i % 3)), taper=True)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.95, location=(0, -1.2, .05)); h = bpy.context.object; h.scale = (1, .3, 1.15); obj(h, E('kapuze', (.05, .02, .08), .3))
    for sx in (-1, 1): bpy.ops.mesh.primitive_uv_sphere_add(radius=.14, location=(sx * .34, -1.55, .12)); o = bpy.context.object; o.scale = (1.6, 1, .55); obj(o, E('auge', (.5, 1, .3), 6))
    sparks(14, 0, 0, 2, [(.7, .5, 1), (.5, 1, .35)])
    finish(sc, 'i_schleier')

ALL = {'doppel': s_doppel, 'rausch': s_rausch, 'ruf': s_ruf, 'trotz': s_trotz, 'gleve': s_gleve, 'dwirbel': s_dwirbel, 'dsprung': s_dsprung, 'seele': s_seele, 'gestalt': s_gestalt, 'schleier': s_schleier}
for k, f in ALL.items():
    if ONLY and k not in ONLY: continue
    f(); print('ICON', k, flush=True)
