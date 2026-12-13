"""Kabine, Gehaenge und Laufwerk der Koblenzer Rheinseilbahn (3S, Doppelmayr/CWA, 2010) fuer Blender (bpy 5.x).

Masse und Quellen: docs/seilbahn/SEILBAHN.md. Alles in Metern, Modellachsen siehe sblib.py.
Zwei Bezugspunkte:
  * Kabine (mit Gehaenge): Ursprung im Gelenk unter dem Laufwerk; die Kabine haengt senkrecht darunter.
  * Laufwerk: Ursprung auf der Mittellinie der zwei Tragseile seiner Fahrbahn; liegt gegenueber dem Gelenk um
    HINGE_OUT nach innen (-X) und HINGE_DOWN nach oben versetzt.
Aufruf (Bau und Export): python tools/seilbahn/export_unity.py [--render]
"""
import math

import numpy as np

import sblib as L

# ------------------------------------------------------------------ Hauptmasse (geschaetzt aus Fotos, siehe SEILBAHN.md)
CABIN_DROP = 5.0          # Kabinenunterkante unter dem Tragseil (wie SeilbahnBuilder.CabinDrop)
HINGE_OUT = 0.62          # Gelenk aussen neben der Fahrbahnmitte (das Gehaenge laeuft aussen an den Seilschuhen vorbei)
HINGE_DOWN = 0.30         # Gelenk unter der Tragseilmitte
Z0 = -(CABIN_DROP - HINGE_DOWN)   # Kabinenunterkante im Kabinenbezug (-4.70)
A, B, RC = 1.30, 2.05, 0.55       # halbe Breite (quer), halbe Laenge (in Fahrtrichtung), Eckradius im Grundriss
TRACK_HALF = 0.30         # halber Abstand der zwei Tragseile einer Fahrbahn
ROPE_R = 0.027            # Tragseil 54 mm
HAUL_Z, HAUL_R = -0.45, 0.024     # Zugseil unter der Fahrbahnmitte (Durchmesser geschaetzt 48 mm)
WHEEL_R = 0.19

# Hoehen ueber der Kabinenunterkante
H_BAND = (0.22, 0.64)     # heller Bruestungsgurt
H_SILL = (0.62, 0.70)     # unterer Fensterrahmen
H_GLASS = (0.66, 2.14)
H_TRANSOM = (1.02, 1.10)  # Querriegel im unteren Drittel jeder Scheibe (Fotos seilbahn_00, _03)
H_HEAD = (2.10, 2.20)     # oberer Rahmen
H_TOP = 2.58              # Dachscheitel
H_FLOOR = 0.30            # Fussboden innen
H_CEIL = 2.16
PILLAR_W = 0.07
GAP = 0.008               # Tuerfuge


def d_glass(h):
    """Einzug der Fensterflaeche gegenueber dem Gurt: die Scheiben neigen sich nach oben leicht nach innen."""
    t = np.clip((h - H_SILL[0]) / (H_HEAD[1] - H_SILL[0]), 0.0, 1.0)
    return 0.03 + 0.11 * t ** 1.5


# ------------------------------------------------------------------ Grundriss: gerundetes Rechteck mit Bogenparameter

class Plan:
    """Umfang der Kabine, Parameter u in Metern (am Gurt gemessen), Start rechts hinten am Ende des Bogens,
    gegen den Uhrzeigersinn (rechte Seite in Fahrtrichtung zuerst)."""

    def __init__(self, a=A, b=B, rc=RC):
        self.a, self.b, self.rc = a, b, rc
        self.ly = 2 * (b - rc)
        self.lx = 2 * (a - rc)
        self.la = 0.5 * math.pi * rc
        lens = [self.ly, self.la, self.lx, self.la, self.ly, self.la, self.lx, self.la]
        self.starts = np.concatenate([[0.0], np.cumsum(lens)])
        self.total = self.starts[-1]

    def seg(self, u):
        u = u % self.total
        k = int(np.searchsorted(self.starts, u, side='right') - 1)
        k = min(max(k, 0), 7)
        return k, (u - self.starts[k]) / (self.starts[k + 1] - self.starts[k])

    def at(self, u, d):
        """Punkt (x, y), Normale nach aussen (nx, ny) und Tangente bei Einzug d."""
        k, f = self.seg(u)
        a, b = self.a - d, self.b - d
        r = max(self.rc - d, 0.03)
        cx, cy = a - r, b - r
        if k % 2 == 0:
            side = k // 2   # 0 rechts, 1 vorn, 2 links, 3 hinten
            if side == 0:
                return np.array([a, -cy + 2 * cy * f]), np.array([1.0, 0.0]), np.array([0.0, 1.0])
            if side == 1:
                return np.array([cx - 2 * cx * f, b]), np.array([0.0, 1.0]), np.array([-1.0, 0.0])
            if side == 2:
                return np.array([-a, cy - 2 * cy * f]), np.array([-1.0, 0.0]), np.array([0.0, -1.0])
            return np.array([-cx + 2 * cx * f, -b]), np.array([0.0, -1.0]), np.array([1.0, 0.0])
        q = k // 2
        ang = 0.5 * math.pi * (q + f)
        centre = [(cx, cy), (-cx, cy), (-cx, -cy), (cx, -cy)][q]
        n = np.array([math.cos(ang), math.sin(ang)])
        return np.array(centre) + r * n, n, np.array([-n[1], n[0]])

    def p3(self, u, d, h):
        p, n, t = self.at(u, d)
        return np.array([p[0], p[1], Z0 + h])

    def columns(self, u0, u1, step, arc_n):
        """Spaltenpositionen zwischen u0 und u1: Segmentgrenzen, Boegen in arc_n Teilen je Viertel, Geraden in step."""
        out = [u0, u1]
        for k in range(8):
            s0, s1 = self.starts[k], self.starts[k + 1]
            lo, hi = max(s0, u0), min(s1, u1)
            if hi <= lo:
                continue
            n = arc_n if k % 2 == 1 else max(1, int(math.ceil((s1 - s0) / step)))
            for i in range(n + 1):
                x = s0 + (s1 - s0) * i / n
                if lo <= x <= hi:
                    out.append(x)
        out = np.unique(np.round(np.array(out), 7))
        return out


