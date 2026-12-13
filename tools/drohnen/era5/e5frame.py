"""Rahmen itsFPV ERA 5" O4 (Compressed X, 225 mm, 6 mm Arme) als Mastermodell in mm.

Koordinaten: X rechts, Y vorn, Z oben; z = 0 Unterseite der vorderen Bodenplatte.
Lagen (Herstellerangaben Dicke, Reihenfolge laut Aufbauanleitung ERA_Assembly_Guide.pdf):
  Bodenplatte vorn 2,5 mm (T800)  z 0 .. 2,5
  Arme 6 mm (T700) + Interlock V2  z 2,5 .. 8,5
  Bodenplatte hinten 2 mm (T800)   z 8,5 .. 10,5
  4 Abstandshalter 20 mm 7075      z 10,5 .. 30,5
  Deckplatte 2 mm (T700)           z 30,5 .. 32,5, darauf Akkupad 1 mm
Umrisse der Platten und Arme: aus Produktfotos und den vier Nutzerfotos nachgezeichnet (geschaetzt, +-1,5 mm), Motorbild
16x16, Stack 30,5, VTX 25,5 belegt. Gedruckte Teile (Kufen, Kamera-Einsaetze, Antennenhalter, Kabelhalter): Original-STL des
Herstellers (Lizenz CC BY-NC-SA 4.0, Quelle/Namensnennung in docs/drohnen/ERA5_MODELL.md).
"""
import math
import os

import numpy as np
from mathutils import Matrix

import e5lib as L

HERE = os.path.dirname(os.path.abspath(__file__))
STL_DIR = os.environ.get('ERA5_STL', os.path.join(HERE, 'stl'))

MX, MY = 77.0, 81.5            # Motorachsen (halbe Abstaende), Diagonale 224,2 mm (Herstellerangabe 225 mm)
ARM_LEN = 92.0                 # Motorachse bis Armende (aus Produktfoto Arm, Massstab Lochbild 16 mm)
Z_FP0, Z_FP1 = 0.0, 2.5
Z_ARM0, Z_ARM1 = 2.5, 8.5
Z_BP0, Z_BP1 = 8.5, 10.5
Z_TP0, Z_TP1 = 30.5, 32.5
KEYS = ('FL', 'FR', 'RL', 'RR')
STACK_C = (0.0, 2.0)           # Mitte FC/ESC-Stack (30,5)
VTX_C = (0.0, -47.0)           # Mitte O4 Air Unit (25,5)
STANDOFFS = [(-16.5, -24.0), (16.5, -24.0), (-13.0, -70.0), (13.0, -70.0)]   # hinten 26 mm: Lochabstand des Original-Antennenhalters (STL)
CAGE_Y0, CAGE_Y1 = 44.0, 77.0  # Kamerakaefig hinten/vorn


def motor_xy(k):
    sx = -1 if k[1] == 'L' else 1
    sy = 1 if k[0] == 'F' else -1
    return np.array([sx * MX, sy * MY])


def arm_frame(k):
    """Ursprung = Armende innen, v-Achse zur Motorachse, u-Achse rechts davon (im Rahmen-Koordinatensystem)."""
    m = motor_xy(k)
    v = m / np.linalg.norm(m)
    u = np.array([v[1], -v[0]])
    o = m - v * ARM_LEN
    return o, u, v


def to_frame(k, pts):
    o, u, v = arm_frame(k)
    pts = np.asarray(pts, float)
    return o + pts[:, :1] * u + pts[:, 1:2] * v


# ------------------------------------------------------------------ 2D-Umrisse

