"""
Kontrollbilder der Festung in Blender (Cycles, CPU): lädt data/citydata/festung/festung.bytes, das Spielgelände
(terrain.raw mit festung/terrain_cut.bin) mit Luftbild und rendert Ansichten.

Aufruf (bpy-Python):  python render.py <ausgabeordner> [ansicht ...] [--lod 0] [--spp 48] [--res 1280x720]
"""
import json, math, os, struct, sys, gzip
import numpy as np
import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fmesh

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
CITY = os.path.join(ROOT, 'data', 'citydata')
FD = os.path.join(CITY, 'festung')
TEX = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Textures', 'CC0')

# Ansichten: (Kamera x, y, z) -> (Ziel x, y, z), Brennweite mm; Unity-Koordinaten
VIEWS = {
    'ueberblick_sw': ((250, 210, -300), (600, 100, 0), 30),
    'rhein_west': ((150, 75, -20), (520, 110, -10), 35),
    'schlosshof': ((470, 118, 30), (560, 112, -40), 24),
    'kurtine_feld': ((800, 108, 60), (700, 108, 0), 28),
    'ravelin': ((690, 122, 110), (640, 112, 40), 26),
    'suedfront': ((520, 95, -220), (520, 110, -100), 28),
    'fels_nah': ((375, 80, -100), (430, 85, -140), 30),
    'oben': ((600, 520, -10), (600, 100, -10), 30),
    'helfenstein': ((380, 60, -470), (470, 80, -330), 30),
    'tor_nah': ((600, 108, -110), (612, 104, -88), 30),
}


def tex(name, kind):
    p = os.path.join(TEX, '%s_%s.jpg' % (name, kind))
    if not os.path.exists(p):
        return None
    img = bpy.data.images.load(p, check_existing=True)
    if kind == 'Normal':
        img.colorspace_settings.name = 'Non-Color'
    return img


def fels_material(d):
    """Blender-Nachbau von FPVSim/Fels: zwei Felsscans triplanar, fleckig gemischt, Boden auf flachen Stellen
    und am Rand der Felszone (uv.y), Höhlungen dunkler (uv.x)."""
    m = bpy.data.materials.new(d['name']); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    bsdf = N['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = 1 - d.get('smooth', 0.12)
    tc = N.new('ShaderNodeTexCoord')
    def img(name, kind, size):
        mp = N.new('ShaderNodeMapping'); L.new(tc.outputs['Object'], mp.inputs['Vector'])
        mp.inputs['Scale'].default_value = (1 / size,) * 3
        t = N.new('ShaderNodeTexImage'); t.image = tex(name, kind); t.projection = 'BOX'; t.projection_blend = 0.3
        L.new(mp.outputs['Vector'], t.inputs['Vector'])
        return t
    a = img(d['tex'], 'Color', d['size'][0]); b = img(d['tex2'], 'Color', d['size2'])
    soil = img('Ground054', 'Color', 2.5)
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 0.06
    L.new(tc.outputs['Object'], nz.inputs['Vector'])
    ramp = N.new('ShaderNodeMapRange'); ramp.inputs['From Min'].default_value = 0.42; ramp.inputs['From Max'].default_value = 0.6
    L.new(nz.outputs['Fac'], ramp.inputs['Value'])
    mix = N.new('ShaderNodeMix'); mix.data_type = 'RGBA'
    L.new(ramp.outputs['Result'], mix.inputs['Factor']); L.new(a.outputs['Color'], mix.inputs[6]); L.new(b.outputs['Color'], mix.inputs[7])
    tint = N.new('ShaderNodeMix'); tint.data_type = 'RGBA'; tint.blend_type = 'MULTIPLY'; tint.inputs['Factor'].default_value = 1
    L.new(mix.outputs[2], tint.inputs[6]); tint.inputs[7].default_value = (*d.get('tint', [1, 1, 1]), 1)
    # Boden: uv.y und nach oben gewandte Flächen
    uvn = N.new('ShaderNodeUVMap'); sep = N.new('ShaderNodeSeparateXYZ'); L.new(uvn.outputs['UV'], sep.inputs['Vector'])
    geo = N.new('ShaderNodeNewGeometry'); sn = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], sn.inputs['Vector'])
    up = N.new('ShaderNodeMapRange'); up.inputs['From Min'].default_value = 0.72; up.inputs['From Max'].default_value = 0.9
    L.new(sn.outputs['Z'], up.inputs['Value'])
    mx = N.new('ShaderNodeMath'); mx.operation = 'MAXIMUM'; L.new(sep.outputs['Y'], mx.inputs[0]); L.new(up.outputs['Result'], mx.inputs[1])
    ms = N.new('ShaderNodeMix'); ms.data_type = 'RGBA'
    L.new(mx.outputs[0], ms.inputs['Factor']); L.new(tint.outputs[2], ms.inputs[6]); L.new(soil.outputs['Color'], ms.inputs[7])
    cav = N.new('ShaderNodeMath'); cav.operation = 'MULTIPLY_ADD'; cav.inputs[1].default_value = -0.55; cav.inputs[2].default_value = 1.0
    L.new(sep.outputs['X'], cav.inputs[0])
    dk = N.new('ShaderNodeMix'); dk.data_type = 'RGBA'; dk.blend_type = 'MULTIPLY'; dk.inputs['Factor'].default_value = 1
    L.new(ms.outputs[2], dk.inputs[6]); L.new(cav.outputs[0], dk.inputs[7])
    L.new(dk.outputs[2], bsdf.inputs['Base Color'])
    nrm = img(d['tex'], 'Normal', d['size'][0])
    nm = N.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = d.get('bump', 1.0)
    L.new(nrm.outputs['Color'], nm.inputs['Color']); L.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    return m


