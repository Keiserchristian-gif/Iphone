# Doppelgleven des Dämonenjägers: Griff in der Mitte, an beiden Enden eine geschwungene Klinge mit leuchtender Schneide.
# Farbe je Seltenheit: 0 blanker Stahl, 1 grün, 2 blau, 3 violett, 4 rot, 5 gold (mythisch).
# Aufruf: blender -b -P gleve.py -- <ausgabeordner>     -> w_glaive0.png … w_glaive5.png (waagrecht, Griff in der Mitte)
import bpy, sys, math
from mathutils import Vector
out = sys.argv[sys.argv.index('--') + 1]
GLOW = [None, (.3, 1, .25), (.25, .6, 1), (.72, .35, 1), (1, .18, .12), (1, .78, .25)]
STEEL = [(.62, .64, .68), (.5, .54, .5), (.48, .5, .58), (.42, .38, .5), (.32, .26, .28), (.75, .62, .38)]

def mat(name, col, metal=0., rough=.5, emit=None, es=0.):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if emit: b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = es
    return m

def slab(pts, z0, z1, m, bev=.006):
    # flache Form aus einem Umriss: gefüllte 2D-Kurve, auch bei eingebuchteten Umrissen sauber
    cu = bpy.data.curves.new('k', 'CURVE'); cu.dimensions = '2D'; cu.fill_mode = 'BOTH'; cu.extrude = (z1 - z0) / 2; cu.bevel_depth = bev; cu.bevel_resolution = 2
    sp = cu.splines.new('POLY'); sp.points.add(len(pts) - 1); sp.use_cyclic_u = True
    for p, (x, y) in zip(sp.points, pts): p.co = (x, y, 0, 1)
    o = bpy.data.objects.new('k', cu); bpy.context.collection.objects.link(o); o.location.z = (z0 + z1) / 2; cu.materials.append(m); return o

def quad(p0, c, p2, n=10): return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t * t * p2[0], (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t * t * p2[1]) for t in [i / n for i in range(n + 1)]]

def cyl(a, b, r, m, v=14):
    a, b = Vector(a), Vector(b); d = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=d.length, location=(a + b) / 2); o = bpy.context.object
    o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized()); o.data.materials.append(m); bpy.ops.object.shade_smooth(); return o

# Umriss einer Klinge (rechtes Ende), y nach oben: Sichel mit Schneide außen, kleiner Dorn unten
OUTER = quad((.14, -.07), (.66, -.1), (.66, .48))
INNER = quad((.66, .48), (.4, .06), (.14, .1))
BLADE = OUTER[:4] + [(.4, -.17)] + OUTER[4:] + INNER[1:]
EDGE = OUTER[2:] + [(x - .045 * (1 - i / 8), y + .02 + .0 * i) for i, (x, y) in enumerate(reversed(OUTER[2:]))]
def build(t):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    st = mat('stahl', STEEL[t], .85, .28); dk = mat('dunkel', (.06, .05, .06), .6, .5); lea = mat('leder', (.12, .06, .04) if t < 3 else (.08, .03, .07), 0, .7)
    gold = mat('gold', (.95, .68, .25), 1, .25)
    for s in (1, -1):
        sg = lambda P: [(s * x, s * y) for x, y in P]
        slab(sg(BLADE), -.016, .016, st)
        slab(sg([(.12, .06), (.17, .09), (.2, -.12), (.15, -.1)]), -.03, .03, gold if t >= 4 else dk)
        if GLOW[t]:
            g = mat('glut', tuple(c * .5 for c in GLOW[t]), 0, .9, GLOW[t], .75)
            slab(sg(EDGE), -.022, .022, g, .002)
            bpy.ops.mesh.primitive_ico_sphere_add(radius=.026, location=(s * .26, s * .04, .02)); bpy.context.object.data.materials.append(g)
    cyl((-.13, 0, 0), (.13, 0, 0), .028, lea)
    for x in (-.13, -.045, .045, .13): cyl((x - .012, 0, 0), (x + .012, 0, 0), .034, gold if t >= 2 else dk)
    bpy.ops.object.camera_add(location=(0, 0, 3)); cam = bpy.context.object; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.56; sc.camera = cam
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(35), math.radians(-25), math.radians(20))); bpy.context.object.data.energy = 4.2
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(-50), math.radians(30), 0)); bpy.context.object.data.energy = 1.4; bpy.context.object.data.color = (.7, .8, 1)
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs['Color'].default_value = (.35, .35, .38, 1); w.node_tree.nodes['Background'].inputs['Strength'].default_value = .6
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 48; sc.cycles.device = 'CPU'; sc.cycles.use_denoising = True
    sc.render.film_transparent = True; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
    sc.render.resolution_x = 600; sc.render.resolution_y = 440
    sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'Medium High Contrast'
    sc.render.use_freestyle = True; sc.render.line_thickness_mode = 'ABSOLUTE'; sc.render.line_thickness = 2.2
    fs = bpy.context.view_layer.freestyle_settings; ls = fs.linesets[0] if len(fs.linesets) else fs.linesets.new('linien')
    if not ls.linestyle: ls.linestyle = bpy.data.linestyles.new('stil')
    ls.linestyle.color = (.06, .04, .03); ls.linestyle.thickness = 2.2
    sc.render.filepath = f'{out}/w_glaive{t}.png'; bpy.ops.render.render(write_still=True); print('GLEVE', t, flush=True)

for t in range(6): build(t)
