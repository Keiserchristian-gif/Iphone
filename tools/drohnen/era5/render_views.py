"""Kontrollansichten des Mastermodells (Cycles CPU). Ausgabe out/views/*.jpg (beste Ansichten werden eingecheckt, < 1 MB).

Aufruf:  python render_views.py out/era5meps_master.blend [--only a,b] [--samples 64] [--w 1600]
Ansichten (Nutzervorgabe Abschnitt 15): front back left right top bottom iso exploded motor_macro bell_top motor_bottom
windings carbon_macro camera_macro flight_low flight_mid flight_high nobattery night
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import e5render as R  # noqa: E402

OUT = os.path.join(HERE, 'out', 'views')


def arg(name, default=None):
    a = sys.argv
    return a[a.index(name) + 1] if name in a else default


def objs_under(name):
    o = bpy.data.objects.get(name)
    return [o] + list(o.children_recursive) if o else []


def set_hidden(names_keep=None, hide=()):
    """names_keep: nur diese Teilbaeume sichtbar (None = alle); hide: Teilbaeume ausblenden."""
    vis = {}
    for o in bpy.data.objects:
        vis[o.name] = o.hide_render
    if names_keep is not None:
        keep = set()
        for n in names_keep:
            keep |= {o.name for o in objs_under(n)}
        for o in bpy.data.objects:
            if o.type in ('MESH', 'CURVE') and o.name not in keep:
                o.hide_render = True
    for n in hide:
        for o in objs_under(n):
            o.hide_render = True
    return vis


def restore(vis):
    for o in bpy.data.objects:
        if o.name in vis:
            o.hide_render = vis[o.name]


def spin_blur(rpm, shutter_s=1 / 120):
    """Echte Bewegungsunschaerfe der Propeller (Cycles): Drehung waehrend der Belichtung = rpm/60 * 360 * Zeit."""
    sc = bpy.context.scene
    sc.render.use_motion_blur = rpm > 0
    sc.render.motion_blur_shutter = 1.0
    sc.render.fps = 30
    deg = rpm / 60.0 * 360.0 * shutter_s
    for k, sgn in (('FL', -1), ('FR', 1), ('RL', 1), ('RR', -1)):
        p = bpy.data.objects.get('Propeller_' + k)
        if p is None:
            continue
        p.animation_data_clear()
        base = p.rotation_euler.z
        p.rotation_euler.z = base
        p.keyframe_insert('rotation_euler', index=2, frame=1)
        p.rotation_euler.z = base + sgn * math.radians(deg)
        p.keyframe_insert('rotation_euler', index=2, frame=2)
        p.rotation_euler.z = base
    sc.frame_set(1)


def explode(on):
    """Explosionsansicht: Baugruppen entlang Z (und Motoren/Propeller nach aussen) versetzt."""
    off = {'Carbon_TopPlate': 70, 'LiPo_Pad': 70, 'Battery': 120, 'Battery_Straps': 120, 'FlightController': 38, 'ESC': 22,
           'Receiver': 60, 'DJI_O4_AirUnit': 40, 'Antennas': 60, 'Camera_Cage': 16, 'FPV_Camera_Pivot': 45, 'Carbon_BottomPlate_Rear': 10,
           'Carbon_BottomPlate_Front': -25, 'Motor_Protectors': -40, 'Hardware': 0}
    for n, dz in off.items():
        o = bpy.data.objects.get(n)
        if o is None:
            continue
        if on:
            o['z0'] = o.location.z
            o.location.z += dz
        elif 'z0' in o:
            o.location.z = o['z0']
    for k in ('FL', 'FR', 'RL', 'RR'):
        for n, dz in (('MEPS_SZ2207_' + k, 18), ('Propeller_' + k, 52)):
            o = bpy.data.objects.get(n)
            if o is None:
                continue
            if on:
                o['z0'] = o.location.z
                o.location.z += dz
            elif 'z0' in o:
                o.location.z = o['z0']
        b = bpy.data.objects.get('Motor_Bell_' + k)
        if b is not None:
            if on:
                b['z0'] = b.location.z
                b.location.z += 26
            elif 'z0' in b:
                b.location.z = b['z0']


def to_jpg(png, jpg):
    from PIL import Image
    im = Image.open(png).convert('RGB')
    q = 90
    while True:
        im.save(jpg, quality=q, optimize=True)
        if os.path.getsize(jpg) < 950_000 or q < 60:
            break
        q -= 8
    os.remove(png)


def main():
    blend = [a for a in sys.argv[1:] if a.endswith('.blend')][0]
    bpy.ops.wm.open_mainfile(filepath=blend)
    os.makedirs(OUT, exist_ok=True)
    only = arg('--only', None)
    only = set(only.split(',')) if only else None
    S = int(arg('--samples', '64'))
    W = int(arg('--w', '1600'))
    H = int(W * 0.75)
    T = (0, -4, 30)
    D = 620
    views = {
        'front': dict(loc=(0, D, 34), tgt=(0, 0, 30), lens=70),
        'back': dict(loc=(0, -D, 40), tgt=(0, 0, 30), lens=70),
        'left': dict(loc=(-D, -4, 34), tgt=(0, -4, 30), lens=70),
        'right': dict(loc=(D, -4, 34), tgt=(0, -4, 30), lens=70),
        'top': dict(loc=(0, -4, D + 30), tgt=(0, -4, 30), lens=70, up='Y'),
        'bottom': dict(loc=(0, -4, -D), tgt=(0, -4, 30), lens=70, up='Y'),
        'iso': dict(loc=(330, 420, 300), tgt=(0, -6, 28), lens=60),
        'iso_back': dict(loc=(-330, -430, 260), tgt=(0, -6, 28), lens=60),
        'exploded': dict(loc=(420, 520, 420), tgt=(0, -6, 60), lens=50, explode=True),
        'motor_macro': dict(loc=(150, 150, 70), tgt=(77, 81.5, 22), lens=100, hide=['Propeller_FR']),
        'bell_top': dict(loc=(77, 81.5, 150), tgt=(77, 81.5, 25), lens=100, up='Y', keep=['MEPS_SZ2207_FR'], hide=[]),
        'motor_bottom': dict(loc=(118, 60, -40), tgt=(77, 81.5, 14), lens=100, keep=['MEPS_SZ2207_FR']),
        'windings': dict(loc=(110, 120, 45), tgt=(77, 81.5, 15), lens=120, keep=['MEPS_SZ2207_FR'], hide=['Motor_Bell_FR']),
        'carbon_macro': dict(loc=(-96, -10, 40), tgt=(-50, -50, 6.5), lens=85),
        'camera_macro': dict(loc=(46, 150, 40), tgt=(0, 66, 18), lens=85),
        'flight_low': dict(loc=(330, 420, 300), tgt=(0, -6, 28), lens=60, rpm=3000),
        'flight_mid': dict(loc=(330, 420, 300), tgt=(0, -6, 28), lens=60, rpm=12000),
        'flight_high': dict(loc=(330, 420, 300), tgt=(0, -6, 28), lens=60, rpm=26000),
        'nobattery': dict(loc=(330, 420, 300), tgt=(0, -6, 28), lens=60, hide=['Battery', 'Battery_Straps']),
    }
    for name, v in views.items():
        if only and name not in only:
            continue
        # FR-Motor sitzt bei (77, 81.5); die Kamera-Ziele oben sind daran ausgerichtet
        R.studio(scale=900 if 'macro' not in name and v.get('keep') is None else 260, target=v['tgt'])
        vis = set_hidden(v.get('keep'), v.get('hide', ()))
        if v.get('explode'):
            explode(True)
        spin_blur(v.get('rpm', 0))
        R.camera(v['loc'], v['tgt'], lens=v['lens'], up=v.get('up'))
        png = os.path.join(OUT, name + '.png')
        R.render(png, W, H, samples=S)
        if v.get('explode'):
            explode(False)
        restore(vis)
        to_jpg(png, os.path.join(OUT, name + '.jpg'))
        print('Ansicht', name)


if __name__ == '__main__':
    main()
