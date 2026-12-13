"""
Bäume in Blender: baut alle Arten und Varianten aus baum_gen.py als Blender-Objekte (Rinde + Blattkarten mit
Alpha), speichert den Master (komprimiert), rendert Kontrollbilder und die Impostor-Ansichten und schreibt die
Spieldaten für Unity (baeume.bytes, gzip).

Aufruf (bpy als Python-Modul):
  python baeume_blender.py <tex-Ordner mit laub_arten*.png, rinde_*.jpg> <Ausgabe> [vorschau|impostor|export|alles] [Art ...]
"""
import gzip, math, os, struct, sys, time
import numpy as np
import bpy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import baum_gen as g

VARIANTS = 3
BARK = {'Platane': 'Bark009', 'Linde': 'Bark011', 'Spitzahorn': 'Bark010', 'Rosskastanie': 'Bark004',
        'Robinie': 'Bark015', 'Pappel': 'Bark007', 'Weide': 'Bark002', 'Eiche': 'Bark001'}
IMP_FRAMES = 8
IMP_PX = 192
RES = (960, 720)


def u2b(v):
    """Unity (x, y oben, z) -> Blender (x, -z?, ...): Blender z oben. Wir nehmen (x, z, y): gespiegelt, darum die
    Dreiecke umdrehen."""
    v = np.asarray(v)
    return np.stack([v[:, 0], v[:, 2], v[:, 1]], 1)


def material_bark(tex, sp):
    name = 'Rinde_' + sp
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bs = nt.nodes['Principled BSDF']
    img = bpy.data.images.load(os.path.join(tex, 'rinde_%s.jpg' % sp.lower()), check_existing=True)
    ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = img
    uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = 'UV'
    nt.links.new(uvn.outputs[0], ti.inputs[0])
    vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Wind'
    sep = nt.nodes.new('ShaderNodeSeparateColor')
    nt.links.new(vc.outputs['Color'], sep.inputs[0])
    mul = nt.nodes.new('ShaderNodeMixRGB'); mul.blend_type = 'MULTIPLY'; mul.inputs[0].default_value = 1.0
    nt.links.new(ti.outputs[0], mul.inputs[1]); nt.links.new(sep.outputs[0], mul.inputs[2])
    nt.links.new(mul.outputs[0], bs.inputs['Base Color'])
    bs.inputs['Roughness'].default_value = 0.85
    try:
        nimg = bpy.data.images.load(os.path.join(tex, 'rinde_%s_n.jpg' % sp.lower()), check_existing=True)
        nimg.colorspace_settings.name = 'Non-Color'
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = nimg
        nt.links.new(uvn.outputs[0], tn.inputs[0])
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.uv_map = 'UV'
        nt.links.new(tn.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], bs.inputs['Normal'])
    except RuntimeError:
        pass
    return m


