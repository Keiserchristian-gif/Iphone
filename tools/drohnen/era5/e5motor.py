"""MEPS SZ2207 V2 (1750KV, Fluorescent Green) als Mastermodell, Masse in mm, Motor-lokal: z = 0 Unterseite Sockel, Welle = Z-Achse.

Version: V2 (nicht V1). Gruende: das Produktbild der aktuellen Seite zeigt das "II"-Zeichen neben KV1750, die Uni-Bell mit
acht verzweigten Speichen und den verstaerkten Sockel; V2-Daten durchgehend: 32 mm Gesamthoehe, 19,8 mm Sockel bis Glocke,
12,2 mm Welle ueber der Glocke, davon 7 mm Gewinde M5x0,8, Glocke 28,93 mm, Lochkreis 16 mm (4x M3), Sockelspanne 21 mm,
Welle 5 mm TC4 hohl, 12N14P, 24 AWG Litze 160 mm, 35 g (Quelle: Herstellerseite/Massbild, siehe docs/drohnen/ERA5_MODELL.md).
Aus Produktfotos gemessen (+-0,3 mm): Glockenkante 3,6 mm ueber Sockelboden, Ringnuten 13,0/13,55 mm, Schrifthoehe 3,3 mm.
Geschaetzt (nicht sichtbar): Statorblechzahl/-dicke, Windungszahl, Lagerbezeichnung, innere Hoehen.

Aufbau:
  feststehend: Sockel (gruen, 4 Augen mit M3-Innengewinde), Unterlager, Stator (20 Bleche, 12 Zaehne, gruener Lack),
               Wicklung (3 Lagen Kupferlackdraht je Zahn, echte Wendel), Oberlager, Motorkabel.
  drehend:     Glocke (Uni-Bell, SDF: Wand, Schulter, 8 verzweigte Speichen, Kordelrand der Nabe, Ringnuten, Schrift per Decal),
               Rueckschlussring, 14 Magnete, Titanwelle (glatt + Gewinde, hohl), Sicherungsschraube M3 Linsenkopf unten.
"""
import math

import numpy as np
from mathutils import Matrix

import e5lib as L

R_BELL = 28.93 / 2
Z_BELL0 = 3.6          # Glockenkante
Z_BELL_TOP = 19.8      # Oberkante Nabe (Propellersitz)
Z_SHAFT_TOP = 32.0
THREAD_LEN = 7.0
R_SHAFT = 2.5
HOLE_R = 8.0           # Lochkreis 16 mm
LOBE_R = 2.5           # Augen: 8 + 2,5 = 10,5 -> Spanne 21 mm
Z_BASE = 2.8
STATOR_Z0, STATOR_Z1 = 4.6, 11.6
N_TEETH, N_MAG = 12, 14
LEAD_ANGLE = -90.0     # Kabelaustritt (Motor-lokal, Grad); beim Einbau zur Rahmenmitte gedreht


# ------------------------------------------------------------------ Speichenbild (Draufsicht) als 2D-Flaeche

