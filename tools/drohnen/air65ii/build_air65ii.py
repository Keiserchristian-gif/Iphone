"""BETAFPV Air65 II Freestyle: High-Poly-Master in Blender bauen.

Aufruf (bpy als Python-Modul):   python build_air65ii.py [--out out/air65ii_master.blend] [--parts frame,motors,...]
Aufruf (Blender):                 blender -b -P build_air65ii.py -- [--out ...]
Braucht: bpy 5.x, numpy, shapely, Pillow (Texturen: make_textures.py vorher).
Masse: a65dims.py; Herkunft und Unsicherheit: docs/drohnen/AIR65_MODELL.md.
Einheit beim Bauen: 1 Blender-Einheit = 1 mm; die gespeicherte Datei ist in Metern (to_meters()).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from shapely.geometry import Point, Polygon, LineString  # noqa: E402
from shapely.ops import unary_union  # noqa: E402

import a65lib as L  # noqa: E402
from a65dims import v  # noqa: E402

TEX = os.path.join(HERE, 'out', 'textures')
MOTORS = {'FL': (-1, 1), 'FR': (1, 1), 'RL': (-1, -1), 'RR': (1, -1)}
# Drehrichtung (von oben): BETAFPV liefert die Whoops mit "Props out": vorn links CCW, vorn rechts CW, hinten links CW, hinten rechts CCW
SPIN = {'FL': 'CCW', 'FR': 'CW', 'RL': 'CW', 'RR': 'CCW'}
MX = v('motor_xy')


# ------------------------------------------------------------------ Materialien (PBR, Principled BSDF)

MATS = {}


def _img(name):
    p = os.path.join(TEX, name)
    if not os.path.exists(p):
        return None
    img = bpy.data.images.load(p, check_existing=True)
    return img


def mat(name, color, rough=0.5, metal=0.0, alpha=1.0, transmission=0.0, ior=1.45, coat=0.0, sss=0.0,
        tex=None, tex_mr=None, tex_n=None, aniso=0.0, emission=None, spec=0.5, thin_alpha=False):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*color, 1.0)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    b.inputs['IOR'].default_value = ior
    b.inputs['Alpha'].default_value = alpha
    b.inputs['Transmission Weight'].default_value = transmission
    b.inputs['Coat Weight'].default_value = coat
    b.inputs['Anisotropic'].default_value = aniso
    b.inputs['Specular IOR Level'].default_value = spec
    if sss > 0:
        b.inputs['Subsurface Weight'].default_value = sss
        b.inputs['Subsurface Radius'].default_value = (0.6, 0.8, 1.0)
        b.inputs['Subsurface Scale'].default_value = 0.6
    uv = None
    if tex or tex_mr or tex_n:
        uv = nt.nodes.new('ShaderNodeTexCoord')
    if tex:
        img = _img(tex)
        if img is not None:
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = img
            t.interpolation = 'Cubic'
            nt.links.new(uv.outputs['UV'], t.inputs['Vector'])
            nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
            if img.depth == 32 or img.channels == 4:
                nt.links.new(t.outputs['Alpha'], b.inputs['Alpha'])
    if tex_mr:
        img = _img(tex_mr)
        if img is not None:
            img.colorspace_settings.name = 'Non-Color'
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = img
            nt.links.new(uv.outputs['UV'], t.inputs['Vector'])
            sep = nt.nodes.new('ShaderNodeSeparateColor')
            nt.links.new(t.outputs['Color'], sep.inputs['Color'])
            nt.links.new(sep.outputs['Red'], b.inputs['Metallic'])
            nt.links.new(sep.outputs['Green'], b.inputs['Roughness'])
    if tex_n:
        img = _img(tex_n)
        if img is not None:
            img.colorspace_settings.name = 'Non-Color'
            t = nt.nodes.new('ShaderNodeTexImage')
            t.image = img
            nt.links.new(uv.outputs['UV'], t.inputs['Vector'])
            nm = nt.nodes.new('ShaderNodeNormalMap')
            nm.inputs['Strength'].default_value = 0.6
            nt.links.new(t.outputs['Color'], nm.inputs['Color'])
            nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    if emission is not None:
        b.inputs['Emission Color'].default_value = (*emission, 1.0)
        b.inputs['Emission Strength'].default_value = 1.0
    if alpha < 1.0 or transmission > 0:
        m.surface_render_method = 'BLENDED' if alpha < 1.0 else 'DITHERED'
    m['unity'] = dict(color=list(color), rough=rough, metal=metal, alpha=alpha, transmission=transmission)
    MATS[name] = m
    return m


def make_materials():
    # halbtransparenter hellblauer PP-Kunststoff (Rahmen): diffus, etwas Licht geht durch
    mat('Air65_FrameBlue', (0.36, 0.62, 0.86), rough=0.42, transmission=0.55, sss=0.25, ior=1.49, alpha=1.0)
    # milchig-weisser Kanzelkunststoff
    mat('Air65_CanopyWhite', (0.86, 0.87, 0.88), rough=0.48, transmission=0.35, sss=0.4, ior=1.5)
    # klarer Propellerkunststoff (PC), leicht grau
    mat('Air65_PropClear', (0.90, 0.92, 0.94), rough=0.18, transmission=0.92, ior=1.52, alpha=1.0)
    mat('Air65_AluBrushed', (0.86, 0.87, 0.89), rough=0.22, metal=1.0, aniso=0.6, tex='motor_bell_albedo.png', tex_mr='motor_bell_mr.png')
    mat('Air65_AluPlain', (0.80, 0.81, 0.83), rough=0.28, metal=1.0, aniso=0.5)
    mat('Air65_BlueAnodized', (0.10, 0.55, 0.85), rough=0.24, metal=1.0)
    mat('Air65_Steel', (0.70, 0.71, 0.73), rough=0.18, metal=1.0)
    mat('Air65_BlackOxide', (0.035, 0.035, 0.04), rough=0.35, metal=0.9)
    mat('Air65_Copper', (0.90, 0.48, 0.26), rough=0.28, metal=1.0)
    mat('Air65_Gold', (1.00, 0.76, 0.33), rough=0.22, metal=1.0)
    mat('Air65_Solder', (0.78, 0.79, 0.80), rough=0.16, metal=1.0)
    mat('Air65_RubberBlack', (0.025, 0.025, 0.028), rough=0.72)
    mat('Air65_PlasticBlack', (0.03, 0.03, 0.033), rough=0.45)
    mat('Air65_WireBlack', (0.03, 0.03, 0.032), rough=0.38, coat=0.3)
    mat('Air65_WireRed', (0.62, 0.03, 0.03), rough=0.35, coat=0.3)
    mat('Air65_WireYellow', (0.85, 0.65, 0.05), rough=0.35, coat=0.3)
    mat('Air65_PlasticWhite', (0.90, 0.90, 0.88), rough=0.45, sss=0.15)
    mat('Air65_PCB', (0.02, 0.02, 0.022), rough=0.35, tex='pcb_albedo.png', tex_mr='pcb_mr.png')
    mat('Air65_PCBEdge', (0.33, 0.33, 0.12), rough=0.5)
    mat('Air65_CamPCB', (0.02, 0.02, 0.022), rough=0.35, tex='campcb_albedo.png', tex_mr='campcb_mr.png')
    mat('Air65_Chip', (0.025, 0.025, 0.028), rough=0.32)
    mat('Air65_Cap', (0.55, 0.42, 0.28), rough=0.5)
    mat('Air65_Glass', (0.75, 0.80, 0.95), rough=0.02, transmission=1.0, ior=1.52, coat=1.0)
    mat('Air65_LensCoat', (0.05, 0.06, 0.12), rough=0.05, metal=0.0, coat=1.0)
    mat('Air65_BatteryWrap', (0.5, 0.8, 0.2), rough=0.32, coat=0.4, tex='battery_albedo.png', tex_n='battery_normal.png')
    mat('Air65_Heatshrink', (0.03, 0.03, 0.032), rough=0.55)
    mat('Air65_BlueSilicone', (0.10, 0.30, 0.85), rough=0.5)
    return MATS


M = MATS


# ------------------------------------------------------------------ kleine Formhelfer

def disc_poly(c, r, n=96):
    return Point(c).buffer(r, quad_segs=max(8, n // 4))


def fillet(g, r):
    """Hohlkehlen (konkave Ecken) mit Radius r und runde Aussenecken."""
    return g.buffer(r, quad_segs=24).buffer(-2 * r, quad_segs=24).buffer(r, quad_segs=24)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rot2(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s], [s, c]])


def mirror_angle(theta, sx, sy):
    """Winkel (Grad) des vorderen linken Rings auf die anderen Ecken gespiegelt."""
    x, y = math.cos(math.radians(theta)), math.sin(math.radians(theta))
    x *= -sx
    y *= sy
    return math.degrees(math.atan2(y, x))


# ================================================================== RAHMEN

RING_OUT = v('ring_od') / 2          # 18.2
RING_H = v('ring_h')
RING_Z0 = v('ring_z0')
CZ = 2.6               # Hoehe der Mittelstreben (Dome, Seitenbruecken)
FOOT_Z = -1.8          # Unterkante der Fuesse unter den Ringen
RING_IN_LO = RING_OUT - v('ring_wall')   # 17.2
RING_IN_HI = RING_OUT - v('ring_lip')    # 16.65
FC_Z = v('fc_z')
BAY_Z = -3.2           # Unterkante Akkuschacht und Fuesse
STRAP_T = 0.9


def ring_profile():
    """Querschnitt der Ringwand (r, z): aussen senkrecht, innen oben verdickt (Lippe), alle Kanten gerundet."""
    poly = Polygon([(RING_IN_LO, 0.0), (RING_OUT, 0.0), (RING_OUT, RING_H), (RING_IN_HI, RING_H),
                    (RING_IN_HI, RING_H - 0.9), (RING_IN_LO, RING_H - 2.4)])
    poly = poly.buffer(-0.28, quad_segs=16, join_style=1).buffer(0.28, quad_segs=16, join_style=1)
    pts = np.asarray(poly.exterior.coords)[:-1]
    # gleichmaessig 48 Punkte
    seg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.vstack([pts, pts[:1]]), axis=0), axis=1))]
    s = np.linspace(0, seg[-1], 64, endpoint=False)
    closed = np.vstack([pts, pts[:1]])
    return np.stack([np.interp(s, seg, closed[:, 0]), np.interp(s, seg, closed[:, 1])], 1)


SPOKES_FL = [(117.6, 87.7), (117.6, 147.6), (-2.4, -14.6), (-122.0, -110.3)]   # (Lappen, Ende am Ring) in Grad
LOBES_FL = [117.6, -2.4, -122.0]


def build_ring(key, parts):
    sx, sy = MOTORS[key]
    c = np.array([sx * MX, sy * MX])
    prof = ring_profile()
    o = L.lathe('ring_' + key, np.vstack([prof, prof[:1]]), n=256, mat=M['Air65_FrameBlue'], center=(c[0], c[1], RING_Z0))
    parts.append(o)
    # Motorhalter: drei Lappen mit Schraubenloechern, Mittelloch
    lobes = [mirror_angle(a, sx, sy) for a in LOBES_FL]
    g = disc_poly(c, 3.1)
    for a in lobes:
        p = c + 3.25 * np.array([math.cos(math.radians(a)), math.sin(math.radians(a))])
        g = g.union(disc_poly(p, 1.6))
    g = fillet(g, 0.7)
    for a in lobes:
        p = c + 3.25 * np.array([math.cos(math.radians(a)), math.sin(math.radians(a))])
        g = g.difference(disc_poly(p, 0.78))
    g = g.difference(disc_poly(c, v('mount_center_hole') / 2))
    parts.append(L.extrude2d('mount_' + key, L.shape_polys(g), 0.0, v('mount_t'), bevel=0.3, mat=M['Air65_FrameBlue']))
    # vier Speichen: vom Lappen flach nach aussen, kurz vor dem Ring steil nach oben bis unter die Lippe
    for la, ea in SPOKES_FL:
        la, ea = mirror_angle(la, sx, sy), mirror_angle(ea, sx, sy)
        p0 = c + 3.6 * np.array([math.cos(math.radians(la)), math.sin(math.radians(la))])
        p1 = c + (RING_IN_LO + 0.25) * np.array([math.cos(math.radians(ea)), math.sin(math.radians(ea))])
        n = 40
        t = np.linspace(0, 1, n)
        xy = p0[None] + (p1 - p0)[None] * t[:, None]
        r = np.linalg.norm(xy - c[None], axis=1)
        u = np.clip((r - 4.0) / (RING_IN_LO - 4.0), 0, 1)
        z = 0.6 + (RING_Z0 + RING_H - 1.3 - 0.6) * u ** 2.2
        path = np.c_[xy, z]
        w = 1.35 - 0.4 * t
        h = 1.3 - 0.3 * t
        prof = L.rrect2(1.0, 1.0, 0.45, 5)
        parts.append(L.sweep('spoke_' + key, path, prof, up=(0, 0, 1), scale=np.c_[w, h], mat=M['Air65_FrameBlue'], caps='round'))
    # zwei Fuesse unter dem Ring (aussen, +-40 Grad zur Diagonale), leicht nach aussen gestellt
    diag = math.degrees(math.atan2(sy, sx))
    for da in (-40.0, 40.0):
        a = math.radians(diag + da)
        rdir = np.array([math.cos(a), math.sin(a), 0.0])
        tang = np.array([-math.sin(a), math.cos(a), 0.0])
        base = np.array([c[0], c[1], 0.0]) + rdir * (RING_OUT - 0.5)
        path = [base + np.array([0, 0, RING_Z0 + 1.2]), base + np.array([0, 0, RING_Z0 - 1.2]) + rdir * 0.25, base + np.array([0, 0, FOOT_Z + 0.35]) + rdir * 0.9]
        path = L.catmull(path, 10)
        k = len(path)
        sc = np.c_[np.linspace(1.0, 0.72, k), np.ones(k)]
        prof = L.rrect2(2.6, 0.85, 0.38, 5)
        parts.append(L.sweep('foot_' + key, path, prof, up=rdir, scale=sc, mat=M['Air65_FrameBlue'], caps='round'))
    return c


def bar(name, p0, p1, w, h, parts, mat=None, up=(0, 0, 1)):
    path = L.resample(np.array([p0, p1], float), 0.4)
    parts.append(L.sweep(name, path, L.rrect2(w, h, min(w, h) * 0.42, 5), up=up, mat=mat or M['Air65_FrameBlue'], caps='round'))


def build_frame(root):
    parts = []
    for k in MOTORS:
        build_ring(k, parts)
    blue = M['Air65_FrameBlue']
    br = v('boss_r')
    # vorn und hinten: Querstrebe mit Platinendom, aussen eine zweite Strebe mit der schraegen Nase
    for sy in (1, -1):
        bar('boss_bar', (-6.4, sy * br, CZ), (6.4, sy * br, CZ), 1.3, 1.4, parts)
        bar('outer_bar', (-5.2, sy * 25.5, CZ), (5.2, sy * 25.5, CZ), 1.0, 1.2, parts)
        g = Polygon([(-4.0, sy * 25.2), (4.0, sy * 25.2), (0.0, sy * v('nose_tip'))])
        g = g.buffer(0.6, quad_segs=12, join_style=1)
        nose = L.extrude2d('nose', L.shape_polys(g), -0.45, 0.45, bevel=0.3, mat=blue)
        # um die Querachse kippen: die Nase zeigt schraeg nach unten (Kufe)
        L.place(nose, (0, 0, 0))
        nose.data.transform(Matrix.Translation((0, -sy * 25.5, -0.0)))
        nose.data.transform(Matrix.Rotation(math.radians(sy * 38.0), 4, 'X'))
        nose.data.transform(Matrix.Translation((0, sy * 25.5, CZ - 0.25)))
        parts.append(nose)
    # Platinendome (4, auf den Achsen) mit Zapfen
    for (x, y) in ((0, br), (0, -br), (br, 0), (-br, 0)):
        parts.append(L.cyl('boss', v('boss_d') / 2, 1.6, (x, y, CZ), n=64, bev=0.35, mat=blue))
        pt = FC_Z + 1.6
        parts.append(L.lathe('post', [(0, CZ + 0.7), (0.80, CZ + 0.7), (0.78, pt - 1.0), (0.6, pt - 0.3), (0.35, pt - 0.05), (0, pt)], n=48, mat=blue))
        parts[-1].data.transform(Matrix.Translation((x, y, 0)))
    # Seitenbruecken links/rechts: gerade Strebe mit Dom und aussen ein flacher Bogen
    for sx in (1, -1):
        bar('side_bar', (sx * 17.9, -6.2, CZ), (sx * 17.9, 6.2, CZ), 1.2, 1.4, parts)
        # Bogen: Kreis durch (sx*30, 0) und die beiden Ringpunkte
        pts = []
        for t in np.linspace(-1, 1, 41):
            y = 6.6 * t
            x = sx * (v('side_arc_x') - 0.45 - 1.9 * t * t)
            pts.append((x, y, RING_Z0 + 0.6))
        prof = L.rrect2(0.9, 2.8, 0.4, 5)
        parts.append(L.sweep('side_arc', np.array(pts), prof, up=(0, 0, 1), mat=blue, caps='round'))
    # Akkuschacht: zwei Seitenschienen (vom Dom-Niveau in S-Kurven nach unten) und zwei Baender unten
    hw = v('bay_w') / 2 - 0.4
    for sx in (1, -1):
        k = [(sx * hw, br + 0.2, CZ), (sx * hw, 15.5, CZ - 0.3), (sx * (hw + 0.5), 12.8, -0.9), (sx * (hw + 0.15), 10.8, BAY_Z + 0.5),
             (sx * hw, 7.0, BAY_Z + 0.5), (sx * hw, -7.0, BAY_Z + 0.5), (sx * (hw + 0.15), -10.8, BAY_Z + 0.5), (sx * (hw + 0.5), -12.8, -0.9),
             (sx * hw, -15.5, CZ - 0.3), (sx * hw, -br - 0.2, CZ)]
        path = L.resample(L.catmull(k, 16), 0.25)
        parts.append(L.sweep('rail', path, L.rrect2(0.85, 1.6, 0.38, 5), up=(0, 0, 1), mat=blue, caps='round'))
    for sy in (1, -1):
        bar('strap', (-hw - 0.3, sy * v('strap_y'), BAY_Z + STRAP_T / 2), (hw + 0.3, sy * v('strap_y'), BAY_Z + STRAP_T / 2), v('strap_w'), STRAP_T, parts, up=(0, 0, 1))
    frame = L.join(parts, 'Frame_raw')
    return frame


def finish_frame(frame, voxel=0.045):
    """Alle Teile zu einem Spritzteil verschmelzen (Voxel), glaetten, auf Master-Dichte reduzieren."""
    L.remesh(frame, voxel, smooth_iter=6, smooth_factor=0.5)
    L.decimate(frame, target=600_000)
    L.smooth_by_angle(frame, 180)
    L.set_mat(frame, M['Air65_FrameBlue'])
    return frame


if __name__ == '__main__':
    L.reset_scene()
    make_materials()
    f = build_frame(None)
    finish_frame(f)
    print('frame tris', L.ntris(f))
    bpy.ops.wm.save_as_mainfile(filepath='/tmp/claude-0/s/724276479117/scratchpad/a65/frame_test.blend')