def material_leaves(tex):
    if 'Laub' in bpy.data.materials:
        return bpy.data.materials['Laub']
    m = bpy.data.materials.new('Laub')
    m.use_nodes = True
    nt = m.node_tree
    bs = nt.nodes['Principled BSDF']
    img = bpy.data.images.load(os.path.join(tex, 'laub_arten.png'), check_existing=True)
    img.alpha_mode = 'CHANNEL_PACKED'
    ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = img; ti.interpolation = 'Cubic'
    uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = 'UV'
    nt.links.new(uvn.outputs[0], ti.inputs[0])
    vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Wind'
    sep = nt.nodes.new('ShaderNodeSeparateColor')
    nt.links.new(vc.outputs['Color'], sep.inputs[0])
    # Offenheit dunkelt das Innere ab
    mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs[3].default_value = 0.35; mr.inputs[4].default_value = 1.0
    nt.links.new(sep.outputs[0], mr.inputs[0])
    mul = nt.nodes.new('ShaderNodeMixRGB'); mul.blend_type = 'MULTIPLY'; mul.inputs[0].default_value = 1.0
    nt.links.new(ti.outputs[0], mul.inputs[1]); nt.links.new(mr.outputs[0], mul.inputs[2])
    nt.links.new(mul.outputs[0], bs.inputs['Base Color'])
    # Alpha hart schneiden (wie im Spiel)
    gt = nt.nodes.new('ShaderNodeMath'); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = 0.45
    nt.links.new(ti.outputs['Alpha'], gt.inputs[0])
    nt.links.new(gt.outputs[0], bs.inputs['Alpha'])
    bs.inputs['Roughness'].default_value = 0.55
    for nm_ in ('Transmission Weight', 'Subsurface Weight'):
        pass
    try:
        bs.inputs['Diffuse Roughness']
    except KeyError:
        pass
    # durchscheinend: etwas Licht von hinten
    try:
        tr = nt.nodes.new('ShaderNodeBsdfTranslucent')
        mix = nt.nodes.new('ShaderNodeMixShader'); mix.inputs[0].default_value = 0.25
        nt.links.new(mul.outputs[0], tr.inputs['Color'])
        out = nt.nodes['Material Output']
        nt.links.new(bs.outputs[0], mix.inputs[1]); nt.links.new(tr.outputs[0], mix.inputs[2])
        # Alpha auch für das Durchscheinen: Mischung mit Transparent
        tp = nt.nodes.new('ShaderNodeBsdfTransparent')
        mix2 = nt.nodes.new('ShaderNodeMixShader')
        nt.links.new(gt.outputs[0], mix2.inputs[0]); nt.links.new(tp.outputs[0], mix2.inputs[1]); nt.links.new(mix.outputs[0], mix2.inputs[2])
        nt.links.new(mix2.outputs[0], out.inputs['Surface'])
    except Exception as e:
        print('Durchscheinen', e)
    try:
        nimg = bpy.data.images.load(os.path.join(tex, 'laub_arten_n.png'), check_existing=True)
        nimg.colorspace_settings.name = 'Non-Color'
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = nimg
        nt.links.new(uvn.outputs[0], tn.inputs[0])
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.uv_map = 'UV'; nm.inputs[0].default_value = 0.6
        nt.links.new(tn.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], bs.inputs['Normal'])
    except RuntimeError:
        pass
    m.blend_method = 'HASHED' if hasattr(m, 'blend_method') else None
    return m


def to_object(name, arrays, mats, coll):
    v, n, uv, c, idx = arrays
    me = bpy.data.meshes.new(name)
    faces, fmat = [], []
    for sub, tri in enumerate(idx):
        tri = np.asarray(tri).reshape(-1, 3)[:, [0, 2, 1]]     # gespiegelt: Umlaufsinn drehen
        faces.append(tri); fmat.append(np.full(len(tri), sub))
    faces = np.concatenate(faces) if faces else np.zeros((0, 3), int)
    fmat = np.concatenate(fmat)
    me.from_pydata(u2b(v).tolist(), [], faces.tolist())
    me.polygons.foreach_set('material_index', fmat.astype(np.int32))
    uvl = me.uv_layers.new(name='UV')
    loops = faces.reshape(-1)
    uvl.data.foreach_set('uv', uv[loops].reshape(-1).astype(np.float32))
    ca = me.color_attributes.new('Wind', 'BYTE_COLOR', 'POINT')
    ca.data.foreach_set('color', (c.astype(np.float32) / 255).reshape(-1))
    me.polygons.foreach_set('use_smooth', np.ones(len(faces), bool))
    try:
        me.normals_split_custom_set_from_vertices(u2b(n).tolist())
    except Exception as e:
        print('Normalen', e)
    for m in mats:
        me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob


def scene_setup():
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.render.film_transparent = False
    w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.55, 0.68, 0.85, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = 0.9
    sun = bpy.data.lights.new('Sonne', 'SUN'); sun.energy = 3.2; sun.angle = math.radians(2)
    so = bpy.data.objects.new('Sonne', sun); sc.collection.objects.link(so)
    so.rotation_euler = (math.radians(50), 0, math.radians(35))
    return sc