PLAN = Plan()


def hint_out(c):
    """Nach aussen fuer Flaechen der Kabinenhuelle (vom Kabinenkern weg)."""
    z = min(max(c[2], Z0 + 0.4), Z0 + 2.2)
    core = np.array([np.clip(c[0], -(A - RC), A - RC), np.clip(c[1], -(B - RC), B - RC), z])
    v = c - core
    return v if np.linalg.norm(v) > 1e-6 else np.array([0.0, 0.0, 1.0])


def hint_in(c):
    return -hint_out(c)


def skin(part, mat, us, prof, hint=hint_out, closed=False):
    """Flaeche ueber die Spalten us und das Profil [(h, d)]."""
    P = np.array([[PLAN.p3(u, d, h) for (h, d) in prof] for u in us])
    L.add_grid(part, mat, P, hint, closed_i=closed)


def round_prof(h0, d0, h1, d1, n, convex=True):
    """Viertelbogen zwischen zwei Profilpunkten."""
    out = []
    for i in range(n + 1):
        t = 0.5 * math.pi * i / n
        if convex:
            out.append((h0 + (h1 - h0) * math.sin(t), d1 + (d0 - d1) * math.cos(t)))
        else:
            out.append((h1 + (h0 - h1) * math.cos(t), d0 + (d1 - d0) * math.sin(t)))
    return out


# ------------------------------------------------------------------ Fensteraufteilung

def layout():
    """Pfosten (Mitte u) und Oeffnungen (u0, u1, art) rundum; art: 'pane' Scheibe, 'door' Tuer."""
    P = PLAN
    s = P.starts
    pillars = [s[0], s[1], s[2], s[3], s[4], s[5], s[6], s[7]]
    # rechte Seite: Scheibe, Doppeltuer 1,40 m in der Mitte, Scheibe
    door = (s[0] + P.ly / 2 - 0.705, s[0] + P.ly / 2 + 0.705)
    pillars += [door[0] - PILLAR_W / 2, door[1] + PILLAR_W / 2]
    # Stirnseiten: zwei Scheiben; linke Seite: drei Scheiben
    pillars += [s[2] + P.lx / 2, s[6] + P.lx / 2, s[4] + P.ly / 3, s[4] + 2 * P.ly / 3]
    pillars = sorted(pillars)
    openings = []
    for i, c in enumerate(pillars):
        nxt = pillars[(i + 1) % len(pillars)] + (P.total if i + 1 == len(pillars) else 0.0)
        u0, u1 = c + PILLAR_W / 2, nxt - PILLAR_W / 2
        kind = 'door' if abs(u0 - door[0]) < 1e-6 else 'pane'
        openings.append((u0, u1, kind))
    return pillars, openings, door


# ------------------------------------------------------------------ Kabine

