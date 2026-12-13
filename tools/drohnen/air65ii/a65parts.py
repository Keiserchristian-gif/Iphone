"""Bauteile des Air65 II ausser dem Rahmen: Motoren, Propeller, Flugsteuerung, Kamera, Kanzel, Antennen, Akku, Kabel,
Schrauben, Stecker. Einheit mm, Koordinaten wie a65frame (X rechts, Y vorn, Z oben, Z = 0 Unterseite Motorhalter)."""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from shapely.geometry import Point, Polygon, box as sbox
from shapely import affinity

import a65lib as L
import a65layout as lay
from a65dims import v
from a65frame import MOTORS, MX, FC_Z, BOSS_TOP, BATT_TOP, BATT_BOT, lobe_points, fillet
from a65mats import MATS as M

TAU = 2 * math.pi
# Drehrichtung von oben: Props out (vorn links und hinten rechts gegen den Uhrzeigersinn)
SPIN = {'FL': 'CCW', 'FR': 'CW', 'RL': 'CW', 'RR': 'CCW'}

# Hoehen (Z) der Antriebsteile
MOUNT_TOP = v('mount_t')            # 1.2
MBASE_Z0, MBASE_Z1 = MOUNT_TOP, MOUNT_TOP + 0.7          # Motor-Grundplatte (FR4)
BELL_Z0, BELL_Z1 = 2.35, 7.0                              # Glocke
HUB_Z0 = BELL_Z1 + 0.15                                   # Unterkante Propellernabe
FC_T = v('fc_t')
FC_TOP = FC_Z + FC_T


def uv_cyl(o, axis_c, z0, z1, u_off=0.0):
    """Zylinder-UV: u = Winkel / 2pi (+ Versatz), v = (z - z0) / (z1 - z0); Naht je Flaeche aufgeloest."""
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new(name='UVMap')
    uvl = me.uv_layers.active.data
    for p in me.polygons:
        us = []
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            us.append(((math.atan2(co.y - axis_c[1], co.x - axis_c[0]) / TAU) - u_off) % 1.0)
        if max(us) - min(us) > 0.5:
            us = [u + 1.0 if u < 0.5 else u for u in us]
        for u, li in zip(us, p.loop_indices):
            co = me.vertices[me.loops[li].vertex_index].co
            uvl[li].uv = (u, (co.z - z0) / (z1 - z0))
    return o


def flip(o):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    return o


def uv_planar(o, fn):
    """Planare UV aus einer Funktion fn(co, normal) -> (u, v)."""
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new(name='UVMap')
    uvl = me.uv_layers.active.data
    for p in me.polygons:
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uvl[li].uv = fn(co, p.normal)
    return o


def mats_by_normal(o, mat_flat, mat_side, thresh=0.85):
    me = o.data
    me.materials.clear()
    me.materials.append(mat_flat)
    me.materials.append(mat_side)
    for p in me.polygons:
        p.material_index = 0 if abs(p.normal.z) > thresh else 1
    return o


def rbox(name, size, center=(0, 0, 0), r=0.2, mat=None, seg=3, rot=None):
    o = L.box(name, size, (0, 0, 0), mat)
    if r > 0:
        L.bevel(o, min(r, min(size) * 0.45), seg, 30.0, harden=False)
        L.smooth_by_angle(o, 35)
    if rot is not None:
        o.data.transform(rot)
    o.data.transform(Matrix.Translation(center))
    return o


def tube(name, path, r, mat, n=16, caps='round', sub=8, step=None):
    P = np.asarray(path, float)
    if len(P) > 2 and sub:
        P = L.catmull(P, sub)
    if step:
        P = L.resample(P, step)
    return L.sweep(name, P, L.circle2(r, n), mat=mat, caps=caps, cap_steps=4)


# ================================================================== Motor 0702

