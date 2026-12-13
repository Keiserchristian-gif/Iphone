"""Spielmodell aus dem Master: LOD0/1/2 je Teil, Rahmen geteilt in Mitte + vier Ringe (Schaden), Propeller mit Drehpunkt auf der
Welle (ganz, gebrochen, Unschaerfescheibe), Kamera-Gelenk mit FPV-Punkt, Risse. Export als FBX (Unity, Meter, y oben, z vorn) und GLB,
dazu die Materialtabelle fuer Unity und die Texturen (Metall/Glaette-Karten in URP-Form: Metall in R, Glaette in A).

Aufruf:  python export.py <master.blend> [--unity <Assets/.../Resources/Drones/air65ii>] [--out out]
Namensregeln: siehe unity/FPVSim/Assets/FPVSim/Runtime/Game/Drones/BlenderDroneModel.cs.
"""
import json
import math
import os
import shutil
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import a65lib as L  # noqa: E402

KEYS = ('FL', 'FR', 'RL', 'RR')
ID = 'air65ii'
# Dreiecksziele je Teil und Stufe (LOD0, LOD1, LOD2)
BUDGET = {
    'frame': (42000, 11000, 2800),
    'canopy': (18000, 4500, 1100),
    'body': (22000, 6000, 1500),
    'battery': (6000, 1600, 400),
    'motor': (5500, 1300, 300),
    'prop': (2800, 800, 180),
    'broken': (2000, 600, 150),
    'camera': (4200, 1000, 220),
}
TEX_OUT = ['battery_albedo.png', 'battery_normal.png', 'motor_bell_albedo.png', 'pcb_albedo.png', 'campcb_albedo.png', 'propblur.png']
MR = ['motor_bell_mr.png', 'pcb_mr.png', 'campcb_mr.png']


def arg(name, default=None):
    a = sys.argv
    return a[a.index(name) + 1] if name in a else default


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def copy_world(objs, name):
    """Kopie der Meshes in Weltkoordinaten, zu einem Objekt verbunden (Materialien bleiben als Unter-Meshes)."""
    out = []
    for o in objs:
        if o is None or o.type != 'MESH' or len(o.data.polygons) == 0:
            continue
        me = o.data.copy()
        me.transform(o.matrix_world)
        c = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(c)
        out.append(c)
    if not out:
        return None
    j = L.join(out, name)
    return j


def decimate(o, target):
    n = tris(o)
    if n > target:
        m = o.modifiers.new('dec', 'DECIMATE')
        m.ratio = max(0.01, target / n)
        m.use_collapse_triangulate = True
        L.apply_mods(o)
        o.data.validate(clean_customdata=False)
    return o


def lods(src, key, name):
    """Drei Stufen als Kopien; die Quelle bleibt."""
    res = []
    for lvl, target in enumerate(BUDGET[key]):
        me = (res[-1] if res else src).data.copy()    # jede Stufe aus der vorigen (grosse Verhaeltnisse in einem Schritt kappt Blender)
        o = bpy.data.objects.new(f'{name}_L{lvl}', me)
        bpy.context.scene.collection.objects.link(o)
        if key == 'canopy' and lvl > 0:          # die Kanzel klemmt beim Vereinfachen bei ~7k Dreiecken: neu vernetzen (grober)
            L.remesh(o, 0.00018 * (lvl + 1))
            L.drop_islands(o, 30)
        decimate(o, target)
        L.smooth_by_angle(o, 50 if lvl else 40)
        o.name = f'{name}_L{lvl}'
        o.data.name = o.name
        res.append(o)
    return res


def split_faces(o, labels, names):
    """Teilt ein Mesh nach Flaechen-Label in mehrere Objekte (Label i -> names[i]); leere Teile entfallen."""
    out = []
    for i, nm in enumerate(names):
        idx = np.nonzero(labels == i)[0]
        if len(idx) == 0:
            continue
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.faces.ensure_lookup_table()
        keep = set(idx.tolist())
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context='FACES')
        me = bpy.data.meshes.new(nm)
        bm.to_mesh(me)
        bm.free()
        for m in o.data.materials:
            me.materials.append(m)
        c = bpy.data.objects.new(nm, me)
        bpy.context.scene.collection.objects.link(c)
        out.append(c)
    return out


