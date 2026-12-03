# Blender: ferne Gebirge für das Startbild (Frostgipfel links, Lavavulkan rechts), freigestellt als PNG.
# Aufruf: blender -b -P hintergrund.py -- <zielordner>
import bpy, sys, math, random
from mathutils import noise, Vector
out = sys.argv[sys.argv.index('--') + 1]
random.seed(7)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = 48; s.cycles.use_denoising = True
    s.render.film_transparent = True; s.render.resolution_x = 1400; s.render.resolution_y = 560
    s.view_settings.view_transform = 'Filmic'; s.view_settings.look = 'Medium High Contrast'
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; bg = w.node_tree.nodes['Background']
    bg.inputs[0].default_value = (0.55, 0.6, 0.78, 1); bg.inputs[1].default_value = 0.55
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); s.collection.objects.link(cam); s.camera = cam
    cam.location = (0, -2, 1.5); cam.rotation_euler = (math.radians(90), 0, 0); cam.data.lens = 50; cam.data.shift_y = .22
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); s.collection.objects.link(sun)
    sun.data.energy = 4.2; sun.data.color = (1.0, 0.72, 0.45); sun.rotation_euler = (math.radians(74), math.radians(-38), math.radians(-60))
    return s

def terrain(name, nx, ny, sx, y0, y1, hf):
    me = bpy.data.meshes.new(name); vs = []; fs = []
    for j in range(ny + 1):
        for i in range(nx + 1):
            x = (i / nx - .5) * sx; y = y0 + (y1 - y0) * j / ny; vs.append((x, y, hf(x, y)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i; fs.append((a, a + 1, a + nx + 2, a + nx + 1))
    me.from_pydata(vs, [], fs); me.update()
    for p in me.polygons: p.use_smooth = True
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob

def ridged(x, y, s):
    return noise.ridged_multi_fractal(Vector((x * s, y * s, 0.3)), 1.0, 2.1, 7, 1.0, 2.2)

def mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; return m, m.node_tree.nodes, m.node_tree.links

# ---------- Frostgipfel ----------
s = reset()
def frost_h(x, y):
    env = max(math.exp(-((x + 16) / 9) ** 2) * .85, math.exp(-((x - 3) / 11) ** 2), math.exp(-((x - 22) / 8) ** 2) * .7, math.exp(-(x / 30) ** 2) * .45)   # drei Hauptgipfel
    back = .55 + .45 * min(1, (y - 40) / 40)
    rg = ridged(x + 13, y, .055)
    h = (rg ** 2.2) * 5.5 * env * back + noise.fractal(Vector((x * .03, y * .03, 1)), 1, 2, 4) * 2
    return max(-1, h + 9 * env * back - 4)
t = terrain('frost', 520, 200, 120, 40, 120, frost_h)
m, N, L = mat('frost'); b = N['Principled BSDF']
geo = N.new('ShaderNodeNewGeometry'); sep = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], sep.inputs[0])
pos = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Position'], pos.inputs[0])
nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 3; L.new(geo.outputs['Position'], nz.inputs['Vector'])
sl = N.new('ShaderNodeMapRange'); sl.inputs[1].default_value = .3; sl.inputs[2].default_value = .55; L.new(sep.outputs[2], sl.inputs[0])
hh = N.new('ShaderNodeMapRange'); hh.inputs[1].default_value = 1; hh.inputs[2].default_value = 4.5; L.new(pos.outputs[2], hh.inputs[0])
mu = N.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'; L.new(sl.outputs[0], mu.inputs[0]); L.new(hh.outputs[0], mu.inputs[1])
ad = N.new('ShaderNodeMath'); ad.operation = 'ADD'; L.new(mu.outputs[0], ad.inputs[0]); L.new(nz.outputs[0], ad.inputs[1]); ad.inputs[1].default_value = 0
cr = N.new('ShaderNodeValToRGB'); L.new(mu.outputs[0], cr.inputs[0])
cr.color_ramp.elements[0].color = (0.1, 0.13, 0.2, 1); cr.color_ramp.elements[1].position = .5; cr.color_ramp.elements[1].color = (0.82, 0.9, 1.0, 1)
L.new(cr.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .55
t.data.materials.append(m)
s.render.filepath = out + '/frost.png'; bpy.ops.render.render(write_still=True)

# ---------- Lavavulkan ----------
s = reset(); s.world.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.42, 0.42, 1); s.view_settings.view_transform = 'Standard'; s.view_settings.look = 'None'
VX, VY, VH, VR = 4, 85, 17, 24
RIV = [(-math.pi / 2 + k * .42 + random.uniform(-.1, .1)) for k in range(-3, 4)]
def lava_h(x, y):
    r = math.hypot(x - VX, (y - VY) * 1.1)
    cone = VH * max(0, 1 - r / VR) ** 1.6
    if r < 2.6: cone -= (2.6 - r) * 1.1         # Krater
    side = ridged(x, y, .14) * 1.6 * math.exp(-((x - VX) / 45) ** 2) + noise.fractal(Vector((x * .05, y * .05, 2)), 1, 2, 4) * 1.4
    gully = noise.fractal(Vector((math.atan2(y - VY, x - VX) * 9, r * .08, 5)), 1, 2, 3) * .5 * min(1, r / 4)
    return cone + side + gully - 2.5
def lava_m(x, y):
    r = math.hypot(x - VX, (y - VY) * 1.1); a = math.atan2(y - VY, x - VX)
    if r < 2.8: return 1.0
    v = 0
    for k, a0 in enumerate(RIV):
        wig = noise.noise(Vector((r * .25, k * 3.1, .5))) * .22 * min(1, r / 6)
        w = .028 * max(0, 1 - r / (VR * (.55 + .4 * ((k * 37) % 10) / 10)))
        d = abs(math.atan2(math.sin(a - a0 - wig), math.cos(a - a0 - wig)))
        if w > 0: v = max(v, max(0, 1 - d / w))
    return min(1, v * 1.6)
t = terrain('lava', 560, 240, 130, 45, 140, lava_h)
col = t.data.color_attributes.new('lava', 'FLOAT_COLOR', 'POINT')
for vtx in t.data.vertices:
    m_ = lava_m(vtx.co.x, vtx.co.y); col.data[vtx.index].color = (m_, m_, m_, 1)
m, N, L = mat('lava'); b = N['Principled BSDF']
b.inputs['Base Color'].default_value = (0.04, 0.032, 0.03, 1); b.inputs['Roughness'].default_value = .8
at = N.new('ShaderNodeAttribute'); at.attribute_name = 'lava'
rp = N.new('ShaderNodeValToRGB'); L.new(at.outputs['Fac'], rp.inputs[0])
rp.color_ramp.elements[0].position = .15; rp.color_ramp.elements[0].color = (0, 0, 0, 1); rp.color_ramp.elements[1].position = .6; rp.color_ramp.elements[1].color = (1, 1, 1, 1)
st = N.new('ShaderNodeMath'); st.operation = 'MULTIPLY'; st.inputs[1].default_value = 3; L.new(rp.outputs[0], st.inputs[0])
b.inputs['Emission Color'].default_value = (1.0, 0.16, 0.015, 1); L.new(st.outputs[0], b.inputs['Emission Strength'])
t.data.materials.append(m)
s.render.filepath = out + '/lava.png'; bpy.ops.render.render(write_still=True)
