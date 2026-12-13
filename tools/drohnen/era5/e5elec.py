"""Elektronik, Propeller, Akku und Kleinteile fuer ERA 5 O4 MEPS (mm, Rahmenkoordinaten wie e5frame).

Belegt (Herstellerangaben): DJI O4 Air Unit Pro Sendemodul 33,5 x 33,5 x 13 mm, Kamera 25,55 x 20 x 23,3 mm, Antennen 110 mm,
Koax 130 mm; Propeller MEPS SZ5145 (5,1" = 129,5 mm, Steigung 4,5", 3 Blatt); Akku 6S 1300 mAh.
Beispiel-Stack (Nutzervorgabe Abschnitt 7, wie im MEPS-Beispielaufbau): F7-FC + 60A-4in1-ESC 30,5 mm, ESC passend zu
SZ2207 V2 1750KV (Spitzenstrom 34,7 A je Motor laut MEPS). Bauteilformen der Platinen und des ELRS-Empfaengers geschaetzt.
"""
import math

import numpy as np
from mathutils import Matrix, Vector

import e5frame as F
import e5lib as L

# ------------------------------------------------------------------ Propeller SZ5145 (3 Blatt), echte Verwindung

PROP_R = 129.5 / 2
PROP_PITCH = 4.5 * 25.4


def airfoil(n=28):
    """Duennes, gewoelbtes Profil (Clark-Y-aehnlich, 8 % dick), Sehne 0..1 entlang x, Dicke in y; geschlossen."""
    t = np.linspace(0, math.pi, n)
    x = 0.5 * (1 - np.cos(t))
    th = 0.08 * (2.969 * np.sqrt(x) - 1.26 * x - 3.516 * x ** 2 + 2.843 * x ** 3 - 1.036 * x ** 4) / 0.2 * 0.5
    camber = 0.045 * 4 * x * (1 - x)
    up = np.stack([x, camber + th], 1)
    lo = np.stack([x, camber - th * 0.55], 1)
    return np.vstack([up[::-1], lo[1:-1]])


def blade_mesh(name, mat, ccw=False, ns=46):
    """Ein Blatt: Stationen r = 7..R, Sehne c(r), Anstellwinkel atan(P/(2 pi r)), Pfeilung; Gitter -> Mesh, Spitze gerundet.
    Drehsinn CW (von oben gesehen im Uhrzeigersinn): Vorderkante zeigt in -Winkelrichtung."""
    af = airfoil(30)
    m = len(af)
    rs = 7.0 + (PROP_R - 7.0) * (1 - np.cos(np.linspace(0, math.pi / 2, ns)))
    V = []
    for r in rs:
        s = (r - 7.0) / (PROP_R - 7.0)
        chord = 9.5 + 9.0 * math.sin(math.pi * min(1.0, s * 1.25)) ** 0.8 - 4.0 * s
        if s > 0.86:
            chord *= math.sqrt(max(0.0, 1 - ((s - 0.86) / 0.14) ** 2)) * 0.9 + 0.1
        thick = 2.2 - 1.4 * s
        beta = math.atan(PROP_PITCH / (2 * math.pi * r))
        sweep = -3.0 * s ** 2                                      # Spitze leicht nach hinten gepfeilt (gegen die Drehrichtung)
        pts = []
        for (x, y) in af:
            cx = (x - 0.32) * chord
            cy = y / 0.08 * thick * 0.5
            # Sehne in der Tangentialebene: Vorderkante bei +Winkel und hoeher (Anstellwinkel beta), Woelbung nach oben
            t = -cx * math.cos(beta) - cy * math.sin(beta)
            z = -cx * math.sin(beta) + cy * math.cos(beta)
            pts.append((r, t + sweep, z))
        V.append(pts)
    V = np.array(V)                                                # (ns, m, 3): x = r, y = tangential, z = axial
    verts = []
    for i in range(ns):
        for j in range(m):
            r, t, z = V[i, j]
            verts.append((r, t, z + 3.6))
    F_ = []
    for i in range(ns - 1):
        for j in range(m):
            j1 = (j + 1) % m
            F_.append((i * m + j, i * m + j1, (i + 1) * m + j1, (i + 1) * m + j))
    tip = len(verts)
    verts.append(tuple(V[-1].mean(0) + np.array([0.2, 0, 3.6])))
    for j in range(m):
        F_.append(((ns - 1) * m + j, (ns - 1) * m + (j + 1) % m, tip))
    o = L.mesh_obj(name, verts, F_, mat)
    if not ccw:                                                   # gebaut fuer Linkslauf (CCW); CW = gespiegelt
        o.data.transform(Matrix.Scale(-1, 4, (0, 1, 0)))
        o.data.flip_normals()
    return o