def arm_shape_local():
    """Arm in eigenen Koordinaten (u quer, v laengs, v = 0 Armende, v = 92 Motorachse)."""
    from shapely.geometry import LineString, Point, Polygon
    from shapely.ops import unary_union
    side = L.catmull(np.array([(4.1, 1.5), (5.4, 6.0), (6.1, 14.0), (5.6, 38.0), (4.8, 62.0), (4.6, 74.0), (5.6, 81.0)]), sub=10)
    left = side.copy()
    left[:, 0] *= -1
    body = Polygon(np.vstack([side, left[::-1]])).buffer(0.0)
    tail = Point(0, 2.6).buffer(4.1, quad_segs=32)
    pad = Point(0, ARM_LEN).buffer(11.2, quad_segs=64)
    lobes = []
    for a in (-52, 0, 52):                                   # drei Nasen aussen (Schutz der Glocke)
        r = math.radians(a)
        d = np.array([math.sin(r), math.cos(r)])
        c0 = np.array([0, ARM_LEN]) + d * 8.0
        c1 = np.array([0, ARM_LEN]) + d * 13.6
        lobes.append(LineString([tuple(c0), tuple(c1)]).buffer(2.35, quad_segs=24))
    s = unary_union([body, tail, pad] + lobes)
    s = s.buffer(1.2, quad_segs=16).buffer(-1.2, quad_segs=16)       # Kehlen
    holes = [Point(0, 2.6).buffer(1.6, quad_segs=24), Point(0, 12.5).buffer(1.6, quad_segs=24),
             Point(0, ARM_LEN).buffer(3.6, quad_segs=48)]
    for j in range(4):                                       # Motorbild 16x16, 45 Grad zur Armachse
        a = math.radians(45 + 90 * j)
        holes.append(Point(8 * math.sin(a), ARM_LEN + 8 * math.cos(a)).buffer(1.6, quad_segs=24))
    slot = LineString([(0, 26.0), (0, 31.0)]).buffer(1.6, quad_segs=16)   # Kabelbinder-/Gewichtsschlitz
    s = s.difference(unary_union(holes + [slot]))
    return L.densify(s, 0.35)


def arm_shape(k):
    from shapely import affinity
    s = arm_shape_local()
    o, u, v = arm_frame(k)
    # affine: (u, v) -> o + u*U + v*V
    return affinity.affine_transform(s, [u[0], v[0], u[1], v[1], o[0], o[1]])


def center_lobes(r_out, w):
    from shapely.geometry import LineString
    from shapely.ops import unary_union
    parts = []
    for k in KEYS:
        m = motor_xy(k)
        d = m / np.linalg.norm(m)
        parts.append(LineString([(0, 0), tuple(d * r_out)]).buffer(w / 2, quad_segs=24))
    return unary_union(parts)


def front_plate_shape():
    from shapely.geometry import LineString, Point, Polygon, box
    from shapely.ops import unary_union
    core = unary_union([center_lobes(37.0, 21.0), box(-21, -18, 21, 18)])
    nose = Polygon([(-18.5, 10), (18.5, 10), (17.5, 74), (13.5, 79.5), (-13.5, 79.5), (-17.5, 74)])
    s = unary_union([core, nose]).buffer(3.0, quad_segs=16).buffer(-6.0, quad_segs=16).buffer(3.0, quad_segs=16)
    cuts = [Polygon([(-5.5, 63), (5.5, 63), (0, 54)]).buffer(1.2, quad_segs=12),          # Dreieck vorn
            LineString([(-9.5, 42), (-6.5, 49)]).buffer(1.9, quad_segs=12),
            LineString([(9.5, 42), (6.5, 49)]).buffer(1.9, quad_segs=12),
            LineString([(-3.5, 26), (3.5, 26)]).buffer(2.2, quad_segs=12),
            Point(0, 0).buffer(1.6, quad_segs=24)]
    for (x, y) in stack_holes():
        cuts.append(Point(x, y).buffer(1.65, quad_segs=24))
    for (x, y) in cage_holes():
        cuts.append(Point(x, y).buffer(1.65, quad_segs=24))
    for k in KEYS:                                          # Schrauben in die Armenden
        cuts.append(Point(*to_frame(k, [(0, 12.5)])[0]).buffer(1.65, quad_segs=24))
    return L.densify(s.difference(unary_union(cuts)), 0.35)