def bar_vertical(part, mat, u, w, h0, h1, nh, proud, depth, round_n):
    """Pfosten: Querschnitt w (entlang u) x Tiefe, folgt der Fensterneigung."""
    hs = np.linspace(h0, h1, nh)
    prof = L.rrect2(w, depth, min(0.012, w * 0.3), round_n) if round_n > 0 else L.rrect2(w, depth, 0.0, 1)
    rings = []
    for h in hs:
        d = d_glass(h)
        p, n, t = PLAN.at(u, d)
        c = np.array([p[0], p[1], Z0 + h])
        n3 = np.array([n[0], n[1], 0.0])
        t3 = np.array([t[0], t[1], 0.0])
        off = depth / 2 - proud     # Mitte des Querschnitts liegt so weit innen
        rings.append([c - n3 * off + t3 * x + n3 * y for (x, y) in prof])
    G = np.array(rings)
    cen = np.array([PLAN.p3(u, d_glass(h) + depth / 2 - proud, h) for h in hs])

    def hint(q):
        k = int(np.argmin(np.linalg.norm(cen - q, axis=1)))
        return q - cen[k]
    L.add_grid(part, mat, G, hint, closed_j=True)
    L.cap_fan(part, mat, G[0], np.array([0, 0, -1.0]), cen[0])
    L.cap_fan(part, mat, G[-1], np.array([0, 0, 1.0]), cen[-1])


def bar_horizontal(part, mat, u0, u1, h0, h1, proud, depth, step, arc_n, round_n, closed=False, dfun=None):
    """Riegel entlang des Umfangs zwischen u0 und u1, Hoehe h0..h1, Querschnitt Hoehe x Tiefe."""
    dfun = dfun or d_glass
    us = PLAN.columns(u0, u1, step, arc_n)
    if closed:
        us = us[:-1]
    hm = 0.5 * (h0 + h1)
    hh = h1 - h0
    prof = L.rrect2(depth, hh, min(0.012, hh * 0.3), round_n) if round_n > 0 else L.rrect2(depth, hh, 0.0, 1)
    rings, cen = [], []
    for u in us:
        d = dfun(hm)
        p, n, t = PLAN.at(u, d)
        n3 = np.array([n[0], n[1], 0.0])
        c = np.array([p[0], p[1], Z0 + hm]) - n3 * (depth / 2 - proud)
        rings.append([c + n3 * x + np.array([0, 0, y]) for (x, y) in prof])
        cen.append(c)
    G = np.array(rings)
    cen = np.array(cen)

    def hint(q):
        k = int(np.argmin(np.linalg.norm(cen - q, axis=1)))
        return q - cen[k]
    L.add_grid(part, mat, G, hint, closed_i=closed, closed_j=True)
    if not closed:
        for k in (0, -1):
            t = PLAN.at(us[k], dfun(hm))[2]
            L.cap_fan(part, mat, G[k], np.array([t[0], t[1], 0.0]) * (-1 if k == 0 else 1), cen[k])


def pane(part, mat, u0, u1, h0, h1, step, arc_n, ov=0.02):
    us = PLAN.columns(u0 - ov, u1 + ov, step, arc_n)
    hs = np.linspace(h0 - ov, h1 + ov, max(2, int(math.ceil((h1 - h0) / 0.25)) + 1))
    P = np.array([[PLAN.p3(u, d_glass(h), h) for h in hs] for u in us])
    L.add_grid(part, mat, P, hint_out)


def seal(part, mat, u0, u1, h0, h1, step, arc_n, r=0.0065, n=6):
    """Gummidichtung als duenner Schlauch rundum an der Kante einer Oeffnung (Ecken gerundet)."""
    rc = 0.03
    pts = []
    us = PLAN.columns(u0 + rc, u1 - rc, step, arc_n)
    hs = np.linspace(h0 + rc, h1 - rc, max(2, int(math.ceil((h1 - h0) / 0.3)) + 1))
    corner = lambda cu, ch, a0: [(cu + rc * math.cos(math.radians(a0 + 90 * k / 4)), ch + rc * math.sin(math.radians(a0 + 90 * k / 4))) for k in range(1, 4)]
    loop = [(u, h0) for u in us] + corner(u1 - rc, h0 + rc, 270) + [(u1, h) for h in hs] + corner(u1 - rc, h1 - rc, 0) \
        + [(u, h1) for u in us[::-1]] + corner(u0 + rc, h1 - rc, 90) + [(u0, h) for h in hs[::-1]] + corner(u0 + rc, h0 + rc, 180)
    path = np.array([PLAN.p3(u, d_glass(h) - 0.004, h) for (u, h) in loop])
    L.tube(part, mat, path, r, n, caps=False, closed=True)