def prop(name, mats, ccw=False):
    """Propeller mit Drehpunkt auf der Wellenachse (z = 0 Unterseite Nabe). Nabe 13 mm, 7,5 mm hoch, Bohrung 5 mm."""
    blades = []
    for k in range(3):
        b = blade_mesh('Blade', mats['E5_PropSmoke'], ccw)
        b.data.transform(Matrix.Rotation(k * 2 * math.pi / 3, 4, 'Z'))
        blades.append(b)
    hub = L.lathe('Hub', [(2.55, 0.0), (6.0, 0.0), (6.5, 0.4), (6.5, 6.6), (6.0, 7.5), (2.55, 7.5)], 96, mats['E5_PropSmoke'], closed=True)
    L.smooth_by_angle(hub, 35)
    o = L.join(blades + [hub], name)
    L.merge(o, 0.01)
    # Uebergang Blatt/Nabe glatt: Voxel-Remesh der Wurzel waere zu grob; Nabe ueberlappt die Wurzel (7 mm), sichtbar sauber
    return o


def prop_broken(name, mats, ccw=False):
    """Gebrochener Propeller (Spiel: nach hartem Aufprall): ein Blatt bei 55 % abgebrochen."""
    o = prop(name, mats, ccw)
    cut = L.box('cut', (80, 80, 40), (40 + PROP_R * 0.55, 0, 3), None)
    L.boolean(o, cut)
    return o


# ------------------------------------------------------------------ DJI O4 Kamera, Air Unit, Antennen

def set_uv(o, uvs):
    """UV je Ecke einer Einzelflaeche (Abziehbild aus dem Atlas)."""
    uv = o.data.uv_layers.new(name='UVMap').data
    for li, lp in enumerate(o.data.loops):
        uv[li].uv = uvs[lp.vertex_index]
    return o