def camera(sc, loc, target, ortho=None, lens=35):
    cam = bpy.data.objects.get('Kamera')
    if cam is None:
        cam = bpy.data.objects.new('Kamera', bpy.data.cameras.new('Kamera')); sc.collection.objects.link(cam)
    cam.location = loc
    d = np.array(target) - np.array(loc)
    import mathutils
    cam.rotation_euler = mathutils.Vector(d).to_track_quat('-Z', 'Y').to_euler()
    if ortho:
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
    else:
        cam.data.type = 'PERSP'; cam.data.lens = lens
    cam.data.clip_end = 2000
    sc.camera = cam
    return cam


def build_all(tex, species, lods=(0, 1, 2)):
    trees = {}
    root = bpy.data.collections.new('Baeume'); bpy.context.scene.collection.children.link(root)
    leaves = material_leaves(tex)
    for si, sp in enumerate(species):
        bark = material_bark(tex, sp)
        coll = bpy.data.collections.new(sp); root.children.link(coll)
        for v in range(VARIANTS):
            t = g.make(sp, v)
            obs = []
            data = []
            for l in lods:
                arr = g.lod_mesh(t, l)
                data.append(arr)
                ob = to_object('%s_%d_LOD%d' % (sp, v + 1, l), arr, [bark, leaves], coll)
                ob.location = (si * 30.0, v * 30.0, 0)
                ob.hide_render = l != 0
                obs.append(ob)
            trees[(sp, v)] = (t, obs, data)
    return trees


def preview(sc, trees, out, tag=''):
    os.makedirs(out, exist_ok=True)
    sc.render.resolution_x, sc.render.resolution_y = RES
    # Boden
    if 'Boden' not in bpy.data.objects:
        bpy.ops.mesh.primitive_plane_add(size=600, location=(100, 30, 0))
        bpy.context.object.name = 'Boden'
        mat = bpy.data.materials.new('Boden'); mat.use_nodes = True
        mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.16, 0.2, 0.1, 1)
        bpy.context.object.data.materials.append(mat)
    for (sp, v), (t, obs, data) in trees.items():
        for o in bpy.data.objects:
            if o.type == 'MESH' and o.name != 'Boden':
                o.hide_render = True
        obs[0].hide_render = False
        x, y = obs[0].location[0], obs[0].location[1]
        H = t.H
        for name, loc, tgt, lens in (('seite', (x + H * 0.9, y - H * 1.15, H * 0.4), (x, y, H * 0.48), 35),
                                     ('innen', (x + t.R * 0.35, y - t.R * 0.2, t.y0 + (H - t.y0) * 0.35), (x - t.R, y + t.R * 0.6, H * 0.75), 20)):
            if name == 'innen' and v != 0:
                continue
            camera(sc, loc, tgt, lens=lens)
            sc.render.filepath = os.path.join(out, '%s_%d_%s%s.jpg' % (sp, v + 1, name, tag))
            sc.render.image_settings.file_format = 'JPEG'
            bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------------- Impostor