def opening_shape():
    """Oeffnungen der Glocke in der Draufsicht (shapely): Scheibe minus Nabe minus 8 verzweigte, gedrehte Speichen."""
    from shapely.geometry import LineString, Point
    from shapely.ops import unary_union
    spokes = []
    for k in range(8):
        ph = k * 45.0

        def P(r, a):
            a = math.radians(ph + a)
            return (r * math.cos(a), r * math.sin(a))
        trunk = L.catmull(np.array([P(5.4, -16), P(7.0, -8), P(8.9, 4), P(10.7, 18)]), sub=12)
        left = L.catmull(np.array([P(10.7, 18), P(11.6, 12.0), P(12.6, 7.0), P(14.2, 3.0)]), sub=10)
        right = L.catmull(np.array([P(10.7, 18), P(11.6, 24.0), P(12.6, 29.0), P(14.2, 33.0)]), sub=10)
        spokes.append(LineString(trunk).buffer(1.2, quad_segs=16))
        spokes.append(LineString(left).buffer(0.78, quad_segs=16))
        spokes.append(LineString(right).buffer(0.78, quad_segs=16))
    solid = unary_union(spokes + [Point(0, 0).buffer(5.9, quad_segs=64)])
    disk = Point(0, 0).buffer(13.1, quad_segs=128)                       # aussen bleibt ein Rand auf der Schulter
    op = disk.difference(solid)
    op = op.buffer(-0.5, quad_segs=16).buffer(0.5, quad_segs=16)    # Oeffnungen organisch gerundet
    # kleine Fenster in der Gabel jeder Speiche (am Rand, zwischen den beiden Aesten)
    from shapely.geometry import Polygon
    small = []
    for k in range(8):
        c = math.radians(k * 45.0 + 18.0)
        pts = [(r * math.cos(c + a), r * math.sin(c + a)) for r, a in
               ((10.9, -0.02), (12.95, -0.25), (12.95, 0.25), (10.9, 0.02))]
        small.append(Polygon(pts).buffer(0.55, quad_segs=16))
    branches = unary_union([sp for i, sp in enumerate(spokes) if i % 3])
    small = unary_union(small).difference(branches.buffer(0.15)).buffer(-0.3, quad_segs=12).buffer(0.3, quad_segs=12)
    op = unary_union([op, small])
    return op


def opening_field(op, half=14.0, res=0.02):
    """Vorzeichenbehaftete 2D-Distanz zu den Oeffnungen (negativ innen) auf einem Raster; gibt Interpolator zurueck."""
    from PIL import Image, ImageDraw
    from scipy import ndimage
    n = int(2 * half / res) + 1
    img = Image.new('L', (n, n), 0)
    d = ImageDraw.Draw(img)
    for g in getattr(op, 'geoms', [op]):
        ext = [((x + half) / res, (y + half) / res) for x, y in g.exterior.coords]
        d.polygon(ext, fill=255)
        for it in g.interiors:
            d.polygon([((x + half) / res, (y + half) / res) for x, y in it.coords], fill=0)
    m = np.asarray(img) > 127                      # [row=y, col=x]
    din = ndimage.distance_transform_edt(m) * res
    dout = ndimage.distance_transform_edt(~m) * res
    sd = np.where(m, -din + res * 0.5, dout - res * 0.5).astype(np.float32)

    def f(x, y):
        c = (x + half) / res
        r = (y + half) / res
        return ndimage.map_coordinates(sd, [r, c], order=1, mode='nearest')
    return f


# ------------------------------------------------------------------ Glocke (SDF)

def _seg2(px, pz, a, b):
    ax, az = a
    bx, bz = b
    vx, vz = bx - ax, bz - az
    t = np.clip(((px - ax) * vx + (pz - az) * vz) / (vx * vx + vz * vz), 0, 1)
    return np.hypot(px - ax - t * vx, pz - az - t * vz), t