def back_plate_shape():
    from shapely.geometry import Point, Polygon, box
    from shapely.ops import unary_union
    core = unary_union([center_lobes(37.0, 21.0), box(-21, -16, 21, 16)])
    tail = box(-19.5, -80, 19.5, 0)
    s = unary_union([core, tail]).buffer(3.0, quad_segs=16).buffer(-6.0, quad_segs=16).buffer(3.0, quad_segs=16)
    cuts = [Point(0, 0).buffer(1.6, quad_segs=24)]
    for sx in (-1, 1):                                      # X-Ausschnitte hinten (wie Produktfoto)
        cuts.append(Polygon([(sx * 2.2, -62.5), (sx * 12.5, -57.5), (sx * 12.5, -67.5)]).buffer(1.6, quad_segs=12))
    cuts.append(Polygon([(-6.5, -55.5), (6.5, -55.5), (0, -60.5)]).buffer(1.4, quad_segs=12))
    cuts.append(Polygon([(-6.5, -74.5), (6.5, -74.5), (0, -64.5)]).buffer(1.4, quad_segs=12))
    for (x, y) in stack_holes() + vtx_holes() + STANDOFFS:
        cuts.append(Point(x, y).buffer(1.65, quad_segs=24))
    for k in KEYS:
        cuts.append(Point(*to_frame(k, [(0, 12.5)])[0]).buffer(1.65, quad_segs=24))
    return L.densify(s.difference(unary_union(cuts)), 0.35)


def top_plate_shape():
    from shapely.geometry import LineString, Point, Polygon
    from shapely.ops import unary_union
    s = Polygon(L.rrect2(38.0, 124.0, 6.0, 10) + np.array([0, -14.0]))   # y -76 .. +48
    cuts = []
    for sx in (-1, 1):
        cuts.append(Polygon([(sx * 2.2, -62.5), (sx * 12.5, -57.5), (sx * 12.5, -67.5)]).buffer(1.6, quad_segs=12))
    cuts.append(Polygon([(-6.5, -55.5), (6.5, -55.5), (0, -60.5)]).buffer(1.4, quad_segs=12))
    cuts.append(Polygon([(-6.0, -72.0), (6.0, -72.0), (0, -64.5)]).buffer(1.4, quad_segs=12))
    for sx in (-1, 1):                                      # Gurtschlitze
        for y in (12.0, -36.0):
            cuts.append(LineString([(sx * 13.5, y - 6.0), (sx * 13.5, y + 6.0)]).buffer(1.6, quad_segs=12))
    for (x, y) in STANDOFFS + top_cage_holes():
        cuts.append(Point(x, y).buffer(1.65, quad_segs=24))
    for (x, y) in ((-15.5, 30.0), (15.5, 30.0), (-15.5, -2.0), (15.5, -2.0), (-15.5, -48.0), (15.5, -48.0)):
        cuts.append(Point(x, y).buffer(0.9, quad_segs=16))  # Gewichtsbohrungen (Foto: Lochreihe am Rand)
    s = s.difference(unary_union(cuts))
    if s.geom_type == 'MultiPolygon':
        s = max(s.geoms, key=lambda g: g.area)
    return L.densify(s, 0.35)


def pad_shape():
    """Akkupad: nach Herstellerbild zugeschnitten, ausserhalb der Ausschnitte, Schlitze und Bohrungen."""
    from shapely.geometry import Polygon
    from shapely.ops import unary_union
    s = Polygon(L.rrect2(33.0, 92.0, 4.0, 8) + np.array([0, -6.0]))      # y -52 .. +40
    tp = top_plate_shape()
    holes = unary_union([Polygon(h.coords).buffer(0.8) for h in tp.interiors])
    return L.densify(s.difference(holes).buffer(-0.2), 0.35)