def guard_labels(o, mx):
    """0 = Mitte (Kreuz, Motorhalter, Speichenansatz innen), 1..4 = Ring der Ecke FL/FR/RL/RR (faellt bei hartem Aufprall ab)."""
    n = len(o.data.polygons)
    cen = np.zeros(n * 3)
    o.data.polygons.foreach_get('center', cen)
    cen = cen.reshape(-1, 3)
    lab = np.zeros(n, int)
    for i, k in enumerate(KEYS):
        sx, sy = (-1 if k[1] == 'L' else 1), (1 if k[0] == 'F' else -1)
        m = np.array([sx * mx, sy * mx])
        d = cen[:, :2] - m
        r = np.linalg.norm(d, axis=1)
        inward = -m / np.linalg.norm(m)
        cosang = (d @ inward) / np.maximum(r, 1e-9)
        sel = (r > 0.0068) & (r < 0.0215) & (cosang < math.cos(math.radians(58)))
        lab[sel] = i + 1
    return lab


def blur_disc(name, R, r0, mat):
    """Flache Kreisscheibe (Ring) mit Planar-UV fuer die Unschaerfe-Textur, beidseitig sichtbar (Material zweiseitig)."""
    n = 96
    V, F = [], []
    for j in range(n):
        a = 2 * math.pi * j / n
        V.append((r0 * math.cos(a), r0 * math.sin(a), 0.0))
        V.append((R * math.cos(a), R * math.sin(a), 0.0))
    for j in range(n):
        a, b = 2 * j, 2 * ((j + 1) % n)
        F.append((a, a + 1, b + 1, b))
    o = L.mesh_obj(name, V, F, mat, smooth=False)
    uv = o.data.uv_layers.new(name='UVMap')
    for p in o.data.polygons:
        for li in p.loop_indices:
            co = o.data.vertices[o.data.loops[li].vertex_index].co
            uv.data[li].uv = (0.5 + co.x / (2 * R), 0.5 + co.y / (2 * R))
    return o


def cracks(mat, z):
    """Dunkle Risslinien ueber der Platine (nur nach hartem Aufprall sichtbar)."""
    pts = [(-0.0060, 0.0080), (-0.0020, 0.0020), (0.0020, 0.0050), (0.0070, -0.0040), (0.0040, -0.0090)]
    path = L.resample(np.array([(x, y, z) for x, y in pts]), 0.0004)
    return L.sweep('Cracks', path, L.circle2(0.00026, 6), mat=mat, caps='flat')


def mr_to_mask(src, dst):
    from PIL import Image
    im = np.asarray(Image.open(src).convert('RGB'), np.float32)
    out = np.zeros(im.shape[:2] + (4,), np.uint8)
    out[..., 0] = im[..., 0]                    # Metall
    out[..., 3] = 255 - im[..., 1]              # Glaette = 1 - Rauheit
    Image.fromarray(out, 'RGBA').save(dst, optimize=True)


def material_table():
    rows = []
    for m in bpy.data.materials:
        if 'unity' not in m:
            continue
        g = eval(m['unity'])
        name = m.name
        tr = bool(g.get('transparent'))
        row = dict(name=name, color=[round(float(x), 4) for x in list(g['color'])[:3]] + [float(g.get('alpha', 1.0))],
                   smooth=float(g.get('smooth', 0.5)), metal=float(g.get('metal', 0.0)), transparent=tr,
                   twoSided=name in ('A65_PropBlur',),
                   # keine empfangenen Schatten: das 8-cm-Modell beschattet sich in der Schattenkaskade der Stadt selbst (Akne, Rahmen
                   # und Kanzel fast schwarz gesprenkelt, Spielfotos 13.12.); Schattenwurf auf den Boden bleibt
                   receiveShadows=False,
                   queue=0 if tr else 2600, albedo=g.get('tex') or '', normal=g.get('tex_n') or '',
                   mask=(g.get('tex_mr') or '').replace('_mr.png', '_mask.png'), normalScale=0.6, emission=[])
        if name == 'A65_PropBlur':
            row['queue'] = 3050
        if name == 'A65_Crack':
            row.update(color=[0.03, 0.03, 0.035, 1.0], smooth=0.2)
        rows.append(row)
    return rows


