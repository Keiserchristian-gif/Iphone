"""Spielmodell ERA 5 O4 MEPS aus dem Master: LOD0..LOD3 je Baugruppe (_L0.._L3), Meter, Unity-Namensregeln
(unity/FPVSim/Assets/FPVSim/Runtime/Game/Drones/BlenderDroneModel.cs). Export FBX + GLB, Materialtabelle, Texturen.

Aufruf:  python export_game.py out/era5meps_master.blend [--unity <.../Resources/Drones/era5meps>] [--out out]

Aufbau des Spielmodells (Wurzel Freestyle5, Achsmarken Axis_Up/Front/Right):
  Frame_L*            Platten, Interlock, Abstandshalter, Schrauben der Mitte, Akkupad
  Arm_XX_L*           Arm, Kufe, Kabelschutz, Arm- und Motorschrauben (bewegt sich mit der Ecke)
  Camera_Cage_L*      Nylonkaefig mit TPU-Einlagen
  Electronics_L*      Stack (ESC/FC), Empfaenger, O4 Air Unit, Kabel der Mitte, Kondensator, XT60 am Rahmen
  Antennas_L*         O4-Antennen und Halter
  Battery > Battery_Pack_L*, Battery_Straps_L*   (Fototour: ohne Akku)
  Motor2207_XX_L*   Stator, Wicklungen, Sockel, Lager, Leitungen (fest)
  Wiring_XX_L*        Motorleitungen zum ESC
  Propeller_XX        Drehpunkt auf der Welle; Kinder: Propeller_XX_Hub_L* (Glocke, Magnete, Welle, Mutter: dreht immer mit und
                      bleibt sichtbar), Propeller_XX_Blades_L* (ganz), Propeller_XX_Broken_L* (gebrochen), Propeller_XX_Blur (Scheibe)
  FPV_Camera_Pivot    Gelenk (ohne Drehung); HD_Camera_L* in Einbaulage, FPV_Camera = Linse
  Cracks              Risse auf der Deckplatte (nach hartem Aufprall)
  Collider_*          getrennte Kollisionskoerper (nicht gezeichnet), Center_Of_Mass (Schwerpunkt aus physics_era5meps.json)
Gleiche Teile (Glocken, Statoren, Propeller je Drehrichtung) teilen ein Mesh (Instanzen im FBX).
"""
import json
import math
import os
import shutil
import sys

import bpy
import bmesh  # noqa: F401
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import e5lib as L  # noqa: E402

ID = 'era5meps'
KEYS = ('FL', 'FR', 'RL', 'RR')
S = 0.001                                           # mm -> m
SM = Matrix.Scale(S, 4)
# Dreiecksziele je Baugruppe und Stufe (LOD0..LOD3)
BUDGET = {                     # LOD0 zusammen ~250 000 Dreiecke (vorher 412 553); Feinheiten tragen die Normal-Maps
    'frame': (42000, 15000, 5000, 1200),
    'arm': (6500, 2600, 900, 220),
    'cage': (16000, 6000, 2000, 500),
    'camera': (9000, 3200, 1000, 260),
    'elec': (22000, 9000, 3400, 800),
    'antennas': (6000, 2200, 800, 200),
    'battery': (8000, 3000, 1000, 260),
    'straps': (4000, 1500, 500, 140),
    'stator': (6000, 2400, 900, 220),
    'hub': (16000, 7000, 2000, 420),
    'prop': (6000, 2000, 700, 200),
    'broken': (3000, 1000, 320, 100),
    'wiring': (2400, 800, 240, 70),
}
LOD_HEIGHTS = [0.30, 0.10, 0.03, 0.004]
TEX = ['carbon_albedo.png', 'carbon_normal.png', 'carbon_edge_albedo.png', 'carbon_edge_normal.png', 'pad_albedo.png', 'pad_normal.png',
       'pcb_esc_albedo.png', 'pcb_fc_albedo.png', 'strap_albedo.png', 'strap_normal.png', 'copper_normal.png', 'battery_wrap.png']


def arg(name, default=None):
    a = sys.argv
    return a[a.index(name) + 1] if name in a else default


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def meshes_under(objs, hidden=False):
    out = []
    for o in objs:
        if o is None:
            continue
        for c in [o] + list(o.children_recursive):
            if c.type == 'MESH' and (hidden or not c.hide_render) and len(c.data.polygons) and c not in out:
                out.append(c)
    return out