def o4_camera(mats, parent):
    """O4-Kamera (25,55 tief x 20 breit x 23,3 hoch): Gehaeuse, mehrstufiger Objektivring, gewoelbtes Glas, Seitenohren mit M2,
    Aufdruck '1/1.3 F2.8' (Atlas o4_labels). Ursprung = Neigungsachse; Blick nach +Y."""
    g = L.empty('DJI_O4_Camera', parent)
    body = L.box('O4Cam_Body', (20.0, 18.5, 23.3), (0, -4.2, 0.0), mats['E5_O4Plastic'], g, bev=2.2, seg=4)
    face = L.box('O4Cam_Face', (19.4, 3.0, 22.6), (0, 5.6, 0.0), mats['E5_O4Plastic'], g, bev=1.6, seg=4)
    # Objektiv: mehrstufiger Ring (Lathe), Glas gewoelbt, innen Linsenbeschichtung
    prof = [(0.0, 0.0), (7.6, 0.0), (7.6, 0.6), (7.0, 1.2), (6.9, 2.8), (6.3, 3.3), (6.2, 4.6), (5.6, 5.0), (5.2, 5.2), (4.9, 5.0)]
    ring = L.lathe('O4Cam_LensRing', prof, 128, mats['E5_LensBarrel'])
    L.smooth_by_angle(ring, 30)
    glass = L.lathe('O4Cam_Glass', [(4.95, 4.95)] + [(4.95 * math.cos(t), 4.95 + 1.6 * math.sin(t)) for t in np.linspace(0.05, math.pi / 2, 12)],
                    128, mats['E5_Glass'])
    coat = L.lathe('O4Cam_Coat', [(4.6, 4.2)] + [(4.6 * math.cos(t), 4.2 + 1.2 * math.sin(t)) for t in np.linspace(0.05, math.pi / 2, 10)],
                   96, mats['E5_LensCoat'])
    for o in (ring, glass, coat):
        o.data.transform(Matrix.Translation((0, 0, 7.1)))
        o.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'X'))
        o.parent = g
    # Seitenohren mit M2-Schrauben (Neigungsachse x)
    for sx in (-1, 1):
        ear = L.cyl('O4Cam_Ear', 3.0, 1.2, (sx * 10.4, 0.0, 0.0), n=48, mat=mats['E5_O4Plastic'], parent=g, axis='X', bev=0.3)
        scr = L.cyl('O4Cam_Screw', 1.9, 1.0, (sx * 11.5, 0.0, 0.0), n=32, mat=mats['E5_ScrewBlack'], parent=g, axis='X', bev=0.3)
    # Aufdruck seitlich (Decal-Flaeche mit Atlas-UV, Feld B)
    lab = L.mesh_obj('O4Cam_Print', [(10.02, -9, -5), (10.02, 1, -5), (10.02, 1, 5), (10.02, -9, 5)], [(0, 1, 2, 3)], mats['E5_O4Label'], g, smooth=False)
    set_uv(lab, [(0.625, 0.625), (0.875, 0.625), (0.875, 0.875), (0.625, 0.875)])       # Atlas Feld B
    # Kamerakabel (Koax) hinten
    path = np.array([(0, -13.4, -2.0), (0, -18, -3.0), (0, -24, -9.0), (2, -32, -12.0)])
    L.sweep('O4Cam_Cable', L.resample(L.catmull(path, 10), 0.3), L.circle2(0.9, 16), mat=mats['E5_SiliconeBlack'], parent=g)
    return g


def o4_air_unit(mats, parent, center):
    """Sendemodul 33,5 x 33,5 x 13: Metalldeckel mit Kuehlrippen, Eckaugen (25,5), USB-C, SD-Slot, zwei Antennenbuchsen, Label."""
    cx, cy, z0 = center
    g = L.empty('DJI_O4_AirUnit', parent)
    base = L.box('O4AU_Body', (33.5, 33.5, 7.0), (cx, cy, z0 + 3.5), mats['E5_O4Metal'], g, bev=1.8, seg=4)
    top = L.box('O4AU_Top', (28.0, 28.0, 2.0), (cx, cy, z0 + 7.8), mats['E5_O4Metal'], g, bev=0.8, seg=3)
    fins = []
    for i in range(9):                                     # Kuehlrippen quer
        y = cy - 13.5 + i * 3.375
        for sx in (-1, 1):
            fins.append(L.box('fin', (5.5, 1.2, 4.0), (cx + sx * 13.2, y, z0 + 9.0), mats['E5_O4Metal'], None, bev=0.35, seg=2))
    L.join(fins, 'O4AU_Fins').parent = g
    for sx in (-1, 1):
        for sy in (-1, 1):
            L.cyl('O4AU_Boss', 2.6, 7.6, (cx + sx * 12.75, cy + sy * 12.75, z0 + 3.8), n=48, mat=mats['E5_O4Metal'], parent=g, bev=0.4)
    # Label (Atlas Feld A) auf dem Deckel
    s = 7.0
    lab = L.mesh_obj('O4AU_Label', [(cx - s, cy - s, z0 + 8.82), (cx + s, cy - s, z0 + 8.82), (cx + s, cy + s, z0 + 8.82), (cx - s, cy + s, z0 + 8.82)],
               [(0, 1, 2, 3)], mats['E5_O4Label'], g, smooth=False)
    set_uv(lab, [(0.075, 0.575), (0.425, 0.575), (0.425, 0.925), (0.075, 0.925)])   # Atlas Feld A
    # USB-C (hinten links), SD-Slot, Antennenbuchsen (hinten), 3-in-1-Stecker (vorn)
    L.box('O4AU_USBC', (9.0, 1.2, 3.4), (cx - 6.0, cy - 16.95, z0 + 3.4), mats['E5_SteelBrushed'], g, bev=0.5, seg=3)
    L.box('O4AU_USBC_in', (7.6, 0.6, 2.2), (cx - 6.0, cy - 17.3, z0 + 3.4), mats['E5_Chip'], g, bev=0.3, seg=2)
    L.box('O4AU_SD', (12.0, 0.8, 1.6), (cx + 7.0, cy - 16.95, z0 + 2.0), mats['E5_Chip'], g, bev=0.2, seg=1)
    for sx in (-1, 1):
        L.cyl('O4AU_AntPort', 1.6, 2.2, (cx + sx * 9.0, cy - 16.0, z0 + 10.2), n=32, mat=mats['E5_Gold'], parent=g)
    L.box('O4AU_Plug', (8.0, 2.4, 3.0), (cx, cy + 17.2, z0 + 2.8), mats['E5_ConnectorWhite'], g, bev=0.3, seg=2)
    return g