def interlock_shape():
    from shapely.geometry import LineString, Point
    from shapely.ops import unary_union
    parts = []
    for k in KEYS:
        m = motor_xy(k)
        d = m / np.linalg.norm(m)
        n = np.array([d[1], -d[0]])
        # Schenkel zwischen den Armenden: X in Diagonalrichtung, Gabel umfasst das Armende
        parts.append(LineString([(0, 0), tuple(d * 17.0)]).buffer(5.5, quad_segs=16))
        for sg in (-1, 1):
            parts.append(LineString([tuple(d * 15.0 + n * sg * 6.5), tuple(d * 23.0 + n * sg * 8.5)]).buffer(2.4, quad_segs=16))
    s = unary_union(parts)
    arms = unary_union([arm_shape(k).buffer(0.15) for k in KEYS])
    s = s.difference(arms).buffer(0.6, quad_segs=12).buffer(-0.6, quad_segs=12)
    s = s.difference(Point(0, 0).buffer(1.6, quad_segs=24))
    return L.densify(s, 0.3)


def stack_holes():
    h = 30.5 / 2
    return [(STACK_C[0] + sx * h, STACK_C[1] + sy * h) for sx in (-1, 1) for sy in (-1, 1)]


def vtx_holes():
    h = 25.5 / 2
    return [(VTX_C[0] + sx * h, VTX_C[1] + sy * h) for sx in (-1, 1) for sy in (-1, 1)]


def cage_holes():
    """5 Schrauben M3x8 von unten in den Kaefig (Anleitung)."""
    return [(-12.0, 47.5), (12.0, 47.5), (-12.0, 70.0), (12.0, 70.0), (0.0, 74.5)]


def top_cage_holes():
    return [(-13.5, 45.5), (13.5, 45.5)]


# ------------------------------------------------------------------ Bauteile

def carbon_part(name, shape, z0, z1, mats, parent, edge_mat=None, bev=0.32):
    o = L.poly_to_mesh(name, shape, z0, z1, bevel=bev, mat=mats['E5_Carbon'], parent=parent, bevel_res=3)
    L.split_mat_by_normal(o, edge_mat or mats['E5_CarbonEdge'], thresh=0.55)
    uv_carbon(o)
    return o


def uv_carbon(o):
    """Plattenflaechen: Draufsicht-Projektion (Gewebe 16 mm Kachel); Kanten: u entlang des Umfangs, v = Hoehe (Lagen)."""
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new(name='UVMap')
    uv = me.uv_layers.active.data
    for p in me.polygons:
        n = p.normal
        for li in p.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co
            if abs(n.z) >= 0.55:
                uv[li].uv = (c.x / 16.0, c.y / 16.0)
            else:
                t = (c.x + c.y) if abs(n.x) < abs(n.y) else (c.y - c.x)
                uv[li].uv = (t / 6.0, c.z / 2.0)
    return o


def interlock(mats, parent):
    """Interlock V2: Carbon mit zwei roten Zwischenlagen (schwarz-rot-schwarz-rot-schwarz, 6 mm)."""
    shp = interlock_shape()
    zs = [(Z_ARM0, Z_ARM0 + 1.6, 'c'), (Z_ARM0 + 1.6, Z_ARM0 + 2.2, 'r'), (Z_ARM0 + 2.2, Z_ARM0 + 3.8, 'c'),
          (Z_ARM0 + 3.8, Z_ARM0 + 4.4, 'r'), (Z_ARM0 + 4.4, Z_ARM1, 'c')]
    objs = []
    for z0, z1, t in zs:
        if t == 'c':
            o = carbon_part('IL', shp, z0, z1, mats, None, bev=0.18)
        else:
            o = L.poly_to_mesh('IL', shp.buffer(-0.12), z0 - 0.01, z1 + 0.01, bevel=0.05, mat=mats['E5_CarbonRedEdge'], bevel_res=1)
        objs.append(o)
    o = L.join(objs, 'Carbon_Interlock')
    o.parent = parent
    return o