def bell_sdf_factory(field):
    wall_r = R_BELL - 0.475
    A0, A1 = (wall_r, Z_BELL0 + 0.475), (wall_r, 14.2)
    arc_c, arc_R = (wall_r - 2.18, 14.2), 2.18
    C0, C1 = (wall_r - 2.18, 14.2 + 2.18), (4.6, 18.1)

    def sdf(P):
        x, y, z = P[:, 0], P[:, 1], P[:, 2]
        r = np.hypot(x, y)
        th = np.arctan2(y, x)
        dA, _ = _seg2(r, z, A0, A1)
        dA -= 0.475
        # Schulterbogen (Viertelkreis aussen oben), Dicke 0,475 -> 0,70
        ang = np.arctan2(z - arc_c[1], r - arc_c[0])
        angc = np.clip(ang, 0, math.pi / 2)
        qx = arc_c[0] + arc_R * np.cos(angc)
        qz = arc_c[1] + arc_R * np.sin(angc)
        hB = 0.475 + (0.70 - 0.475) * angc / (math.pi / 2)
        dB = np.hypot(r - qx, z - qz) - hB
        dC, _ = _seg2(r, z, C0, C1)
        dC -= 0.70
        shell = np.minimum(np.minimum(dA, dB), dC)
        # Nabe mit Kordelrand (36 radiale Rippen) und Huelse nach unten
        tri = np.abs(((th * 36 / (2 * math.pi)) % 1.0) - 0.5) * 2.0          # 0..1
        ztop = Z_BELL_TOP - 0.16 * tri * np.clip((r - 3.3) / 0.4, 0, 1) * np.clip((5.4 - r) / 0.3, 0, 1)
        hub = L.sd_box(np.stack([r, z, np.zeros_like(r)], 1), ((2.5 + 5.9) / 2, (16.9 + 19.8) / 2, 0), ((5.9 - 2.5) / 2, (19.8 - 16.9) / 2, 1), 0.35)
        hub = np.maximum(hub, z - ztop)
        sleeve = L.sd_box(np.stack([r, z, np.zeros_like(r)], 1), ((2.5 + 3.7) / 2, (12.8 + 18.5) / 2, 0), ((3.7 - 2.5) / 2, (18.5 - 12.8) / 2, 1), 0.3)
        body = L.smin(shell, np.minimum(hub, sleeve), 0.5)
        body = np.maximum(body, -(r - 2.5))                                   # Bohrung fuer die Welle
        # Fenster: Draufsicht-Oeffnungen, nach unten bogenfoermig bis knapp ueber die Ringnuten
        W = field(x, y)
        zlim = 15.2 + 0.30 * W
        cut = np.maximum(W, zlim - z)
        cut = np.maximum(cut, -(r - 5.9))                                    # Nabe bleibt
        body = L.smax(body, -cut, 0.32)
        # Ringnuten (zwei oben, eine unten) als feine Rillen
        for zg, rg in ((13.0, 0.12), (13.55, 0.12), (4.45, 0.10)):
            g = np.hypot(r - R_BELL - 0.02, z - zg) - rg
            body = np.maximum(body, -g)
        return body
    return sdf


def build_bell(name, mat, parent=None, step=0.07):
    field = opening_field(opening_shape())
    sdf = bell_sdf_factory(field)
    lo = (-R_BELL - 0.25, -R_BELL - 0.25, Z_BELL0 - 0.2)
    hi = (R_BELL + 0.25, R_BELL + 0.25, Z_BELL_TOP + 0.15)
    o = sdf_slices(name, sdf, lo, hi, step, mat, parent)
    L.decimate(o, target=550000)                      # Marching-Cubes-Raster ausduennen (Form bleibt, < 0,01 mm Abweichung)
    o.data.shade_smooth()
    L.uv_cyl(o, (0, 0), Z_BELL0, 16.0)
    return o


def sdf_slices(name, sdf, lo, hi, step, mat=None, parent=None, smooth_iter=3):
    """Wie L.sdf_mesh, aber scheibenweise ausgewertet (wenig Speicher bei feinem Raster)."""
    from skimage import measure
    lo = np.asarray(lo, float)
    hi = np.asarray(hi, float)
    n = np.ceil((hi - lo) / step).astype(int) + 1
    xs = lo[0] + np.arange(n[0]) * step
    ys = lo[1] + np.arange(n[1]) * step
    X, Y = np.meshgrid(xs, ys, indexing='ij')
    D = np.empty((n[0], n[1], n[2]), np.float32)
    for k in range(n[2]):
        z = lo[2] + k * step
        P = np.stack([X.ravel(), Y.ravel(), np.full(X.size, z)], 1)
        D[:, :, k] = sdf(P).reshape(X.shape)
    v, f, _, _ = measure.marching_cubes(D, 0.0, spacing=(step, step, step))
    v += lo
    o = L.mesh_obj(name, v, f, mat, parent)   # skimage-Reihenfolge zeigt bei sdf < 0 innen schon nach aussen
    L.merge(o, step * 0.02)
    if smooth_iter:
        m = o.modifiers.new('cs', 'CORRECTIVE_SMOOTH')
        m.iterations = smooth_iter
        m.smooth_type = 'SIMPLE'
        m.use_only_smooth = True
        m.factor = 0.5
        L.apply_mods(o)
    o.data.shade_smooth()
    return o