def o4_antenna(name, mats, base, tip_dir, length=110.0, via=None):
    """Koax 110 mm (Kabel 1,8 mm) mit Antennenkappe (Durchmesser 12, 22 lang) und Knickschutz; base -> Richtung tip_dir."""
    d = np.asarray(tip_dir, float)
    d /= np.linalg.norm(d)
    b = np.asarray(base, float)
    if via is None:
        pts = np.array([b, b + d * 20 + np.array([0, 0, 2]), b + d * (length - 26)])
    else:                                      # erst nach hinten zum Halter, dann in Richtung d
        v = np.asarray(via, float)
        pts = np.array([b, (b + v) / 2 + np.array([0, 0, -1.0]), v, v + d * max(20.0, length - 26 - np.linalg.norm(v - b))])
    P = L.resample(L.catmull(pts, 10), 0.4)
    coax = L.sweep(name + '_Coax', P, L.circle2(0.95, 16), mat=mats['E5_SiliconeBlack'])
    # sichtbarer Antennenschaft: schwarze Huelle 3,4 mm ueber dem Koax (wie am Original, Foto 1 und 3)
    n0 = int(len(P) * 0.30)
    sleeve = L.sweep(name + '_Sleeve', P[n0:], L.circle2(1.7, 24), mat=mats['E5_RubberBlack'], caps='round') if len(P) - n0 > 2 else None
    boot = L.lathe(name + '_Boot', [(0.0, -6.0), (1.6, -6.0), (2.2, -1.0), (3.4, 0.0), (0.0, 0.0)], 48, mats['E5_RubberBlack'])
    cap = L.lathe(name + '_Cap', [(0.0, 0.0), (4.6, 0.0), (6.0, 2.0), (6.1, 18.5), (5.2, 21.0), (3.0, 22.0), (0.0, 22.2)], 96, mats['E5_RubberBlack'])
    L.smooth_by_angle(cap, 40)
    M = Matrix.Translation(tuple(P[-1])) @ Vector((0, 0, 1)).rotation_difference(Vector(tuple(d))).to_matrix().to_4x4()
    for o in (boot, cap):
        o.data.transform(M)
    return L.join([x for x in (coax, sleeve, boot, cap) if x is not None], name)


# ------------------------------------------------------------------ Stack, Empfaenger

def pcb(name, mats, matname, center, z0, size=36.0, t=1.6):
    from shapely.geometry import Point, Polygon
    from shapely.ops import unary_union
    s = Polygon(L.rrect2(size, size, 2.5, 8))
    h = 30.5 / 2
    s = s.difference(unary_union([Point(sx * h, sy * h).buffer(1.6, quad_segs=24) for sx in (-1, 1) for sy in (-1, 1)]))
    o = L.poly_to_mesh(name, s, z0, z0 + t, bevel=0.15, mat=mats[matname], bevel_res=1)
    L.split_mat_by_normal(o, mats['E5_PCBEdge'], 0.5)
    L.uv_planar(o, (0, 1), 1.0 / size, (0.5, 0.5))
    L.place(o, (center[0], center[1], 0))
    return o