def cabin(lod):
    """Kabinenkoerper mit Innenraum; lod 0 (nah), 1 (mittel), 2 (fern)."""
    part = L.Part('Kabine_L%d' % lod)
    arc = (16, 6, 3)[lod]
    step = (0.35, 0.8, 3.0)[lod]
    rnd = (3, 0, 0)[lod]
    P = PLAN
    pillars, openings, door = layout()
    us_all = P.columns(0.0, P.total, step, arc)[:-1]

    # Unterboden: ebene Platte, nach oben schraeg zum Gurt
    ub = [(0.0, 0.42)] + round_prof(0.0, 0.42, 0.04, 0.37, (4, 2, 1)[lod], convex=False)[1:] + [(0.20, 0.07)]
    skin(part, 'Unterboden', us_all, ub, closed=True)
    ring = np.array([P.p3(u, 0.42, 0.0) for u in us_all])
    L.cap_fan(part, 'Unterboden', ring, np.array([0, 0, -1.0]), np.array([0, 0, Z0]))
    if lod == 0:
        # Wartungsklappe und zwei Abschleppoesen unter dem Boden (Foto seilbahn_00)
        L.box(part, 'Unterboden', (0, 0, Z0 - 0.004), (0.95, 1.30, 0.012), bev=0.004, seg=1)
        for y in (-1.25, 1.25):
            L.box(part, 'Edelstahl', (0, y, Z0 - 0.03), (0.08, 0.10, 0.06), bev=0.012, seg=1)

    # Gurt (hell) mit gerundeter Unterkante; an der Tuer unterbrochen
    band = [(0.20, 0.07)] + round_prof(0.20, 0.07, 0.28, 0.0, (5, 2, 1)[lod])[1:] + [(H_BAND[1], 0.0)]
    if lod == 2:
        skin(part, 'Lack', us_all, band, closed=True)
    else:
        du0, du1 = door[0] - GAP, door[1] + GAP
        skin(part, 'Lack', P.columns(du1, du0 + P.total, step, arc), band)
        # Schwelle unter der Tuer
        skin(part, 'Lack', P.columns(du0, du1, step, arc), [(h, d) for (h, d) in band if h <= 0.25] + [(0.25, 0.0)])
        # Stossleiste an der Unterkante des Gurts (Foto seilbahn_00: heller Streifen)
        if lod == 0:
            bar_horizontal(part, 'Edelstahl', 0.0, P.total, 0.225, 0.245, 0.012, 0.03, step, arc, 2, closed=True,
                           dfun=lambda h: 0.03)

    if lod == 2:
        # fern: Fensterband als eine Flaeche, Rahmen oben und unten, Dach
        skin(part, 'Glas', us_all, [(h, d_glass(h)) for h in np.linspace(H_SILL[0], H_HEAD[1], 3)], closed=True)
        skin(part, 'Rahmen', us_all, [(H_BAND[1], 0.0), (H_SILL[1], d_glass(H_SILL[1]))], closed=True)
    else:
        bar_horizontal(part, 'Rahmen', door[1] + PILLAR_W / 2, door[0] - PILLAR_W / 2 + P.total, H_SILL[0], H_SILL[1],
                       0.012, 0.07, step, arc, rnd)
        bar_horizontal(part, 'Rahmen', 0.0, P.total, H_HEAD[0], H_HEAD[1], 0.016, 0.08, step, arc, rnd, closed=True)
        for c in pillars:
            bar_vertical(part, 'Rahmen', c, PILLAR_W, H_SILL[1] if not (door[0] - 0.1 < c < door[1] + 0.1) else 0.25,
                         H_HEAD[0], (12, 6, 2)[lod], 0.012, 0.07, rnd)
        for (u0, u1, kind) in openings:
            if kind == 'door':
                door_leaves(part, lod, u0, u1, step, arc, rnd)
                continue
            bar_horizontal(part, 'Rahmen', u0, u1, H_TRANSOM[0], H_TRANSOM[1], 0.022, 0.08, step, arc, rnd)
            pane(part, 'Glas', u0, u1, H_SILL[1], H_HEAD[0], step, arc)
            if lod == 0:
                seal(part, 'Gummi', u0, u1, H_SILL[1], H_TRANSOM[0], step, arc)
                seal(part, 'Gummi', u0, u1, H_TRANSOM[1], H_HEAD[0], step, arc)

    # Dach: Rand, gewoelbte Schale, ebener Scheitel
    d_top = 0.62
    roof = [(H_HEAD[1] - 0.005, d_glass(H_HEAD[1]))]
    for i in range(1, (9, 4, 2)[lod] + 1):
        t = 0.5 * math.pi * i / (9, 4, 2)[lod]
        roof.append((H_HEAD[1] + (H_TOP - H_HEAD[1]) * math.sin(t), d_glass(H_HEAD[1]) + (d_top - d_glass(H_HEAD[1])) * (1 - math.cos(t))))
    skin(part, 'Dach', us_all, roof, closed=True)
    ring = np.array([P.p3(u, d_top, H_TOP) for u in us_all])
    L.cap_fan(part, 'Dach', ring, np.array([0, 0, 1.0]), np.array([0, 0, Z0 + H_TOP]))
    if lod < 2:
        # Lueftungshaube vorn auf dem Dach (Foto seilbahn_00)
        L.box(part, 'Dach', (0.55, 0.95, Z0 + H_TOP + 0.06), (0.50, 0.42, 0.14), bev=(0.04, 0.0)[lod], seg=2)

    if lod < 2:
        interior(part, lod, us_all, step, arc)
    return part