def screw_button(name, mats, d=3.0, length=8.0, black=True):
    """ISO 7380 Linsenkopf M3: Kopf 5,7 x 1,65, Innensechskant SW2; Schaft mit Gewinde. Spitze bei z = -length, Kopf auf z = 0."""
    mat = mats['E5_ScrewBlack'] if black else mats['E5_ScrewSteel']
    hd, hh = 5.7, 1.65
    prof = [(0.0, hh)] + [(hd / 2 * math.sin(t), hh * math.cos(t) ** 0.65) for t in np.linspace(0.05, math.pi / 2, 12)] + [(hd / 2, 0.0), (d / 2, 0.0)]
    head = L.lathe(name + '_h', prof, 64, mat)
    hexc = L.cyl('hx', 2.0 / math.sqrt(3), 2.6, (0, 0, hh), n=6)
    L.boolean(head, hexc)
    L.smooth_by_angle(head, 35)
    th = L.thread_shaft(name + '_t', d / 2, 0.5, -length, 0.0, n_ang=40, mat=mat, chamfer=0.3, per_pitch=10)
    # Gewinde zeigt nach unten: Fase an der Spitze -> spiegeln
    th.data.transform(Matrix.Scale(-1, 4, (0, 0, 1)) @ Matrix.Translation((0, 0, length)))
    th.data.flip_normals()
    return L.join([head, th], name)


def screw_countersunk(name, mats, length=20.0):
    mat = mats['E5_ScrewBlack']
    prof = [(0.0, 0.0), (3.0, 0.0), (1.5, -1.65), (0.0, -1.65)]
    head = L.lathe(name + '_h', prof, 64, mat, closed=False)
    hexc = L.cyl('hx', 2.0 / math.sqrt(3), 3.0, (0, 0, 0), n=6)
    L.boolean(head, hexc)
    th = L.thread_shaft(name + '_t', 1.5, 0.5, 1.65, length, n_ang=40, mat=mat, chamfer=0.3, per_pitch=10)
    th.data.transform(Matrix.Scale(-1, 4, (0, 0, 1)))
    th.data.flip_normals()
    return L.join([head, th], name)


def nut_m3(name, mats, lock=False):
    mat = mats['E5_ScrewSteel']
    hx = L.cyl(name, 5.5 / math.sqrt(3), 2.4 if not lock else 2.4, (0, 0, 1.2), n=6, mat=mat)
    L.bevel(hx, 0.15, 2, 30)
    hole = L.cyl('h', 1.3, 4, (0, 0, 1.2), n=32)
    L.boolean(hx, hole)
    if lock:
        cap = L.lathe(name + '_c', [(1.4, 2.4), (2.5, 2.4), (2.4, 3.8), (1.4, 3.8)], 48, mats['E5_NylonBlack'], closed=True)
        hx = L.join([hx, cap], name)
    return hx


def standoff(name, mats, h=20.0):
    """7075 rund 5 mm, gestrahlt schwarz eloxiert, M3-Innengewinde, Kanten gefast."""
    o = L.lathe(name, [(1.35, 0.0), (2.2, 0.0), (2.5, 0.3), (2.5, h - 0.3), (2.2, h), (1.35, h)], 64, mats['E5_Alu7075Black'], closed=True)
    L.smooth_by_angle(o, 35)
    return o