def _impostor_material(src, mode):
    """Kopie eines Materials, die nur Farbe (Albedo x Offenheit) oder die Normale in Kameraraum ausstrahlt."""
    m = src.copy(); m.name = src.name + '_' + mode
    nt = m.node_tree
    out = nt.nodes['Material Output']
    em = nt.nodes.new('ShaderNodeEmission')
    alpha = None
    for n in nt.nodes:
        if n.type == 'MATH' and n.operation == 'GREATER_THAN':
            alpha = n.outputs[0]
    if mode == 'farbe':
        mul = [n for n in nt.nodes if n.type == 'MIX_RGB' and n.blend_type == 'MULTIPLY'][0]
        nt.links.new(mul.outputs[0], em.inputs['Color'])
    else:
        geo = nt.nodes.new('ShaderNodeNewGeometry')
        vt = nt.nodes.new('ShaderNodeVectorTransform'); vt.vector_type = 'NORMAL'; vt.convert_from = 'WORLD'; vt.convert_to = 'CAMERA'
        nt.links.new(geo.outputs['Normal'], vt.inputs[0])
        # Kamera schaut entlang -z: zum Betrachter zeigt -z der Kamera -> z umdrehen; Rückseiten zum Betrachter drehen
        sc = nt.nodes.new('ShaderNodeVectorMath'); sc.operation = 'MULTIPLY'; sc.inputs[1].default_value = (0.5, 0.5, -0.5)
        nt.links.new(vt.outputs[0], sc.inputs[0])
        ad = nt.nodes.new('ShaderNodeVectorMath'); ad.operation = 'ADD'; ad.inputs[1].default_value = (0.5, 0.5, 0.5)
        nt.links.new(sc.outputs[0], ad.inputs[0])
        nt.links.new(ad.outputs[0], em.inputs['Color'])
    if alpha is not None:
        tp = nt.nodes.new('ShaderNodeBsdfTransparent')
        mx = nt.nodes.new('ShaderNodeMixShader')
        nt.links.new(alpha, mx.inputs[0]); nt.links.new(tp.outputs[0], mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2])
        nt.links.new(mx.outputs[0], out.inputs['Surface'])
    else:
        nt.links.new(em.outputs[0], out.inputs['Surface'])
    return m


def impostors(sc, trees, out):
    """Je Baum 8 Ansichten (alle 45 Grad, 8 Grad von oben), orthografisch, Farbe und Normale, im Atlas
    (2 Bäume je Zeile, je 8 Felder zu IMP_PX). Liefert je Baum (Feldgröße m, untere Kante m, Spalte, Zeile)."""
    import tempfile
    from PIL import Image
    keys = list(trees.keys())
    cols = 2 * IMP_FRAMES
    rows = (len(keys) + 1) // 2
    W, Hh = cols * IMP_PX, rows * IMP_PX
    atlas = np.zeros((Hh, W, 4), np.float32)
    natlas = np.zeros((Hh, W, 4), np.float32)
    sc.render.resolution_x = sc.render.resolution_y = IMP_PX
    sc.render.film_transparent = True
    sc.cycles.samples = 16
    sc.cycles.filter_width = 1.0
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    sc.render.image_settings.color_depth = '16'
    sc.view_settings.view_transform = 'Standard'
    sc.world.node_tree.nodes['Background'].inputs[1].default_value = 0.0
    if 'Boden' in bpy.data.objects:
        bpy.data.objects['Boden'].hide_render = True
    tmp = tempfile.mkdtemp()
    info = {}
    for i, key in enumerate(keys):
        t, obs, data = trees[key]
        for o in bpy.data.objects:
            if o.type == 'MESH':
                o.hide_render = True
        ob = obs[0]; ob.hide_render = False
        S = max(t.H * 1.04, 2 * t.R * 1.12, 2 * (max(np.abs(data[0][0][:, 0]).max(), np.abs(data[0][0][:, 2]).max())) * 1.02)
        S = max(S, (data[0][0][:, 1].max() + 0.3) * 1.02)
        y0 = -0.25
        orig = [m for m in ob.data.materials]
        x, y = ob.location[0], ob.location[1]
        col0, row = (i % 2) * IMP_FRAMES, i // 2
        for mode, dst in (('farbe', atlas), ('normale', natlas)):
            for k, m in enumerate(orig):
                ob.data.materials[k] = _impostor_material(m, mode)
            for f in range(IMP_FRAMES):
                a = 2 * math.pi * f / IMP_FRAMES
                el = math.radians(8)
                D = 200
                cz = y0 + S / 2
                loc = (x + math.cos(a) * D * math.cos(el), y + math.sin(a) * D * math.cos(el), cz + D * math.sin(el))
                camera(sc, loc, (x, y, cz + 0.0), ortho=S)
                sc.render.filepath = os.path.join(tmp, 'f.png')
                bpy.ops.render.render(write_still=True)
                img = np.asarray(Image.open(sc.render.filepath).convert('RGBA'), np.float32) / 255
                r0, c0 = row * IMP_PX, (col0 + f) * IMP_PX
                dst[r0:r0 + IMP_PX, c0:c0 + IMP_PX] = img
            for k, m in enumerate(orig):
                ob.data.materials[k] = m
        info[key] = (S, y0, col0, row)
        print('Impostor', key, 'S=%.1f' % S)
    # Farbe unter durchsichtige Pixel (Mipmaps ohne Saum)
    from scipy import ndimage as ndi
    for arr in (atlas, natlas):
        m = atlas[..., 3] < 0.3
        idx = ndi.distance_transform_edt(m, return_distances=False, return_indices=True)
        arr[..., :3] = arr[idx[0], idx[1], :3]
    natlas[..., 3] = atlas[..., 3]
    Image.fromarray((np.clip(atlas, 0, 1) * 255).astype(np.uint8)).save(os.path.join(out, 'baum_impostor.png'), optimize=True)
    Image.fromarray((np.clip(natlas[..., :3], 0, 1) * 255).astype(np.uint8)).save(os.path.join(out, 'baum_impostor_n.png'), optimize=True)
    return info, (W, Hh)