def material(d):
    if d.get('shader') == 'fels':
        return fels_material(d)
    m = bpy.data.materials.new(d['name'])
    m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    bsdf = N['Principled BSDF']
    tint = d.get('tint', [1, 1, 1]); col = d.get('color')
    bsdf.inputs['Roughness'].default_value = 1 - d.get('smooth', 0.2)
    bsdf.inputs['Metallic'].default_value = d.get('metal', 0.0)
    if col:
        bsdf.inputs['Base Color'].default_value = (*col, 1)
    t = d.get('tex')
    if t and tex(t, 'Color'):
        sz = d.get('size', [2, 2])
        tc = N.new('ShaderNodeTexCoord')
        mp = N.new('ShaderNodeMapping')
        if d.get('shader') == 'fels':
            L.new(tc.outputs['Object'], mp.inputs['Vector'])
        else:
            L.new(tc.outputs['UV'], mp.inputs['Vector'])
        mp.inputs['Scale'].default_value = (1 / sz[0], 1 / sz[1], 1 / sz[0])
        ic = N.new('ShaderNodeTexImage'); ic.image = tex(t, 'Color')
        if d.get('shader') == 'fels':
            ic.projection = 'BOX'; ic.projection_blend = 0.35
        L.new(mp.outputs['Vector'], ic.inputs['Vector'])
        mix = N.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
        mix.inputs['Factor'].default_value = 1.0
        L.new(ic.outputs['Color'], mix.inputs[6])
        mix.inputs[7].default_value = (*tint, 1)
        L.new(mix.outputs[2], bsdf.inputs['Base Color'])
        nimg = tex(t, 'Normal')
        if nimg:
            inn = N.new('ShaderNodeTexImage'); inn.image = nimg
            if d.get('shader') == 'fels':
                inn.projection = 'BOX'; inn.projection_blend = 0.35
            L.new(mp.outputs['Vector'], inn.inputs['Vector'])
            nm = N.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = d.get('bump', 1.0)
            L.new(inn.outputs['Color'], nm.inputs['Color'])
            L.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    elif not col:
        bsdf.inputs['Base Color'].default_value = (*tint, 1)
    return m


def to_blender(P):
    return np.stack([P[:, 0], P[:, 2], P[:, 1]], 1)