def build_game(master):
    bpy.ops.wm.open_mainfile(filepath=master)
    import a65mats
    a65mats.make_materials()                    # fehlende (im Master unbenutzte) Materialien, z. B. die Unschaerfescheibe
    sc = bpy.context.scene
    old = list(bpy.data.objects)
    O = {o.name: o for o in old}
    for o in old:                               # Masterobjekte umbenennen, damit die neuen Namen frei sind
        o.name = 'master_' + o.name
    game = []                                   # Wurzelobjekte des Spielmodells

    def root_obj(o):
        game.append(o)
        return o

    def empty(name, loc=(0, 0, 0), parent=None):
        e = bpy.data.objects.new(name, None)
        sc.collection.objects.link(e)
        e.empty_display_size = 0.004
        e.location = loc
        if parent is not None:
            e.parent = parent
        return e

    mx = abs(O['Motor_FL'].matrix_world.translation.x)
    model = empty('Whoop65')
    # Achsmarken 5 cm oben / vorn / rechts: der Lader dreht (und spiegelt) das Modell danach, egal wie FBX-Export und -Import umrechnen
    empty('Axis_Up', (0, 0, 0.05), parent=model)
    empty('Axis_Front', (0, 0.05, 0), parent=model)
    empty('Axis_Right', (0.05, 0, 0), parent=model)
    bpy.context.view_layer.update()
    stats = {}

    # ---- Rahmen: Stufen, dann in Mitte + vier Ringe geteilt
    fr = copy_world([O['Frame']], 'frame_src')
    for lvl, o in enumerate(lods(fr, 'frame', 'Frame')):
        o.name = o.data.name = f'frame_tmp_{lvl}'     # Namen frei machen fuer die Teile
        lab = guard_labels(o, mx)
        parts = split_faces(o, lab, [f'Frame_L{lvl}'] + [f'Guard_{k}_L{lvl}' for k in KEYS])
        bpy.data.objects.remove(o, do_unlink=True)
        for p in parts:
            p.name = p.data.name
            L.smooth_by_angle(p, 40)
            p.parent = model
            stats[p.name] = tris(p)
    bpy.data.objects.remove(fr, do_unlink=True)

    # ---- Mittelteil: Flugsteuerung, Stecker, Schrauben, Antennen, Kabel; Kanzel extra (eigenes Budget)
    pick = lambda names: [O[n] for n in names if n in O]
    fc = [o for o in O['FlightController'].children] + pick(['Screws_FC', 'JST_Motor', 'BT20_Socket', 'Camera_Cable', 'Power_Leads',
                                                             'Power_Shrink']) + list(O['Antennas'].children)
    body = copy_world(fc, 'body_src')
    for o in lods(body, 'body', 'Body'):
        o.parent = model
        stats[o.name] = tris(o)
    bpy.data.objects.remove(body, do_unlink=True)
    can = copy_world([O['Canopy']], 'canopy_src')
    L.drop_islands(can, 200)
    for o in lods(can, 'canopy', 'Canopy'):
        o.parent = model
        stats[o.name] = tris(o)
    bpy.data.objects.remove(can, do_unlink=True)

    # ---- Akku (Gruppe "Battery": die Fototour blendet sie fuer den nackten Rahmen aus)
    bat_g = empty('Battery', parent=model)
    bat = copy_world(list(O['Battery'].children), 'battery_src')
    for o in lods(bat, 'battery', 'Battery_Pack'):
        o.parent = bat_g
        stats[o.name] = tris(o)
    bpy.data.objects.remove(bat, do_unlink=True)

    # ---- Ecken: Motor (mit Schrauben, Kabeln, Schrumpfschlauch) und Propeller mit Drehpunkt auf der Welle
    for k in KEYS:
        mot = copy_world(list(O['Motor_' + k].children) + pick([f'Screws_Motor_{k}', f'Wires_{k}', f'Wires_{k}_Shrink']), 'motor_src')
        for o in lods(mot, 'motor', 'Motor_' + k):
            o.parent = model
            stats[o.name] = tris(o)
        bpy.data.objects.remove(mot, do_unlink=True)
        P = O['Propeller_' + k]
        piv = P.matrix_world.translation.copy()
        pe = empty('Propeller_' + k, tuple(piv), parent=model)
        bpy.context.view_layer.update()
        for src, key, nm in ((P, 'prop', f'Propeller_{k}_Whole'), (O['Propeller_' + k + '_Broken'], 'broken', f'Propeller_{k}_Broken')):
            s = copy_world([src], 'prop_src')
            s.data.transform(Matrix.Translation(-piv))
            for o in lods(s, key, nm):
                o.parent = pe
                o.location = (0, 0, 0)
                stats[o.name] = tris(o)
            bpy.data.objects.remove(s, do_unlink=True)
        bd = blur_disc(f'Propeller_{k}_Blur', 0.0155, 0.0026, bpy.data.materials['A65_PropBlur'])
        bd.location = (0, 0, 0.0016)          # Hoehe der Blattmitte ueber dem Nabenfuss
        bd.parent = pe

    # ---- Kamera: Gelenk an der Linse (ohne Drehung), Netz in Weltlage; FPV-Punkt 1 mm vor dem Glas
    C = O['Camera']
    lens = C.matrix_world.translation.copy()
    fwd = (C.matrix_world.to_3x3() @ Vector((0, 1, 0))).normalized()
    ce = empty('Camera', tuple(lens), parent=model)
    cam = copy_world(list(C.children), 'cam_src')
    cam.data.transform(Matrix.Translation(-lens))
    for o in lods(cam, 'camera', 'CameraBody'):
        o.parent = ce
        o.location = (0, 0, 0)
        stats[o.name] = tris(o)
    bpy.data.objects.remove(cam, do_unlink=True)
    empty('FPV_Camera', tuple(fwd * 0.0012), parent=ce)

    # ---- Risse (dunkel, ausgeschaltet bis zum harten Aufprall)
    cm = bpy.data.materials.get('A65_Crack') or bpy.data.materials.new('A65_Crack')
    cm.diffuse_color = (0.03, 0.03, 0.035, 1)
    cm['unity'] = repr(dict(color=[0.03, 0.03, 0.035], smooth=0.2, metal=0.0, alpha=1.0, tex=None, tex_mr=None, tex_n=None, transparent=False))
    fc_top = max((O['FC_Board'].matrix_world @ Vector(b)).z for b in O['FC_Board'].bound_box)
    ck = cracks(cm, fc_top + 0.00035)
    if ck is not None:
        ck.name = 'Cracks'
        ck.parent = model

    # alles Alte weg (Master bleibt unangetastet, Datei wird nicht gespeichert)
    for o in list(old):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()
    return model, stats