def copy_world(objs, name, M=None, hidden=False):
    """Kopien (Weltlage, in Metern, danach M) zu einem Objekt verbunden; Materialien bleiben Unter-Meshes."""
    out = []
    for o in meshes_under(objs, hidden):
        me = o.data.copy()
        me.transform(o.matrix_world)
        me.transform(SM)
        if M is not None:
            me.transform(M)
        c = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(c)
        out.append(c)
    if not out:
        return None
    return L.join(out, name)


def decimate(o, target):
    n = tris(o)
    if n > target:
        m = o.modifiers.new('dec', 'DECIMATE')
        m.ratio = max(0.002, target / n)
        m.use_collapse_triangulate = True
        L.apply_mods(o)
        o.data.validate(clean_customdata=False)
    return o


def dedupe_slots(o):
    """Doppelte Materialplaetze nach dem Verbinden zusammenlegen (sonst verwechselt der FBX-Export bei geteilten Meshes die Indizes)."""
    me = o.data
    mats = list(me.materials)
    uniq, remap = [], []
    for m in mats:
        if m not in uniq:
            uniq.append(m)
        remap.append(uniq.index(m))
    if len(uniq) == len(mats):
        return
    idx = np.zeros(len(me.polygons), np.int32)
    me.polygons.foreach_get('material_index', idx)
    idx = np.array(remap, np.int32)[np.clip(idx, 0, len(remap) - 1)]
    me.materials.clear()
    for m in uniq:
        me.materials.append(m)
    me.polygons.foreach_set('material_index', idx)


def drop_small(o, size):
    """Lose Teile mit Ausdehnung unter size (m) entfernen (Schrauben, Kleinteile in den fernen Stufen)."""
    import bmesh as bm_
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    me = o.data
    nv = len(me.vertices)
    if nv == 0:
        return
    ed = np.zeros(len(me.edges) * 2, np.int32)
    me.edges.foreach_get('vertices', ed)
    ed = ed.reshape(-1, 2)
    g = coo_matrix((np.ones(len(ed)), (ed[:, 0], ed[:, 1])), shape=(nv, nv))
    nc, lab = connected_components(g, directed=False)
    co = np.zeros(nv * 3)
    me.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3)
    lo = np.full((nc, 3), np.inf)
    hi = np.full((nc, 3), -np.inf)
    np.minimum.at(lo, lab, co)
    np.maximum.at(hi, lab, co)
    small = np.linalg.norm(hi - lo, axis=1) < size
    if not small.any() or small.all():
        return
    bm = bm_.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    kill = [bm.verts[i] for i in np.nonzero(small[lab])[0]]
    bm_.ops.delete(bm, geom=kill, context='VERTS')
    bm.to_mesh(me)
    bm.free()


def flatten(o, deg):
    """Ebene Flaechen zusammenfassen (Platten mit Loechern: der Kollaps-Vereinfacher kommt dort nicht weiter)."""
    import bmesh as bm_
    bm = bm_.new()
    bm.from_mesh(o.data)
    bm_.ops.dissolve_limit(bm, angle_limit=math.radians(deg), verts=bm.verts, edges=bm.edges, delimit={'MATERIAL'})
    bm_.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()


def clean(o):
    """Entartete Reste der Vereinfachung (Punkte, Nullflaechen) entfernen."""
    import bmesh as bm_
    bm = bm_.new()
    bm.from_mesh(o.data)
    bm_.ops.dissolve_degenerate(bm, dist=1e-7, edges=bm.edges)
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bm_.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(o.data)
    bm.free()


def lods(src, key, name, angle=40):
    """Vier Stufen als Kopien, jede aus der vorigen (grosse Verhaeltnisse in einem Schritt kappt Blender); ab LOD2 ohne Kleinteile."""
    dedupe_slots(src)
    res = []
    for lvl, target in enumerate(BUDGET[key]):
        me = (res[-1] if res else src).data.copy()
        o = bpy.data.objects.new(f'{name}_L{lvl}', me)
        bpy.context.scene.collection.objects.link(o)
        if lvl >= 2:
            drop_small(o, 0.003 if lvl == 2 else 0.008)
        if lvl == 3:
            flatten(o, 6.0)
        decimate(o, target)
        clean(o)
        L.smooth_by_angle(o, angle if lvl == 0 else 50)
        o.name = o.data.name = f'{name}_L{lvl}'
        res.append(o)
    return res


