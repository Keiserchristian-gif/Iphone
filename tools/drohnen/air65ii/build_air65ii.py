"""BETAFPV Air65 II Freestyle: High-Poly-Master in Blender bauen (Blender-Python, bpy 5.x als Modul oder in Blender).

Aufruf:  python build_air65ii.py [--out out/air65ii_master.blend] [--fast]
         blender -b -P build_air65ii.py -- [--out ...] [--fast]
Vorher:  python make_textures.py   (Texturen unter out/textures, werden in die .blend gepackt)
Masse:   a65dims.py (Herkunft je Wert), Lage der Platinenbauteile: a65layout.py, Teile: a65frame.py, a65parts.py.

Ergebnis: Szene in Metern (1 Einheit = 1 m), Hierarchie
  Air65II / Frame, Canopy, Camera (Drehpunkt = Linse, Neigung einstellbar), FlightController, Battery,
            Motor_FL/FR/RL/RR, Propeller_FL/FR/RL/RR (Drehpunkt auf der Welle), Antennas, Wiring, Screws, Connectors,
            FPV_Camera (Linsenmitte), Colliders.
--fast: grobere Voxel fuer Rahmen/Kanzel (schnelle Kontrollrenders).
"""
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import a65lib as L  # noqa: E402
import a65mats  # noqa: E402
from a65mats import MATS as M  # noqa: E402
import a65frame as FR  # noqa: E402
import a65parts as PT  # noqa: E402

KEYS = ('FL', 'FR', 'RL', 'RR')


def arg(name, default=None):
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    if name in a:
        i = a.index(name)
        return a[i + 1] if i + 1 < len(a) and not a[i + 1].startswith('--') else True
    return default


def group(name, parent=None, loc=(0, 0, 0)):
    return L.empty(name, parent, loc, size=3.0)


def put(o, name, parent):
    o.name = name
    if o.data is not None:
        o.data.name = name
    o.parent = parent
    return o


def origin_to(o, p):
    """Objektursprung nach p (Weltkoordinaten in mm) setzen, ohne die Geometrie zu verschieben."""
    o.data.transform(Matrix.Translation(-Vector(p)))
    o.location = Vector(p)
    return o


def to_meters(root):
    for o in [root] + list(root.children_recursive):
        o.location = o.location * 0.001
        if o.type == 'MESH':
            o.data.transform(Matrix.Scale(0.001, 4))
            o.data.update()
        elif o.type == 'EMPTY':
            o.empty_display_size *= 0.001
    sc = bpy.context.scene
    sc.unit_settings.scale_length = 1.0
    sc.unit_settings.length_unit = 'MILLIMETERS'