def door_leaves(part, lod, u0, u1, step, arc, rnd):
    """Zweifluegelige Schiebetuer: Fluegel mit Fugen, eigenem Rahmen, Scheiben und Gummi in der Mittelfuge."""
    um = 0.5 * (u0 + u1)
    leaves = [(u0 + GAP, um - GAP / 2), (um + GAP / 2, u1 - GAP)]
    for (a, b) in leaves:
        # untere Fuellung (hell), 6 mm vor dem Gurt, mit Stirnkanten in der Fuge
        us = PLAN.columns(a, b, step, arc)
        prof = [(0.26, 0.012), (0.262, -0.004), (0.27, -0.006), (H_SILL[0], -0.006)]
        skin(part, 'Lack', us, prof)
        for uu, sgn in ((a, -1.0), (b, 1.0)):
            P = np.array([[PLAN.p3(uu, d, h) for d in (-0.006, 0.02)] for h in (0.26, H_SILL[0])])
            t = PLAN.at(uu, 0.0)[2]
            L.add_grid(part, 'Lack', P, np.array([t[0], t[1], 0.0]) * sgn)
        # Fluegelrahmen
        bar_horizontal(part, 'Rahmen', a, b, H_SILL[0], H_SILL[1], 0.014, 0.06, step, arc, rnd)
        bar_horizontal(part, 'Rahmen', a, b, H_HEAD[0] - 0.06, H_HEAD[0], 0.010, 0.06, step, arc, rnd)
        bar_horizontal(part, 'Rahmen', a + 0.05, b - 0.05, H_TRANSOM[0], H_TRANSOM[1], 0.022, 0.07, step, arc, rnd)
        for c in (a + 0.025, b - 0.025):
            bar_vertical(part, 'Rahmen', c, 0.05, H_SILL[1], H_HEAD[0] - 0.06, (12, 6, 2)[lod], 0.014, 0.06, rnd)
        pane(part, 'Glas', a + 0.05, b - 0.05, H_SILL[1], H_HEAD[0] - 0.06, step, arc)
        if lod == 0:
            seal(part, 'Gummi', a + 0.05, b - 0.05, H_SILL[1], H_TRANSOM[0], step, arc)
            seal(part, 'Gummi', a + 0.05, b - 0.05, H_TRANSOM[1], H_HEAD[0] - 0.06, step, arc)
    # dunkle Hinterlegung der Fugen (man sieht in eine Fuge, nicht hindurch)
    for (uu, w) in ((u0, 0.03), (um, 0.03), (u1, 0.03)):
        P = np.array([[PLAN.p3(x, d_glass(h) + 0.035 if h > H_SILL[0] else 0.03, h) for h in (0.24, H_SILL[0], H_HEAD[0])] for x in (uu - w, uu + w)])
        L.add_grid(part, 'Gummi', P, hint_out)
    P = np.array([[PLAN.p3(x, 0.03, h) for h in (0.24, 0.275)] for x in PLAN.columns(u0 - 0.03, u1 + 0.03, step, arc)])
    L.add_grid(part, 'Gummi', P, hint_out)
    if lod == 0:
        # Gummi in der Mittelfuge
        path = np.array([PLAN.p3(um, (d_glass(h) if h > H_SILL[0] else -0.004) - 0.004, h) for h in np.linspace(0.27, H_HEAD[0] - 0.01, 14)])
        L.tube(part, 'Gummi', path, 0.007, 6)