def empty(name, loc=(0, 0, 0), parent=None):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.empty_display_size = 0.004
    e.location = loc
    if parent is not None:
        e.parent = parent
    return e


def blur_disc(name, R, r0, mat):
    """Ring mit Planar-UV fuer die Unschaerfe-Textur (Material zweiseitig)."""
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


def clamp_bell_uv(o):
    """Glocken-UV: v ausserhalb der Wand auf schriftfreie Zeilen klemmen (Unity wiederholt Texturen, Blender klemmt)."""
    for lay in o.data.uv_layers:
        a = np.zeros(len(lay.data) * 2)
        lay.data.foreach_get('uv', a)
        a = a.reshape(-1, 2)
        a[:, 1] = np.clip(a[:, 1], 0.004, 0.996)
        lay.data.foreach_set('uv', a.ravel())


def material_table(used):
    rows = []
    for m in bpy.data.materials:
        if m.name not in used or 'unity' not in m:
            continue
        g = eval(m['unity'])
        name = m.name
        tr = bool(g.get('transparent'))
        col = [round(float(x), 4) for x in list(g['color'])[:3]] + [float(g.get('alpha', 1.0))]
        row = dict(name=name, color=col, smooth=float(g.get('smooth', 0.5)), metal=float(g.get('metal', 0.0)), transparent=tr,
                   twoSided=name in ('E5_PropBlur', 'E5_PrintWhite'), receiveShadows=not name.startswith('E5_Prop'),
                   queue=0 if tr else 2600, albedo=g.get('tex') or '', normal=g.get('tex_n') or '', mask=g.get('mask') or '',
                   normalScale=0.6, emission=[])
        if name == 'E5_PropBlur':
            row['queue'] = 3050
        if name == 'E5_Crack':
            row.update(color=[0.03, 0.03, 0.035, 1.0], smooth=0.2)
        rows.append(row)
    return rows