def motor(key):
    sx, sy = MOTORS[key]
    c = np.array([sx * MX, sy * MX])
    out = {}
    to_fc = -c / np.linalg.norm(c)                      # Richtung zur Platine (Kabelabgang)
    ang_fc = math.atan2(to_fc[1], to_fc[0])
    # --- Grundplatte (FR4, schwarz mit olivgruener Kante): rund mit Lasche zum Kabelabgang
    g = Point(0, 0).buffer(4.45, quad_segs=48).union(sbox(0, -2.4, 7.0, 2.4)).union(Point(7.0, 0).buffer(2.4, quad_segs=24))
    g = fillet(g, 0.8)
    g = g.difference(Point(0, 0).buffer(0.9, quad_segs=24))
    g = affinity.rotate(g, ang_fc, origin=(0, 0), use_radians=True)
    g = affinity.translate(g, c[0], c[1])
    plate = L.extrude2d('mbase', L.shape_polys(g), MBASE_Z0, MBASE_Z1, bevel=0.08, mat=M['A65_PCBEdge'], bevel_res=0)
    L.smooth_by_angle(plate, 40)
    mats_by_normal(plate, M['A65_Chip'], M['A65_PCBEdge'])
    out['base'] = plate
    # Loetpunkte der drei Motorlitzen auf der Lasche
    pads = []
    for j in (-1, 0, 1):
        p = c + to_fc * 6.6 + np.array([-to_fc[1], to_fc[0]]) * j * 1.15
        pads.append(L.lathe('pad', [(0, 0), (0.55, 0), (0.5, 0.18), (0.3, 0.3), (0, 0.33)], n=32, mat=M['A65_Solder'],
                            center=(p[0], p[1], MBASE_Z1 - 0.03)))
    out['pads'] = L.join(pads, 'mpads')
    # --- Statorhalter (blau eloxiert) unter der Glocke
    out['flange'] = L.lathe('flange', [(0.62, MBASE_Z1 - 0.05), (2.9, MBASE_Z1 - 0.05), (2.9, MBASE_Z1 + 0.35), (2.2, BELL_Z0 + 0.1), (1.2, BELL_Z0 + 0.3),
                                       (0.62, BELL_Z0 + 0.3)], n=96, mat=M['A65_BlueAnodized'], center=(c[0], c[1], 0), closed=True)
    L.smooth_by_angle(out['flange'], 40)
    # --- Glocke: Aluminium-Mantel (bedruckt), blauer Rand oben mit Fase, Innenwand mit Magneten
    R = v('motor_od') / 2
    zt = BELL_Z1 - 0.75
    skirt = L.lathe('bell', [(R - 0.35, BELL_Z0), (R - 0.12, BELL_Z0), (R, BELL_Z0 + 0.12), (R, zt), (R - 0.4, zt), (R - 0.4, BELL_Z0 + 0.3)],
                    n=192, mat=M['A65_BellAlu'], center=(c[0], c[1], 0), closed=True)
    skirt.data.materials.append(M['A65_AluPlain'])
    for p in skirt.data.polygons:      # nur die Aussenseite bekommt den Druck
        cx = sum(skirt.data.vertices[i].co.x for i in p.vertices) / len(p.vertices) - c[0]
        cy = sum(skirt.data.vertices[i].co.y for i in p.vertices) / len(p.vertices) - c[1]
        p.material_index = 0 if math.hypot(cx, cy) > R - 0.05 and abs(p.normal.z) < 0.3 else 1
    # Druck so drehen, dass "Freestyle" zur Seite (aussen) zeigt
    uv_cyl(skirt, c, BELL_Z0, zt, u_off=(math.atan2(c[1], c[0]) / TAU) - 0.30)
    L.smooth_by_angle(skirt, 40)
    out['bell'] = skirt
    rim = L.lathe('rim', [(R - 0.4, zt), (R, zt), (R, BELL_Z1 - 0.32), (R - 0.12, BELL_Z1 - 0.1), (R - 0.35, BELL_Z1), (R - 0.75, BELL_Z1),
                          (R - 0.9, BELL_Z1 - 0.25), (R - 0.9, zt - 0.1)], n=192, mat=M['A65_BlueAnodized'], center=(c[0], c[1], 0), closed=True)
    L.smooth_by_angle(rim, 35)
    out['rim'] = rim
    # Deckel: drei geschwungene Speichen mit grossen Oeffnungen, Nabe in der Mitte
    top = Point(0, 0).buffer(R - 0.8, quad_segs=64)
    holes = []
    for k in range(3):
        a0 = k * 120.0 + 18.0
        ring = Point(0, 0).buffer(R - 1.25, quad_segs=64).difference(Point(0, 0).buffer(1.75, quad_segs=48))
        wedge = Polygon([(0, 0)] + [(9 * math.cos(math.radians(a0 + t)), 9 * math.sin(math.radians(a0 + t))) for t in np.linspace(0, 78, 24)])
        hole = ring.intersection(wedge)
        hole = affinity.rotate(hole, 0.0)
        holes.append(fillet(hole, 0.35).buffer(-0.05))
    for h in holes:
        top = top.difference(h)
    top = top.difference(Point(0, 0).buffer(0.55, quad_segs=24))
    top = affinity.rotate(top, math.degrees(math.atan2(c[1], c[0])) * 0.0 + (17.0 if SPIN[key] == 'CW' else -17.0), origin=(0, 0))
    top = affinity.translate(top, c[0], c[1])
    lid = L.extrude2d('lid', L.shape_polys(top), BELL_Z1 - 0.62, BELL_Z1 - 0.12, bevel=0.08, mat=M['A65_BlueAnodized'], bevel_res=0)
    L.smooth_by_angle(lid, 40)
    out['lid'] = lid
    # Magnetring innen (dunkel), Stator mit 9 Zaehnen und Kupferwicklungen, Lager, Welle
    out['magnets'] = L.lathe('magnets', [(R - 0.4, BELL_Z0 + 0.4), (R - 0.4, zt), (R - 0.75, zt), (R - 0.75, BELL_Z0 + 0.4)], n=128,
                             mat=M['A65_Magnet'], center=(c[0], c[1], 0), closed=True)
    sz0, sz1 = BELL_Z0 + 0.6, BELL_Z0 + 0.6 + v('stator_h') + 1.2
    core = L.lathe('stator_core', [(0.6, sz0), (1.6, sz0), (1.6, sz1), (0.6, sz1)], n=64, mat=M['A65_Steel'], center=(c[0], c[1], 0), closed=True)
    coils = [core]
    for k in range(9):
        a = k * TAU / 9 + 0.1
        d = np.array([math.cos(a), math.sin(a)])
        # Zahn (Blechpaket) und Wicklung: kleine gewickelte Spule aus mehreren Windungen
        tooth = rbox('tooth', (2.0, 0.55, sz1 - sz0 - 0.2), (0, 0, 0), r=0.08, mat=M['A65_Steel'], seg=1)
        tooth.data.transform(Matrix.Rotation(a, 4, 'Z'))
        tooth.data.transform(Matrix.Translation((c[0] + d[0] * 2.4, c[1] + d[1] * 2.4, (sz0 + sz1) / 2)))
        coils.append(tooth)
        shoe = rbox('shoe', (0.35, 1.9, sz1 - sz0), (0, 0, 0), r=0.08, mat=M['A65_Steel'], seg=1)
        shoe.data.transform(Matrix.Rotation(a, 4, 'Z'))
        shoe.data.transform(Matrix.Translation((c[0] + d[0] * 3.3, c[1] + d[1] * 3.3, (sz0 + sz1) / 2)))
        coils.append(shoe)
        for w in range(4):          # Windungslagen (sichtbar als Kupferrillen)
            rr = 1.75 + w * 0.32
            loop = rbox('coil', (0.30, 1.05, sz1 - sz0 - 0.35), (0, 0, 0), r=0.13, mat=M['A65_Copper'], seg=2)
            loop.data.transform(Matrix.Rotation(a, 4, 'Z'))
            loop.data.transform(Matrix.Translation((c[0] + d[0] * rr, c[1] + d[1] * rr, (sz0 + sz1) / 2)))
            coils.append(loop)
    out['stator'] = L.join(coils, 'stator')
    out['bearing'] = L.lathe('bearing', [(0.5, BELL_Z1 - 0.7), (1.0, BELL_Z1 - 0.7), (1.0, BELL_Z1 - 0.1), (0.5, BELL_Z1 - 0.1)], n=64,
                             mat=M['A65_Steel'], center=(c[0], c[1], 0), closed=True)
    out['shaft'] = L.cyl('shaft', v('shaft_d') / 2, HUB_Z0 + 4.4 - (MBASE_Z0 - 0.4), (c[0], c[1], (HUB_Z0 + 4.4 + MBASE_Z0 - 0.4) / 2), n=48,
                         mat=M['A65_Steel'], bev=0.12)
    return out