def cage_sdf_factory():
    """Nylon-Kaefig O4 (Spritzguss): Seitenwangen mit zwei abgerundeten Fenstern und hinterem Dreieck, Bugbuegel, Kinnschutz,
    Deckel mit Actioncam-Sockel (quadratische Tasche), hintere Ohren mit Einpressmuttern. Aus Produktbildern, Masse geschaetzt."""
    y0, y1 = CAGE_Y0, CAGE_Y1
    yc = (y0 + y1) / 2
    zb, zt = Z_FP1, Z_TP0

    def sdf(P):
        outer = L.sd_box(P, (0, yc, (zb + zt) / 2), (17.0, (y1 - y0) / 2, (zt - zb) / 2), 3.2)
        inner = L.sd_box(P, (0, yc + 1.0, (zb + zt) / 2 + 0.2), (13.3, (y1 - y0) / 2 + 3.0, (zt - zb) / 2 - 2.6), 2.0)
        d = L.smax(outer, -inner, 0.8)
        # Fenster in den Wangen (x-Richtung durchgehend)
        P2 = P.copy()
        P2[:, 0] = np.abs(P2[:, 0])
        for (yy, zz) in ((60.5, 12.0), (60.5, 21.5)):
            w = L.sd_box(P2, (15.0, yy, zz), (4.0, 3.1, 3.0), 1.4)
            d = L.smax(d, -w, 0.5)
        from shapely.geometry import Polygon
        tri = Polygon([(47.5, 9.0), (53.5, 9.0), (47.5, 24.0)]).buffer(1.1)
        wt = L.sd_poly_extrude(P2, tri, 12.0, 18.0, 0.3, plane=(1, 2, 0))
        d = L.smax(d, -wt, 0.5)
        # Kinnschutz vorn unten und Bugbuegel
        chin = L.sd_box(P, (0, y1 - 1.5, zb + 2.6), (17.6, 3.2, 2.6), 1.6)
        d = L.smin(d, chin, 0.8)
        # Deckel: Actioncam-Sockel mit Tasche, M3-Bohrung davor
        boss = L.sd_box(P, (0, 59.0, zt + 0.6), (9.0, 8.5, 2.6), 1.6)
        d = L.smin(d, boss, 1.0)
        pocket = L.sd_box(P, (0, 58.5, zt + 2.2), (5.0, 5.0, 2.4), 0.8)
        d = L.smax(d, -pocket, 0.3)
        hole = L.sd_cyl(P, (0, 70.0, zt), 1.6, 4.0)
        d = L.smax(d, -hole, 0.2)
        # hintere Ohren mit Bohrung (Deckplatte)
        for sx in (-1, 1):
            ear = L.sd_box(P, (sx * 13.5, 45.5, zt - 1.6), (3.4, 3.0, 1.6), 1.0)
            d = L.smin(d, ear, 0.8)
            eh = L.sd_cyl(P, (sx * 13.5, 45.5, zt - 1.5), 1.65, 3.0)
            d = L.smax(d, -eh, 0.2)
        # Kaefig sitzt auf der Platte: unten plan
        d = np.maximum(d, zb - P[:, 2])
        # Bohrungen unten (5x M3 von unten)
        for (x, y) in cage_holes():
            d = L.smax(d, -L.sd_cyl(P, (x, y, zb + 2.0), 1.3, 3.0), 0.15)
        # Seitliche Kamera-Schraubloecher (M2, Neigungsachse)
        d = L.smax(d, -L.sd_cyl(P, (0, 63.0, 17.0), 1.1, 20.0, axis=0), 0.15)
        return d
    return sdf


def build_cage(mats, parent, step=0.14):
    from e5motor import sdf_slices
    sdf = cage_sdf_factory()
    o = sdf_slices('Camera_Cage', sdf, (-19.5, CAGE_Y0 - 2.5, Z_FP1 - 0.3), (19.5, CAGE_Y1 + 3.5, Z_TP0 + 4.2), step, mats['E5_NylonBlack'], parent, 3)
    L.decimate(o, target=160000)
    o.data.shade_smooth()
    L.uv_box(o, 0.25)
    return o