# ------------------------------------------------------------------ Sockel, Stator, Wicklung, Magnete, Welle

def base_shape():
    from shapely.geometry import Point
    from shapely.ops import unary_union
    parts = [Point(0, 0).buffer(6.9, quad_segs=48)]
    holes = []
    for k in range(4):
        a = math.radians(45 + 90 * k)
        c = (HOLE_R * math.cos(a), HOLE_R * math.sin(a))
        lobe = Point(c).buffer(LOBE_R, quad_segs=48)
        parts.append(lobe.union(Point(0, 0).buffer(3.0)).convex_hull)     # kraeftige Arme (V2)
        holes.append(Point(c).buffer(1.6, quad_segs=48))
    s = unary_union(parts)
    s = s.buffer(0.9, quad_segs=16).buffer(-0.9, quad_segs=16)               # Kehlen zwischen Armen und Mitte
    s = s.difference(unary_union(holes)).difference(Point(0, 0).buffer(3.4, quad_segs=64))
    # Kabelkanal zwischen zwei Augen (Richtung LEAD_ANGLE)
    from shapely.geometry import box
    from shapely import affinity
    ch = affinity.rotate(box(-1.2, -12, 1.2, -4.8), LEAD_ANGLE + 90, origin=(0, 0))
    return s, ch


def build_base(mats, parent):
    shp, channel = base_shape()
    shp = L.densify(shp, 0.2)
    o = L.poly_to_mesh('Base', shp, 0.0, Z_BASE, bevel=0.32, mat=mats['E5_MotorGreenPlain'], parent=parent, bevel_res=4)
    # Stator-Traeger (Dom) mit Kehle
    dome = L.lathe('BaseDome', [(3.4, Z_BASE - 0.2), (6.6, Z_BASE - 0.2), (6.4, Z_BASE + 0.4), (5.6, Z_BASE + 1.0), (5.0, STATOR_Z0 - 0.05),
                                (4.0, STATOR_Z0 - 0.05), (3.4, STATOR_Z0 - 0.05), (3.4, Z_BASE - 0.2)], 160, mats['E5_MotorGreenPlain'], parent)
    o = L.join([o, dome], 'Base')
    L.weighted_normals(o)
    # M3-Innengewinde in den Augen (Flaeche nach innen gekehrt)
    th = []
    for k in range(4):
        a = math.radians(45 + 90 * k)
        t = L.thread_shaft('Thread', 1.6, 0.5, 0.05, Z_BASE - 0.05, n_ang=40, mat=mats['E5_MotorGreenPlain'], depth=0.27, chamfer=0.0)
        L.place(t, (HOLE_R * math.cos(a), HOLE_R * math.sin(a), 0))
        t.data.flip_normals()
        th.append(t)
    return L.join([o] + th, 'Base')


def stator_plate_shape():
    from shapely.geometry import Point, Polygon
    from shapely.ops import unary_union
    parts = [Point(0, 0).buffer(6.3, quad_segs=96)]
    for k in range(N_TEETH):
        a = k * 2 * math.pi / N_TEETH
        ca, sa = math.cos(a), math.sin(a)
        w = 1.0
        neck = Polygon([(5.8 * ca - w * sa, 5.8 * sa + w * ca), (9.9 * ca - w * sa, 9.9 * sa + w * ca),
                        (9.9 * ca + w * sa, 9.9 * sa - w * ca), (5.8 * ca + w * sa, 5.8 * sa - w * ca)])
        half = math.radians(360 / N_TEETH / 2) - 0.70 / 10.95
        arc_o = [(10.95 * math.cos(a + t), 10.95 * math.sin(a + t)) for t in np.linspace(-half, half, 24)]
        arc_i = [(9.55 * math.cos(a + t), 9.55 * math.sin(a + t)) for t in np.linspace(half * 0.92, -half * 0.92, 24)]
        parts += [neck, Polygon(arc_o + arc_i)]
    s = unary_union(parts).buffer(0.25, quad_segs=8).buffer(-0.25, quad_segs=8)
    s = s.difference(Point(0, 0).buffer(4.75, quad_segs=96))
    return L.densify(s, 0.3)


