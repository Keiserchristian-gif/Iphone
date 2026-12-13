"""Rahmen Air65 II (Spritzteil, hellblau, leicht durchscheinend).

Alle Teile werden zuerst als glatte Einzelformen gebaut (Drehkoerper mit 256 Segmenten, Sweeps mit gerundeten Profilen,
extrudierte Umrisse mit Hohlkehlen) und dann per Voxel-Remesh zu einem Stueck verschmolzen: Uebergaenge werden organisch
(Hohlkehlen wie beim Spritzguss), Wandstaerken bleiben gleichmaessig. Danach geglaettet und auf Master-Dichte reduziert.
"""
import math

import numpy as np
from mathutils import Matrix
from shapely.geometry import Point, Polygon

import a65lib as L
from a65dims import v
from a65mats import MATS as M

MOTORS = {'FL': (-1, 1), 'FR': (1, 1), 'RL': (-1, -1), 'RR': (1, -1)}
MX = v('motor_xy')
RING_OUT = v('ring_od') / 2
RING_H = v('ring_h')
RING_Z0 = v('ring_z0')
RING_IN_LO = RING_OUT - v('ring_wall')
RING_IN_HI = RING_OUT - v('ring_lip')
FC_Z = v('fc_z')
CZ = 2.6                # Hoehe der Mittelstreben (Dome, Querstreben)
BOSS_TOP = CZ + 0.8
BATT_TOP = 4.3          # Oberseite Akku (knapp unter den Bauteilen der Platinenunterseite)
BATT_BOT = BATT_TOP - v('batt_t')
STRAP_T = 0.9
BAY_Z = BATT_BOT - STRAP_T   # Unterkante der Akkubaender


def disc_poly(c, r, n=96):
    return Point(c).buffer(r, quad_segs=max(8, n // 4))


def fillet(g, r):
    return g.buffer(r, quad_segs=24).buffer(-2 * r, quad_segs=24).buffer(r, quad_segs=24)


def mirror_angle(theta, sx, sy):
    """Winkel (Grad) des vorderen linken Rings auf die anderen Ecken gespiegelt."""
    x, y = math.cos(math.radians(theta)), math.sin(math.radians(theta))
    x *= -sx
    y *= sy
    return math.degrees(math.atan2(y, x))


def ring_profile():
    """Querschnitt der Ringwand (r, z): aussen senkrecht, innen oben verdickt (Lippe), alle Kanten gerundet."""
    poly = Polygon([(RING_IN_LO, 0.0), (RING_OUT, 0.0), (RING_OUT, RING_H), (RING_IN_HI, RING_H),
                    (RING_IN_HI, RING_H - 0.9), (RING_IN_LO, RING_H - 2.2)])
    poly = poly.buffer(-0.28, quad_segs=16, join_style=1).buffer(0.28, quad_segs=16, join_style=1)
    pts = np.asarray(poly.exterior.coords)[:-1]
    closed = np.vstack([pts, pts[:1]])
    seg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(closed, axis=0), axis=1))]
    s = np.linspace(0, seg[-1], 72, endpoint=False)
    return np.stack([np.interp(s, seg, closed[:, 0]), np.interp(s, seg, closed[:, 1])], 1)


# Speichen des vorderen linken Rings (Draufsicht Hersteller): (Lappen, Ende am Ring) in Grad
SPOKES_FL = [(117.6, 89.0), (117.6, 149.0), (-2.4, -15.5), (-122.0, -106.0)]
LOBES_FL = [117.6, -2.4, -122.0]
# Fuesse: zwei je Ring, aussen (Winkel relativ zur Diagonale nach aussen)
FEET_DA = (-42.0, 42.0)


def lobe_points(key):
    sx, sy = MOTORS[key]
    c = np.array([sx * MX, sy * MX])
    lobes = [mirror_angle(a, sx, sy) for a in LOBES_FL]
    return c, [c + 3.25 * np.array([math.cos(math.radians(a)), math.sin(math.radians(a))]) for a in lobes]