def build(fast=False):
    t0 = time.time()
    L.reset_scene()
    a65mats.make_materials()
    root = group('Air65II')

    # ---- Rahmen
    f = FR.build_frame()
    FR.finish_frame(f, voxel=0.09 if fast else 0.05, target=120_000 if fast else 420_000)
    put(f, 'Frame', root)
    print('Rahmen', L.ntris(f), round(time.time() - t0, 1))

    # ---- Motoren, Propeller, Motorschrauben
    screws = group('Screws', root)
    wiring = group('Wiring', root)
    for k in KEYS:
        sx, sy = FR.MOTORS[k]
        c = (sx * FR.MX, sy * FR.MX, 0.0)
        g = group('Motor_' + k, root, c)
        for part, o in PT.motor(k).items():
            o.data.transform(Matrix.Translation((-c[0], -c[1], 0)))
            put(o, f'Motor_{k}_{part.capitalize()}', g)
        ms = L.join(PT.motor_screws(k), f'Screws_Motor_{k}')
        put(ms, f'Screws_Motor_{k}', screws)
        p = PT.propeller(PT.SPIN[k])
        put(p, 'Propeller_' + k, root)
        p.location = (c[0], c[1], PT.HUB_Z0)
        p['spin'] = PT.SPIN[k]
        pb = PT.propeller(PT.SPIN[k], broken=[0.45, 0.0, None])
        put(pb, 'Propeller_' + k + '_Broken', p)
        pb.hide_render = True
        pb.hide_viewport = True
        wires, shrink = PT.motor_wires(k)
        put(L.join(wires, 'w'), 'Wires_' + k, wiring)
        put(shrink, 'Wires_' + k + '_Shrink', wiring)
    print('Antrieb', round(time.time() - t0, 1))

    # ---- Flugsteuerung, Gummituellen, Schrauben, Stecker
    fc = group('FlightController', root)
    for part, o in PT.flight_controller().items():
        put(o, 'FC_' + part.capitalize(), fc)
    gro, scr = PT.grommets_and_screws()
    put(L.join(gro, 'g'), 'FC_Grommets', fc)
    put(L.join(scr, 's'), 'Screws_FC', screws)
    con = group('Connectors', root)
    put(L.join(PT.jst_connectors(), 'j'), 'JST_Motor', con)

    # ---- Kamera (Drehpunkt Linse) und Kanzel
    T = PT.cam_matrix()
    cam = group('Camera', root)
    cam.matrix_world = T
    for part, o in PT.camera().items():
        put(o, 'Camera_' + part.capitalize(), cam)
    fpv = group('FPV_Camera', root)
    fpv.matrix_world = T
    cp = PT.canopy()
    PT.finish_canopy(cp, voxel=0.08 if fast else 0.04, target=60_000 if fast else 240_000)
    put(cp, 'Canopy', root)
    print('Kanzel', L.ntris(cp), round(time.time() - t0, 1))

    # ---- Antennen, Kabel
    ant = group('Antennas', root)
    for part, o in PT.antennas().items():
        put(o, 'Antenna_' + part.upper() if len(part) <= 3 else 'Antenna_' + part.capitalize(), ant)
    put(L.join(PT.camera_cable(), 'c'), 'Camera_Cable', wiring)

    # ---- Akku
    bat = group('Battery', root)
    for part, o in PT.battery().items():
        if part in ('leads', 'shrink'):
            put(o, 'Power_' + part.capitalize(), wiring)
        elif part == 'socket':
            put(o, 'BT20_Socket', con)
        elif part == 'loop':
            put(o, 'Battery_PullLoop', bat)
        else:
            put(o, 'Battery_' + part.capitalize(), bat)

    # ---- Kollider (nur Referenz; das Spiel nutzt seinen Box-Kollider): Koerper und vier Ringe, sehr grob
    col = group('Colliders', root)
    body = L.box('Collider_Body', (26.0, 64.0, 24.0), (0, 0, 9.0), M['A65_Collider'])
    put(body, 'Collider_Body', col)
    for k in KEYS:
        sx, sy = FR.MOTORS[k]
        r = L.cyl('Collider_Ring_' + k, FR.RING_OUT, FR.RING_H + 2.6, (sx * FR.MX, sy * FR.MX, (FR.RING_Z0 + FR.RING_H) / 2), n=12,
                  mat=M['A65_Collider'])
        put(r, 'Collider_Ring_' + k, col)
    for o in col.children:
        o.hide_render = True
        o.display_type = 'WIRE'

    for o in root.children_recursive:
        if o.type == 'MESH':
            o.data.validate(clean_customdata=False)
    to_meters(root)
    print('fertig', round(time.time() - t0, 1), 's')
    return root


def stats(root):
    n = 0
    for o in root.children_recursive:
        if o.type == 'MESH' and not o.name.startswith('Collider') and 'Broken' not in o.name:
            n += L.ntris(o)
    return n


if __name__ == '__main__':
    fast = bool(arg('--fast', False))
    out = arg('--out', os.path.join(HERE, 'out', 'air65ii_master.blend'))
    root = build(fast)
    print('Dreiecke Master:', stats(root))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    if not fast:
        bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print('gespeichert', out, os.path.getsize(out) // 1024, 'KB')