def build_stator(mats, parent):
    """20 Bleche je 0,35 mm (gruen lackiert, Fugen sichtbar) auf Lagerbuchse."""
    shp = stator_plate_shape()
    n = 20
    dz = (STATOR_Z1 - STATOR_Z0) / n
    p0 = L.poly_to_mesh('StatorPlate', shp, 0.0, dz - 0.025, bevel=0.06, mat=mats['E5_StatorEpoxy'], bevel_res=1)
    plates = [p0]
    for i in range(1, n):
        c = L.copy_obj(p0, 'StatorPlate')
        L.place(c, (0, 0, i * dz))
        plates.append(c)
    L.place(p0, (0, 0, 0))
    st = L.join(plates, 'Stator')
    L.place(st, (0, 0, STATOR_Z0))
    st.parent = parent
    # Lagerbuchse (Alu, gruen) innen
    tube = L.lathe('StatorTube', [(3.0, STATOR_Z0 - 0.4), (4.75, STATOR_Z0 - 0.4), (4.75, STATOR_Z1 + 0.6), (3.0, STATOR_Z1 + 0.6)], 128,
                   mats['E5_MotorGreenPlain'], parent, closed=True)
    L.smooth_by_angle(tube, 40)
    return L.join([st, tube], 'Stator')


def coil_path(a, layer, rw):
    """Wendel einer Wicklungslage um den Zahnhals (Breite 2,0 tangential, Hoehe 7 axial), radial fortschreitend."""
    ins = 0.16
    ha = 1.0 + ins + rw * (1 + 1.9 * layer)          # halbe Breite (tangential) der Windung
    hb = (STATOR_Z1 - STATOR_Z0) / 2 + ins + rw * (1 + 1.9 * layer)
    r0, r1 = (6.55 + 0.25 * layer, 9.25 - 0.30 * layer)
    pitch = 2 * rw * 1.04
    turns = max(2.0, (r1 - r0) / pitch)
    if layer % 2:
        r0, r1 = r1, r0
    rc = min(0.9, ha * 0.9)
    per = 56
    loop = L.rrect2(2 * ha, 2 * hb, rc, n=per // 4)   # (t, z) um den Hals
    loop = L.resample(np.hstack([loop, np.zeros((len(loop), 1))]), 0.2, closed=True)[:, :2]
    m = len(loop)
    N = int(turns * m)
    s = np.arange(N + 1) / m
    idx = np.arange(N + 1) % m
    rr = r0 + (r1 - r0) * s / turns
    tt, zz = loop[idx, 0], loop[idx, 1] + (STATOR_Z0 + STATOR_Z1) / 2
    ca, sa = math.cos(a), math.sin(a)
    x = rr * ca - tt * sa
    y = rr * sa + tt * ca
    return np.stack([x, y, zz], 1)


def build_windings(mats, parent, rw=0.21, layers=3, prof_n=8):
    """Kupferlackdraht: je Zahn 3 Lagen echte Wendel (Drahtstruktur sichtbar), dazu Isolierlack-Ecken."""
    objs = []
    prof = L.circle2(rw, prof_n)
    for k in range(N_TEETH):
        a = k * 2 * math.pi / N_TEETH
        for ly in range(layers):
            P = coil_path(a, ly, rw)
            objs.append(L.sweep('Coil', P, prof, mat=mats['E5_Copper'], caps='flat'))
    o = L.join(objs, 'Windings')
    o.parent = parent
    return o


def build_magnets(mats, parent):
    objs = []
    gap = math.radians(2.6)
    seg = 2 * math.pi / N_MAG
    for k in range(N_MAG):
        a0 = k * seg + gap / 2
        a1 = (k + 1) * seg - gap / 2
        from shapely.geometry import Polygon
        pts = [(12.45 * math.cos(t), 12.45 * math.sin(t)) for t in np.linspace(a0, a1, 20)]
        pts += [(11.45 * math.cos(t), 11.45 * math.sin(t)) for t in np.linspace(a1, a0, 20)]
        objs.append(L.poly_to_mesh('Magnet', Polygon(pts), 4.2, 12.1, bevel=0.12, mat=mats['E5_Magnet'], bevel_res=2))
    mg = L.join(objs, 'Magnets')
    ring = L.lathe('BackIron', [(12.45, 3.7), (13.53, 3.7), (13.53, 12.6), (12.45, 12.6)], 160, mats['E5_SteelHard'], closed=True)
    L.smooth_by_angle(ring, 40)
    L.bevel(ring, 0.08, 2, 40)
    o = L.join([mg, ring], 'Magnets')
    o.parent = parent
    return o


def build_bearings(mats, parent):
    out = []
    for z0, h in ((1.2, 3.0), (STATOR_Z1 + 0.6, 3.0)):
        prof = [(2.5, z0), (4.6, z0), (4.6, z0 + 0.35), (4.25, z0 + 0.45), (3.0, z0 + 0.45), (2.85, z0 + 0.35), (2.85, z0 + h - 0.35),
                (3.0, z0 + h - 0.45), (4.25, z0 + h - 0.45), (4.6, z0 + h - 0.35), (4.6, z0 + h), (2.5, z0 + h)]
        b = L.lathe('Bearing', prof, 128, mats['E5_SteelHard'], closed=True)
        L.smooth_by_angle(b, 30)
        sh = L.lathe('BearingShield', [(3.0, z0 + 0.42), (4.25, z0 + 0.42)], 128, mats['E5_BearingShield'])
        sh2 = L.lathe('BearingShield', [(4.25, z0 + h - 0.42), (3.0, z0 + h - 0.42)], 128, mats['E5_BearingShield'])
        out += [b, sh, sh2]
    o = L.join(out, 'Bearings')
    o.parent = parent
    return o


def build_shaft(mats, parent):
    zt0 = Z_SHAFT_TOP - THREAD_LEN
    sm = L.lathe('ShaftSmooth', [(0.0, 1.0), (1.9, 1.0), (2.2, 1.3), (R_SHAFT, 1.6), (R_SHAFT, zt0 - 0.15), (R_SHAFT - 0.12, zt0)], 192,
                 mats['E5_Titanium'])
    th = L.thread_shaft('ShaftThread', R_SHAFT, 0.8, zt0, Z_SHAFT_TOP, n_ang=192, mat=mats['E5_Titanium'], bore=1.45, chamfer=0.45)
    o = L.join([sm, th], 'Shaft')
    L.merge(o, 0.01)
    o.parent = parent
    return o


def build_bottom_screw(mats, parent):
    """M3 Linsenkopf mit Innensechskant (haelt die Welle), sitzt im Sockel unten."""
    # Kuppel von unten gesehen: flache Unterseite oben am Lager, Wolbung nach unten
    prof = [(0.0, 0.35)] + [(2.7 * math.sin(t), 1.6 - 1.25 * math.cos(t)) for t in np.linspace(0, math.pi / 2, 14)][1:] + [(0.0, 1.6)]
    o = L.lathe('BottomScrew', prof, 128, mats['E5_BlackOxide'])
    hexc = L.cyl('hex', 1.0, 2.0, (0, 0, 0.6), n=6, mat=mats['E5_BlackOxide'])
    L.boolean(o, hexc)
    L.smooth_by_angle(o, 35)
    o.parent = parent
    return o


def build_leads(mats, parent, out_len=10.0):
    """Drei Motorleitungen (24 AWG Silikon schwarz) aus der Wicklung durch den Kanal im Sockel nach aussen, Schrumpfschlauch."""
    objs = []
    a = math.radians(LEAD_ANGLE)
    ca, sa = math.cos(a), math.sin(a)
    rw = 0.42
    ends = []
    for j, off in enumerate((-0.95, 0.0, 0.95)):
        tx, ty = -sa * off, ca * off
        pts = np.array([(6.6 * ca + tx, 6.6 * sa + ty, STATOR_Z0 + 0.2), (7.4 * ca + tx, 7.4 * sa + ty, 3.4), (8.6 * ca + tx, 8.6 * sa + ty, 1.4),
                        (10.5 * ca + tx, 10.5 * sa + ty, 0.9), ((10.5 + out_len) * ca + tx, (10.5 + out_len) * sa + ty, 0.9)])
        P = L.resample(L.catmull(pts, 10), 0.2)
        objs.append(L.sweep('Lead', P, L.circle2(rw, 16), mat=mats['E5_SiliconeBlack'], caps='round'))
        ends.append(tuple(P[-1]))
    sh = L.sweep('LeadShrink', L.resample(np.array([(11.2 * ca, 11.2 * sa, 0.9), ((11.2 + 6.0) * ca, (11.2 + 6.0) * sa, 0.9)]), 0.2),
                 L.rrect2(3 * 0.95 + 2 * rw + 0.35, 2 * rw + 0.3, 0.42, 6), mat=mats['E5_Heatshrink'], caps='flat')
    o = L.join(objs + [sh], 'Leads')
    o.parent = parent
    return o, ends


def build_prop_nut(mats, name='PropNut'):
    """M5 Flansch-Sicherungsmutter (5,8 mm): Flansch 10 mm, SW 8, Klemmring oben; Innengewinde angedeutet."""
    flange = L.lathe(name + '_F', [(2.5, 0.0), (4.85, 0.0), (5.0, 0.15), (5.0, 1.0), (4.6, 1.35), (2.5, 1.35)], 128, mats['E5_SteelBrushed'], closed=True)
    L.smooth_by_angle(flange, 35)
    hx = L.cyl(name + '_H', 8.0 / math.sqrt(3), 3.4, (0, 0, 1.35 + 1.7), n=6, mat=mats['E5_SteelBrushed'])
    # Sechskant-Kanten 30 Grad angefast (Kegelschnitt)
    cone = L.lathe('cone', [(0, 4.75), (3.9, 4.75), (5.6, 3.05), (5.6, 6.0), (0, 6.0)], 96, closed=False)
    L.boolean(hx, cone)
    L.bevel(hx, 0.12, 2, 30)
    top = L.lathe(name + '_T', [(2.5, 4.75), (3.75, 4.75), (3.75, 5.5), (3.55, 5.8), (2.5, 5.8)], 128, mats['E5_SteelBrushed'], closed=True)
    L.smooth_by_angle(top, 35)
    bore = L.thread_shaft('nt', 2.5, 0.8, 0.0, 5.8, n_ang=96, mat=mats['E5_SteelBrushed'], depth=0.45, chamfer=0.0)
    bore.data.flip_normals()
    o = L.join([flange, hx, top, bore], name)
    L.merge(o, 0.005)
    hole = L.cyl('h', 2.15, 7.0, (0, 0, 2.9), n=96)
    L.boolean(o, hole)
    return o


# ------------------------------------------------------------------ Zusammenbau

def build_motor(mats, key='M', bell_step=0.07):
    """Gibt (root, rotor) zurueck: root (Empty im Sockelboden, Motor-lokal) mit Stator-Teilen; rotor = drehende Gruppe."""
    root = L.empty('MEPS_SZ2207_' + key)
    stat = L.empty('Motor_Stator_' + key, root)
    rot = L.empty('Motor_Bell_' + key, root)
    build_base(mats, stat)
    build_stator(mats, stat)
    build_windings(mats, stat)
    build_bearings(mats, stat)
    _, ends = build_leads(mats, stat)
    build_bell('Bell', mats['E5_MotorGreen'], rot, bell_step)
    build_magnets(mats, rot)
    build_shaft(mats, rot)
    build_bottom_screw(mats, rot)
    root['lead_ends'] = repr(ends)
    return root, rot