def build_game(master):
    bpy.ops.wm.open_mainfile(filepath=master)
    import e5mats
    e5mats.make_materials()
    sc = bpy.context.scene
    sc.unit_settings.scale_length = 1.0
    old = list(bpy.data.objects)
    O = {o.name: o for o in old}
    for o in old:
        o.name = 'master_' + o.name
    stats = {}

    def keep(objs, key, name, parent, M=None, angle=40, hidden=False):
        src = copy_world(objs, name + '_src', M, hidden)
        if src is None:
            print('leer:', name)
            return []
        out = lods(src, key, name, angle)
        for o in out:
            o.parent = parent
            stats[o.name] = tris(o)
        bpy.data.objects.remove(src, do_unlink=True)
        return out

    model = empty('Freestyle5')
    empty('Axis_Up', (0, 0, 0.05), model)
    empty('Axis_Front', (0, 0.05, 0), model)
    empty('Axis_Right', (0.05, 0, 0), model)

    corner_hw = {k: [o for o in O['Hardware'].children if o.name.endswith('_' + k) or ('_%s_' % k) in o.name] for k in KEYS}
    mid_hw = [o for o in O['Hardware'].children if not any(o in v for v in corner_hw.values())]
    frame_parts = [o for o in O['Frame'].children if not (o.name.startswith(('Arm_', 'Skid_', 'Cable_Protector_')))]

    # ---- Rahmen (Mitte) und Arme
    keep(frame_parts + mid_hw, 'frame', 'Frame', model)
    for k in KEYS:
        parts = [O.get('Arm_' + k), O.get('Skid_' + k), O.get('Cable_Protector_' + k)] + corner_hw[k]
        keep([p for p in parts if p is not None], 'arm', 'Arm_' + k, model)
    keep([O['Camera_Cage']], 'cage', 'Camera_Cage', model)

    # ---- Elektronik der Mitte (ohne Motorleitungen), Antennen
    wiring_mid = [o for o in O['Wiring'].children if not o.name.startswith('Wiring_')]
    keep([O['ESC'], O['FlightController'], O['HD_VTX'], O.get('Receiver')] + wiring_mid, 'elec', 'Electronics', model)
    keep([O['Antennas']], 'antennas', 'Antennas', model)

    # ---- Akku mit Gurten (Gruppe Battery)
    bat = empty('Battery', parent=model)
    keep([O['Battery']], 'battery', 'Battery_Pack', bat)
    keep([O['Battery_Straps']], 'straps', 'Battery_Straps', bat)

    # ---- Motoren: Stator fest, Glocke (+Welle, Magnete, Mutter) dreht am Propeller; Meshes je Teil geteilt
    m0 = O['Motor2207_FL']
    inv0 = (SM @ m0.matrix_world @ SM.inverted()).inverted()     # Motor-lokal (Meter), Ursprung Sockelboden
    stat = keep([O['Motor_Stator_FL']], 'stator', 'Motor2207_FL', model, inv0)
    P0 = O['Propeller_FL']
    piv_local = inv0 @ (P0.matrix_world.translation * S)
    # Magnetring 0,8 mm nach innen: er liegt im Master fast an der Glockenwand an; nach dem Vereinfachen der Glocke stach er sonst
    # als dunkle Streifen durch die gruene Wand (Unity-Fotos 13.12.). Von aussen nicht sichtbar, durch die Speichen kaum.
    mg = O.get('Magnets_FL')
    if mg is not None:
        ax = O['Motor2207_FL'].matrix_world.translation
        Wm, Wi = mg.matrix_world, mg.matrix_world.inverted()
        for v in mg.data.vertices:
            w = Wm @ v.co
            w.x = ax.x + (w.x - ax.x) * 0.94
            w.y = ax.y + (w.y - ax.y) * 0.94
            v.co = Wi @ w
    hub_objs = [O['Motor_Bell_FL'], O.get('Propeller_FL_Nut')]
    hub = keep([h for h in hub_objs if h is not None], 'hub', 'Propeller_FL_Hub', model, Matrix.Translation(-piv_local) @ inv0)
    for o in hub:
        clamp_bell_uv(o)
    props = {}
    for cw, nm in ((True, 'SRC_Prop_CW'), (False, 'SRC_Prop_CCW')):
        src = O[nm]
        sb = O[nm + '_Broken']
        props[cw] = (keep([src], 'prop', 'Prop_%s' % ('CW' if cw else 'CCW'), None, (SM @ src.matrix_world @ SM.inverted()).inverted(),
                          hidden=True),
                     keep([sb], 'broken', 'PropBroken_%s' % ('CW' if cw else 'CCW'), None, (SM @ sb.matrix_world @ SM.inverted()).inverted(),
                          hidden=True))
    blur_mat = bpy.data.materials['E5_PropBlur']
    import build_era5 as B
    for k in KEYS:
        mo = O['Motor2207_' + k]
        Mk = SM @ mo.matrix_world @ SM.inverted()                 # Motor-lokal -> Welt (Meter)
        P = O['Propeller_' + k]
        piv = P.matrix_world.translation * S
        if k == 'FL':
            st = stat
            for o in st:
                o.matrix_world = Mk
        else:
            st = []
            for lvl, s0 in enumerate(stat):
                c = bpy.data.objects.new(f'Motor2207_{k}_L{lvl}', s0.data.copy())   # eigene Kopie (s. Hub)
                sc.collection.objects.link(c)
                c.parent = model
                c.matrix_world = Mk
                st.append(c)
                stats[c.name] = stats[s0.name]
        pe = empty('Propeller_' + k, tuple(piv), model)
        bpy.context.view_layer.update()
        rot_z = Mk.to_euler().z
        for lvl, h0 in enumerate(hub):
            c = h0 if k == 'FL' else bpy.data.objects.new(f'Propeller_{k}_Hub_L{lvl}', h0.data.copy())   # eigene Kopie: der FBX-Export
            # verwechselt bei geteilten Meshes mit vielen Materialien die Materialplaetze
            if k != 'FL':
                sc.collection.objects.link(c)
                stats[c.name] = stats[h0.name]
            c.parent = pe
            c.location = (0, 0, 0)
            c.rotation_euler = (0, 0, rot_z)
        blades, broken = props[B.CW[k]]
        bl_rot = O['Propeller_%s_Blades' % k].matrix_local.to_euler().z
        for grp, nm in ((blades, 'Blades'), (broken, 'Broken')):
            for lvl, b0 in enumerate(grp):
                c = bpy.data.objects.new(f'Propeller_{k}_{nm}_L{lvl}', b0.data.copy())   # eigene Kopie (s. Hub)
                sc.collection.objects.link(c)
                c.parent = pe
                c.location = (0, 0, 0)
                c.rotation_euler = (0, 0, bl_rot)
                stats[c.name] = tris(c)
        bd = blur_disc(f'Propeller_{k}_Blur', 0.0645, 0.0075, blur_mat)
        bd.location = (0, 0, 0.0040)                  # Hoehe der Blattmitte ueber der Glockenoberkante
        bd.parent = pe
        keep([O['Wiring_' + k]], 'wiring', 'Wiring_' + k, model)
    for grp in props.values():
        for lst in grp:
            for o in lst:
                stats.pop(o.name, None)
                bpy.data.objects.remove(o, do_unlink=True)

    # ---- Kamera: Gelenk ohne Drehung an der Neigungsachse, Netz in Einbaulage; FPV-Punkt an der Linse
    C = O['FPV_Camera_Pivot']
    hinge = C.matrix_world.translation * S
    ce = empty('FPV_Camera_Pivot', tuple(hinge), model)
    keep([O['HD_Camera']], 'camera', 'HD_Camera', ce, Matrix.Translation(-hinge))
    for o in ce.children:
        o.location = (0, 0, 0)
    lens = O['FPV_Camera'].matrix_world.translation * S
    empty('FPV_Camera', tuple(lens - hinge), ce)

    # ---- Risse (dunkel, aus bis zum harten Aufprall), Kollider (nicht gezeichnet), Schwerpunkt
    cm = bpy.data.materials['E5_Crack']
    cm['unity'] = repr(dict(color=[0.03, 0.03, 0.035], smooth=0.2, metal=0.0, alpha=1.0, tex=None, tex_n=None, mask=None, transparent=False))
    z = 0.0325 + 0.0011
    pts = [(-0.011, 0.020), (-0.004, 0.012), (0.003, 0.016), (0.010, 0.004), (0.006, -0.010), (0.012, -0.022)]
    ck = L.sweep('Cracks', L.resample(np.array([(x, y, z) for x, y in pts]), 0.0005), L.circle2(0.00028, 6), mat=cm, caps='flat')
    ck.parent = model
    for o in O['Physics_Colliders'].children:
        c = copy_world([o], o.name.replace('master_', ''), hidden=True)
        c.parent = model
    phys = os.path.join(HERE, 'out', 'physics_era5meps.json')
    com = json.load(open(phys))['schwerpunkt_mm'] if os.path.exists(phys) else [0, -6, 28]
    empty('Center_Of_Mass', tuple(np.array(com) * S), model)

    for o in old:
        bpy.data.objects.remove(o, do_unlink=True)
    for o in list(bpy.data.objects):
        if o.parent is None and o != model:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()
    return model, stats