def motor_screws(key):
    """Drei schwarze Kreuzschlitz-Linsenkopfschrauben M1,4 von unten durch den Motorhalter."""
    c, lps = lobe_points(key)
    objs = []
    for p in lps:
        objs.append(screw_head((p[0], p[1], 0.06), 2.3, 0.65, down=True))
    return objs


def screw_head(pos, d, h, down=False, mat=None):
    r = d / 2
    prof = [(0, 0), (r * 0.98, 0), (r, h * 0.25), (r * 0.82, h * 0.85), (r * 0.45, h), (0, h)]
    o = L.lathe('screw', prof, n=64, mat=mat or M['A65_BlackOxide'])
    # Kreuzschlitz
    for a in (0, 90):   # nacheinander schneiden (ein verbundener Kreuz-Schneider schneidet sich selbst -> leeres Ergebnis)
        cb = L.box('x', (d * 0.62, d * 0.16, h * 1.2), (0, 0, h * 0.95))
        cb.data.transform(Matrix.Rotation(math.radians(a + 20), 4, 'Z'))
        L.boolean(o, cb, 'DIFFERENCE')
    L.smooth_by_angle(o, 40)
    if down:
        o.data.transform(Matrix.Scale(-1, 4, (0, 0, 1)))
        flip(o)
    o.data.transform(Matrix.Translation(pos))
    return o


# ================================================================== Propeller GF 1219S

def _planform(r, r0, R):
    """Blatttiefe c und Lage der Profilmitte m (Bogenlaenge, + = Vorderkante) ueber dem Radius."""
    cmax = v('prop_chord')
    rm = 11.2
    if r <= rm:
        t = (r - r0) / (rm - r0)
        c = 3.9 + (cmax - 3.9) * math.sin(0.5 * math.pi * min(max(t, 0), 1)) ** 0.85
    else:
        t = (r - rm) / (R - rm)
        c = cmax * math.sqrt(max(1 - t ** 2.2, 0.0))
    # Vorderkante stark gewoelbt (breites Paddel), Hinterkante fast gerade, Spitze nach hinten gezogen
    m = 0.55 * math.sin(math.pi * min(max((r - r0) / (R - r0), 0), 1)) - 0.10 * (r - r0)
    return c, m


def prop_blade(spin='CCW', n_span=44, n_chord=26, R=None, broken_at=None):
    """Ein Blatt als geschlossene Flaeche (Ober-/Unterseite), Verwindung nach der Steigung, gewoelbtes Profil."""
    R = R or v('prop_d') / 2
    r0 = 1.7
    P = v('prop_pitch')
    Rend = R if broken_at is None else r0 + (R - r0) * broken_at
    # Spannweite dichter an der Spitze
    s = np.linspace(0, 1, n_span)
    rs = r0 + (Rend - r0) * (1 - (1 - s) ** 1.6)
    if broken_at is None:
        rs[-1] = R - 0.002
    xc = 0.5 - 0.5 * np.cos(np.linspace(0, math.pi, n_chord))   # Kosinusverteilung entlang der Sehne (0 = Vorderkante)
    rows_top, rows_bot = [], []
    for r in rs:
        c, m = _planform(r, r0, R)
        c = max(c, 0.05)
        phi = math.atan(P / (TAU * r))
        phi = min(phi, math.radians(58))
        tmax = 0.62 - 0.30 * (r - r0) / (R - r0)
        tmax = min(tmax, 0.16 * c + 0.05)
        camber = 0.055 * c
        top, bot = [], []
        for x in xc:
            yt = 5 * tmax * (0.2969 * math.sqrt(x) - 0.1260 * x - 0.3516 * x ** 2 + 0.2843 * x ** 3 - 0.1036 * x ** 4)
            yc = 4 * camber * x * (1 - x)
            u = (0.5 - x) * c + m           # entlang der Sehne, + Richtung Vorderkante
            for (lst, n) in ((top, yc + yt), (bot, yc - yt)):
                # Sehne um phi angestellt: Vorderkante hoch
                st = u * math.cos(phi) - n * math.sin(phi)
                z = u * math.sin(phi) + n * math.cos(phi)
                a = st / r
                lst.append((r * math.cos(a), r * math.sin(a), z))
        rows_top.append(top)
        rows_bot.append(bot)
    # Ring je Spannstation: Oberseite VK->HK, dann Unterseite HK->VK (ohne doppelte Endpunkte)
    rings = []
    for top, bot in zip(rows_top, rows_bot):
        rings.append(top + bot[-2:0:-1])
    m = len(rings[0])
    V = [p for ring in rings for p in ring]
    F = []
    for i in range(len(rings) - 1):
        for j in range(m):
            j1 = (j + 1) % m
            F.append((i * m + j, i * m + j1, (i + 1) * m + j1, (i + 1) * m + j))
    # Kappen: Wurzel (steckt in der Nabe) und Spitze/Bruchkante
    for i, rev in ((0, True), (len(rings) - 1, False)):
        cidx = len(V)
        V.append(tuple(np.mean(rings[i], axis=0)))
        for j in range(m):
            j1 = (j + 1) % m
            F.append((cidx, i * m + j1, i * m + j) if rev else (cidx, i * m + j, i * m + j1))
    o = L.mesh_obj('blade', V, F, M['A65_PropClear'])
    if spin == 'CW':
        o.data.transform(Matrix.Scale(-1, 4, (1, 0, 0)))
        flip(o)
    return o


def prop_hub():
    """Nabe: unten Zylinder, oben breiterer gerundeter Kopf mit Rille und Mittelstift (Welle sichtbar)."""
    prof = [(0.52, 0.0), (2.15, 0.0), (2.4, 0.25), (2.4, 2.4), (2.2, 3.05), (2.55, 3.4), (2.75, 3.9), (2.7, 4.5), (2.35, 4.95),
            (1.6, 5.2), (1.05, 5.1), (0.85, 4.85), (0.6, 4.9), (0.52, 4.6)]
    o = L.lathe('hub', np.vstack([prof, prof[:1]]), n=128, mat=M['A65_PropHub'])
    L.smooth_by_angle(o, 50)
    return o