def cable_protector(name, mats, length=46.0, w=11.4):
    """U-Kanal aus Nylon ueber dem Arm (Kabelschutz), Laschen greifen unter die Armkanten. Laenge entlang +v."""
    t = 0.9
    h = Z_ARM1 - Z_ARM0
    ht = h + 1.3                                            # 1,3 mm Raum fuer die drei Motorleitungen auf dem Arm
    pts = [(-w / 2 - t, -0.8), (-w / 2 + 0.6, -0.8), (-w / 2 + 0.6, -0.1), (-w / 2, -0.1), (-w / 2, ht),
           (w / 2, ht), (w / 2, -0.1), (w / 2 - 0.6, -0.1), (w / 2 - 0.6, -0.8), (w / 2 + t, -0.8), (w / 2 + t, ht + t),
           (-w / 2 - t, ht + t)]
    from shapely.geometry import Polygon
    prof = Polygon(pts).buffer(0.25, quad_segs=6).buffer(-0.25, quad_segs=6)
    P = np.asarray(prof.exterior.coords)[:-1]
    path = np.array([(0, v, 0) for v in np.linspace(0, length, 2)])
    o = L.sweep(name, path, P[::-1], mat=mats['E5_NylonBlack'], caps='flat', up=(0, 0, 1))
    L.smooth_by_angle(o, 35)
    L.uv_box(o, 0.25)
    return o


def stl_part(fname, name, mats, matname, M):
    p = os.path.join(STL_DIR, fname)
    if not os.path.exists(p):
        print('STL fehlt:', p)
        return None
    o = L.import_stl(p, name, mats[matname], None, M)
    L.smooth_by_angle(o, 32)
    L.uv_box(o, 0.25)
    return o


def stl_bbox_center(o):
    co = np.array([v.co[:] for v in o.data.vertices])
    return co.min(0), co.max(0)