def build_ring(key, parts):
    sx, sy = MOTORS[key]
    blue = M['A65_FrameBlue']
    c = np.array([sx * MX, sy * MX])
    prof = ring_profile()
    parts.append(L.lathe('ring_' + key, np.vstack([prof, prof[:1]]), n=256, mat=blue, center=(c[0], c[1], RING_Z0)))
    # Motorhalter: Dreieck mit drei Lappen und Schraubenloechern, Mittelloch
    c, lps = lobe_points(key)
    g = disc_poly(c, 3.15)
    for p in lps:
        g = g.union(disc_poly(p, 1.65))
    g = fillet(g, 0.75)
    for p in lps:
        g = g.difference(disc_poly(p, 0.72))
    g = g.difference(disc_poly(c, v('mount_center_hole') / 2))
    parts.append(L.extrude2d('mount_' + key, L.shape_polys(g), 0.0, v('mount_t'), bevel=0.3, mat=blue))
    # vier Speichen: vom Lappen flach nach aussen, zum Ring hin in einem Bogen nach oben bis unter die Lippe
    for la, ea in SPOKES_FL:
        la, ea = mirror_angle(la, sx, sy), mirror_angle(ea, sx, sy)
        p0 = c + 3.5 * np.array([math.cos(math.radians(la)), math.sin(math.radians(la))])
        p1 = c + (RING_IN_LO + 0.2) * np.array([math.cos(math.radians(ea)), math.sin(math.radians(ea))])
        t = np.linspace(0, 1, 48)
        xy = p0[None] + (p1 - p0)[None] * t[:, None]
        r = np.linalg.norm(xy - c[None], axis=1)
        u = np.clip((r - 4.0) / (RING_IN_LO - 4.0), 0, 1)
        z = 0.6 + (RING_Z0 + RING_H - 1.5 - 0.6) * u ** 2.4
        path = np.c_[xy, z]
        w = 1.30 - 0.38 * t
        h = 1.15 - 0.25 * t
        parts.append(L.sweep('spoke_' + key, path, L.rrect2(1.0, 1.0, 0.45, 5), up=(0, 0, 1), scale=np.c_[w, h], mat=blue, caps='round'))
    # zwei Fuesse unter dem Ring: flache Laschen mit runder Unterkante und Loch (wirken als kleine Boegen)
    diag = math.degrees(math.atan2(sy, sx))
    for da in FEET_DA:
        a = math.radians(diag + da)
        rdir = np.array([math.cos(a), math.sin(a), 0.0])
        tang = np.array([-math.sin(a), math.cos(a), 0.0])
        fh = v('foot_h')
        tab = Polygon([(-1.9, 0.9), (1.9, 0.9), (1.9, -fh + 1.5), (-1.9, -fh + 1.5)]).union(disc_poly((0.0, -fh + 1.5), 1.9))
        tab = tab.difference(disc_poly((0.0, -fh + 1.75), 0.85)).difference(Polygon([(-0.75, -fh + 1.75), (0.75, -fh + 1.75), (0.6, -0.15), (-0.6, -0.15)]))
        tab = fillet(tab, 0.3)
        o = L.extrude2d('foot_' + key, L.shape_polys(tab), -0.45, 0.45, bevel=0.3, mat=blue)
        # lokale Achsen: x = Tangente, y = Hoehe, z = radial
        base = np.array([c[0], c[1], RING_Z0 + 0.2]) + rdir * (RING_OUT - 0.55)
        R = Matrix(((tang[0], 0.0, rdir[0], 0.0), (tang[1], 0.0, rdir[1], 0.0), (0.0, 1.0, 0.0, 0.0), (0, 0, 0, 1)))
        lean = Matrix.Rotation(math.radians(-8.0), 4, "X")  # leicht nach aussen gestellt
        o.data.transform(lean)
        o.data.transform(R)
        o.data.transform(Matrix.Translation(base))
        parts.append(o)
    return c


def bar(name, p0, p1, w, h, parts, up=(0, 0, 1)):
    path = L.resample(np.array([p0, p1], float), 0.35)
    parts.append(L.sweep(name, path, L.rrect2(w, h, min(w, h) * 0.42, 5), up=up, mat=M['A65_FrameBlue'], caps='round'))