def propeller(spin, broken=None):
    """Ganzer Propeller im eigenen Koordinatensystem (Drehpunkt = Wellenachse, Z = 0 Unterkante Nabe)."""
    parts = [prop_hub()]
    lengths = broken or [None, None, None]
    for k in range(3):
        if lengths[k] == 0:
            continue
        b = prop_blade(spin, broken_at=lengths[k])
        b.data.transform(Matrix.Translation((0, 0, 1.75)))
        b.data.transform(Matrix.Rotation(k * TAU / 3 + 0.35, 4, 'Z'))
        parts.append(b)
    hub = parts[0]
    for b in parts[1:]:
        try:
            L.boolean(hub, b, 'UNION', solver='EXACT')
        except Exception as e:  # pragma: no cover
            print('prop union', e)
    L.smooth_by_angle(hub, 50)
    L.set_mat(hub, M['A65_PropClear'])
    return hub


# ================================================================== Flugsteuerung Matrix 1S 5IN1 II

def board_outline():
    S = v('fc_size')
    sq = Polygon([(0, S / math.sqrt(2)), (S / math.sqrt(2), 0), (0, -S / math.sqrt(2)), (-S / math.sqrt(2), 0)])
    sq = sq.buffer(-0.9, join_style=2).buffer(0.9, quad_segs=16)
    br = v('boss_r')
    g = sq
    for (x, y) in ((0, br), (br, 0), (0, -br), (-br, 0)):
        g = g.union(Point(x, y).buffer(2.3, quad_segs=32))
    g = fillet(g, 0.6)
    for (x, y) in ((0, br), (br, 0), (0, -br), (-br, 0)):
        g = g.difference(Point(x, y).buffer(0.75, quad_segs=24))
    return g


def pcb_uv(co, n):
    u, w = lay.frame_to_board(co.x, co.y)
    S = lay.SIZE
    if n.z >= 0:
        return (0.5 * (u + S / 2) / S, (w + S / 2) / S)
    return (0.5 + 0.5 * (S / 2 - u) / S, (w + S / 2) / S)


def flight_controller():
    out = {}
    g = board_outline()
    b = L.extrude2d('fc_board', L.shape_polys(g), FC_Z, FC_TOP, bevel=0.1, mat=M['A65_PCB'], bevel_res=0)
    L.smooth_by_angle(b, 40)
    mats_by_normal(b, M['A65_PCB'], M['A65_PCBEdge'], 0.9)
    uv_planar(b, pcb_uv)
    out['board'] = b
    chips, caps, metal, solder, white = [], [], [], [], []

    def place(o, u, w, z, rot=0.0):
        x, y = lay.board_to_frame(u, w)
        z += -0.03 if z > FC_Z + 0.5 else 0.03      # Bauteile minimal eingesenkt: keine deckungsgleichen Flaechen mit der Platine
        # Bauteile liegen parallel zu den Platinenkanten (45 Grad zum Rahmen)
        o.data.transform(Matrix.Rotation(math.radians(45 + rot), 4, 'Z'))
        o.data.transform(Matrix.Translation((x, y, z)))
        return o

    for (k, u, w, lu, lw, h) in lay.TOP:
        if k in ('qfn', 'sot'):
            o = rbox('chip', (lw, lu, h), (0, 0, h / 2), r=0.08, mat=M['A65_Chip'], seg=2)
            chips.append(place(o, u, w, FC_TOP))
            if k == 'sot':          # Beinchen
                for j in (-1, 1):
                    for q in (-0.6, 0.6) if lu > 2.5 else (0.0,):
                        leg = rbox('leg', (0.35, 0.4, 0.15), (j * (lw / 2 + 0.15), q * lu / 2, 0.08), r=0.04, mat=M['A65_Solder'], seg=1)
                        solder.append(place(leg, u, w, FC_TOP))
        elif k == 'xtal':
            o = rbox('xtal', (lw, lu, h), (0, 0, h / 2), r=0.12, mat=M['A65_AluPlain'], seg=2)
            metal.append(place(o, u, w, FC_TOP))
        elif k == 'led':
            o = rbox('led', (lw, lu, h), (0, 0, h / 2), r=0.05, mat=M['A65_PlasticWhite'], seg=1)
            white.append(place(o, u, w, FC_TOP))
        elif k == 'solder':
            o = L.lathe('blob', [(0, 0), (lu * 0.5, 0), (lu * 0.45, h * 0.35), (lu * 0.25, h * 0.85), (0, h)], n=48, mat=M['A65_Solder'])
            solder.append(place(o, u, w, FC_TOP))
    for (u, w, rot, k) in lay.SMALL:
        lu, lw = 1.0, 0.5
        body = rbox('smd', (lw, lu * 0.62, 0.42), (0, 0, 0.22), r=0.06, mat=M['A65_CapTan'] if k == 'cap' else M['A65_ResBlack'], seg=1)
        caps.append(place(body, u, w, FC_TOP, rot))
        for j in (-1, 1):
            t = rbox('term', (lw * 1.02, lu * 0.2, 0.44), (0, j * lu * 0.4, 0.22), r=0.05, mat=M['A65_Solder'], seg=1)
            solder.append(place(t, u, w, FC_TOP, rot))
    # Unterseite: ESC-MOSFETs, Treiber, Kondensatoren
    for (k, u, w, lu, lw, h) in lay.BOTTOM:
        o = rbox('chip', (lw, lu, h), (0, 0, -h / 2), r=0.08, mat=M['A65_Chip'], seg=2)
        chips.append(place(o, u, w, FC_Z))
    for (u, w, rot, k) in lay.BOTTOM_SMALL:
        body = rbox('smd', (0.8, 1.6, 0.8), (0, 0, -0.4), r=0.08, mat=M['A65_CapTan'], seg=1)
        caps.append(place(body, u, w, FC_Z, rot))
    out['chips'] = L.join(chips, 'fc_chips')
    out['smd'] = L.join(caps, 'fc_smd')
    out['metal'] = L.join(metal, 'fc_metal')
    out['solder'] = L.join(solder, 'fc_solder')
    out['led'] = L.join(white, 'fc_led')
    return out