def export(model, out_dir, unity_dir):
    os.makedirs(out_dir, exist_ok=True)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    objs = [model] + list(model.children_recursive)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = model
    fbx = os.path.join(out_dir, ID + '_game.fbx')
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'EMPTY', 'MESH'}, axis_forward='-Z', axis_up='Y',
                             # ohne bake_space_transform: das experimentelle Einbacken drehte Kinder von Empties (Propeller, Akku, Kamera, FPV-Punkt)
                             # anders als die Wurzelteile (Unity: FPV-Punkt 28 mm statt 15 mm vorn, Breite 101 mm). Unity backt die Achsen beim
                             # Import (bakeAxisConversion), die Achsmarken richten den Rest aus.
                             bake_space_transform=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             mesh_smooth_type='OFF', use_tspace=True, add_leaf_bones=False, path_mode='STRIP', embed_textures=False,
                             use_mesh_modifiers=True, bake_anim=False)
    glb = os.path.join(out_dir, ID + '_game.glb')
    bpy.ops.export_scene.gltf(filepath=glb, use_selection=True, export_format='GLB', export_yup=True, export_apply=True,
                              export_image_format='AUTO')
    table = dict(cameraNode='Camera', lensNode='FPV_Camera', designTiltDeg=25.0, lodHeights=[0.16, 0.045, 0.004],
                 blurRpmStart=4000.0, blurRpmFull=16000.0, blurHideBlades=0.65, materials=material_table())
    with open(os.path.join(out_dir, ID + '_materials.json'), 'w') as f:
        json.dump(table, f, indent=1)
    if unity_dir:
        os.makedirs(unity_dir, exist_ok=True)
        shutil.copy(fbx, os.path.join(unity_dir, ID + '.fbx'))
        with open(os.path.join(unity_dir, ID + '_model.json'), 'w') as f:
            json.dump(table, f, indent=1)
        tex = os.path.join(HERE, 'out', 'textures')
        for t in TEX_OUT:
            shutil.copy(os.path.join(tex, t), os.path.join(unity_dir, t))
        for t in MR:
            mr_to_mask(os.path.join(tex, t), os.path.join(unity_dir, t.replace('_mr.png', '_mask.png')))
    return fbx, glb


if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    master = a[0]
    out = arg('--out', os.path.join(HERE, 'out'))
    unity = arg('--unity', None)
    model, stats = build_game(master)
    fbx, glb = export(model, out, unity)
    lv = [sum(v for k, v in stats.items() if k.endswith(f'_L{i}') and 'Broken' not in k) for i in range(3)]
    print('Dreiecke LOD0/1/2 (ohne gebrochene Propeller):', lv)
    with open(os.path.join(out, ID + '_lods.json'), 'w') as f:
        json.dump(dict(lod_tris=lv, parts=stats), f, indent=1)
    print(fbx, os.path.getsize(fbx) // 1024, 'KB;', glb, os.path.getsize(glb) // 1024, 'KB')
