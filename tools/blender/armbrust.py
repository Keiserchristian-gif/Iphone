# Armbrüste für den Waldläufer: leichte (xbow) und schwere (hxbow), je vier Stufen.
# Aufsicht: Bogen (Prod) waagrecht, Schaft nach unten, Bolzenspitze oben. Ausgabe 300 px breit, durchsichtiger Hintergrund.
# Aufruf: blender -b -P armbrust.py -- <ausgabeordner>
import bpy, sys, math
from mathutils import Vector
out = sys.argv[sys.argv.index('--') + 1]

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, col, metal=0.0, rough=.5, emit=None, estr=0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if emit: b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = estr
    return m

def wood(name, c1, c2):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; N = nt.nodes
    b = N['Principled BSDF']; b.inputs['Roughness'].default_value = .55
    tc = N.new('ShaderNodeTexCoord'); mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1, 14, 1)
    wv = N.new('ShaderNodeTexWave'); wv.inputs['Scale'].default_value = 3; wv.inputs['Distortion'].default_value = 6; wv.inputs['Detail'].default_value = 3
    cr = N.new('ShaderNodeValToRGB'); cr.color_ramp.elements[0].color = (*c1, 1); cr.color_ramp.elements[1].color = (*c2, 1)
    L = nt.links; L.new(tc.outputs['Object'], mp.inputs['Vector']); L.new(mp.outputs['Vector'], wv.inputs['Vector']); L.new(wv.outputs['Fac'], cr.inputs['Fac']); L.new(cr.outputs['Color'], b.inputs['Base Color'])
    return m

def box(name, loc, size, m, bev=.01):
    bpy.ops.mesh.primitive_cube_add(location=loc); o = bpy.context.object; o.name = name; o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
    bpy.ops.object.transform_apply(scale=True)
    if bev: md = o.modifiers.new('b', 'BEVEL'); md.width = bev; md.segments = 2
    o.data.materials.append(m); return o

def cyl(name, a, b, r, m, verts=12):
    a, b = Vector(a), Vector(b); d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=d.length, location=(a + b) / 2); o = bpy.context.object; o.name = name
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.data.materials.append(m); bpy.ops.object.shade_smooth(); return o

def prod(name, span, depth, thick, m, recurve=0.0):
    # gebogener Bogen als Kurve mit Rechteck-Querschnitt
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'; sp = cu.splines.new('BEZIER')
    pts = [(-span / 2, -depth + recurve, 0), (0, 0, 0), (span / 2, -depth + recurve, 0)]
    sp.bezier_points.add(len(pts) - 1)
    for p, c in zip(sp.bezier_points, pts): p.co = c; p.handle_left_type = p.handle_right_type = 'AUTO'
    cu.bevel_depth = thick; cu.bevel_resolution = 3; cu.resolution_u = 24
    o = bpy.data.objects.new(name, cu); bpy.context.collection.objects.link(o); o.scale = (1, 1, .55); o.data.materials.append(m)
    return o, pts