def textures(unity_dir, out_dir):
    """Texturen fuer Unity: Kopien; Glocke = Albedo (Gruen/Alu-Schrift) + Maske (Metall R, Glaette A); Atlas O4 als RGBA."""
    from PIL import Image
    tex = os.path.join(HERE, 'out', 'textures')
    dst = unity_dir or out_dir
    for t in TEX:
        im = Image.open(os.path.join(tex, t))
        if max(im.size) > 2048:
            im = im.resize((im.width // 2, im.height // 2), Image.LANCZOS)
        im.save(os.path.join(dst, t), optimize=True)
    m = np.asarray(Image.open(os.path.join(tex, 'motor_bell_decal.png')).convert('L').resize((4096, 1024), Image.LANCZOS), np.float32) / 255
    green = np.array([176, 217, 26], np.float32)              # E5_MotorGreen (sRGB)
    alu = np.array([134, 134, 132], np.float32)
    alb = green[None, None] * (1 - m[..., None]) + alu[None, None] * m[..., None]
    Image.fromarray(alb.astype(np.uint8), 'RGB').save(os.path.join(dst, 'motor_bell_albedo.png'), optimize=True)
    mask = np.zeros(m.shape + (4,), np.uint8)
    mask[..., 0] = (255 * (0.30 + 0.30 * m)).astype(np.uint8)
    mask[..., 3] = (255 * (0.66 + 0.04 * m)).astype(np.uint8)
    Image.fromarray(mask, 'RGBA').save(os.path.join(dst, 'motor_bell_mask.png'), optimize=True)
    c = Image.open(os.path.join(tex, 'carbon_mask.png'))
    c.save(os.path.join(dst, 'carbon_mask.png'), optimize=True)
    lab = np.asarray(Image.open(os.path.join(tex, 'vtx_labels.png')).convert('L').resize((1024, 1024), Image.LANCZOS))
    rgba = np.zeros(lab.shape + (4,), np.uint8)
    rgba[..., :3] = 255
    rgba[..., 3] = lab
    Image.fromarray(rgba, 'RGBA').save(os.path.join(dst, 'vtx_labels_rgba.png'), optimize=True)
    Image.open(os.path.join(tex, 'prop_blur_1.png')).save(os.path.join(dst, 'prop_blur_1.png'), optimize=True)
    # alle in der Materialtabelle genannten Texturen muessen im Modellordner liegen
    mj = os.path.join(dst, ID + '_model.json')
    if os.path.exists(mj):
        for m in json.load(open(mj))['materials']:
            for t in (m.get('albedo'), m.get('normal'), m.get('mask')):
                if t and not os.path.exists(os.path.join(dst, t)):
                    im = Image.open(os.path.join(tex, t))
                    if max(im.size) > 2048:
                        im = im.resize((im.width // 2, im.height // 2), Image.LANCZOS)
                    im.save(os.path.join(dst, t), optimize=True)
                    print('Textur nachkopiert:', t)


def export(model, out_dir, unity_dir):
    os.makedirs(out_dir, exist_ok=True)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    objs = [model] + list(model.children_recursive)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = model
    used = {s.material.name for o in objs if o.type == 'MESH' for s in o.material_slots if s.material}
    fbx = os.path.join(out_dir, ID + '_game.fbx')
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'EMPTY', 'MESH'}, axis_forward='-Z', axis_up='Y',
                             # wie Air65 II: ohne bake_space_transform (das Einbacken drehte Kinder von Empties anders als Wurzelteile);
                             # Unity backt die Achsen beim Import (bakeAxisConversion), die Achsmarken richten den Rest aus.
                             bake_space_transform=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             mesh_smooth_type='OFF', use_tspace=True, use_triangles=True, add_leaf_bones=False, path_mode='STRIP', embed_textures=False,
                             use_mesh_modifiers=True, bake_anim=False)
    glb = os.path.join(out_dir, ID + '_game.glb')
    bpy.ops.export_scene.gltf(filepath=glb, use_selection=True, export_format='GLB', export_yup=True, export_apply=True,
                              export_image_format='AUTO')
    table = dict(cameraNode='FPV_Camera_Pivot', lensNode='FPV_Camera', designTiltDeg=25.0, lodHeights=LOD_HEIGHTS,
                 blurRpmStart=2500.0, blurRpmFull=12000.0, blurHideBlades=0.7, materials=material_table(used))
    with open(os.path.join(out_dir, ID + '_materials.json'), 'w') as f:
        json.dump(table, f, indent=1)
    if unity_dir:
        os.makedirs(unity_dir, exist_ok=True)
        shutil.copy(fbx, os.path.join(unity_dir, ID + '.fbx'))
        with open(os.path.join(unity_dir, ID + '_model.json'), 'w') as f:
            json.dump(table, f, indent=1)
    textures(unity_dir, out_dir)
    return fbx, glb


if __name__ == '__main__':
    master = [a for a in sys.argv[1:] if a.endswith('.blend')][0]
    out = arg('--out', os.path.join(HERE, 'out'))
    unity = arg('--unity', None)
    model, stats = build_game(master)
    fbx, glb = export(model, out, unity)
    lv = [sum(v for k, v in stats.items() if k.endswith(f'_L{i}') and 'Broken' not in k) for i in range(4)]
    print('Dreiecke LOD0..3 (ohne gebrochene Propeller):', lv)
    with open(os.path.join(out, ID + '_lods.json'), 'w') as f:
        json.dump(dict(lod_tris=lv, parts=stats), f, indent=1)
    print(fbx, os.path.getsize(fbx) // 1024, 'KB;', glb, os.path.getsize(glb) // 1024, 'KB')