def jst_connectors():
    """Vier weisse JST-1,25-Buchsen (3-polig) auf der Platinenunterseite an den Kantenmitten, Oeffnung nach aussen."""
    objs = []
    for key, (sx, sy) in MOTORS.items():
        d = np.array([sx, sy]) / math.sqrt(2)
        p = d * 10.2
        a = math.atan2(d[1], d[0])
        o = rbox('jst', (3.2, 5.0, 2.7), (0, 0, 0), r=0.18, mat=M['A65_PlasticWhite'], seg=2)
        # Steckeroeffnung (dunkel) und Rastnase
        hole = L.box('cut', (1.2, 4.0, 1.8), (1.2, 0, -0.1))
        L.boolean(o, hole, 'DIFFERENCE')
        L.smooth_by_angle(o, 35)
        o.data.transform(Matrix.Rotation(a, 4, 'Z'))
        o.data.transform(Matrix.Translation((p[0], p[1], FC_Z - 1.35)))
        objs.append(o)
        # Stecker (weiss) mit den Litzen steckt aussen davor
        plug = rbox('jst_plug', (2.0, 4.4, 2.2), (0, 0, 0), r=0.2, mat=M['A65_PlasticWhite'], seg=2)
        plug.data.transform(Matrix.Rotation(a, 4, 'Z'))
        q = d * 12.1
        plug.data.transform(Matrix.Translation((q[0], q[1], FC_Z - 1.35)))
        objs.append(plug)
    return objs


def grommets_and_screws():
    """Gummituellen zwischen Dom und Platine, Schrauben oben (schwarz, Kreuzschlitz)."""
    gro, scr = [], []
    br = v('boss_r')
    for (x, y) in ((0, br), (br, 0), (0, -br), (-br, 0)):
        z0 = FC_Z - 1.5             # kurze Tuelle auf dem blauen Steher des Rahmens
        prof = [(0.82, z0), (1.55, z0), (1.7, z0 + 0.25), (1.35, z0 + 0.75), (1.7, FC_Z - 0.25), (1.6, FC_Z + 0.06), (0.82, FC_Z + 0.06)]
        o = L.lathe('grommet', np.vstack([prof, prof[:1]]), n=64, mat=M['A65_RubberBlack'], center=(x, y, 0))
        L.smooth_by_angle(o, 50)
        gro.append(o)
        top = FC_TOP + 1.02         # auf der Kanzel-Lasche (TPU 1,1 mm), leicht eingesenkt
        scr.append(screw_head((x, y, top), 2.6, 0.85))
    return gro, scr


# ================================================================== Kamera C03 und Kanzel

def cam_frame():
    """Lage der Kamera: Linsenmitte (vorn) und Blickrichtung (nach vorn, um cam_tilt nach oben)."""
    t = math.radians(v('cam_tilt'))
    fwd = Vector((0, math.cos(t), math.sin(t)))
    up = Vector((0, -math.sin(t), math.cos(t)))
    lens = Vector((0, v('cam_y'), v('cam_z')))
    return lens, fwd, up


def cam_matrix():
    lens, fwd, up = cam_frame()
    right = fwd.cross(up)
    # lokale Achsen: x = rechts, y = vorn (Blick), z = oben; Ursprung = Vorderkante Objektiv
    return Matrix(((right.x, fwd.x, up.x, lens.x), (right.y, fwd.y, up.y, lens.y), (right.z, fwd.z, up.z, lens.z), (0, 0, 0, 1)))


def camera():
    """Kamera im eigenen System (Ursprung Objektivvorderkante, y = Blickrichtung); wird mit cam_matrix() platziert."""
    out = {}
    Rl = v('lens_d') / 2
    rg = Rl - 1.75                      # Glasradius (sichtbare Linse)
    # mehrstufiger Objektivring: vorne Ring mit Fase, Stufe, Fassung
    barrel = [(0, -4.3), (Rl - 0.25, -4.3), (Rl - 0.25, -2.6), (Rl, -2.4), (Rl, -0.55), (Rl - 0.2, -0.15), (Rl - 0.55, 0.0),
              (Rl - 0.9, 0.0), (Rl - 1.1, -0.35), (Rl - 1.55, -0.45), (Rl - 1.7, -0.75), (rg - 0.05, -0.85), (0, -0.85)]
    o = L.lathe('barrel', barrel, n=192, mat=M['A65_LensBarrel'])
    L.smooth_by_angle(o, 35)
    o.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'X'))     # Drehachse z -> y (Blickrichtung), z<0 -> hinten
    out['barrel'] = o
    # gewoelbtes Glas
    glass = []
    for k in range(13):
        a = k / 12 * 0.42
        glass.append((rg * math.sin(a) / math.sin(0.42), -0.85 + 0.55 * (math.cos(a) - math.cos(0.42)) / (1 - math.cos(0.42))))
    glass = glass[::-1] + [(rg, -1.0), (0, -1.0)]
    g = L.lathe('glass', [(0, glass[0][1])] + glass[1:], n=128, mat=M['A65_Glass'])
    g.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'X'))
    out['glass'] = g
    inner = L.lathe('inner', [(0, -1.25), (rg - 0.1, -1.25), (rg - 0.1, -1.05), (0, -1.05)], n=96, mat=M['A65_LensInner'])
    inner.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'X'))
    out['inner'] = inner
    # Gehaeuse: schwarzer Quader mit gerundeten Kanten hinter dem Objektiv
    cb = v('cam_body')
    body = rbox('cam_body', (cb, 7.2, cb), (0, -4.0 - 3.6, 0), r=0.9, mat=M['A65_PlasticBlack'], seg=4)
    out['body'] = body
    # Kameraplatine hinten (schwarz, olivgruene Kante), nach unten verlaengert, drei Goldpads oben
    pcb = rbox('cam_pcb', (cb + 0.6, 0.8, 12.0), (0, -11.7, -1.8), r=0.12, mat=M['A65_CamPCB'], seg=1)
    me = pcb.data
    me.materials.append(M['A65_PCBEdge'])
    for p in me.polygons:
        p.material_index = 0 if abs(p.normal.y) > 0.9 else 1
    uv_planar(pcb, lambda co, n: ((co.x + 5.5) / 11.0, (co.z + 8.0) / 12.4))
    out['pcb'] = pcb
    pads = []
    for j in (-1, 0, 1):
        pads.append(L.cyl('cpad', 0.55, 0.16, (j * 1.5, -11.25, 3.25), n=32, mat=M['A65_Gold'], axis='Y'))
    out['pads'] = L.join(pads, 'cam_pads')
    return out