# ---------------------------------------------------------------------- Export für Unity
def export(trees, info, size, out):
    buf = bytearray(b'FPVT')
    keys = list(trees.keys())
    buf += struct.pack('<iiiiii', 1, len(keys), len(g.SPECIES), size[0], size[1], IMP_PX)
    buf += struct.pack('<i', IMP_FRAMES)
    stats = []
    for key in keys:
        t, obs, data = trees[key]
        sp, v = key
        s = g.SPECIES.index(sp)
        S, y0, col, row = info.get(key, (t.H, 0, 0, 0))
        buf += struct.pack('<BBxx', s, v)
        buf += struct.pack('<fffffffii', t.H, t.R, t.y0, t.r0, float(data[0][0][:, 1].max()), S, y0, col, row)
        caps = g.colliders(t)
        buf += struct.pack('<i', len(caps))
        for p0, p1, r in caps:
            buf += struct.pack('<7f', *p0, *p1, r)
        st = [sp, v + 1]
        for l in range(3):
            arr = data[l] if l == 0 else g.single_submesh(data[l], s)
            vv, nn, uv, cc, idx = arr
            buf += struct.pack('<ii', len(vv), 2)
            for sub in idx:
                buf += struct.pack('<i', len(np.asarray(sub).reshape(-1)))
            buf += np.asarray(vv, '<f4').tobytes() + np.asarray(nn, '<f4').tobytes() + np.asarray(uv, '<f4').tobytes() + np.asarray(cc, np.uint8).tobytes()
            for sub in idx:
                a = np.asarray(sub).reshape(-1)
                assert len(vv) < 65536
                buf += a.astype('<u2').tobytes()
            st.append(sum(len(np.asarray(x).reshape(-1)) for x in idx) // 3)
        stats.append(st)
    open(os.path.join(out, 'baeume.bytes'), 'wb').write(gzip.compress(bytes(buf), 9))
    with open(os.path.join(out, 'baeume_dreiecke.txt'), 'w') as f:
        f.write('Art;Variante;LOD0;LOD1;LOD2;Impostor\n')
        for st in stats:
            f.write('%s;%d;%d;%d;%d;2\n' % tuple(st))
    print('Export', len(keys), 'Bäume', len(buf) // 1024, 'kB roh')


def main():
    tex, out = sys.argv[1], sys.argv[2]
    mode = sys.argv[3] if len(sys.argv) > 3 else 'vorschau'
    species = sys.argv[4:] or g.SPECIES
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = scene_setup()
    t0 = time.time()
    trees = build_all(tex, species)
    print('gebaut', time.time() - t0)
    if mode in ('vorschau', 'alles'):
        preview(sc, trees, os.path.join(out, 'vorschau'))
    if mode in ('export', 'alles'):
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'baeume_master.blend'), compress=True)
        info, size = impostors(sc, trees, out)
        export(trees, info, size, out)
    print('fertig', time.time() - t0)


if __name__ == '__main__':
    main()