def stack(mats, parent):
    """ESC 60A 4in1 unten (MOSFETs, Kondensatoren, Loetpads), FC F7 oben (MCU, Gyro, Stecker); Gummigrommets, M3-Schrauben."""
    cx, cy = F.STACK_C
    g_esc = L.empty('ESC', parent)
    g_fc = L.empty('FlightController', parent)
    z_esc = F.Z_BP1 + 3.0
    z_fc = z_esc + 1.6 + 6.0
    pcb('ESC_PCB', mats, 'E5_PCB_ESC', (cx, cy), z_esc).parent = g_esc
    pcb('FC_PCB', mats, 'E5_PCB_FC', (cx, cy), z_fc).parent = g_fc
    parts = []
    rng = np.random.default_rng(11)
    # ESC: 24 MOSFETs (5x6 PDFN) oben, Treiber, Kondensatoren
    for q in range(4):
        qx, qy = (-1 if q in (0, 2) else 1), (-1 if q < 2 else 1)
        for i in range(3):
            for j in range(2):
                x = cx + qx * (6.5 + i * 3.9 - 3.9)
                y = cy + qy * (9.8 + j * 5.0)
                parts.append(L.box('mos', (3.3, 4.4, 1.0), (x, y, z_esc + 1.6 + 0.5), mats['E5_Mosfet'], None, bev=0.12, seg=1))
                parts.append(L.box('mtab', (3.0, 0.9, 0.25), (x, y + 2.5, z_esc + 1.6 + 0.12), mats['E5_Solder'], None))
        parts.append(L.box('drv', (3.0, 3.0, 0.8), (cx + qx * 4.0, cy + qy * 4.0, z_esc + 2.0), mats['E5_Chip'], None, bev=0.1, seg=1))
    parts.append(L.box('mcu_esc', (5.0, 5.0, 0.9), (cx, cy, z_esc + 2.05), mats['E5_Chip'], None, bev=0.1, seg=1))
    for k in range(14):
        x, y = rng.uniform(-13, 13, 2)
        if abs(x) < 3 and abs(y) < 3:
            continue
        parts.append(L.box('cap', (1.0, 0.5, 0.5), (cx + x, cy + y, z_esc + 1.85), mats['E5_CapCeramic'], None))
    L.join(parts, 'ESC_Parts').parent = g_esc
    # Loetstellen an den Motorpads und Akkupads (Lotkuppen)
    sol = []
    for (px, py) in ((-13.8, -8.5), (13.8, -8.5), (-13.8, 8.5), (13.8, 8.5)):
        for k in range(3):
            s = L.lathe('sol', [(0.0, 0.0), (1.05, 0.0), (0.9, 0.4), (0.5, 0.75), (0.0, 0.85)], 24, mats['E5_Solder'])
            L.place(s, (cx + px, cy + py - 2.9 + k * 2.9, z_esc + 1.6))
            sol.append(s)
    L.join(sol, 'ESC_Solder').parent = g_esc
    # FC: MCU (LQFP64 mit Beinchen), Gyro, Baro, Stecker, Kondensatoren, LEDs
    parts = []
    parts.append(L.box('mcu', (10.0, 10.0, 1.4), (cx, cy, z_fc + 1.6 + 0.7), mats['E5_Chip'], None, bev=0.15, seg=1))
    for side in range(4):
        for i in range(16):
            off = (i - 7.5) * 0.5
            if side < 2:
                x, y = cx + off, cy + (5.6 if side == 0 else -5.6)
                sz = (0.22, 1.2, 0.18)
            else:
                x, y = cx + (5.6 if side == 2 else -5.6), cy + off
                sz = (1.2, 0.22, 0.18)
            parts.append(L.box('pin', sz, (x, y, z_fc + 1.6 + 0.12), mats['E5_Solder'], None))
    parts.append(L.box('gyro', (3.0, 3.0, 0.9), (cx + 9.0, cy - 9.0, z_fc + 2.05), mats['E5_Chip'], None, bev=0.1, seg=1))
    parts.append(L.box('baro', (2.0, 2.5, 0.8), (cx - 9.0, cy - 9.5, z_fc + 2.0), mats['E5_ConnectorWhite'], None, bev=0.1, seg=1))
    for (x, y, w, d) in ((-9.0, 13.0, 8.0, 3.2), (9.0, 13.0, 6.0, 3.2), (0.0, -14.0, 9.0, 3.2)):
        parts.append(L.box('jst', (w, d, 2.4), (cx + x, cy + y, z_fc + 2.8), mats['E5_ConnectorWhite'], None, bev=0.15, seg=1))
    for k in range(22):
        x, y = rng.uniform(-14, 14, 2)
        if abs(x) < 7 and abs(y) < 7:
            continue
        parts.append(L.box('cap', (1.0, 0.5, 0.5), (cx + x, cy + y, z_fc + 1.85), mats['E5_CapCeramic'], None))
    L.join(parts, 'FC_Parts').parent = g_fc
    # Grommets und Mutter
    hw = []
    h = 30.5 / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = cx + sx * h, cy + sy * h
            for z0, z1 in ((F.Z_BP1, z_esc), (z_esc + 1.6, z_fc)):
                gr = L.lathe('grommet', [(1.6, z0), (2.6, z0), (2.3, (z0 + z1) / 2), (2.6, z1), (1.6, z1)], 32, mats['E5_RubberBlack'], closed=True)
                L.place(gr, (x, y, 0))
                hw.append(gr)
            nt = F.nut_m3('nut', mats, lock=True)
            L.place(nt, (x, y, z_fc + 1.6))
            hw.append(nt)
    L.join(hw, 'Stack_Hardware').parent = g_fc
    return g_esc, g_fc, z_esc, z_fc


