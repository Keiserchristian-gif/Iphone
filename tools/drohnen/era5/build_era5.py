"""Baut das Mastermodell ERA 5 O4 MEPS (Blender, mm) und speichert out/era5meps_master.blend.

Aufruf (bpy-Wheel im venv):  python build_era5.py [--quick] [--out out]
  --quick   groeberes SDF-Raster fuer Glocke/Kaefig (Proben), sonst Endqualitaet.

Hierarchie (Nutzervorgabe Abschnitt 12):
ERA_5_O4_MEPS_Root
  Frame (Carbon_TopPlate, Carbon_BottomPlate_Front, Carbon_BottomPlate_Rear, Carbon_Interlock, Arm_FL/FR/RL/RR, LiPo_Pad)
  Camera_Cage, FPV_Camera_Pivot > DJI_O4_Camera (+ FPV_Camera = Linsenpunkt), DJI_O4_AirUnit
  MEPS_SZ2207_FL/FR/RL/RR > Motor_Stator_XX, Motor_Bell_XX   (Sammlungen Motor_Bells / Motor_Stators fassen sie zusammen)
  Propeller_FL/FR/RL/RR (Drehpunkt auf der Welle, Unterseite Nabe) > Blades + Mutter
  FlightController, ESC, Receiver, Battery, Battery_Straps, Antennas, Wiring, Motor_Protectors, Hardware,
  Physics_Colliders, Center_Of_Mass
Drehsinn: Betaflight-Standard (Props in): FL CW, FR CCW, RL CCW, RR CW (wie QuadDynamics bei propsOut = false).
"""
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import e5elec as E  # noqa: E402
import e5frame as F  # noqa: E402
import e5lib as L  # noqa: E402
import e5mats  # noqa: E402
import e5motor as M  # noqa: E402

KEYS = F.KEYS
CW = {'FL': True, 'FR': False, 'RL': False, 'RR': True}
CAM_PIVOT = (0.0, 63.0, 17.0)
DESIGN_TILT = 25.0


def arg(name, default=None):
    a = sys.argv
    return a[a.index(name) + 1] if name in a else default


def coll(name):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(c)
    return c


def instance_tree(src_root, name_map, parent):
    """Kopiert eine Objektgruppe (Meshes geteilt = verknuepfte Duplikate) mit neuen Namen."""
    def rec(o, par):
        c = o.copy()
        c.name = name_map(o.name)
        bpy.context.scene.collection.objects.link(c)
        c.parent = par
        for ch in o.children:
            rec(ch, c)
        return c
    return rec(src_root, parent)