def canopy():
    """Kanzel (weisser TPU): Ring um das Objektiv, Haube ueber die Kamera mit Fenstern, Ruecken mit dem Antennenauge,
    Beine und Baender zu den vier Platinenschrauben, Lasche hinten. Einzelformen, per Voxel zu einem Teil verschmolzen."""
    mat = M['A65_CanopyWhite']
    T = cam_matrix()
    parts = []
    Rl = v('lens_d') / 2
    cb = v('cam_body')
    # 1) Kragen um das Objektiv (gerundetes Profil, 1,1 mm Wand)
    col = [(Rl + 0.05, -3.0), (Rl + 1.05, -3.0), (Rl + 1.15, -2.3), (Rl + 1.05, -1.0), (Rl + 0.7, -0.8), (Rl + 0.05, -0.85)]   # schmaler Rand
    o = L.lathe('collar', np.vstack([col, col[:1]]), n=192, mat=mat)
    o.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'X'))
    o.data.transform(T)
    parts.append(o)
    # 2) Haube: Schale um das Gehaeuse (Wand 0,9 mm), unten offen, seitlich Fenster
    shell_out = rbox('hood', (cb + 2.0, 9.4, cb + 1.8), (0, -7.0, 0.4), r=2.2, mat=mat, seg=8)   # Wand ~0,9 mm (schlanker, Nutzervergleich)
    shell_in = rbox('hood_in', (cb + 0.15, 10.6, cb + 0.1), (0, -7.4, -0.3), r=1.6, mat=mat, seg=6)
    L.boolean(shell_out, shell_in, 'DIFFERENCE')
    cut_bottom = L.box('cutb', (cb + 4, 7.0, 4.0), (0, -8.2, -cb / 2 - 1.2))
    L.boolean(shell_out, cut_bottom, 'DIFFERENCE')
    # Die Haube ist kein geschlossener Kasten, sondern ein Korb aus Stegen (Produktbilder): grosse Seitenfenster, zwei Dachfenster
    # links und rechts eines Mittelstegs zur Antenne, Rueckseite offen (dort steht die Kameraplatine)
    for sx in (-1, 1):
        w = rbox('win', (6.0, 5.4, 8.8), (sx * (cb / 2 + 1.0), -7.4, 0.0), r=1.8, seg=4)
        L.boolean(shell_out, w, 'DIFFERENCE')
        t = rbox('roof', (3.8, 5.4, 6.0), (sx * 3.3, -7.4, cb / 2 + 1.6), r=1.4, seg=4)
        L.boolean(shell_out, t, 'DIFFERENCE')
    shell_out.data.transform(T)
    parts.append(shell_out)
    # 3) Ruecken: von der Haube schraeg nach hinten unten zum Antennenauge und weiter zur hinteren Schraube (Lasche)
    lens, fwd, up = cam_frame()
    hb = T @ Vector((0, -10.5, 1.8))
    eye = Vector(ANT_BASE) + Vector((0, 0, -1.2))
    br = v('boss_r')
    back = Vector((0, -br, FC_TOP + 0.55))
    spine = [tuple(hb), tuple(hb + (eye - hb) * 0.5 + Vector((0, 0, 0.6))), tuple(eye), tuple(eye + (back - eye) * 0.45 + Vector((0, 0, 1.2))),
             tuple(back + Vector((0, 2.6, 0.2))), tuple(back)]
    path = L.resample(L.catmull(spine, 12), 0.25)
    parts.append(L.sweep('spine', path, L.rrect2(3.0, 1.0, 0.45, 6), up=(0, 0, 1), mat=mat, caps='round'))
    # Antennenauge: Rohr um den Antennenfuss
    ad = Vector(ANT_DIR)
    eye_p = [tuple(Vector(ANT_BASE) - ad * 2.2), tuple(Vector(ANT_BASE) + ad * 2.6)]
    parts.append(tube('eye', np.array(eye_p), v('antenna_d') / 2 + 0.95, mat, n=48, caps='flat', sub=0, step=0.25))
    # 4) Ohren um die vier Schrauben (flache Ringe auf der Platine)
    for (x, y) in ((0, br), (br, 0), (0, -br), (-br, 0)):
        ear = L.lathe('ear', [(0.7, FC_TOP - 0.3), (2.5, FC_TOP - 0.3), (2.65, FC_TOP + 0.5), (2.45, FC_TOP + 1.1), (0.7, FC_TOP + 1.1)], n=64, mat=mat,
                      center=(x, y, 0))
        parts.append(ear)
    # Lasche hinten (ueber die hintere Schraube hinaus, mit zwei Loechern)
    tab = Polygon([(-1.6, -br), (1.6, -br), (1.4, -br - 5.6), (-1.4, -br - 5.6)]).union(Point(0, -br - 5.6).buffer(1.4, quad_segs=16))
    tab = tab.difference(Point(0, -br - 3.0).buffer(0.45, quad_segs=12)).difference(Point(0, -br - 5.4).buffer(0.45, quad_segs=12))
    parts.append(L.extrude2d('tab', L.shape_polys(fillet(tab, 0.3)), FC_TOP - 0.3, FC_TOP + 1.0, bevel=0.3, mat=mat))
    # 5) Beine vom Kragen zur vorderen Schraube und Baender entlang der Vorderkanten zu den Seitenschrauben
    front = Vector((0, br, FC_TOP + 0.55))
    for sx in (-1, 1):
        k0 = T @ Vector((sx * (Rl + 1.2), -2.2, -(Rl + 0.6)))
        leg = [tuple(k0), tuple(k0 + Vector((sx * 0.6, 0.6, -2.5))), tuple(front + Vector((sx * 1.6, 0.4, 2.8))), tuple(front + Vector((sx * 1.5, -0.4, 0.3)))]
        nrm = tuple(Vector((sx * 0.55, 0.85, 0.0)).normalized())   # Bandnormale ~ nach aussen: breite, flache Beine wie am Original
        parts.append(L.sweep('leg', L.resample(L.catmull(leg, 12), 0.22), L.rrect2(2.1, 0.95, 0.42, 6), up=nrm, mat=mat, caps='round'))
        # seitlicher Haubenfuss (Kamerahalter) runter auf die Platine und als Band zur Seitenschraube
        k1 = T @ Vector((sx * (cb / 2 + 0.9), -7.0, -cb / 2 + 0.6))
        side = Vector((sx * br, 0, FC_TOP + 0.55))
        band = [tuple(k1), tuple(k1 + Vector((sx * 0.8, -0.6, -3.0))), tuple(Vector((sx * 6.5, 9.5, FC_TOP + 0.6))),
                tuple(Vector((sx * 12.0, 4.6, FC_TOP + 0.55))), tuple(side + Vector((-sx * 1.0, 1.2, 0)))]
        parts.append(L.sweep('band', L.resample(L.catmull(band, 12), 0.22), L.rrect2(2.6, 1.0, 0.45, 6), up=(0, 0, 1), mat=mat, caps='round'))
        # Steg vom Kragen hinunter zum Band (zweites Bein)
        k2 = T @ Vector((sx * (Rl + 1.6), -2.6, -1.0))
        web = [tuple(k2), tuple(k2 + Vector((sx * 1.0, -0.8, -3.2))), tuple(Vector((sx * 5.0, 11.2, FC_TOP + 0.9)))]
        parts.append(L.sweep('web', L.resample(L.catmull(web, 12), 0.22), L.rrect2(2.2, 0.9, 0.4, 6), up=nrm, mat=mat, caps='round'))
    return L.join(parts, 'Canopy_raw')