def receiver(mats, parent, at):
    g = L.empty('Receiver', parent)
    x, y, z = at
    L.box('RX_PCB', (11.0, 18.0, 1.0), (x, y, z + 0.5), mats['E5_PCB_FC'], g, bev=0.1, seg=1)
    L.box('RX_Chip', (4.0, 4.0, 0.8), (x, y + 2.0, z + 1.4), mats['E5_Chip'], g, bev=0.1, seg=1)
    L.box('RX_TCXO', (2.0, 1.6, 0.6), (x - 2.5, y - 3.0, z + 1.3), mats['E5_SteelBrushed'], g, bev=0.05, seg=1)
    L.box('RX_Shrink', (12.6, 20.0, 3.0), (x, y, z + 1.3), mats['E5_HeatshrinkClear'], g, bev=0.9, seg=3)
    # ELRS-Antenne: T-Dipol (zwei Drahtenden 2x 31 mm, Schrumpfschlauch-Enden)
    base = np.array([x, y - 10.5, z + 1.0])
    pts = np.array([base, base + (0, -6, 3), base + (0, -14, 12)])
    L.sweep('RX_Coax', L.resample(L.catmull(pts, 8), 0.3), L.circle2(0.55, 12), mat=mats['E5_SiliconeBlack'], parent=g)
    tee = pts[-1]
    for sx in (-1, 1):
        a = np.array([tee, tee + (sx * 15.5, -3.0, 4.0), tee + (sx * 31.0, -6.0, 8.0)])
        L.sweep('RX_Dipole', L.resample(L.catmull(a, 8), 0.3), L.circle2(0.65, 12), mat=mats['E5_Heatshrink'], parent=g)
    return g


# ------------------------------------------------------------------ Akku, Gurte, Kabel

BAT = dict(L=75.0, W=35.0, H=38.0)