def build_frame(mats, root):
    """Alle Rahmenteile unter root (Hierarchie wie Abschnitt 12 der Nutzervorgabe). Gibt dict mit Gruppen zurueck."""
    G = {}
    G['Frame'] = L.empty('Frame', root)
    fr = G['Frame']
    carbon_part('Carbon_BottomPlate_Front', front_plate_shape(), Z_FP0, Z_FP1, mats, fr)
    carbon_part('Carbon_BottomPlate_Rear', back_plate_shape(), Z_BP0, Z_BP1, mats, fr)
    carbon_part('Carbon_TopPlate', top_plate_shape(), Z_TP0, Z_TP1, mats, fr)
    interlock(mats, fr)
    for k in KEYS:
        carbon_part('Arm_' + k, arm_shape(k), Z_ARM0, Z_ARM1, mats, fr, bev=0.4)
    pad = L.poly_to_mesh('LiPo_Pad', pad_shape(), Z_TP1, Z_TP1 + 1.0, bevel=0.3, mat=mats['E5_PadBlack'], parent=fr, bevel_res=2)
    L.uv_planar(pad, (0, 1), 1.0 / 12.8)
    # Abstandshalter + Schrauben
    hw = L.empty('Hardware', root)
    G['Hardware'] = hw
    so = standoff('Standoff', mats)
    for i, (x, y) in enumerate(STANDOFFS):
        c = so if i == 0 else L.copy_obj(so, 'Standoff')
        c.location = (x, y, Z_BP1)
        c.parent = hw
        c.name = 'Standoff_%d' % i
    sb = screw_button('Screw_M3x8', mats, length=8.0)
    n = 0
    tops = [(x, y, Z_TP1 + 1.0 * 0) for (x, y) in STANDOFFS + top_cage_holes()]
    for (x, y, z) in tops:                                   # Deckplatte: 6x M3x8 von oben
        c = L.copy_obj(sb, 'Screw_M3x8')
        c.location = (x, y, z)
        c.parent = hw
        n += 1
    for (x, y) in STANDOFFS:                                 # Abstandshalter unten: M3x8 von unten durch die hintere Platte
        c = L.copy_obj(sb, 'Screw_M3x8')
        c.location = (x, y, Z_BP0)
        c.rotation_euler = (math.pi, 0, 0)
        c.parent = hw
    for (x, y) in cage_holes():                              # Kaefig: 5x M3x8 von unten
        c = L.copy_obj(sb, 'Screw_M3x8')
        c.location = (x, y, Z_FP0)
        c.rotation_euler = (math.pi, 0, 0)
        c.parent = hw
    bpy_remove(sb)
    cs = screw_countersunk('Screw_M3x20_CS', mats, 20.0)
    for (x, y) in stack_holes():                             # Stack: 4x M3x20 Senkkopf von unten
        c = L.copy_obj(cs, 'Screw_M3x20_CS')
        c.location = (x, y, Z_FP0)
        c.rotation_euler = (math.pi, 0, 0)
        c.parent = hw
    for k in KEYS:                                           # Armenden: M3 Senkkopf + Mutter oben
        x, y = to_frame(k, [(0, 12.5)])[0]
        c = L.copy_obj(cs, 'Screw_Arm_' + k)
        c.location = (x, y, Z_FP0)
        c.rotation_euler = (math.pi, 0, 0)
        c.data = cs.data
        c.parent = hw
        nt = nut_m3('Nut_Arm_' + k, mats, lock=True)
        nt.location = (x, y, Z_BP1)
        nt.parent = hw
    c = L.copy_obj(cs, 'Screw_Center')
    c.location = (0, 0, Z_FP0)
    c.rotation_euler = (math.pi, 0, 0)
    c.parent = hw
    bpy_remove(cs)
    # Kaefig, Einsaetze
    G['Camera_Cage'] = build_cage(mats, root)
    ins = stl_part('ERA_O4_TPU_Camera_Insert.STL', 'TPU_Insert', mats, 'E5_TPUBlack', None)
    if ins is not None:
        lo, hi = stl_bbox_center(ins)
        c0 = (lo + hi) / 2
        # 12 x 10,3 x 5: flache Seite (5 mm) nach aussen in die Fenster der Wangen
        ins.data.transform(Matrix.Translation(-c0))
        ins.data.transform(Matrix.Rotation(math.pi / 2, 4, 'Y'))
        for sx in (-1, 1):
            for (yy, zz) in ((60.5, 12.0), (60.5, 21.5)):
                c = L.copy_obj(ins, 'TPU_Camera_Insert')
                c.location = (sx * 14.6, yy, zz)
                c.scale = (1, 0.52, 0.56)
                c.parent = G['Camera_Cage']
        bpy_remove(ins)
    # Kufen unter den Motorpads (Original-STL, flache Seite an den Arm)
    sk = stl_part('Skid.STL', 'Skid', mats, 'E5_NylonBlack', None)
    if sk is not None:
        lo, hi = stl_bbox_center(sk)
        c0 = (lo + hi) / 2
        sk.data.transform(Matrix.Rotation(math.pi, 4, 'Y') @ Matrix.Translation((-c0[0], -c0[1], -lo[2])))
        for k in KEYS:
            m = motor_xy(k)
            ang = math.atan2(m[1], m[0])
            c = L.copy_obj(sk, 'Skid_' + k)
            c.location = (m[0], m[1], Z_ARM0)
            c.rotation_euler = (0, 0, ang - math.pi / 2)
            c.parent = G['Frame']
        bpy_remove(sk)
    # Kabelschutz auf den Armen
    cp = cable_protector('Cable_Protector', mats)
    for k in KEYS:
        o, u, v = arm_frame(k)
        c = L.copy_obj(cp, 'Cable_Protector_' + k)
        M = Matrix(((u[0], v[0], 0, 0), (u[1], v[1], 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
        c.matrix_world = Matrix.Translation((o[0] + v[0] * 33.0, o[1] + v[1] * 33.0, Z_ARM0)) @ M
        c.parent = G['Frame']
    bpy_remove(cp)
    return G


def bpy_remove(o):
    import bpy
    bpy.data.objects.remove(o, do_unlink=True)