def interior(part, lod, us_all, step, arc):
    P = PLAN
    # Wandverkleidung innen im Gurtbereich, Boden, Decke mit Lichtband
    d_in = 0.06
    skin(part, 'Innen', us_all, [(H_FLOOR, d_in), (H_SILL[1] - 0.01, d_in), (H_SILL[1] - 0.01, d_glass(H_SILL[1]) + 0.05)], hint=hint_in, closed=True)
    ring = np.array([P.p3(u, d_in, H_FLOOR) for u in us_all])
    L.cap_fan(part, 'Boden', ring, np.array([0, 0, 1.0]), np.array([0, 0, Z0 + H_FLOOR]))
    dc = d_glass(H_HEAD[0]) + 0.05
    skin(part, 'Innen', us_all, [(H_HEAD[0] + 0.01, dc), (H_CEIL, dc), (H_CEIL, 0.38)], hint=hint_in, closed=True)
    ring = np.array([P.p3(u, 0.38, H_CEIL) for u in us_all])
    L.cap_fan(part, 'Innen', ring, np.array([0, 0, -1.0]), np.array([0, 0, Z0 + H_CEIL]))
    # Lichtband rundum an der Decke
    skin(part, 'Licht', us_all, [(H_CEIL - 0.004, 0.30), (H_CEIL - 0.004, 0.22)], hint=lambda c: np.array([0, 0, -1.0]), closed=True)

    bev = (0.02, 0.0)[lod]
    seg = (2, 1)[lod]
    yb = B - d_in
    # Klappsitze: je drei an den Stirnseiten, fuenf links, je einer neben der Tuer (13, geschaetzt)
    seats = [(x, s * (yb - 0.22), 0.0 if s > 0 else 180.0) for s in (-1, 1) for x in (-0.5, 0.0, 0.5)]
    seats += [(-(A - d_in) + 0.22, y, 90.0) for y in (-1.0, -0.5, 0.0, 0.5, 1.0)]
    seats += [((A - d_in) - 0.22, y, -90.0) for y in (-1.12, 1.12)]
    for (x, y, yaw) in seats:
        R = L.rot_to(x_axis=(math.cos(math.radians(yaw)), math.sin(math.radians(yaw)), 0), z_axis=(0, 0, 1))
        # lokal: y zeigt zur Wand
        def at(lx, ly, lz):
            return np.array([x, y, Z0]) + R @ np.array([lx, ly, lz])
        L.box(part, 'Sitz', at(0, 0.0, H_FLOOR + 0.45), (0.46, 0.42, 0.05), rot=R, bev=bev, seg=seg)
        L.box(part, 'Sitz', at(0, 0.19, H_FLOOR + 0.78), (0.46, 0.05, 0.42), rot=R, bev=bev, seg=seg)
        if lod == 0:
            L.box(part, 'Edelstahl', at(0, 0.12, H_FLOOR + 0.40), (0.30, 0.14, 0.05), rot=R, bev=0.01, seg=1)
    if lod == 0:
        # Haltestangen: Handlauf rundum unter dem Fensterriegel (ausser an der Tuer), zwei Stangen, Deckenholm
        pillars, openings, door = layout()
        us = P.columns(door[1] + 0.1, door[0] - 0.1 + P.total, 0.25, 10)
        path = np.array([P.p3(u, d_glass(1.30) + 0.10, 1.30) for u in us])
        L.tube(part, 'Edelstahl', path, 0.016, 12)
        for c in pillars:
            if door[0] - 0.2 < c < door[1] + 0.2:
                continue
            a, b = P.p3(c, d_glass(1.30) + 0.04, 1.30), P.p3(c, d_glass(1.30) + 0.10, 1.30)
            L.tube(part, 'Edelstahl', np.array([a, b]), 0.012, 10)
        for y in (-0.62, 0.62):
            L.tube(part, 'Edelstahl', np.array([[-0.15, y, Z0 + H_FLOOR], [-0.15, y, Z0 + H_CEIL]]), 0.02, 16)
        L.tube(part, 'Edelstahl', np.array([[-0.15, -1.3, Z0 + 2.0], [-0.15, 1.3, Z0 + 2.0]]), 0.017, 14)
        for y in (-1.3, 0.0, 1.3):
            L.tube(part, 'Edelstahl', np.array([[-0.15, y, Z0 + 2.0], [-0.15, y, Z0 + H_CEIL]]), 0.012, 10)


# ------------------------------------------------------------------ Gehaenge

def catmull(points, sub):
    P = np.asarray(points, dtype=np.float64)
    out = []
    for i in range(len(P) - 1):
        p0 = P[max(i - 1, 0)]
        p1, p2 = P[i], P[i + 1]
        p3 = P[min(i + 2, len(P) - 1)]
        for k in range(sub):
            t = k / sub
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(P[-1])
    return np.array(out)


HANGER_CTRL = [(0.0, 0.0, -0.06), (0.05, 0.0, -0.30), (0.30, 0.0, -0.62), (0.58, 0.0, -0.95), (0.70, 0.0, -1.30),
               (0.70, 0.0, -1.62), (0.58, 0.0, -1.88), (0.30, 0.0, -2.04), (0.0, 0.0, Z0 + H_TOP + 0.04)]