def battery(mats, parent, y0=-12.0):
    """6S 1300 mAh: sechs Pouch-Zellen (gestapelt, sichtbare Zellkanten), Schrumpfschlauch mit Etikett, Hauptleitungen 12 AWG
    mit XT60, Balancerkabel 7-polig."""
    g = L.empty('Battery', parent)
    Lb, W, H = BAT['L'], BAT['W'], BAT['H']
    z0 = F.Z_TP1 + 1.0
    cells = []
    for i in range(6):
        c = L.box('Cell', (W - 0.4, Lb - 0.6, H / 6 - 0.5), (0, y0, z0 + (i + 0.5) * H / 6), mats['E5_BatteryWrap'], None, bev=1.6, seg=4)
        cells.append(c)
    wrap = L.box('Battery_Wrap', (W, Lb, H), (0, y0, z0 + H / 2), mats['E5_BatteryWrap'], None, bev=3.0, seg=6)
    # Abwicklung: Oberseite (v 0.5..1) Etikett, Seiten (v 0..0.5) Zellkanten
    me = wrap.data
    uv = me.uv_layers.new(name='UVMap').data
    for p in me.polygons:
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if p.normal.z > 0.7:
                uv[li].uv = (0.5 + (co.y - y0) / Lb * 0.95, 0.75 - co.x / W * 0.45)
            else:
                uv[li].uv = (((co.y - y0) / Lb + 0.5) * 0.5 + (0.5 if co.x > 0 else 0.0), (co.z - z0) / H * 0.5)
    o = wrap
    o.name = o.data.name = 'Battery_Pack'
    cg = L.empty('Battery_Cells', g)
    for c in cells:                                 # Zellen nur fuer die Explosionsansicht (sonst in der Huelle verborgen)
        c.parent = cg
        c.hide_render = True
    o.parent = g
    # Leitungen hinten oben (wie Nutzerfoto: XT60 hinten am Akku), Stecker liegt hinter dem Akku
    yb = y0 - Lb / 2
    zl = z0 + H - 7.0
    for sx, matn in ((-1, 'E5_SiliconeBlack'), (1, 'E5_SiliconeRed')):
        pts = np.array([(sx * 3.6, yb + 3, zl), (sx * 3.6, yb - 4, zl), (sx * 3.6, yb - 10, zl - 1.0), (sx * 3.6, yb - 14, zl - 2.0)])
        L.sweep('Bat_Lead', L.resample(L.catmull(pts, 10), 0.3), L.circle2(1.75, 20), mat=mats[matn], parent=g)
    xt = xt60(mats, 'Bat_XT60', female=True)
    xt.data.transform(Matrix.Rotation(math.radians(90), 4, 'X'))     # Steckrichtung nach hinten (-Y)
    L.place(xt, (0, yb - 14.0, zl - 2.0))
    xt.parent = g
    bal = np.array([(9.0, yb + 1, z0 + H - 3), (11.0, yb - 6, z0 + H), (10.0, yb - 2, z0 + H + 3), (6.0, yb + 10, z0 + H + 1.2)])
    L.sweep('Bat_Balance', L.resample(L.catmull(bal, 10), 0.3), L.rrect2(7 * 1.0, 1.0, 0.45, 3), mat=mats['E5_SiliconeBlack'], parent=g)
    L.box('Bat_BalancePlug', (9.6, 4.5, 5.6), (6.0, yb + 13, z0 + H + 2.2), mats['E5_ConnectorWhite'], g, bev=0.3, seg=2)
    return g


def xt60(mats, name, female=False):
    """XT60 (gelb, Nylon): Gehaeuse 15,5 x 8 x 16, abgeschraegte Seite (Polung), Messingkontakte."""
    from shapely.geometry import Polygon
    prof = Polygon([(-7.75, -4.0), (5.0, -4.0), (7.75, -1.3), (7.75, 1.3), (5.0, 4.0), (-7.75, 4.0)]).buffer(0.4, quad_segs=6).buffer(-0.4, quad_segs=6)
    body = L.poly_to_mesh(name, prof, 0.0, 16.0, bevel=0.5, mat=mats['E5_XT60'], bevel_res=2)
    pins = []
    for sx in (-1, 1):
        p = L.cyl('pin', 1.75 if female else 1.5, 6.0, (sx * 3.6, 0, -2.0 if female else 17.5), n=24, mat=mats['E5_Brass'])
        pins.append(p)
    return L.join([body] + pins, name)