def add_mesh(name, P, N, UV, subs, mats):
    me = bpy.data.meshes.new(name)
    tris = []; mi = []
    for k, I in subs.items():
        tris.append(I[:, [0, 2, 1]]); mi.append(np.full(len(I), k))
    T = np.vstack(tris); M = np.concatenate(mi)
    V = to_blender(P)
    me.vertices.add(len(V)); me.vertices.foreach_set('co', V.astype(np.float32).ravel())
    me.loops.add(T.size); me.loops.foreach_set('vertex_index', T.astype(np.int32).ravel())
    me.polygons.add(len(T))
    me.polygons.foreach_set('loop_start', (np.arange(len(T)) * 3).astype(np.int32))
    me.polygons.foreach_set('loop_total', np.full(len(T), 3, np.int32))
    uvl = me.uv_layers.new(name='UV')
    uvl.data.foreach_set('uv', UV[T.ravel()].astype(np.float32).ravel())
    used = sorted(set(M.tolist()))
    for k in used:
        me.materials.append(mats[k])
    remap = {k: i for i, k in enumerate(used)}
    me.polygons.foreach_set('material_index', np.array([remap[k] for k in M], np.int32))
    me.update()
    me.normals_split_custom_set_from_vertices(to_blender(N).astype(np.float32).tolist())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def terrain(box, step=1.0):
    tj = json.load(open(os.path.join(CITY, 'terrain.json')))
    R = tj['resolution']
    raw = np.fromfile(os.path.join(CITY, 'terrain.raw'), '<u2').copy()
    cut = os.path.join(FD, 'terrain_cut.bin')
    if os.path.exists(cut):
        b = open(cut, 'rb').read()
        n, = struct.unpack_from('<i', b, 0)
        a = np.frombuffer(b, np.dtype([('k', '<u4'), ('h', '<u2')]), n, 4)
        raw[a['k']] = np.minimum(raw[a['k']], a['h'])
    H = raw.reshape(R, R).astype(np.float64) / 65535 * (tj['hmax'] - tj['hmin']) + tj['hmin']
    x0, x1, z0, z1 = box
    c0 = int(x0 - tj['x0']); c1 = int(x1 - tj['x0']); r0 = int(z0 - tj['z0']); r1 = int(z1 - tj['z0'])
    sub = H[r0:r1 + 1, c0:c1 + 1]
    nz, nx = sub.shape
    X, Z = np.meshgrid(np.arange(nx) + tj['x0'] + c0, np.arange(nz) + tj['z0'] + r0)
    V = np.stack([X.ravel(), Z.ravel(), sub.ravel()], 1)
    me = bpy.data.meshes.new('Gelaende')
    me.vertices.add(len(V)); me.vertices.foreach_set('co', V.astype(np.float32).ravel())
    a = (np.arange(nz - 1)[:, None] * nx + np.arange(nx - 1)[None]).ravel()
    Q = np.stack([a, a + 1, a + nx + 1, a + nx], 1)
    me.loops.add(Q.size); me.loops.foreach_set('vertex_index', Q.astype(np.int32).ravel())
    me.polygons.add(len(Q))
    me.polygons.foreach_set('loop_start', (np.arange(len(Q)) * 4).astype(np.int32))
    me.polygons.foreach_set('loop_total', np.full(len(Q), 4, np.int32))
    uv = me.uv_layers.new(name='UV')
    VV = V[Q.ravel()]
    uv.data.foreach_set('uv', np.stack([(VV[:, 0] + 1400) / 2304, (VV[:, 1] + 1404) / 2304], 1).astype(np.float32).ravel())
    me.update()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new('Gelaende', me)
    bpy.context.scene.collection.objects.link(ob)
    m = bpy.data.materials.new('Luftbild'); m.use_nodes = True
    ic = m.node_tree.nodes.new('ShaderNodeTexImage')
    ic.image = bpy.data.images.load(os.path.join(CITY, 'ortho.jpg'))
    ic.interpolation = 'Cubic'
    b = m.node_tree.nodes['Principled BSDF']
    m.node_tree.links.new(ic.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = 0.95
    me.materials.append(m)
    return ob


def setup(res, spp):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = spp
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.image_settings.file_format = 'JPEG'
    sc.render.image_settings.quality = 88
    sc.view_settings.view_transform = 'AgX'
    w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
    hdr = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Art', 'Sky', 'himmel_sommer_4k.hdr')
    bg = w.node_tree.nodes['Background']
    if os.path.exists(hdr):
        et = w.node_tree.nodes.new('ShaderNodeTexEnvironment'); et.image = bpy.data.images.load(hdr)
        w.node_tree.links.new(et.outputs['Color'], bg.inputs['Color'])
        bg.inputs['Strength'].default_value = 0.8
    sun = bpy.data.lights.new('Sonne', 'SUN'); sun.energy = 3.2; sun.angle = math.radians(1.0)
    so = bpy.data.objects.new('Sonne', sun); sc.collection.objects.link(so)
    so.rotation_euler = (math.radians(50), 0, math.radians(-35))
    cam = bpy.data.cameras.new('Kamera'); cam.clip_end = 5000; cam.clip_start = 0.1
    co = bpy.data.objects.new('Kamera', cam); sc.collection.objects.link(co); sc.camera = co
    return co


def look(co, pos, tgt, lens):
    from mathutils import Vector
    p = Vector((pos[0], pos[2], pos[1])); t = Vector((tgt[0], tgt[2], tgt[1]))
    co.location = p
    co.rotation_euler = (t - p).to_track_quat('-Z', 'Y').to_euler()
    co.data.lens = lens


def main():
    args = sys.argv[1:]
    out = args[0]
    os.makedirs(out, exist_ok=True)
    lod = int(args[args.index('--lod') + 1]) if '--lod' in args else 0
    spp = int(args[args.index('--spp') + 1]) if '--spp' in args else 48
    res = tuple(int(v) for v in (args[args.index('--res') + 1] if '--res' in args else '1280x720').split('x'))
    names = [a for a in args[1:] if a in VIEWS] or list(VIEWS)
    extra = [a for a in args[1:] if a.startswith('cam=')]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    co = setup(res, spp)
    meta = json.load(open(os.path.join(FD, 'festung.json')))
    mats = [material(d) for d in meta['materials']]
    want = {g['lods'][min(lod, len(g['lods']) - 1)] for g in meta['groups']}
    for name, P, N, UV, S in fmesh.read(os.path.join(FD, 'festung.bytes')):
        if name in want:
            add_mesh(name, P, N, UV, S, mats)
    terrain((300, 905, -460, 340))
    for e in extra:
        v = [float(x) for x in e[4:].split(',')]
        VIEWS['cam'] = ((v[0], v[1], v[2]), (v[3], v[4], v[5]), v[6] if len(v) > 6 else 30)
        names = ['cam']
    for n in names:
        pos, tgt, lens = VIEWS[n]
        look(co, pos, tgt, lens)
        bpy.context.scene.render.filepath = os.path.join(out, n + '.jpg')
        bpy.ops.render.render(write_still=True)
        print('Bild', n, flush=True)


if __name__ == '__main__':
    main()