def build_frame():
    parts = []
    for k in MOTORS:
        build_ring(k, parts)
    blue = M['A65_FrameBlue']
    br = v('boss_r')
    # vorn und hinten: Querstrebe mit Platinendom, aussen eine zweite Strebe mit der schraegen Nase (Kufe)
    for sy in (1, -1):
        bar('boss_bar', (-7.0, sy * br, CZ), (7.0, sy * br, CZ), 1.25, 1.4, parts)
        bar('outer_bar', (-5.6, sy * 25.4, CZ - 0.2), (5.6, sy * 25.4, CZ - 0.2), 1.0, 1.6, parts)
        g = Polygon([(-3.9, sy * 25.0), (3.9, sy * 25.0), (0.0, sy * v('nose_tip'))]).buffer(0.55, quad_segs=12, join_style=1)
        nose = L.extrude2d('nose', L.shape_polys(g), -0.42, 0.42, bevel=0.3, mat=blue)
        nose.data.transform(Matrix.Translation((0, -sy * 25.4, 0.0)))
        nose.data.transform(Matrix.Rotation(math.radians(sy * 42.0), 4, 'X'))
        nose.data.transform(Matrix.Translation((0, sy * 25.4, CZ - 0.6)))
        parts.append(nose)
    # Platinendome (4, auf den Achsen) mit Zapfen fuer die Gummituellen
    for (x, y) in ((0, br), (0, -br), (br, 0), (-br, 0)):
        parts.append(L.cyl('boss', v('boss_d') / 2, 1.6, (x, y, CZ), n=96, bev=0.35, mat=blue))
        pt = FC_Z + 1.3
        r = v('post_d') / 2
        parts.append(L.lathe('post', [(0, CZ + 0.6), (r, CZ + 0.6), (r * 0.97, pt - 0.9), (r * 0.8, pt - 0.25), (r * 0.45, pt - 0.03), (0, pt)], n=64, mat=blue))
        parts[-1].data.transform(Matrix.Translation((x, y, 0)))
        # Steher (Platine sitzt ~5 mm ueber dem Dom, Nutzerbild 1 und 2): kegelig bis unter die Gummituelle
        parts.append(L.lathe('standoff', [(0, CZ + 1.0), (2.0, CZ + 1.0), (1.75, CZ + 2.0), (1.45, FC_Z - 1.6), (0, FC_Z - 1.6)], n=64, mat=blue))
        parts[-1].data.transform(Matrix.Translation((x, y, 0)))
    # Seitenbruecken links/rechts: gerade Strebe mit Dom, aussen ein senkrechter Bogen (Ringabschnitt)
    for sx in (1, -1):
        bar('side_bar', (sx * br, -7.0, CZ), (sx * br, 7.0, CZ), 1.2, 1.4, parts)
        for sy in (1, -1):    # kurze Stege von der Strebe zum Bogen
            bar('side_web', (sx * br, sy * 5.9, CZ), (sx * 25.2, sy * 5.9, CZ), 0.9, 1.3, parts)
        pts = []
        for t in np.linspace(-1, 1, 61):
            y = 7.2 * t
            x = sx * (v('side_arc_x') - 0.5 - 2.3 * t * t)
            pts.append((x, y, RING_Z0 + 0.9))
        parts.append(L.sweep('side_arc', np.array(pts), L.rrect2(0.95, 2.6, 0.42, 5), up=(0, 0, 1), mat=blue, caps='round'))
    # Akkuschacht: zwei Seitenschienen (vom Dom-Niveau in S-Kurven nach unten) und zwei breite Baender unten
    hw = v('bay_w') / 2 - 0.5
    for sx in (1, -1):
        k = [(sx * hw, br - 0.4, CZ), (sx * hw, 15.6, CZ - 0.2), (sx * (hw + 0.35), 13.4, 0.2), (sx * hw, 11.6, BAY_Z + 0.55),
             (sx * hw, 7.0, BAY_Z + 0.55), (sx * hw, -7.0, BAY_Z + 0.55), (sx * hw, -11.6, BAY_Z + 0.55), (sx * (hw + 0.35), -13.4, 0.2),
             (sx * hw, -15.6, CZ - 0.2), (sx * hw, -br + 0.4, CZ)]
        path = L.resample(L.catmull(k, 16), 0.22)
        parts.append(L.sweep('rail', path, L.rrect2(0.95, 1.5, 0.4, 5), up=(0, 0, 1), mat=blue, caps='round'))
    for sy in (1, -1):
        bar('strap', (-hw - 0.2, sy * v('strap_y'), BAY_Z + STRAP_T / 2), (hw + 0.2, sy * v('strap_y'), BAY_Z + STRAP_T / 2),
            v('strap_w'), STRAP_T, parts, up=(0, 0, 1))
    return L.join(parts, 'Frame_raw')


def finish_frame(frame, voxel=0.05, target=420_000):
    """Alle Teile zu einem Spritzteil verschmelzen (Voxel), glaetten, auf Master-Dichte reduzieren."""
    L.remesh(frame, voxel, smooth_iter=5, smooth_factor=0.5)
    L.decimate(frame, target=target)
    L.smooth_by_angle(frame, 180)
    L.set_mat(frame, M['A65_FrameBlue'])
    return frame
