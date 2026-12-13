"""Kontrollansichten des Masters rendern (Cycles CPU, Studiolicht, neutraler Hintergrund).

python render_views.py <master.blend> <ausgabeordner> [--views iso,vorn,...] [--samples 64] [--w 1200] [--h 900] [--jpg]
Ansichten: vorn, hinten, links, rechts, oben, unten, iso, iso_hinten, explosion, makro_motor, makro_elektronik, makro_kamera,
           nutzer1, nutzer2, nutzer3 (Kamera wie die Nutzerbilder, aus cams.json von compare.py).
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import a65render as R  # noqa: E402

C = (0.0, 0.0, 0.016)        # Bildmitte: halbe Hoehe inklusive Antenne
VIEWS = {
    'vorn': dict(loc=(0, 0.42, 0.02), fov=19),
    'hinten': dict(loc=(0, -0.42, 0.02), fov=19),
    'links': dict(loc=(-0.42, 0, 0.02), fov=19),
    'rechts': dict(loc=(0.42, 0, 0.02), fov=19),
    'oben': dict(loc=(0, 0.0005, 0.45), fov=17),
    'unten': dict(loc=(0, 0.0005, -0.45), fov=17, bg_dark=False),
    'iso': dict(loc=(-0.22, 0.22, 0.24), fov=18),
    'iso_hinten': dict(loc=(0.24, -0.22, 0.20), fov=18),
    'explosion': dict(loc=(-0.26, 0.26, 0.24), fov=24, explode=True),
    'makro_motor': dict(loc=(0.050, 0.008, 0.040), target=(0.023, -0.023, 0.006), fov=22),
    'makro_elektronik': dict(loc=(0.050, -0.055, 0.075), target=(0.0, -0.002, 0.006), fov=24),
    'makro_kamera': dict(loc=(-0.032, 0.078, 0.052), target=(0.0, 0.010, 0.022), fov=24),
}

EXPLODE = {'Canopy': (0, 0, 0.020), 'Camera': (0, 0.012, 0.030), 'FlightController': (0, 0, 0.010), 'Battery': (0, 0, -0.022),
           'Antennas': (0, 0, 0.034), 'Screws': (0, 0, 0.026), 'Connectors': (0, 0, -0.004), 'Wiring': (0, 0, -0.008)}


def explode(on):
    root = bpy.data.objects['Air65II']
    for o in root.children:
        base = o.get('_base')
        if base is None:
            o['_base'] = list(o.location)
            base = o['_base']
        off = Vector((0, 0, 0))
        if on:
            if o.name.startswith('Propeller_'):
                off = Vector((0, 0, 0.016))
            elif o.name.startswith('Motor_'):
                off = Vector((0, 0, 0.006))
            else:
                off = Vector(EXPLODE.get(o.name, (0, 0, 0)))
        o.location = Vector(base) + off


def set_user_cam(spec):
    """Kamera aus compare.py: Position C (m), Rotation (Welt->Kamera, Zeilen = Kameraachsen), Brennweite in px, Bildgroesse."""
    sc = bpy.context.scene
    co = bpy.data.objects.get('Cam') or R.camera((0, 0, 1))
    Rm = Matrix(spec['R'])        # Zeilen: x rechts, y oben, z nach hinten (Blender-Kamera)
    M = Rm.transposed().to_4x4()
    M.translation = Vector(spec['C'])
    co.matrix_world = M
    cd = co.data
    cd.type = 'PERSP'
    cd.sensor_fit = 'HORIZONTAL'
    cd.sensor_width = 36.0
    cd.lens = spec['f'] / spec['w'] * 36.0
    cd.shift_x = -(spec['cx'] - spec['w'] / 2) / spec['w']
    cd.shift_y = (spec['cy'] - spec['h'] / 2) / spec['w']
    sc.camera = co
    return spec['w'], spec['h']


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    src, outdir = a[0], a[1]
    opts = {a[i]: a[i + 1] for i in range(2, len(a) - 1) if a[i].startswith('--')}
    views = opts.get('--views', ','.join(VIEWS)).split(',')
    samples = int(opts.get('--samples', 64))
    W, H = int(opts.get('--w', 1200)), int(opts.get('--h', 900))
    jpg = '--jpg' in a
    bpy.ops.wm.open_mainfile(filepath=src)
    os.makedirs(outdir, exist_ok=True)
    cams = {}
    cj = opts.get('--cams', os.path.join(os.path.dirname(os.path.abspath(src)), 'cams.json'))
    if os.path.exists(cj):
        cams = json.load(open(cj))
    for vname in views:
        explode(False)
        if vname.startswith('nutzer'):
            if vname not in cams:
                print('keine Kamera fuer', vname)
                continue
            R.studio(strength=1.0)
            w, h = set_user_cam(cams[vname])
            # Akku nur bei Bild 3 (Bild 1 und 2 zeigen die Drohne ohne Akku bzw. von oben)
            for o in bpy.data.objects['Battery'].children_recursive:
                o.hide_render = (vname == 'nutzer1' and o.name.startswith('Battery_')) or o.name.endswith('Broken')
            R.render(os.path.join(outdir, vname + ('.jpg' if jpg else '.png')), int(w), int(h), samples, fmt='JPEG' if jpg else 'PNG')
            for o in bpy.data.objects['Battery'].children_recursive:
                o.hide_render = False
            continue
        v = VIEWS[vname]
        R.studio(strength=1.0)
        explode(bool(v.get('explode')))
        R.camera(v['loc'], v.get('target', C), fov_deg=v['fov'])
        R.render(os.path.join(outdir, vname + ('.jpg' if jpg else '.png')), W, H, samples, fmt='JPEG' if jpg else 'PNG')
    explode(False)


if __name__ == '__main__':
    main()