def build(quick=False):
    t0 = time.time()
    L.reset_scene()
    mats = e5mats.make_materials()
    root = L.empty('ERA_5_O4_MEPS_Root', size=40)
    G = F.build_frame(mats, root)
    print('Rahmen', round(time.time() - t0, 1), 's')

    # ---- Motoren: einer gebaut, drei als verknuepfte Duplikate (gleiche Meshes)
    m_root, _ = M.build_motor(mats, 'FL', bell_step=0.1 if quick else 0.07)
    ends_local = eval(m_root['lead_ends'])
    bells, stators = coll('Motor_Bells'), coll('Motor_Stators')
    motors = {}
    for k in KEYS:
        if k == 'FL':
            mo = m_root
            mo.parent = root
        else:
            mo = instance_tree(m_root, lambda n, k=k: n.replace('_FL', '_' + k) if '_FL' in n else n + '_' + k, root)
        m = F.motor_xy(k)
        phi = math.atan2(m[1], m[0])
        rot = phi + math.pi + math.pi / 2                  # Kabel (lokal -Y) zur Mitte, Schrift (lokal +Y) nach aussen
        mo.location = (m[0], m[1], F.Z_ARM1)
        mo.rotation_euler = (0, 0, rot)
        motors[k] = mo
        for ch in mo.children:
            if ch.name.startswith('Motor_Bell'):
                bells.objects.link(ch)
            elif ch.name.startswith('Motor_Stator'):
                stators.objects.link(ch)
    # Motorschrauben: 4x M3x10 Linsenkopf von unten durch Kufe und Arm in die Motorbasis (Lochkreis 16 mm, 45 Grad zur Armachse)
    hw = bpy.data.objects['Hardware']
    sm = F.screw_button('Screw_Motor', mats, length=10.0)
    for k in KEYS:
        m = F.motor_xy(k)
        phi = math.atan2(m[1], m[0])
        for j in range(4):
            a = phi + math.radians(45 + 90 * j)
            c = L.copy_obj(sm, 'Screw_Motor_%s_%d' % (k, j))
            c.location = (m[0] + M.HOLE_R * math.cos(a), m[1] + M.HOLE_R * math.sin(a), F.Z_ARM0 - 3.0)
            c.rotation_euler = (math.pi, 0, 0)
            c.parent = hw
    bpy.data.objects.remove(sm, do_unlink=True)
    for o in list(m_root.children_recursive):                 # Teilnamen des ersten Motors eindeutig machen
        if not o.name.endswith('_FL') and o.type == 'MESH':
            o.name = o.name + '_FL'
    bpy.context.view_layer.update()
    print('Motoren', round(time.time() - t0, 1), 's')

    # ---- Propeller mit Mutter (Drehpunkt Welle, Unterseite Nabe = Glockenoberkante)
    nut = M.build_prop_nut(mats, 'PropNut')
    pr = {True: E.prop('Prop_CW', mats, False), False: E.prop('Prop_CCW', mats, True)}
    prb = {True: E.prop_broken('Prop_CW_Broken', mats, False), False: E.prop_broken('Prop_CCW_Broken', mats, True)}
    for k in KEYS:
        m = F.motor_xy(k)
        pe = L.empty('Propeller_' + k, root, (m[0], m[1], F.Z_ARM1 + M.Z_BELL_TOP), size=8)
        b = pr[CW[k]].copy()
        b.name = 'Propeller_%s_Blades' % k
        bpy.context.scene.collection.objects.link(b)
        b.parent = pe
        b.rotation_euler = (0, 0, math.radians({'FL': 10, 'FR': 50, 'RL': 75, 'RR': 30}[k]))
        n = nut.copy()
        n.name = 'Propeller_%s_Nut' % k
        bpy.context.scene.collection.objects.link(n)
        n.parent = pe
        n.location = (0, 0, 7.5)
        bb = prb[CW[k]].copy()
        bb.name = 'Propeller_%s_Broken' % k
        bpy.context.scene.collection.objects.link(bb)
        bb.parent = pe
        bb.hide_render = True
        bb.hide_viewport = True
    for o in list(pr.values()) + list(prb.values()) + [nut]:
        o.hide_render = True
        o.hide_viewport = True
        o.name = 'SRC_' + o.name

    # ---- Kamera mit Neigungsachse, Air Unit, Antennen, Stack, Empfaenger
    piv = L.empty('FPV_Camera_Pivot', root, CAM_PIVOT, size=6)
    cam = E.o4_camera(mats, piv)
    piv.rotation_euler = (math.radians(DESIGN_TILT), 0, 0)
    lens = L.empty('FPV_Camera', piv, (0, 13.0, 0), size=3)
    au = E.o4_air_unit(mats, root, (F.VTX_C[0], F.VTX_C[1], F.Z_BP1 + 2.0))
    esc, fc, z_esc, z_fc = E.stack(mats, root)
    E.receiver(mats, root, (0.0, F.VTX_C[1] + 2.0, F.Z_BP1 + 2.0 + 11.0))
    ant = L.empty('Antennas', root)
    z_port = F.Z_BP1 + 2.0 + 10.2
    for sx in (-1, 1):
        a = E.o4_antenna('O4_Antenna_' + ('L' if sx < 0 else 'R'), mats, (sx * 9.0, F.VTX_C[1] - 16.0, z_port), (sx * 0.30, -0.55, 0.78),
                         length=110.0, via=(sx * 4.5, -79.0, F.Z_TP1 + 7.0))
        a.parent = ant
    hold = F.stl_part('ERA_O4_Dual_VTX_Antenna_Holder.STL', 'O4_Antenna_Holder', mats, 'E5_TPUBlack', None)
    if hold is not None:
        # STL: Ringe (Schraubenloecher, 26 mm Abstand) oben bei x 86,6, Rohre zeigen nach +x und -z. Eingebaut: Ringe auf der
        # Deckplatte um die hinteren Schrauben, Rohre nach hinten oben: X = -y, Y = -x, Z = -z (eigentliche Drehung, det +1)
        R3 = Matrix(((0, -1, 0, 0), (-1, 0, 0, 0), (0, 0, -1, 0), (0, 0, 0, 1)))
        hold.data.transform(Matrix.Translation((16.0, 86.6 - 70.0, F.Z_TP1 + 15.55)) @ R3)
        hold.parent = ant
    # ---- Akku und Gurte
    bat = E.battery(mats, root)
    straps = L.empty('Battery_Straps', root)
    for i, y in enumerate((12.0, -36.0)):
        E.strap('Battery_Strap_%d' % i, mats, y).parent = straps

    # ---- Verkabelung: Motorleitungen zum ESC, Akkuanschluss mit Kondensator
    wiring = L.empty('Wiring', root)
    cx, cy = F.STACK_C
    pads = {'FL': (cx - 13.8, cy + 8.5), 'FR': (cx + 13.8, cy + 8.5), 'RL': (cx - 13.8, cy - 8.5), 'RR': (cx + 13.8, cy - 8.5)}
    for k in KEYS:
        mo = motors[k]
        Mw = mo.matrix_world
        e = Mw @ Vector(ends_local[1])
        E.motor_wiring(mats, wiring, k, tuple(e), (pads[k][0], pads[k][1], z_esc + 1.6 + 0.6))
    yb = -12.0 - E.BAT['L'] / 2
    zl = F.Z_TP1 + 1.0 + E.BAT['H'] - 9.0
    for sx, matn in ((-1, 'E5_SiliconeBlack'), (1, 'E5_SiliconeRed')):
        pts = [(cx + sx * 3.4, cy - 14.9, z_esc + 2.2), (cx + sx * 4.0, cy - 24, z_esc + 5), (sx * 5.0, -62, F.Z_TP0 - 4),
               (sx * 4.0, -86, F.Z_TP1 + 4), (sx * 3.6, yb - 50, zl - 2.0)]
        E.wire('XT60_Lead', mats, pts, 1.75, matn).parent = wiring
    xt = E.xt60(mats, 'XT60_Frame', female=False)
    xt.data.transform(Matrix.Rotation(math.radians(-90), 4, 'X'))     # Stecker zeigt nach vorn in die Buchse des Akkus
    L.place(xt, (0, yb - 46.5, zl - 2.0))
    xt.parent = wiring
    capo = L.cyl('Capacitor', 5.0, 16.0, (0, -50, F.Z_BP1 + 18.0), n=64, mat=mats['E5_CapElko'], parent=wiring, axis='Y', bev=0.6)
    for sx in (-1, 1):
        E.wire('Capacitor_Leg', mats, [(sx * 2.0, -42, F.Z_BP1 + 18.0), (sx * 3.0, -36, F.Z_BP1 + 14.0), (sx * 3.4, -20, z_esc + 2.4)],
               0.45, 'E5_Solder').parent = wiring

    # ---- Motorschutz (Kufen), Physik-Kollider, Schwerpunkt
    mp = L.empty('Motor_Protectors', root)
    for k in KEYS:
        o = bpy.data.objects.get('Skid_' + k)
        if o is not None:
            mw = o.matrix_world.copy()
            o.parent = mp
            o.matrix_world = mw
    pc = L.empty('Physics_Colliders', root)
    col = L.box('Collider_Body', (42.0, 156.0, 44.0), (0, -2.0, 22.0), mats['E5_Collider'], pc)
    for k in KEYS:
        m = F.motor_xy(k)
        L.cyl('Collider_Rotor_' + k, M.R_BELL + 1.0, 30.0, (m[0], m[1], F.Z_ARM1 + 15.0), n=24, mat=mats['E5_Collider'], parent=pc)
    for o in pc.children:
        o.hide_render = True
        o.display_type = 'WIRE'
    com = L.empty('Center_Of_Mass', root, (0.0, -6.0, 30.0), size=6)   # aus physics_era5meps.json (Massenbilanz) gesetzt
    bpy.context.view_layer.update()
    fix_winding()
    tris = sum(L.ntris(o) for o in bpy.data.objects if o.type == 'MESH' and not o.hide_render)
    print('fertig', round(time.time() - t0, 1), 's, Dreiecke (sichtbar, verknuepfte Motoren je einzeln gezaehlt):', tris)
    return root