def finish_canopy(o, voxel=0.045, target=220_000):
    L.remesh(o, voxel, smooth_iter=4, smooth_factor=0.5)
    L.drop_islands(o, 200)          # Voxel-Kruemel weg (sonst bleiben beim Vereinfachen Hunderte Mini-Inseln stehen)
    L.decimate(o, target=target)
    L.smooth_by_angle(o, 180)
    L.set_mat(o, M['A65_CanopyWhite'])
    return o


# ================================================================== Antennen

ANT_BASE = (-1.6, -3.8, 25.8)                        # Antennenfuss hinter der Haube (Nutzerbild 1, Kamerarekonstruktion)
ANT_DIR = tuple(Vector((-0.06, -0.50, 0.86)).normalized())  # schraeg nach hinten oben (Nutzerbild 1: Spitze 150 px rechts, 295 px hoeher)


def antennas():
    out = {}
    base = Vector(ANT_BASE)
    d = Vector(ANT_DIR)
    Lh = v('antenna_l')
    rb = v('antenna_d') / 2
    # Huelse: unten Schrumpfschlauch dick (Stufe), oben duenner, runde Spitze
    prof = [(0, -2.5), (rb + 0.15, -2.5), (rb + 0.2, 4.2), (rb - 0.05, 4.8), (rb - 0.32, 5.4), (rb - 0.42, Lh - 0.9), (rb - 0.55, Lh - 0.3),
            (rb - 1.0, Lh), (0, Lh + 0.05)]
    o = L.lathe('vtx_ant', prof, n=64, mat=M['A65_Heatshrink'])
    L.smooth_by_angle(o, 40)
    rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    o.data.transform(rot)
    o.data.transform(Matrix.Translation(base))
    out['vtx'] = o
    # Koaxkabel vom Antennenfuss hinunter zur Platine (unter der Kanzel)
    p0 = base - d * 2.4
    path = [tuple(p0), tuple(p0 + Vector((0, -0.5, -3.0))), (-2.6, 1.5, FC_TOP + 2.0), (-3.4, -1.0, FC_TOP + 0.3)]
    out['coax'] = tube('coax', np.array(path), 0.55, M['A65_WireBlack'], n=16, step=0.3)
    # Empfaengerantenne: rote Lackdrahtantenne (0,35 mm) schraeg ueber die Platine, vorn leicht angehoben
    a0 = Vector((1.6, -14.3, FC_TOP + 0.35))
    a1 = Vector((-2.9, 11.0, FC_TOP + 0.6))
    rx = [tuple(a0), tuple(a0 + (a1 - a0) * 0.3 + Vector((0, 0, 0.5))), tuple(a0 + (a1 - a0) * 0.7 + Vector((0, 0, 0.55))), tuple(a1)]
    out['rx'] = tube('rx_ant', np.array(rx), 0.18, M['A65_WireRed'], n=12, step=0.25)
    out['rx_solder'] = L.lathe('rx_pad', [(0, 0), (0.55, 0), (0.45, 0.2), (0.2, 0.35), (0, 0.4)], n=32, mat=M['A65_Solder'],
                               center=(a0.x, a0.y, FC_TOP - 0.03))
    return out


# ================================================================== Akku LAVA 1S 320 mAh mit BT2.0

BATT_Y_FRONT = 31.5