def strap(name, mats, y, width=14.0):
    """Nylon-Kevlar-Gurt (250 mm, gummiert) um Akku und Deckplatte, durch die Schlitze der Deckplatte, Metallschnalle seitlich."""
    W, H = BAT['W'], BAT['H']
    zt = F.Z_TP1 + 1.0 + H
    zb = F.Z_TP0 - 1.1
    xs = 13.5
    loop = [(-W / 2 - 0.9, F.Z_TP1 + 1.0), (-W / 2 - 0.9, zt - 2.5), (-W / 2 + 2.0, zt + 0.9), (W / 2 - 2.0, zt + 0.9), (W / 2 + 0.9, zt - 2.5),
            (W / 2 + 0.9, F.Z_TP1 + 1.0), (xs + 0.9, F.Z_TP1 + 0.4), (xs + 0.6, zb + 1.0), (xs - 1.0, zb), (-xs + 1.0, zb), (-xs - 0.6, zb + 1.0),
            (-xs - 0.9, F.Z_TP1 + 0.4)]
    P2 = L.catmull(np.array(loop), 8, closed=True)
    P = np.array([(x, y, z) for x, z in P2])
    P = L.resample(P, 0.5, closed=True)
    o = L.sweep(name, P, L.rrect2(1.3, width, 0.5, 3), closed=True, mat=mats['E5_Strap'], up=(0, 1, 0))   # duenn radial, breit laengs
    # UV laengs des Gurts (Gewebe), quer
    me = o.data
    uvl = me.uv_layers.new(name='UVMap').data
    n = len(P)
    m = len(me.vertices) // n
    for p in me.polygons:
        for li in p.loop_indices:
            vi = me.loops[li].vertex_index
            i, j = vi // m, vi % m
            uvl[li].uv = (i * 0.5 / 8.0, j / m * width / 8.0)
    L.smooth_by_angle(o, 50)
    # Schnalle (geschweisst, Metall) und Klettlage oben
    bk = L.sweep(name + '_Buckle', L.resample(np.array([(W / 2 + 1.6, y - width / 2 - 1.5, zt - 8), (W / 2 + 1.6, y + width / 2 + 1.5, zt - 8)]), 0.5),
                 L.circle2(0.8, 12), mat=mats['E5_Buckle'], caps='round')
    ring = L.sweep(name + '_BuckleRing', L.catmull(np.array([(W / 2 + 1.6, y - width / 2 - 1.5, zt - 8), (W / 2 + 1.6, y - width / 2 - 1.5, zt - 15),
                                                             (W / 2 + 1.6, y + width / 2 + 1.5, zt - 15), (W / 2 + 1.6, y + width / 2 + 1.5, zt - 8)]), 6),
                   L.circle2(0.8, 12), mat=mats['E5_Buckle'], caps='round')
    vel = L.box(name + '_Velcro', (W - 6, width - 1.0, 0.8), (0, y, zt + 1.6), mats['E5_Velcro'], None, bev=0.3, seg=2)
    L.uv_box(vel, 1 / 8.0)
    return L.join([o, bk, ring, vel], name)


def wire(name, mats, pts, r, matname, sub=10):
    P = L.resample(L.catmull(np.asarray(pts, float), sub), max(0.25, r * 0.5))
    return L.sweep(name, P, L.circle2(r, 16), mat=mats[matname])


def motor_wiring(mats, parent, k, lead_end, esc_pad):
    """Drei Motorleitungen vom Motor unter dem Kabelschutz entlang des Arms zu den ESC-Pads (leicht verdrillt, rund)."""
    o, u, v = F.arm_frame(k)
    a = np.array([lead_end[0], lead_end[1], lead_end[2]])
    pts_c = [a, a + np.r_[-v * 8, 0], np.r_[o + v * 50, F.Z_ARM1 + 1.2], np.r_[o + v * 20, F.Z_ARM1 + 1.2],
             np.r_[o + v * 6, F.Z_BP1 + 2.0], np.asarray(esc_pad, float)]
    objs = []
    for j, off in enumerate((-1.0, 0.0, 1.0)):
        sh = np.r_[u * off, 0]
        pts = [p + sh * (1.0 if i < len(pts_c) - 1 else 0.3) for i, p in enumerate(pts_c)]
        pts[-1] = pts[-1] + np.array([0, (j - 1) * 2.9, 0])
        objs.append(wire('MotorWire_%s_%d' % (k, j), mats, pts, 0.42, 'E5_SiliconeBlack'))
    g = L.join(objs, 'Wiring_' + k)
    g.parent = parent
    return g