def hanger(lod):
    """Gehaenge: Kastentraeger aus dem Gelenk nach aussen, senkrecht, im Bogen zurueck zur Dachmitte
    (Fotos seilbahn_00, _07, _09), unten zum Dachanschluss verbreitert; Langloecher in den Seitenflaechen."""
    part = L.Part('Gehaenge_L%d' % lod)
    path = catmull(HANGER_CTRL, (8, 4, 2)[lod])
    n = len(path)
    t = np.linspace(0.0, 1.0, n)
    # Querschnitt: Seite = T x up -> liegt in Fahrtrichtung (y); Normale in der x-z-Ebene
    prof = L.rrect2(0.15, 0.24, 0.035, (3, 1, 1)[lod]) if lod < 2 else L.rrect2(0.15, 0.24, 0.0, 1)
    scale = [(1.0 + 0.25 * max(0.0, (x - 0.86) / 0.14), 1.0 + 0.9 * max(0.0, (x - 0.86) / 0.14) ** 1.5) for x in t]
    L.sweep(part, 'Gehaenge', path, prof, up=(0.0, 1.0, 0.0), scale=scale)
    # Gelenkauge um den Bolzen (Achse quer, x)
    L.lathe(part, 'Gehaenge', [(0.0, -0.09), (0.085, -0.09), (0.095, -0.08), (0.095, 0.08), (0.085, 0.09), (0.0, 0.09)],
            (24, 12, 6)[lod], (0.0, 0.0, 0.0), (1.0, 0.0, 0.0), (0.0, 0.0, 1.0))
    # Dachanschluss: Fussplatte
    L.box(part, 'Gehaenge', (0.0, 0.0, Z0 + H_TOP + 0.03), (0.62, 0.70, 0.06), bev=(0.02, 0.0, 0.0)[lod], seg=2)
    if lod == 0:
        # Langloecher in den Flanken (Foto seilbahn_00), als dunkle Vertiefungen
        for z in (-1.15, -1.35, -1.55):
            for sy in (-1.0, 1.0):
                c = np.array([0.70, sy * 0.121, z])
                L.box(part, 'Rahmen', c, (0.07, 0.004, 0.14), bev=0.0019, seg=2)
    return part


# ------------------------------------------------------------------ Laufwerk (Ursprung: Fahrbahnmitte zwischen den Tragseilen)

WHEEL_Y = (-1.08, -0.42, 0.42, 1.08)


def carriage(lod):
    part = L.Part('Laufwerk_L%d' % lod)
    hz = -HINGE_DOWN
    hx = HINGE_OUT
    wn = (40, 16, 8)[lod]
    bev = (0.03, 0.0, 0.0)[lod]
    wz = ROPE_R + WHEEL_R
    for x in (-TRACK_HALF, TRACK_HALF):
        for y in WHEEL_Y:
            c = (x, y, wz)
            if lod == 2:
                L.lathe(part, 'Rolle', [(0.0, -0.05), (WHEEL_R, -0.05), (WHEEL_R, 0.05), (0.0, 0.05)], wn, c, (1, 0, 0), (0, 0, 1))
                continue
            # Laufrolle: Felge aus Stahl, Futter mit Rille fuer das Seil
            L.lathe(part, 'Stahl', [(0.0, -0.035), (0.05, -0.035), (0.06, -0.055), (0.155, -0.05), (0.16, -0.04),
                                    (0.16, 0.04), (0.155, 0.05), (0.06, 0.055), (0.05, 0.035), (0.0, 0.035)], wn, c, (1, 0, 0), (0, 0, 1))
            groove = [(0.158, -0.052), (0.205, -0.052), (0.212, -0.042), (0.208, -0.028), (0.196, -0.016), (WHEEL_R, 0.0),
                      (0.196, 0.016), (0.208, 0.028), (0.212, 0.042), (0.205, 0.052), (0.158, 0.052)]
            L.lathe(part, 'Rolle', groove if lod == 0 else [groove[0], groove[2], groove[5], groove[8], groove[10]], wn, c, (1, 0, 0), (0, 0, 1))
        # Schwingen: je zwei Rollen zwischen zwei Blechen, drehbar um einen Bolzen
        for yc in (-0.75, 0.75):
            for sx in (-1.0, 1.0):
                L.box(part, 'Stahl', (x + sx * 0.085, yc, wz + 0.04), (0.018, 0.92, 0.26), bev=(0.008, 0.0, 0.0)[lod], seg=2)
            L.lathe(part, 'Stahl', [(0.0, -0.11), (0.035, -0.11), (0.035, 0.11), (0.0, 0.11)], (16, 8, 6)[lod], (x, yc, wz + 0.13), (1, 0, 0), (0, 0, 1))
            if lod < 2:
                for y in (yc - 0.33, yc + 0.33):
                    L.lathe(part, 'Stahl', [(0.0, -0.10), (0.028, -0.10), (0.028, 0.10), (0.0, 0.10)], (16, 8)[lod], (x, y, wz), (1, 0, 0), (0, 0, 1))
    # Quertraeger ueber den Schwingen, Laengstraeger, Gelenkbock aussen
    for yc in (-0.75, 0.75):
        L.box(part, 'Stahl', (0.12, yc, wz + 0.21), (1.02, 0.16, 0.14), bev=bev, seg=2)
    L.box(part, 'Stahl', (0.0, 0.0, wz + 0.30), (0.20, 1.80, 0.16), bev=bev, seg=2)
    L.box(part, 'Stahl', (hx, 0.0, wz + 0.21), (0.14, 1.66, 0.16), bev=bev, seg=2)
    L.box(part, 'Stahl', (hx, 0.0, (wz + 0.15 + hz + 0.06) / 2), (0.12, 0.34, wz + 0.15 - hz), bev=bev, seg=2)
    for sx in (-1.0, 1.0):
        L.box(part, 'Stahl', (hx + sx * 0.12, 0.0, hz + 0.05), (0.03, 0.30, 0.30), bev=(0.01, 0.0, 0.0)[lod], seg=2)
    L.lathe(part, 'Edelstahl', [(0.0, -0.17), (0.04, -0.17), (0.04, 0.17), (0.0, 0.17)], (16, 8, 6)[lod], (hx, 0.0, hz), (1, 0, 0), (0, 0, 1))
    # Klemme auf dem Zugseil: Federpaket oben, Koerper, zwei Backen um das Seil, Hebel mit Rolle
    L.box(part, 'Stahl', (0.0, 0.0, 0.02), (0.14, 0.36, 0.50), bev=bev, seg=2)
    if lod < 2:
        L.lathe(part, 'Dunkel', [(0.0, -0.30), (0.075, -0.30), (0.08, -0.28), (0.08, 0.28), (0.075, 0.30), (0.0, 0.30)],
                (24, 10)[lod], (0.0, 0.0, wz + 0.42), (0, 1, 0), (0, 0, 1))
    for sx in (-1.0, 1.0):
        L.box(part, 'Dunkel', (sx * (HAUL_R + 0.03), 0.0, HAUL_Z + 0.02), (0.05, 0.30, 0.16), bev=(0.01, 0.0, 0.0)[lod], seg=2)
    L.box(part, 'Dunkel', (0.0, 0.0, HAUL_Z + 0.13), (0.16, 0.30, 0.08), bev=(0.01, 0.0, 0.0)[lod], seg=2)
    if lod == 0:
        L.box(part, 'Stahl', (-0.16, 0.25, -0.12), (0.05, 0.05, 0.42), bev=0.01, seg=1)
        L.lathe(part, 'Rolle', [(0.0, -0.03), (0.06, -0.03), (0.06, 0.03), (0.0, 0.03)], 16, (-0.16, 0.25, -0.34), (1, 0, 0), (0, 0, 1))
    return part