def battery():
    out = {}
    Lb, Lc = v('batt_l'), v('batt_cap')
    pts, s, P, bnd = __import__('a65dims').batt_section()
    zc = (BATT_TOP + BATT_BOT) / 2
    y1 = BATT_Y_FRONT
    y0 = y1 - Lb
    # Folienkoerper: Querschnitt entlang Y extrudiert, vorne gerundet (Schrumpffolie), UV: u = Laenge, v = Umfang
    n_len = 120
    ys = np.linspace(y0, y1, n_len)
    rings = []
    for y in ys:
        f = 1.0
        if y > y1 - 1.6:     # vordere Rundung der Folie
            t = (y - (y1 - 1.6)) / 1.6
            f = math.sqrt(max(1 - t ** 2, 0.02))
        rings.append([(x * (0.82 + 0.18 * f), y, zc + z * (0.82 + 0.18 * f)) for (x, z) in pts])
    m = len(pts)
    V = [p for r in rings for p in r]
    F = []
    for i in range(n_len - 1):
        for j in range(m):
            j1 = (j + 1) % m
            F.append((i * m + j, (i + 1) * m + j, (i + 1) * m + j1, i * m + j1))
    cidx = len(V)
    V.append((0, y1 + 0.05, zc))
    for j in range(m):
        F.append((cidx, (n_len - 1) * m + (j + 1) % m, (n_len - 1) * m + j))
    o = L.mesh_obj('battery', V, F, M['A65_Battery'])
    me = o.data
    me.uv_layers.new(name='UVMap')
    uvl = me.uv_layers.active.data
    Hn = round(P * 4096 / Lb) / 4096   # Folienbereich im Atlas (oben, gleicher Massstab wie die Laenge), Kappe ab Zeile 2900
    for p in me.polygons:
        js = [li for li in p.loop_indices]
        vs = [me.loops[li].vertex_index for li in js]
        jj = [vi % m for vi in vs]
        if max(jj) - min(jj) > m / 2:
            jj = [j + m if j < m / 2 else j for j in jj]
        for li, vi, j in zip(js, vs, jj):
            if vi == cidx:
                uvl[li].uv = (1.0, 1 - 0.5 * Hn)
                continue
            i = vi // m
            sj = s[j % m] + (P if j >= m else 0)
            uvl[li].uv = ((ys[i] - y0) / Lb, 1 - sj / P * Hn)
    out['body'] = o
    # Endkappe hinten: schwarzer Kunststoff, etwas groesser, BETAFPV-Aufdruck (Kappenbereich im Atlas)
    capw, capt = v('batt_w') + 0.3, v('batt_t') + 0.3
    cap = rbox('batt_cap', (capw, Lc, capt), (0, y0 - Lc / 2 + 0.4, zc), r=0.9, mat=M['A65_Battery'], seg=4)
    ycap_front = y0 + 0.4

    def cap_uv(co, n):
        if n.z < -0.7:   # Unterseite mit BETAFPV (von unten lesbar)
            return ((capw / 2 - co.x) * (4096 / Lb) / 4096, 1 - (2900 + (ycap_front - co.y) * (4096 / Lb)) / 4096)
        return (0.98, 0.02)
    uv_planar(cap, cap_uv)
    out['cap'] = cap
    # BT2.0-Stecker (weiss) am Ende, Gegenstecker der Drohne mit zwei kurzen Litzen zur Platine
    yb = y0 - Lc + 0.4
    plug = rbox('bt20', (7.4, 5.0, 3.6), (0, yb - 2.3, zc - 0.6), r=0.35, mat=M['A65_PlasticWhite'], seg=3)
    grip = rbox('bt20_grip', (5.0, 2.6, 0.8), (0, yb - 3.6, zc + 1.4), r=0.25, mat=M['A65_PlasticWhite'], seg=2)
    out['plug'] = L.join([plug, grip], 'bt20')
    mate = rbox('bt20_f', (7.8, 3.4, 4.0), (0, yb - 6.2, zc - 0.6), r=0.4, mat=M['A65_PlasticWhite'], seg=3)
    out['socket'] = mate
    leads = []
    for sx, mt in ((-1.6, 'A65_WireRed'), (1.6, 'A65_WireBlack')):
        p = [(sx, yb - 7.8, zc - 0.6), (sx * 1.1, yb - 9.6, zc + 1.2), (sx * 0.9, -17.5, FC_Z - 1.5), (sx * 0.8, -13.4, FC_Z - 0.2)]
        leads.append(tube('lead', np.array(p), 0.55, M[mt], n=16, step=0.3))
    out['leads'] = L.join(leads, 'power_leads')
    # Schrumpfschlauch der Litzen am Gegenstecker
    out['shrink'] = rbox('lead_shrink', (5.6, 2.2, 2.0), (0, yb - 8.8, zc - 0.2), r=0.8, mat=M['A65_Heatshrink'], seg=3)
    # blaue Silikonschlaufe (Zuglasche) hinten links
    yl = yb + Lc + 9.0              # Zuglasche seitlich am Akku, gut 9 mm vor der Endkappe (Nutzerbild 3)
    loop = [(5.2, yl + 1.6, zc - 1.0), (7.4, yl + 2.2, zc - 1.6), (9.0, yl + 0.4, zc - 1.9), (8.6, yl - 2.0, zc - 1.6),
            (6.6, yl - 2.4, zc - 1.0), (5.2, yl - 1.0, zc - 0.8)]
    out['loop'] = L.sweep('pull_loop', L.resample(L.catmull(loop, 10, closed=True), 0.25, closed=True), L.circle2(0.7, 20), closed=True,
                          mat=M['A65_BlueSilicone'])
    return out


# ================================================================== Motorkabel

def motor_wires(key):
    """Drei schwarze Litzen (0,7 mm) von der Lasche der Motorplatte unter dem Ring hindurch zur JST-Buchse, am Motor mit
    Schrumpfschlauch, an der Buchse leicht gespreizt; natuerlich gebogen (Catmull-Rom, Rotationsminimierende Rahmen)."""
    sx, sy = MOTORS[key]
    c = np.array([sx * MX, sy * MX])
    d = -c / np.linalg.norm(c)
    side = np.array([-d[1], d[0]])
    jst = np.array([sx, sy]) / math.sqrt(2) * 13.3
    wires = []
    for j in (-1, 0, 1):
        o = side * j * 0.86
        p0 = c + d * 6.6 + side * j * 1.15
        pts = [(p0[0], p0[1], MBASE_Z1 + 0.35),
               (*(c + d * 8.4 + o * 1.1), MBASE_Z1 + 0.9),
               (*(c + d * 11.0 + o), 1.9),
               (*(c + d * 15.0 + o * 0.9 + side * 0.5), 2.4),
               (*(jst - d * 2.6 + o * 0.85), FC_Z - 2.6),
               (*(jst - d * 0.6 + o * 0.9), FC_Z - 1.4),
               (*(jst + d * 0.2 + o * 0.9), FC_Z - 1.35)]
        wires.append(tube('mw', np.array(pts), 0.42, M['A65_WireBlack'], n=16, step=0.25))   # Litze 0,84 mm (Produktbilder: kraeftiges Buendel)
    # Schrumpfschlauch ueber den drei Litzen an der Motorplatte
    hs = [(*(c + d * 6.2), MBASE_Z1 + 0.45), (*(c + d * 8.2), MBASE_Z1 + 0.95), (*(c + d * 10.0), 1.75)]
    shrink = L.sweep('mw_shrink', L.resample(L.catmull(hs, 10), 0.2), L.superellipse2(2.15, 0.75, 3.0, 40), up=(0, 0, 1),
                     mat=M['A65_Heatshrink'], caps='round')
    return wires, shrink


def camera_cable():
    """Kamerakabel (gelb, rot, schwarz) von der Kameraplatine hinunter zur Platine."""
    T = cam_matrix()
    out = []
    for j, mt in ((-1, 'A65_WireBlack'), (0, 'A65_WireRed'), (1, 'A65_WireBlack')):
        p0 = T @ Vector((j * 1.2, -12.3, -6.5))
        pts = [tuple(p0), tuple(p0 + Vector((0, -1.0, -1.4))), (j * 1.0 + 0.8, 4.5, FC_TOP + 1.2), (j * 0.9 + 1.5, 2.6, FC_TOP + 0.3)]
        out.append(tube('camw', np.array(pts), 0.22, M[mt], n=12, step=0.25))
    return out