def build(kind, tier):
    clear()
    heavy = kind == 'hxbow'
    woods = [((.2, .1, .04), (.36, .19, .08)), ((.15, .07, .03), (.28, .14, .06)), ((.08, .04, .03), (.17, .09, .06)), ((.07, .03, .03), (.15, .06, .05))]
    W = wood('holz', *woods[tier])
    metal = [mat('eisen', (.42, .42, .44), 1, .45), mat('bronze', (.55, .36, .18), 1, .38), mat('silber', (.78, .8, .86), 1, .25), mat('gold', (.95, .7, .25), 1, .22)][tier]
    dark = mat('dunkel', (.08, .08, .09), .9, .5)
    trim = [dark, metal, metal, metal][tier]
    glow = [None, None, (.35, .6, 1.0), (1.0, .75, .3)][tier]
    L = 1.15 if heavy else .95                  # Schaftlänge
    span = 1.0 if heavy else .9                 # Spannweite des Bogens
    sw = .15 if heavy else .12                 # Schaftbreite
    # Schaft: vorn schmal, hinten Kolben
    box('schaft', (0, -L / 2 + .12, 0), (sw, L, .07), W, .012)
    box('kolben', (0, -L + .1, 0), (sw * 1.7, .26, .09), W, .02)
    box('schiene', (0, -L / 2 + .14, .04), (.025, L * .8, .012), trim, .003)
    # Bogen
    pm = metal if (heavy or tier >= 2) else W
    pr, pts = prod('prod', span, .2 if heavy else .16, .07 if heavy else .05, pm, .0)
    pr.location = (0, .1, .01)
    # Sehne bis zur Nuss gespannt
    nut = (0, -.22 if heavy else -.18, .045)
    for s in (-1, 1): cyl('sehne', (s * span / 2, .1 - (.2 if heavy else .16), .02), nut, .01, mat('sehne', (.85, .8, .65), 0, .7), 6)
    # Bolzen
    cyl('bolzen', (0, nut[1] - .02, .06), (0, .32, .06), .018, mat('schaftb', (.55, .4, .25), 0, .6), 8)
    bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=.03, depth=.08, location=(0, .36, .06)); t = bpy.context.object; t.rotation_euler = (-math.pi / 2, 0, 0); t.data.materials.append(metal)
    for s in (-1, 1): box('feder', (s * .02, nut[1] + .01, .06), (.03, .07, .004), mat('feder', (.8, .15, .12) if tier else (.9, .9, .85), 0, .8), 0)
    # Beschläge
    box('kopf', (0, .1, 0), (sw * 1.5, .1, .08), trim, .01)
    box('nussb', (0, nut[1], .02), (sw * 1.35, .07, .07), trim, .01)
    if heavy:
        # Steigbügel vorn und Kurbel hinten
        bpy.ops.mesh.primitive_torus_add(major_radius=.09, minor_radius=.014, location=(0, .24, 0)); st = bpy.context.object; st.scale = (1, 1.2, .4); st.data.materials.append(dark if tier == 0 else metal)
        cyl('achse', (-.12, -L + .32, .02), (.12, -L + .32, .02), .02, dark)
        for s in (-1, 1): cyl('kurbel', (s * .12, -L + .32, .02), (s * .12, -L + .2, .02), .012, metal); cyl('griff', (s * .12, -L + .2, .02), (s * .19, -L + .2, .02), .016, W)
        box('trommel', (0, -L + .32, .02), (.16, .06, .06), dark, .01)
    # Verzierung je Stufe
    if tier >= 1:
        for y in (-L * .35, -L * .62): box('band', (0, y, 0), (sw * 1.18, .025, .085), metal, .004)
    if glow:
        g = mat('rune', (0, 0, 0), 0, .4, glow, 6)
        for y in (-L * .45, -L * .2): box('rune', (0, y, .041), (.02, .06, .004), g, 0)
        bpy.ops.mesh.primitive_ico_sphere_add(radius=.03, location=(0, .1, .05)); bpy.context.object.data.materials.append(g)
        for s in (-1, 1): bpy.ops.mesh.primitive_ico_sphere_add(radius=.022, location=(s * span / 2, .1 - (.2 if heavy else .16), .02)); bpy.context.object.data.materials.append(g)
    # Licht und Kamera: senkrecht von oben, leicht schräg für Tiefe
    sc = bpy.context.scene
    ymin, ymax = -L - .06, .44; xs = span + .14; hh = ymax - ymin
    bpy.ops.object.camera_add(location=(0, (ymin + ymax) / 2, 3), rotation=(0, 0, 0)); cam = bpy.context.object; cam.data.type = 'ORTHO'
    sc.camera = cam
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(35), math.radians(-25), math.radians(20))); bpy.context.object.data.energy = 4.2
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(-50), math.radians(30), 0)); bpy.context.object.data.energy = 1.4; bpy.context.object.data.color = (.7, .8, 1)
    w = sc.world or bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs['Color'].default_value = (.35, .35, .38, 1); w.node_tree.nodes['Background'].inputs['Strength'].default_value = .6
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 64; sc.cycles.device = 'CPU'
    sc.render.film_transparent = True; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
    # Ausschnitt: Bildbreite = Spannweite mit Rand, Höhe passt sich an
    sc.render.resolution_x = 600; sc.render.resolution_y = int(600 * hh / xs)
    cam.data.ortho_scale = max(xs, hh)
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'Medium High Contrast'
    sc.render.use_freestyle = True; sc.render.line_thickness_mode = 'ABSOLUTE'; sc.render.line_thickness = 2.2
    fs = bpy.context.view_layer.freestyle_settings; lset = fs.linesets[0] if len(fs.linesets) else fs.linesets.new('linien')
    if not lset.linestyle: lset.linestyle = bpy.data.linestyles.new('stil')
    lset.linestyle.color = (.06, .04, .03); lset.linestyle.thickness = 2.2
    sc.render.filepath = f'{out}/w_{kind}{tier}.png'; bpy.ops.render.render(write_still=True)

for kind in ('xbow', 'hxbow'):
    for tier in range(4): build(kind, tier)