# ------------------------------------------------------------------ Kabinennummer

def number_part(num):
    """Nummer als flache Schrift auf der Scheibe: beide Laengsseiten vorn oben, beide Stirnseiten oben."""
    import bpy
    part = L.Part('Nummer_%02d' % num)
    cu = bpy.data.curves.new('n%d' % num, 'FONT')
    cu.body = str(num)
    cu.size = 0.20
    cu.extrude = 0.0015
    cu.align_x = 'CENTER'
    cu.resolution_u = 6
    ob = bpy.data.objects.new('ntmp', cu)
    bpy.context.scene.collection.objects.link(ob)
    dg = bpy.context.evaluated_depsgraph_get()
    me = ob.evaluated_get(dg).to_mesh()
    V = np.array([v.co[:] for v in me.vertices])
    F = [tuple(p.vertices) for p in me.polygons]
    ob.evaluated_get(dg).to_mesh_clear()
    bpy.data.objects.remove(ob)
    P = PLAN
    h = 1.78
    places = [P.starts[0] + P.ly * 0.80, P.starts[4] + P.ly * 0.20, P.starts[2] + P.lx * 0.25, P.starts[6] + P.lx * 0.75]
    for u in places:
        d = d_glass(h) - 0.0045
        p, n, t = P.at(u, d)
        c = np.array([p[0], p[1], Z0 + h])
        ex = np.array([t[0], t[1], 0.0])
        nz = np.array([n[0], n[1], 0.0])
        # Glasneigung beruecksichtigen
        slope = (d_glass(h + 0.05) - d_glass(h - 0.05)) / 0.1
        up = np.array([0, 0, 1.0]) - nz * slope
        up /= np.linalg.norm(up)
        W = c + np.outer(V[:, 0], ex) + np.outer(V[:, 1], up) + np.outer(V[:, 2], nz)
        part.add('Schrift', W, F, True, 30.0)
    return part


def axis_marker():
    part = L.Part('Achsmarke')
    c = np.array([0.3, 0.5, 0.7])
    v = c + 0.01 * np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1], [-1, -1, -1.0]])
    part.add('Rahmen', v, L.orient_each(v, [(0, 1, 2), (0, 3, 1), (1, 3, 2), (2, 3, 0)], c), False, None)
    return part