def fix_winding():
    """Geschlossene Teile mit nach innen zeigenden Flaechen umdrehen (Unity zeichnet nur Vorderseiten).
    Kriterium: vorzeichenbehaftetes Volumen deutlich negativ; geteilte Meshes nur einmal."""
    import numpy as np
    seen, flipped = set(), []
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.data.name in seen or len(o.data.vertices) == 0:
            continue
        seen.add(o.data.name)
        me = o.data
        me.calc_loop_triangles()
        v = np.array([x.co[:] for x in me.vertices])
        t = np.array([tri.vertices[:] for tri in me.loop_triangles])
        if len(t) == 0:
            continue
        vol = np.einsum('ij,ij->i', v[t[:, 0]], np.cross(v[t[:, 1]], v[t[:, 2]])).sum() / 6.0
        box = float(np.prod(np.maximum(v.max(0) - v.min(0), 1e-6)))
        if vol < -0.02 * box:
            me.flip_normals()
            flipped.append(o.name)
    print('Wicklung umgedreht:', len(flipped), flipped[:40])


if __name__ == '__main__':
    out = arg('--out', os.path.join(HERE, 'out'))
    os.makedirs(out, exist_ok=True)
    build('--quick' in sys.argv)
    p = os.path.join(out, 'era5meps_master.blend')
    bpy.ops.wm.save_as_mainfile(filepath=p, compress=True)
    print(p, os.path.getsize(p) // 1024, 'KB')
