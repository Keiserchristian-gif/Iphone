"""Schiffe fuer Rhein und Mosel (Blender-Python, bpy 5.x): Rumpf aus Spanten, Aufbauten, Fenster, Relinge,
Kleinteile, Navigationslichter. Jede Bauart als Funktion bau_<typ>(lod) -> (Part, Info).

Achsen und Ursprung siehe schifflib.py (X Steuerbord, Y Bug, Z oben, Z = 0 Wasserlinie, Y = 0 Schiffsmitte).
Masse sind typische Werte der Binnenschifffahrt (Großmotorgueterschiff 110 x 11,45 m, Flusskreuzfahrtschiff
135 x 11,4 m, Ausflugs- und Fahrgastschiffe auf Rhein und Mosel), Einzelheiten nach frei zugaenglichen Fotos
geschaetzt (siehe docs/schiffe/SCHIFFE.md). Alle Namen sind erfunden, keine Reederei-Farben oder -Zeichen.

Navigationslichter nach Binnenschifffahrtsstrassen-Ordnung: Topplicht weiss vorn und hoch, Seitenlichter rot
(Backbord, links) und gruen (Steuerbord, rechts) mit Blenden, Hecklicht weiss; Sportboot: Zweifarbenlaterne am Bug
und weisses Rundumlicht achtern.
"""
import math

import numpy as np

import schifflib as L


# ------------------------------------------------------------------ Rumpf

class Hull:
    """Binnenschiffsrumpf aus Spanten: flacher Boden, Kimmrundung, senkrechte Seiten im Mittelschiff, vorn ein
    gerundeter Bug mit hochgezogenem Boden (Loeffelbug), hinten ein Spiegel. Masse in Metern, Ursprung Mitte/WL."""

    def __init__(self, L_, B, T, zdeck, bow_len, stern_len, transom=0.8, bow_p=2.0, keel_len=None, keel_bow=0.4,
                 stern_rise=0.8, stern_rise_len=None, bilge=0.5, sheer_bow=0.5, sheer_len=None, flare=0.35,
                 deadrise=0.0, camber=0.06, stern_p=2.0, sheer_stern=0.0):
        self.L, self.B, self.T, self.zd = L_, B, T, zdeck
        self.bow_len, self.stern_len = bow_len, stern_len
        self.transom, self.bow_p, self.stern_p = transom, bow_p, stern_p
        self.keel_len = keel_len or bow_len * 1.15
        self.keel_bow = keel_bow
        self.stern_rise = stern_rise
        self.stern_rise_len = stern_rise_len or stern_len * 2.0
        self.bilge = bilge
        self.sheer_bow = sheer_bow
        self.sheer_len = sheer_len or L_ * 0.2
        self.sheer_stern = sheer_stern
        self.flare = flare
        self.deadrise = deadrise
        self.camber = camber
        self.y0, self.y1 = -L_ / 2, L_ / 2

    # Grundriss an Deck
    def hb_deck(self, y):
        hb = self.B / 2
        yb = self.y1 - self.bow_len
        if y > yb:
            s = min(1.0, (y - yb) / self.bow_len)
            return hb * max(0.0, 1 - s ** self.bow_p) ** (1 / self.bow_p)
        ys = self.y0 + self.stern_len
        if y < ys:
            s = min(1.0, (ys - y) / self.stern_len)
            return hb * (self.transom + (1 - self.transom) * max(0.0, 1 - s ** self.stern_p) ** (1 / self.stern_p))
        return hb

    def zdeck(self, y):
        z = self.zd
        ys = self.y1 - self.sheer_len
        if y > ys:
            z += self.sheer_bow * ((y - ys) / self.sheer_len) ** 2
        if self.sheer_stern and y < self.y0 + self.sheer_len * 0.5:
            s = (self.y0 + self.sheer_len * 0.5 - y) / (self.sheer_len * 0.5)
            z += self.sheer_stern * s ** 2
        return z

    def zkeel(self, y):
        z = -self.T
        yk = self.y1 - self.keel_len
        if y > yk:
            s = min(1.0, (y - yk) / self.keel_len)
            z = -self.T + (self.T + self.keel_bow) * s ** 1.7
        ys = self.y0 + self.stern_rise_len
        if y < ys:
            s = min(1.0, (ys - y) / self.stern_rise_len)
            z = -self.T + self.stern_rise * s ** 2
        return z

    def flare_at(self, y):
        yb = self.y1 - self.bow_len * 1.3
        if y > yb:
            return self.flare * min(1.0, (y - yb) / (self.bow_len * 1.3)) ** 1.2
        ys = self.y0 + self.stern_len
        if y < ys:
            return 0.25 * self.flare * min(1.0, (ys - y) / self.stern_len)
        return 0.0

    def hb_at(self, y, z):
        """Halbe Breite auf Hoehe z (Seiten ziehen sich vorn nach unten ein)."""
        zk, zd = self.zkeel(y), self.zdeck(y)
        t = min(1.0, max(0.0, (zd - z) / max(0.05, zd - zk)))
        return self.hb_deck(y) * (1 - self.flare_at(y) * t ** 1.6)

    def stations(self, lod):
        st_end = [0.25, 0.6, 1.5][lod]
        st_mid = [4.0, 8.0, 30.0][lod]
        ys = set()
        a = self.y0
        b = self.y0 + max(self.stern_len, self.stern_rise_len)
        c = self.y1 - max(self.bow_len * 1.3, self.keel_len)
        for y in np.arange(a, b, st_end * 1.5):
            ys.add(round(float(y), 4))
        for y in np.linspace(b, c, max(2, int((c - b) / st_mid) + 1)):
            ys.add(round(float(y), 4))
        n = max(4, int((self.y1 - c) / st_end))
        for k in range(n + 1):
            t = k / n
            ys.add(round(float(c + (self.y1 - c) * (1 - (1 - t) ** 1.5)), 4))
        return np.array(sorted(ys))

    def section(self, y, levels, lod):
        """Spantpunkte (x, z) von Backbord-Deckskante ueber den Kiel nach Steuerbord-Deckskante."""
        nb, na = [3, 2, 1][lod], [7, 4, 2][lod]
        zk, zd = self.zkeel(y), self.zdeck(y)
        td = math.tan(self.deadrise)
        r = min(self.bilge, 0.8 * max(0.02, zd - zk))
        hbr = self.hb_at(y, zk + r)
        r = min(r, 0.95 * hbr)
        xb = max(0.0, hbr - r)
        zb = zk + xb * td
        pts = [(xb * k / nb, zk + xb * k / nb * td) for k in range(nb + 1)]
        a0 = -0.5 * math.pi + self.deadrise
        cx, cz = xb, zb + r
        for k in range(1, na + 1):
            a = a0 + (0.0 - a0) * k / na
            pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
        z_lo = pts[-1][1]
        for lv in list(levels) + [zd]:
            z = min(max(lv, z_lo), zd)
            pts.append((self.hb_at(y, z), z))
        right = np.array(pts)
        left = right[::-1][:-1] * np.array([-1, 1])
        return np.vstack([left, right])

    def build(self, part, matfn, lod, levels, deck_mat, deck=True, cap_mat=None):
        ys = self.stations(lod)
        S = [self.section(y, levels, lod) for y in ys]
        G = np.array([[(p[0], y, p[1]) for p in s] for s, y in zip(S, ys)])
        # Flaechen einzeln nach Material (Farbe nach Hoehe der Flaechenmitte: Unterwasser, Streifen, Rumpf)
        ni, nj = G.shape[0], G.shape[1]
        byMat = {}
        for i in range(ni - 1):
            for j in range(nj - 1):
                f = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                pts = np.array([G[a, b] for a, b in f])
                # Normale nach aussen: von der Mittellinie weg
                n = L.face_normal(pts)
                c = pts.mean(axis=0)
                out = np.array([c[0], 0.0, c[2] - (self.zdeck(c[1]) + self.zkeel(c[1])) / 2])
                if abs(c[0]) < 0.02:
                    out = np.array([0.0, 0.0, -1.0])
                if c[1] > self.y1 - self.bow_len * 0.5:
                    out = out + np.array([0.0, 0.6, 0.0])
                if np.dot(n, out) < 0:
                    f = f[::-1]
                byMat.setdefault(matfn(c[2], c[1]), []).append([G[a, b] for a, b in f])
        for mat, quads in byMat.items():
            V = np.array(quads).reshape(-1, 3)
            F = [(4 * k, 4 * k + 1, 4 * k + 2, 4 * k + 3) for k in range(len(quads))]
            part.add(mat, V, F)
        # Spiegel hinten (Heck)
        ring = G[0]
        L.cap_poly(part, cap_mat or matfn(0.5, ys[0]), ring, (0, -1, 0))
        if deck:
            nx = [8, 4, 2][lod]
            D = []
            for y in ys:
                hb = self.hb_deck(y)
                zd = self.zdeck(y)
                D.append([(hb * (2 * k / nx - 1), y, zd + self.camber * (1 - (2 * k / nx - 1) ** 2)) for k in range(nx + 1)])
            L.add_grid(part, deck_mat, np.array(D), lambda p: (0, 0, 1))
        return G

    def deck_patch(self, part, mat, y0, y1, lod, xin=None):
        """Decksflaeche zwischen y0 und y1; mit xin nur die zwei Seitenstreifen ausserhalb |x| > xin."""
        ys = [y for y in self.stations(lod) if y0 < y < y1]
        ys = np.array([y0] + ys + [y1])
        nx = [6, 3, 1][lod]
        if xin is None:
            D = [[(self.hb_deck(y) * (2 * k / nx - 1), y, self.zdeck(y) + self.camber * (1 - (2 * k / nx - 1) ** 2))
                  for k in range(nx + 1)] for y in ys]
            L.add_grid(part, mat, np.array(D), lambda p: (0, 0, 1))
            return
        for s in (-1, 1):
            D = []
            for y in ys:
                hb = max(self.hb_deck(y), xin + 0.01)
                row = []
                for k in range(3):
                    x = xin + (hb - xin) * k / 2
                    row.append((s * x, y, self.zdeck(y) + self.camber * (1 - (x / hb) ** 2)))
                D.append(row)
            L.add_grid(part, mat, np.array(D), lambda p: (0, 0, 1))

    def edge(self, y0, y1, inset, z_off=0.0, step=0.5, side=1):
        """Pfad an der Deckskante (Steuerbord side=1 / Backbord -1) von y0 bis y1, inset nach innen."""
        ys = np.linspace(y0, y1, max(2, int(abs(y1 - y0) / step) + 1))
        return np.array([(side * max(0.0, self.hb_deck(y) - inset), y, self.zdeck(y) + z_off) for y in ys])

    def bow_loop(self, y0, inset, z_off=0.0, n=40):
        """Pfad an der Deckskante von Backbord y0 ueber den Bug nach Steuerbord y0 (fuer Relinge am Vorschiff)."""
        ytip = self.y1 - inset * 0.6
        pts = []
        for k in range(n + 1):
            a = math.pi * k / n          # 0 = Backbord, pi = Steuerbord
            t = 1 - abs(math.cos(a))     # 0 an den Enden, 1 am Bug
            y = y0 + (ytip - y0) * (t ** 0.8 if t < 1 else 1.0)
            y = min(y, ytip)
            side = -1 if a < math.pi / 2 else 1
            pts.append((side * max(0.0, self.hb_deck(y) - inset), y, self.zdeck(y) + z_off))
        P = np.array(pts)
        # Punkte gleichmaessiger verteilen
        out = [P[0]]
        for p in P[1:]:
            if np.linalg.norm(p - out[-1]) > 0.05:
                out.append(p)
        return np.array(out)

    def stern_loop(self, y1, inset, z_off=0.0, n=24):
        """Pfad von Steuerbord y1 um das Heck nach Backbord y1."""
        pts = []
        ys = np.linspace(y1, self.y0 + inset, n)
        for y in ys:
            pts.append((self.hb_deck(y) - inset, y, self.zdeck(y) + z_off))
        hb = self.hb_deck(self.y0 + inset) - inset
        for k in range(1, 8):
            x = hb * (1 - 2 * k / 8)
            pts.append((x, self.y0 + inset, self.zdeck(self.y0 + inset) + z_off))
        for y in ys[::-1]:
            pts.append((-(self.hb_deck(y) - inset), y, self.zdeck(y) + z_off))
        return np.array(pts)

    def plan(self, y0, y1, inset, step=0.4):
        """Geschlossener Grundriss (gegen den Uhrzeigersinn) innerhalb der Deckskante zwischen y0 und y1."""
        ys = np.linspace(y0, y1, max(3, int((y1 - y0) / step) + 1))
        right = [(max(0.02, self.hb_deck(y) - inset), y) for y in ys]
        left = [(-x, y) for x, y in right[::-1]]
        return np.array(right + left)


def mat_bands(under='Unterwasser', hull='RumpfWeiss', stripes=()):
    """Farbe einer Rumpfflaeche nach ihrer Hoehe: unter 0,05 m Unterwasserfarbe, dann Baender [(z0, z1, mat)]."""
    def f(z, y):
        if z < 0.04:
            return under
        for z0, z1, m in stripes:
            if z0 <= z < z1:
                return m
        return hull
    return f


def band_levels(stripes, extra=()):
    lv = {0.04}
    for z0, z1, _ in stripes:
        lv.add(z0)
        lv.add(z1)
    for e in extra:
        lv.add(e)
    return sorted(lv)


# ------------------------------------------------------------------ gemeinsame Kleinteile

GLASS = ('FensterWarm', 'FensterWarm', 'FensterHell', 'FensterDunkel')


def nav_side_lights(part, x, y, z, lod, w=0.22):
    """Seitenlichter mit Blenden: rot an Backbord (x < 0), gruen an Steuerbord (x > 0), nach vorn und aussen."""
    for s, mat in ((-1, 'NavRot'), (1, 'NavGruen')):
        cx = s * x
        L.box(part, 'Dunkel', (cx + s * 0.02, y - 0.12, z), (0.03, 0.55, 0.32), bev=0.008 if lod == 0 else 0)   # Blende
        L.box(part, 'Dunkel', (cx + s * 0.13, y, z - 0.17), (0.24, 0.3, 0.025))
        L.lathe(part, mat, [(0.0, -0.11), (0.07, -0.11), (0.085, -0.06), (0.085, 0.06), (0.07, 0.11), (0.0, 0.11)],
                16 if lod == 0 else 8, (cx + s * 0.13, y + 0.02, z), (0, 0, 1))


def nav_lamp(part, p, mat, lod, r=0.08, h=0.2):
    """Rundum- oder Topplicht: Glaszylinder mit Deckel auf einem Fuss."""
    p = np.asarray(p, dtype=np.float64)
    n = 16 if lod == 0 else 8
    L.lathe(part, 'Dunkel', [(0.0, 0.0), (r * 1.1, 0.0), (r * 1.1, 0.04), (0.0, 0.04)], n, p, (0, 0, 1))
    L.lathe(part, mat, [(0.0, 0.04), (r, 0.04), (r, 0.04 + h), (0.0, 0.04 + h)], n, p, (0, 0, 1))
    L.lathe(part, 'Dunkel', [(0.0, 0.04 + h), (r * 1.15, 0.04 + h), (r * 0.8, 0.08 + h), (0.0, 0.09 + h)], n, p, (0, 0, 1))


def anchor_pocket(part, hull, y, side, lod, mat='Dunkel'):
    """Ankertasche in der Bordwand mit Anker (Patentanker: Schaft, Flunken)."""
    z = hull.zdeck(y) - 0.55
    x = side * (hull.hb_at(y, z) + 0.005)
    # Tasche: dunkle Platte buendig, Anker davor
    L.box(part, mat, (x - side * 0.005, y, z), (0.03, 0.75, 0.6), bev=0.1 if lod == 0 else 0)
    if lod >= 2:
        return
    sx = side * 0.07
    sx = side * 0.045
    L.box(part, 'Anker', (x + sx, y, z + 0.08), (0.06, 0.08, 0.42), bev=0.015 if lod == 0 else 0)
    for d in (-1, 1):
        R = L.rot_x(d * 0.6)
        L.box(part, 'Anker', (x + sx, y + d * 0.13, z - 0.16), (0.07, 0.28, 0.09), rot=R, bev=0.02 if lod == 0 else 0)
    L.box(part, 'Anker', (x + sx, y, z - 0.1), (0.065, 0.2, 0.08), bev=0.02 if lod == 0 else 0)


def rope_coil(part, c, lod, r=0.28, mat='Tau'):
    """Aufgeschossenes Tau auf Deck (drei Lagen)."""
    if lod > 0:
        return
    c = np.asarray(c, dtype=np.float64)
    for k in range(3):
        rr = r - 0.035 * k
        ring = np.array([c + (rr * math.cos(a), rr * math.sin(a), 0.025 + 0.045 * k) for a in np.linspace(0, L.TAU, 25)])
        L.tube(part, mat, ring, 0.022, 8, caps=False, closed=False)


def mast(part, p, h, lod, mat='Weiss', r=0.07):
    p = np.asarray(p, dtype=np.float64)
    L.cyl(part, mat, p, p + (0, 0, h), r, 12 if lod == 0 else 6)


def radar(part, p, lod, w=2.0):
    p = np.asarray(p, dtype=np.float64)
    L.cyl(part, 'Dunkel', p, p + (0, 0, 0.35), 0.12, 12 if lod == 0 else 6)
    L.box(part, 'Radar', p + (0, 0, 0.45), (w, 0.16, 0.2), bev=0.05 if lod == 0 else 0)


def whip(part, p, h, lod, r=0.012):
    if lod > 0:
        return
    p = np.asarray(p, dtype=np.float64)
    L.cyl(part, 'Dunkel', p, p + (0, 0, 0.12), r * 2.5, 8)
    L.cyl(part, 'Antenne', p + (0, 0, 0.12), p + (0, 0, h), r, 6)


def fenders(part, hull, ys, z, lod, side=(-1, 1), mat='Gummi'):
    """Fender (Reifen aus Gummi) an der Bordwand."""
    if lod > 0:
        return
    for s in side:
        for y in ys:
            x = s * (hull.hb_at(y, z) + 0.12)
            L.lathe(part, mat, [(0.0, -0.22), (0.08, -0.21), (0.11, -0.12), (0.11, 0.12), (0.08, 0.21), (0.0, 0.22)], 12,
                    (x - s * 0.02, y, z), (0, 0, 1))


def rubbing_strake(part, hull, z, y0, y1, lod, mat='Dunkel', r=0.07):
    """Scheuerleiste (halbrund) an beiden Seiten und um den Bug."""
    n = [8, 6, 0][lod]
    if n == 0:
        return
    ys = [y for y in hull.stations(min(lod, 1)) if y0 <= y <= y1]
    for s in (-1, 1):
        path = np.array([(s * (hull.hb_at(y, z) + r * 0.3), y, z) for y in ys])
        if len(path) >= 2:
            L.tube(part, mat, path, r, n)


def wheelhouse(part, c, w, d, h, lod, rng, roof_over=0.25, frame='Rahmen', wall='Weiss', roof='Weiss',
               sidelights=True, front_round=0.6):
    """Steuerhaus: Wand unten, ringsum Glas mit schmalen Pfosten, Dach mit Ueberstand, Seitenlichter."""
    cx, cy, cz = c
    O = L.rrect2(w, d, front_round, 4) + np.array([cx, cy])
    hw = 0.42 * h
    L.prism(part, wall, O, cz, cz + hw, top=False)
    gl0, gl1 = cz + hw, cz + h - 0.12
    # Glas rundum (leicht nach aussen geneigt waere schoen; hier senkrecht, Rahmen als duenne Pfosten)
    L.prism(part, 'FensterDunkel' if lod > 0 else 'Steuerglas', L.offset2(O, -0.04), gl0, gl1, top=False)
    L.prism(part, wall, O, gl1, cz + h, top=False)
    if lod == 0:
        cum = L.arclen(O)
        k = int(cum[-1] / 1.1)
        for i in range(k):
            p, t = L.at_len(O, cum[-1] * i / k)
            L.box(part, frame, (p[0], p[1], (gl0 + gl1) / 2), (0.07, 0.07, gl1 - gl0))
        L.prism(part, frame, L.offset2(O, 0.01), gl0 - 0.04, gl0 + 0.02, top=False)
        L.prism(part, frame, L.offset2(O, 0.01), gl1 - 0.02, gl1 + 0.04, top=False)
    L.rounded_slab(part, roof, L.offset2(O, roof_over), cz + h, cz + h + 0.14)
    if sidelights:
        nav_side_lights(part, w / 2 + 0.05, cy + d / 2 - 0.4, cz + h - 0.45, lod)


# ------------------------------------------------------------------ Frachtschiff (Großmotorgueterschiff)

def bau_frachter(lod, rng, ladung='luken'):
    """Großmotorgueterschiff 110 x 11,45 m, Tiefgang 2,6 m (abgeladen), Steuerhaus hinten auf einem Hubwerk,
    Wohnung achtern, Laderaum mit Lukendeckeln oder Containern, Vorschiff mit Ankerwinde und Mast."""
    p = L.Part('Frachter')
    Ls, B, T = 110.0, 11.45, 2.6
    zd = 1.15
    h = Hull(Ls, B, T, zd, bow_len=7.5, stern_len=6.0, transom=0.86, bow_p=2.2, keel_len=9.0, keel_bow=0.5,
             stern_rise=1.4, stern_rise_len=12.0, bilge=0.55, sheer_bow=0.75, sheer_len=14.0, flare=0.32, camber=0.05)
    stripes = [(zd - 0.18, zd + 2.0, 'RumpfRot')]       # rote Scheuerkante oben (Schanz), sonst schwarz
    h.build(p, mat_bands('Unterwasser', 'RumpfSchwarz', stripes), lod, band_levels(stripes, (0.6,)), 'DeckGruen')
    info = dict(length=Ls, beam=B, draft=T, deck=zd)
    # Laderaum: Suell (Lukenrand) mit Lukendeckeln
    yh0, yh1 = -Ls / 2 + 15.5, Ls / 2 - 9.0
    cw = B - 2 * 0.95
    cz1 = zd + 1.05
    Oc = L.rrect2(cw, yh1 - yh0, 0.3, 3) + np.array([0, (yh0 + yh1) / 2])
    L.prism(p, 'RumpfSchwarz', Oc, zd, cz1, top=False)
    L.prism(p, 'Suell', L.offset2(Oc, 0.03), cz1 - 0.12, cz1 + 0.02, top=False)
    if lod == 0:   # Handlauf auf dem Suell
        for s in (-1, 1):
            path = np.array([(s * (cw / 2 - 0.15), y, cz1 + 0.02) for y in np.linspace(yh0 + 1, yh1 - 1, 12)])
            L.railing(p, 'Edelstahl', path, 0.9, 4.0, lod, mid=1, r_top=0.022, r_post=0.02)
    if ladung == 'luken':
        n = 13
        seg = (yh1 - yh0) / n
        for k in range(n):
            y0 = yh0 + k * seg + 0.03
            y1 = y0 + seg - 0.06
            # Lukendeckel: flach gewoelbt, Rand, Querrippen
            nx = [10, 4, 2][lod]
            G = []
            for y in (y0, y1):
                G.append([(cw / 2 * (2 * i / nx - 1), y, cz1 + 0.05 + 0.22 * (1 - (2 * i / nx - 1) ** 2)) for i in range(nx + 1)])
            L.add_grid(p, 'Luke', np.array(G), lambda q: (0, 0, 1))
            if lod < 2:
                for y in (y0, y1):
                    prof = np.array([(cw / 2 * (2 * i / nx - 1), y, cz1 + 0.05 + 0.22 * (1 - (2 * i / nx - 1) ** 2)) for i in range(nx + 1)])
                    lo = prof.copy()
                    lo[:, 2] = cz1 - 0.02
                    L.add_grid(p, 'Luke', np.array([lo, prof]).transpose(1, 0, 2), lambda q, yy=y: (0, (q[1] - (y0 + y1) / 2), 0))
                for s in (-1, 1):
                    L.box(p, 'Luke', (s * (cw / 2 + 0.02), (y0 + y1) / 2, cz1 + 0.02), (0.05, y1 - y0, 0.14))
                if lod == 0:
                    for yy in np.linspace(y0 + 1.0, y1 - 1.0, 3):
                        L.box(p, 'LukeRippe', (0, yy, cz1 + 0.06 + 0.11), (cw * 0.9, 0.08, 0.12))
                    # Handgriffe zum Verschieben
                    for s in (-1, 1):
                        L.box(p, 'Dunkel', (s * (cw / 2 - 0.4), (y0 + y1) / 2, cz1 + 0.2), (0.25, 0.6, 0.06))
        info['top'] = cz1 + 0.3
    else:
        # Container (zwei Lagen, 40- und 20-Fuss), vier nebeneinander, eigene neutrale Farben
        cols = ['ContainerRot', 'ContainerBlau', 'ContainerGruen', 'ContainerGrau', 'ContainerWeiss', 'ContainerOrange',
                'ContainerBlau', 'ContainerGrau']
        cwid, chgt = 2.44, 2.59
        y = yh0 + 0.4
        top = cz1
        rows = []
        while y + 12.19 <= yh1 - 0.3:
            rows.append((y, 12.19))
            y += 12.19 + 0.35
        if y + 6.06 <= yh1 - 0.3:
            rows.append((y, 6.06))
        for ri, (y0, ln) in enumerate(rows):
            tiers = 2                                  # zwei Lagen: Sicht vom Steuerhaus bleibt frei
            if ri == len(rows) - 1:
                tiers = 1
            for tz in range(tiers):
                for ix in range(4):
                    if tz == 2 and ix in (0, 3):
                        continue
                    if rng.random() < 0.06 and tz > 0:
                        continue
                    x = (ix - 1.5) * (cwid + 0.04)
                    z0 = zd + 0.25 + tz * chgt
                    mat = cols[int(rng.integers(len(cols)))]
                    L.box(p, mat, (x, y0 + ln / 2, z0 + chgt / 2), (cwid, ln, chgt), bev=0.03 if lod == 0 else 0)
                    if lod == 0:
                        # Wellblech angedeutet: Rippen an den Seiten der aeusseren Reihe, Eckbeschlaege
                        if ix in (0, 3):
                            sx = -1 if ix == 0 else 1
                            for yy in np.linspace(y0 + 0.3, y0 + ln - 0.3, int(ln / 0.6)):
                                L.box(p, mat, (x + sx * (cwid / 2 + 0.012), yy, z0 + chgt / 2), (0.024, 0.13, chgt - 0.25))
                        for sy in (0, 1):
                            for sx in (-1, 1):
                                L.box(p, 'Dunkel', (x + sx * (cwid / 2 - 0.08), y0 + sy * ln + (0.08 if sy == 0 else -0.08), z0 + chgt / 2),
                                      (0.17, 0.17, chgt + 0.01))
                top = max(top, z0 + chgt)
        info['top'] = top
    # Vorschiff: Ankerwinde, Poller, Mast mit Topplicht, Bugreling
    yv = yh1 + 0.4
    L.box(p, 'Stahl', (0, yv + 2.4, h.zdeck(yv + 2.4) + 0.35), (2.2, 0.9, 0.6), bev=0.08 if lod == 0 else 0)
    for s in (-1, 1):
        L.lathe(p, 'Stahl', [(0.0, -0.4), (0.35, -0.4), (0.35, 0.4), (0.0, 0.4)], 16 if lod == 0 else 8,
                (s * 1.35, yv + 2.4, h.zdeck(yv + 2.4) + 0.4), (1, 0, 0), (0, 0, 1))
    if lod < 2:
        for s in (-1, 1):
            L.bollard(p, 'Stahl', (s * (B / 2 - 0.75), yv + 1.2, h.zdeck(yv + 1.2)), lod, yaw=math.pi / 2)
            L.bollard(p, 'Stahl', (s * (B / 2 - 0.75), -Ls / 2 + 3.0, h.zdeck(-Ls / 2 + 3.0)), lod, yaw=math.pi / 2)
            for yy in np.linspace(yh0 + 8, yh1 - 8, 4):
                L.bollard(p, 'Stahl', (s * (B / 2 - 0.45), yy, zd), lod, r=0.1, h=0.3, gap=0.4, yaw=math.pi / 2)
        rope_coil(p, (2.6, yv + 3.6, h.zdeck(yv + 3.6)), lod)
        rope_coil(p, (-3.0, -Ls / 2 + 4.2, h.zdeck(-Ls / 2 + 4.2)), lod)
    yb = Ls / 2 - 5.0
    L.railing(p, 'Edelstahl', h.bow_loop(yv + 0.5, 0.15), 1.0, 1.4, lod)
    zm = h.zdeck(yb)
    mast(p, (0, yb, zm), 5.6, lod, mat='Gelb', r=0.09)
    nav_lamp(p, (0, yb, zm + 5.6), 'NavWeiss', lod)
    if lod == 0:
        L.box(p, 'Gelb', (0, yb, zm + 4.6), (1.2, 0.08, 0.08))
    for s in (-1, 1):
        anchor_pocket(p, h, Ls / 2 - 3.2, s, lod)
    # Hinterschiff: Wohnung, Steuerhaus auf Hubsaeule, Abgasrohre, Hecklicht, Rettungsringe
    ya0, ya1 = -Ls / 2 + 1.6, yh0 - 0.6
    wh = 2.45
    Ow = L.rrect2(B - 2.0, ya1 - ya0, 0.6, 4) + np.array([0, (ya0 + ya1) / 2])
    L.prism(p, 'Creme', Ow, zd - 0.05, zd + wh, top=False)
    L.rounded_slab(p, 'Weiss', L.offset2(Ow, 0.15), zd + wh, zd + wh + 0.12)
    rs = np.random.default_rng(int(rng.integers(1 << 30)))
    for s in (-1, 1):
        x = s * (B / 2 - 1.0)
        path = np.array([(x, ya0 + 1.2 if s > 0 else ya1 - 1.2), (x, ya1 - 1.2 if s > 0 else ya0 + 1.2)])
        L.window_band(p, path, 0.0, np.linalg.norm(path[1] - path[0]), zd + 1.0, zd + 1.9, 1.3, 1.6, GLASS, 'Rahmen', rs,
                      closed=False, corner=0.12, frame_w=0.05 if lod == 0 else 0.0)
    # Heckwand
    path = np.array([(-(B / 2 - 1.6), ya0), ((B / 2 - 1.6), ya0)])
    L.window_band(p, path, 0.0, B - 3.2, zd + 1.0, zd + 1.9, 1.2, 1.4, GLASS, 'Rahmen', rs, closed=False, corner=0.12,
                  frame_w=0.05 if lod == 0 else 0)
    if lod < 2:
        L.railing(p, 'Edelstahl', np.array([(x, y, zd + wh + 0.12) for x, y in L.offset2(Ow, -0.1)]), 0.9, 1.5, lod, closed=True)
    # Hubsaeule und Steuerhaus
    yw = ya1 - 3.2
    zr = zd + wh + 0.12
    L.cyl(p, 'Stahl', (0, yw, zr), (0, yw, zr + 1.6), 0.45, 20 if lod == 0 else 8)
    if lod == 0:
        L.cyl(p, 'Edelstahl', (0, yw, zr + 1.0), (0, yw, zr + 2.0), 0.3, 20)
    wheelhouse(p, (0, yw, zr + 1.6), 3.4, 3.0, 2.3, lod, rs, front_round=0.5)
    zt = zr + 1.6 + 2.3 + 0.14
    radar(p, (0, yw - 0.4, zt), lod, 2.2)
    whip(p, (0.9, yw - 1.0, zt), 2.2, lod)
    whip(p, (-0.9, yw - 1.0, zt), 1.6, lod)
    # Abgas: zwei schlanke Rohre hinter dem Steuerhaus
    for s in (-1, 1):
        L.cyl(p, 'Dunkel', (s * 0.6, ya0 + 1.0, zr), (s * 0.6, ya0 + 1.0, zr + 2.6), 0.16, 16 if lod == 0 else 6)
    nav_lamp(p, (0, -Ls / 2 + 0.6, h.zdeck(-Ls / 2 + 0.6) + 0.9), 'NavWeiss', lod)
    if lod < 2:
        L.cyl(p, 'Edelstahl', (0, -Ls / 2 + 0.6, zd), (0, -Ls / 2 + 0.6, zd + 0.9), 0.03, 8)
        L.railing(p, 'Edelstahl', h.stern_loop(ya0 - 0.2, 0.15), 1.0, 1.4, lod)
        for s in (-1, 1):
            L.lifebuoy(p, (s * 2.6, ya1 + 0.04, zd + 1.3), (0, 1, 0), lod)
    rubbing_strake(p, h, zd - 0.25, -Ls / 2 + 0.3, Ls / 2 - 1.0, lod)
    rubbing_strake(p, h, 0.35, -Ls / 2 + 2.0, Ls / 2 - 3.0, lod)
    if lod == 0:
        for s in (-1, 1):
            d = np.array([0, s * 1.0, 0])
            L.text_part(p, 'Schrift', 'HELGARD', 0.55, (s * (h.hb_at(Ls / 2 - 9.5, zd - 0.6) + 0.006), Ls / 2 - 9.5, zd - 0.6),
                        (0, s * 1.0, 0), (0, 0, 1))
        L.text_part(p, 'Schrift', 'HELGARD', 0.45, (0, -Ls / 2 - 0.006, zd - 0.55), (1, 0, 0), (0, 0, 1))
    info['wheelhouse'] = [0, yw, zr + 1.6 + 2.3]
    info['colliders'] = [
        [0, -T / 2 + zd / 2, 0, B, T + zd, Ls - 4.0],
        [0, (zd + info['top']) / 2, (yh0 + yh1) / 2, cw, info['top'] - zd, yh1 - yh0],
        [0, zd + wh / 2, (ya0 + ya1) / 2, B - 2.0, wh, ya1 - ya0],
        [0, zr + 2.75, yw, 3.4, 2.4, 3.0],
    ]
    return p, info


# ------------------------------------------------------------------ Flusskreuzfahrtschiff

def bau_kreuzfahrt(lod, rng):
    """Flusskreuzfahrtschiff 135 x 11,4 m, Tiefgang 1,6 m: Hauptdeck mit Fenstern im Rumpf, Mittel- und Oberdeck
    mit franzoesischen Balkonen, Panoramasalon vorn, Sonnendeck mit Reling, Liegen, Sonnensegel, Steuerhaus vorn,
    Schornstein achtern."""
    p = L.Part('Kreuzfahrt')
    Ls, B, T = 135.0, 11.4, 1.6
    zd = 2.05
    h = Hull(Ls, B, T, zd, bow_len=14.0, stern_len=4.0, transom=0.9, bow_p=1.8, keel_len=14.0, keel_bow=0.8,
             stern_rise=0.7, stern_rise_len=10.0, bilge=0.5, sheer_bow=0.55, sheer_len=18.0, flare=0.4, camber=0.04)
    stripes = [(0.04, 0.42, 'StreifenBlau'), (zd - 0.32, zd - 0.12, 'StreifenBlau')]
    h.build(p, mat_bands('Unterwasser', 'RumpfWeiss', stripes), lod, band_levels(stripes, (1.2,)), 'DeckGrau')
    rs = np.random.default_rng(int(rng.integers(1 << 30)))
    # Hauptdeck: Fenster im Rumpf (je Kabine eines)
    for s in (-1, 1):
        y0, y1 = -Ls / 2 + 12.0, Ls / 2 - 22.0
        path = np.array([(s * (B / 2), y0 if s > 0 else y1), (s * (B / 2), y1 if s > 0 else y0)])
        L.window_band(p, path, 0.0, y1 - y0, 0.72, 1.32, 1.5, 2.5, GLASS, 'Rahmen', rs, closed=False, corner=0.1,
                      frame_w=0.04 if lod == 0 else 0)
    # Aufbau: zwei Decks (Mitteldeck, Oberdeck) von achtern bis zum gerundeten Vorderende
    ys0, ys1 = -Ls / 2 + 5.0, Ls / 2 - 13.0
    deck_h = 2.65
    O = L.outline_ship(B - 0.3, ys0, ys1, 6.0, stern_r=1.2, n=16, bow_pow=1.6)
    for k in range(2):
        z0 = zd + k * deck_h
        L.prism(p, 'Weiss', O, z0, z0 + deck_h - 0.25, top=False)
        L.prism(p, 'StreifenBlau' if k == 1 else 'Weiss', L.offset2(O, 0.05), z0 + deck_h - 0.25, z0 + deck_h, top=False)
        cum = L.arclen(O)
        # Laengsseiten: franzoesische Balkone (hohe Scheiben, Glasbruestung davor)
        for s in (-1, 1):
            x = s * (B - 0.3) / 2
            y0, y1 = ys0 + 3.0, ys1 - 7.5
            path = np.array([(x, y0 if s > 0 else y1), (x, y1 if s > 0 else y0)])
            L.window_band(p, path, 0.0, y1 - y0, z0 + 0.15, z0 + 2.1, 1.75, 2.2, GLASS, 'Rahmen', rs, closed=False,
                          corner=0.06, frame_w=0.05 if lod == 0 else 0)
            if lod == 0:
                k_n = int((y1 - y0 + 2.2) // (1.75 + 2.2))
                pw = (y1 - y0 - 2.2 * (k_n - 1)) / k_n
                for i in range(k_n):
                    ya = y0 + i * (pw + 2.2)
                    yb = ya + pw
                    L.box(p, 'Edelstahl', (x + s * 0.09, (ya + yb) / 2, z0 + 1.1), (0.04, pw + 0.1, 0.04))
                    for yy in (ya, yb):
                        L.box(p, 'Edelstahl', (x + s * 0.06, yy, z0 + 0.6), (0.06, 0.04, 1.0))
                    L.box(p, 'GlasBruestung', (x + s * 0.07, (ya + yb) / 2, z0 + 0.6), (0.015, pw, 0.95))
        # Vorderende (Bogen): Panoramaverglasung
        sa = cum[-1] * 0.0
        # Bogenlaenge des Bugbogens im Umriss: Punkte mit y > ys1 - 6
        idx = [i for i in range(len(O)) if O[i, 1] > ys1 - 6.0]
        s_a, s_b = cum[idx[0]] - 0.6, cum[idx[-1]] + 0.6
        L.window_band(p, O, s_a, s_b, z0 + 0.15 if k == 1 else z0 + 0.5, z0 + 2.2, 1.6 if k == 1 else 1.4, 0.12,
                      ('FensterWarm', 'FensterHell'), 'Rahmen', rs, corner=0.04, frame_w=0.04 if lod == 0 else 0, step=0.4)
        # Heck: Fenster
        idx = [i for i in range(len(O)) if O[i, 1] < ys0 + 1.0]
        if idx:
            s_a, s_b = cum[min(idx)] + 0.2, cum[max(idx)] - 0.2
            if s_b > s_a + 2:
                L.window_band(p, O, s_a, s_b, z0 + 0.6, z0 + 2.0, 1.4, 0.8, GLASS, 'Rahmen', rs, corner=0.06, frame_w=0.04 if lod == 0 else 0)
    zs = zd + 2 * deck_h       # Sonnendeck
    L.rounded_slab(p, 'Weiss', L.offset2(O, 0.12), zs - 0.02, zs + 0.18)
    # Belag des Sonnendecks
    L.prism(p, 'Holzdeck', L.offset2(O, -0.35), zs + 0.18, zs + 0.19, top=True)
    L.railing(p, 'Edelstahl', np.array([(x, y, zs + 0.18) for x, y in L.resample_closed(L.offset2(O, -0.1), 0.7)]), 1.05,
              1.6, lod, closed=True)
    if lod == 0:   # Glasbruestung vorn auf dem Sonnendeck
        Of = L.offset2(O, -0.14)
        cum = L.arclen(Of)
        idx = [i for i in range(len(Of)) if Of[i, 1] > ys1 - 10.0]
        path = L.sub_path(Of, cum[idx[0]], cum[idx[-1]], 0.4)
        G = np.array([[(q[0], q[1], zs + 0.2), (q[0], q[1], zs + 1.0)] for q in path])
        L.add_grid(p, 'GlasBruestung', G, lambda q: (q[0], q[1] - (ys1 - 12), 0))
    # Steuerhaus vorn auf dem Sonnendeck (versenkbar), Radarmast, Schornstein achtern
    yw = ys1 - 9.0
    wheelhouse(p, (0, yw, zs + 0.19), 5.2, 3.4, 2.35, lod, rs, front_round=1.0)
    zt = zs + 0.19 + 2.35 + 0.14
    radar(p, (0, yw - 0.6, zt), lod, 2.4)
    whip(p, (1.6, yw - 1.0, zt), 1.8, lod)
    nav_lamp(p, (0, yw + 1.1, zt), 'NavWeiss', lod)
    # Sonnensegel (Pergola) und Liegen
    if lod < 2:
        for yc in (-20.0, 6.0):
            for s in (-1, 1):
                for yy in (yc - 6.0, yc + 6.0):
                    L.cyl(p, 'Edelstahl', (s * 3.6, yy, zs + 0.19), (s * 3.6, yy, zs + 2.5), 0.06, 12 if lod == 0 else 6)
            L.box(p, 'Plane', (0, yc, zs + 2.55), (7.6, 12.6, 0.06), bev=0.02 if lod == 0 else 0)
        if lod == 0:
            for yy in np.arange(-34.0, 30.0, 2.2):
                if -14 < yy < -2:
                    continue
                for s in (-1, 1):
                    x = s * 3.0
                    L.box(p, 'Liege', (x, yy, zs + 0.45), (0.7, 1.4, 0.08), bev=0.02)
                    L.box(p, 'Liege', (x, yy + 0.85, zs + 0.7), (0.7, 0.6, 0.08), rot=L.rot_x(0.9), bev=0.02)
                    for dy in (-0.55, 0.5):
                        L.box(p, 'Edelstahl', (x, yy + dy, zs + 0.3), (0.65, 0.04, 0.22))
            L.box(p, 'Rasen', (0, -8.0, zs + 0.2), (5.0, 7.0, 0.02))   # Putting-Gruen
    # Schornstein: oval, nach hinten geneigt
    Of = L.rrect2(1.6, 3.2, 0.75, 6) + np.array([0, -Ls / 2 + 13.0])
    L.prism(p, 'Weiss', Of, zs + 0.19, zs + 1.6, top=False, shift_top=(0, -0.25))
    L.prism(p, 'StreifenBlau', Of + np.array([0, -0.25]), zs + 1.6, zs + 2.0, top=True, shift_top=(0, -0.08))
    # Vorschiff (offen, Mitteldeckhoehe): Ankerwinden, Poller, Mast, Reling
    yv = ys1 + 0.3
    L.railing(p, 'Edelstahl', h.bow_loop(yv, 0.15), 1.0, 1.3, lod)
    for s in (-1, 1):
        L.lathe(p, 'Stahl', [(0.0, -0.3), (0.3, -0.3), (0.3, 0.3), (0.0, 0.3)], 16 if lod == 0 else 8,
                (s * 1.1, yv + 4.5, h.zdeck(yv + 4.5) + 0.35), (1, 0, 0), (0, 0, 1))
        if lod < 2:
            L.bollard(p, 'Stahl', (s * (h.hb_deck(yv + 2.0) - 0.8), yv + 2.0, h.zdeck(yv + 2.0)), lod, yaw=math.pi / 2)
            L.bollard(p, 'Stahl', (s * (B / 2 - 0.7), -Ls / 2 + 2.5, zd), lod, yaw=math.pi / 2)
        anchor_pocket(p, h, Ls / 2 - 5.0, s, lod)
    rope_coil(p, (1.5, yv + 6.5, h.zdeck(yv + 6.5)), lod)
    mast(p, (0, Ls / 2 - 4.0, h.zdeck(Ls / 2 - 4.0)), 3.2, lod, r=0.07)
    nav_lamp(p, (0, Ls / 2 - 4.0, h.zdeck(Ls / 2 - 4.0) + 3.2), 'NavWeiss', lod)
    if lod < 2:
        L.railing(p, 'Edelstahl', h.stern_loop(ys0 - 0.3, 0.15), 1.0, 1.4, lod)
        for yy in np.linspace(-40, 40, 5):
            for s in (-1, 1):
                L.lifebuoy(p, (s * ((B - 0.3) / 2 - 0.03), yy + 1.0, zd + 2 * deck_h + 0.72), (s, 0, 0), lod)
    nav_lamp(p, (0, -Ls / 2 + 0.6, zd), 'NavWeiss', lod)
    # Deckslaternen unter dem Ueberstand (nachts warm)
    if lod < 2:
        for s in (-1, 1):
            for yy in np.linspace(ys0 + 4, ys1 - 9, 14):
                for k in range(2):
                    L.box(p, 'Deckslicht', (s * ((B - 0.3) / 2 + 0.04), yy, zd + k * deck_h + deck_h - 0.35), (0.04, 0.4, 0.05))
    rubbing_strake(p, h, 0.55, -Ls / 2 + 1.0, Ls / 2 - 2.0, lod)
    if lod == 0:
        for s in (-1, 1):
            L.text_part(p, 'SchriftBlau', 'AMELINA', 0.75, (s * (h.hb_at(Ls / 2 - 16.0, zd - 0.75) + 0.006), Ls / 2 - 16.0, zd - 0.75),
                        (0, s * 1.0, 0), (0, 0, 1))
        L.text_part(p, 'SchriftBlau', 'AMELINA', 0.5, (0, -Ls / 2 - 0.006, zd - 0.8), (1, 0, 0), (0, 0, 1))
    top = zs + 0.19 + 2.35 + 0.14 + 0.65
    info = dict(length=Ls, beam=B, draft=T, deck=zd, top=top, wheelhouse=[0, yw, zs + 2.5])
    info['colliders'] = [
        [0, -T / 2 + zd / 2, 0, B, T + zd, Ls - 6.0],
        [0, zd + deck_h, (ys0 + ys1) / 2 - 1.0, B - 0.3, 2 * deck_h + 0.2, ys1 - ys0 - 2.0],
        [0, zs + 1.4, yw, 5.4, 2.4, 3.6],
        [0, zs + 0.7, 0.0, B - 0.4, 1.1, ys1 - ys0 - 4.0],
    ]
    return p, info


# ------------------------------------------------------------------ Ausflugsschiff

def bau_ausflug(lod, rng):
    """Ausflugsschiff 62 x 10,4 m (typisch Rhein/Mosel): Salon auf dem Hauptdeck mit grossen Fenstern, Oberdeck vorn
    verglast, hinten offen mit Baenken, Steuerhaus oben vorn, Schornstein/Mast."""
    p = L.Part('Ausflug')
    Ls, B, T = 62.0, 10.4, 1.45
    zd = 1.3
    h = Hull(Ls, B, T, zd, bow_len=9.0, stern_len=4.5, transom=0.82, bow_p=1.8, keel_len=9.0, keel_bow=0.7,
             stern_rise=0.6, stern_rise_len=7.0, bilge=0.45, sheer_bow=0.6, sheer_len=12.0, flare=0.38, camber=0.05)
    stripes = [(0.04, 0.3, 'StreifenBlau'), (zd - 0.38, zd - 0.12, 'StreifenRot')]
    h.build(p, mat_bands('Unterwasser', 'RumpfWeiss', stripes), lod, band_levels(stripes, (0.8,)), 'DeckGrau')
    rs = np.random.default_rng(int(rng.integers(1 << 30)))
    ys0, ys1 = -Ls / 2 + 3.5, Ls / 2 - 9.5
    hd = 2.55
    O = L.outline_ship(B - 1.4, ys0, ys1, 4.5, stern_r=1.5, n=16, bow_pow=1.5)
    L.prism(p, 'Weiss', O, zd, zd + hd, top=False)
    cum = L.arclen(O)
    for s in (-1, 1):
        x = s * (B - 1.4) / 2
        y0, y1 = ys0 + 2.0, ys1 - 3.5
        path = np.array([(x, y0 if s > 0 else y1), (x, y1 if s > 0 else y0)])
        L.window_band(p, path, 0.0, y1 - y0, zd + 0.85, zd + 2.3, 2.3, 0.25, GLASS, 'Rahmen', rs, closed=False, corner=0.1,
                      frame_w=0.05 if lod == 0 else 0)
    idx = [i for i in range(len(O)) if O[i, 1] > ys1 - 4.5]
    L.window_band(p, O, cum[idx[0]] - 0.4, cum[idx[-1]] + 0.4, zd + 0.85, zd + 2.3, 1.5, 0.15, ('FensterWarm', 'FensterHell'),
                  'Rahmen', rs, corner=0.06, frame_w=0.05 if lod == 0 else 0)
    idx = [i for i in range(len(O)) if O[i, 1] < ys0 + 1.5]
    L.window_band(p, O, cum[min(idx)] + 0.3, cum[max(idx)] - 0.3, zd + 0.85, zd + 2.3, 1.6, 0.3, GLASS, 'Rahmen', rs,
                  corner=0.1, frame_w=0.05 if lod == 0 else 0)
    # Gangbord-Reling auf dem Hauptdeck
    for s in (-1, 1):
        L.railing(p, 'Weiss', h.edge(ys0 - 2.0, ys1 + 2.5, 0.12, side=s), 1.0, 1.5, lod, post_mat='Edelstahl')
    L.railing(p, 'Weiss', h.bow_loop(ys1 + 2.5, 0.12), 1.0, 1.3, lod, post_mat='Edelstahl')
    L.railing(p, 'Weiss', h.stern_loop(ys0 - 2.0, 0.12), 1.0, 1.3, lod, post_mat='Edelstahl')
    zo = zd + hd
    L.rounded_slab(p, 'Weiss', L.offset2(O, 0.5), zo, zo + 0.2)
    O2 = L.offset2(O, 0.38)
    L.prism(p, 'DeckGrau', L.offset2(O2, -0.2), zo + 0.2, zo + 0.21)
    # Oberdeck: vorderer Salon (verglast) und offenes Achterdeck
    yo0 = ys0 + 18.0
    Ou = L.outline_ship(B - 1.6, yo0, ys1 - 0.5, 4.2, stern_r=0.5, n=16, bow_pow=1.5)
    L.prism(p, 'Weiss', Ou, zo + 0.2, zo + 0.95, top=False)
    L.prism(p, 'FensterDunkel' if lod > 0 else 'Steuerglas', L.offset2(Ou, -0.03), zo + 0.95, zo + 2.25, top=False)
    if lod == 0:
        cu = L.arclen(Ou)
        for i in range(int(cu[-1] / 1.6)):
            q, t = L.at_len(Ou, cu[-1] * i / int(cu[-1] / 1.6))
            L.box(p, 'Rahmen', (q[0], q[1], zo + 1.6), (0.08, 0.08, 1.3))
    L.prism(p, 'Weiss', Ou, zo + 2.25, zo + 2.45, top=False)
    L.rounded_slab(p, 'Weiss', L.offset2(Ou, 0.3), zo + 2.45, zo + 2.6)
    yst = ys0 - 0.75
    L.stairs(p, (-(B - 1.4) / 2 + 0.3, yst, zd + 0.02), (0.6, yst, zo + 0.2), 0.9, lod)
    L.railing_runs(p, 'Edelstahl', np.array([(x, y, zo + 0.2) for x, y in L.resample_closed(L.offset2(O2, -0.12), 0.3)]),
                   1.0, 1.5, lod, lambda q: q[1] < ys0 + 0.3 and 0.0 < q[0] < 1.2)
    # Baenke auf dem Achterdeck
    if lod == 0:
        for yy in np.arange(ys0 + 2.0, yo0 - 1.0, 1.6):
            for s in (-1, 1):
                L.box(p, 'Holzdeck', (s * 2.1, yy, zo + 0.65), (2.6, 0.45, 0.06), bev=0.015)
                L.box(p, 'Holzdeck', (s * 2.1, yy - 0.24, zo + 0.95), (2.6, 0.05, 0.45), rot=L.rot_x(-0.2), bev=0.015)
                for dx in (-1.1, 1.1):
                    L.box(p, 'Dunkel', (s * 2.1 + dx, yy, zo + 0.42), (0.06, 0.4, 0.42))
    # Steuerhaus auf dem Salon des Oberdecks
    yw = ys1 - 5.0
    zw = zo + 2.6
    wheelhouse(p, (0, yw, zw), 3.6, 2.8, 2.1, lod, rs, front_round=0.8)
    zt = zw + 2.1 + 0.14
    radar(p, (0, yw - 0.5, zt), lod, 1.6)
    nav_lamp(p, (0, yw + 0.9, zt), 'NavWeiss', lod)
    whip(p, (1.1, yw - 0.9, zt), 1.6, lod)
    # Schornstein mit Streifen
    Of = L.rrect2(1.3, 2.2, 0.6, 6) + np.array([0, yo0 + 2.0])
    L.prism(p, 'Weiss', Of, zo + 2.6, zo + 3.6, top=False, shift_top=(0, -0.2))
    L.prism(p, 'StreifenRot', Of + np.array([0, -0.2]), zo + 3.6, zo + 3.95, top=True, shift_top=(0, -0.07))
    # Vorschiff
    yv = ys1 + 1.0
    for s in (-1, 1):
        if lod < 2:
            L.bollard(p, 'Stahl', (s * (h.hb_deck(yv + 1.5) - 0.7), yv + 1.5, h.zdeck(yv + 1.5)), lod, yaw=math.pi / 2)
            L.bollard(p, 'Stahl', (s * (B / 2 - 0.6), -Ls / 2 + 1.6, zd), lod, yaw=math.pi / 2)
            L.bollard(p, 'Stahl', (s * (B / 2 - 0.35), 0.0, zd), lod, r=0.1, h=0.3, gap=0.4, yaw=math.pi / 2)
        anchor_pocket(p, h, Ls / 2 - 3.2, s, lod)
    L.lathe(p, 'Stahl', [(0.0, -0.6), (0.25, -0.6), (0.25, 0.6), (0.0, 0.6)], 16 if lod == 0 else 8,
            (0, yv + 3.2, h.zdeck(yv + 3.2) + 0.3), (1, 0, 0), (0, 0, 1))
    rope_coil(p, (1.6, yv + 3.0, h.zdeck(yv + 3.0)), lod)
    rope_coil(p, (-2.2, -Ls / 2 + 1.8, zd), lod)
    mast(p, (0, Ls / 2 - 2.5, h.zdeck(Ls / 2 - 2.5)), 2.8, lod)
    nav_lamp(p, (0, Ls / 2 - 2.5, h.zdeck(Ls / 2 - 2.5) + 2.8), 'NavWeiss', lod)
    nav_lamp(p, (0, -Ls / 2 + 0.5, zd + 0.9), 'NavWeiss', lod)
    if lod < 2:
        for s in (-1, 1):
            for yy in (-8.0, 10.0):
                L.lifebuoy(p, (s * ((B - 1.4) / 2 + 0.04), yy, zd + 0.45), (s, 0, 0), lod, r_out=0.33, r_in=0.2)
        for s in (-1, 1):
            for yy in np.linspace(ys0 + 2, ys1 - 4, 8):
                L.box(p, 'Deckslicht', (s * ((B - 1.4) / 2 + 0.6), yy, zo - 0.05), (0.3, 0.3, 0.04))
    fenders(p, h, np.linspace(-Ls / 2 + 6, Ls / 2 - 10, 6), zd - 0.5, lod)
    rubbing_strake(p, h, zd - 0.05, -Ls / 2 + 0.6, Ls / 2 - 1.0, lod, r=0.06)
    if lod == 0:
        for s in (-1, 1):
            L.text_part(p, 'SchriftBlau', 'SOMMERWIND', 0.5, (s * (h.hb_at(Ls / 2 - 15.5, zd - 0.7) + 0.006), Ls / 2 - 15.5, zd - 0.7),
                        (0, s * 1.0, 0), (0, 0, 1))
        L.text_part(p, 'SchriftBlau', 'SOMMERWIND', 0.4, (0, -Ls / 2 - 0.006, zd - 0.6), (1, 0, 0), (0, 0, 1))
    info = dict(length=Ls, beam=B, draft=T, deck=zd, top=zt + 0.6, wheelhouse=[0, yw, zt])
    info['colliders'] = [
        [0, -T / 2 + zd / 2, 0, B, T + zd, Ls - 4.0],
        [0, zd + hd / 2, (ys0 + ys1) / 2, B - 1.4, hd, ys1 - ys0],
        [0, zo + 1.3, (yo0 + ys1) / 2, B - 1.6, 2.4, ys1 - yo0],
        [0, zw + 1.1, yw, 3.6, 2.2, 2.8],
    ]
    return p, info


# ------------------------------------------------------------------ Fahrgastschiff / Personenfaehre

def bau_fahrgast(lod, rng):
    """Kleines Fahrgastschiff 32 x 7,2 m (Faehre und Rundfahrten): Salon mit Fenstern, offenes Oberdeck mit
    Baenken und Reling, kleines Steuerhaus vorn auf dem Oberdeck."""
    p = L.Part('Fahrgast')
    Ls, B, T = 32.0, 7.2, 1.15
    zd = 1.0
    h = Hull(Ls, B, T, zd, bow_len=5.5, stern_len=3.0, transom=0.82, bow_p=1.7, keel_len=5.5, keel_bow=0.55,
             stern_rise=0.45, stern_rise_len=4.5, bilge=0.4, sheer_bow=0.45, sheer_len=7.0, flare=0.38, camber=0.04)
    stripes = [(0.04, 0.25, 'StreifenGruen'), (zd - 0.3, zd - 0.1, 'StreifenGruen')]
    h.build(p, mat_bands('Unterwasser', 'RumpfWeiss', stripes), lod, band_levels(stripes, (0.6,)), 'DeckGrau')
    rs = np.random.default_rng(int(rng.integers(1 << 30)))
    ys0, ys1 = -Ls / 2 + 2.2, Ls / 2 - 6.0
    hd = 2.35
    O = L.outline_ship(B - 1.0, ys0, ys1, 3.0, stern_r=0.8, n=14, bow_pow=1.5)
    L.prism(p, 'Weiss', O, zd, zd + hd, top=False)
    cum = L.arclen(O)
    for s in (-1, 1):
        x = s * (B - 1.0) / 2
        y0, y1 = ys0 + 1.2, ys1 - 2.4
        path = np.array([(x, y0 if s > 0 else y1), (x, y1 if s > 0 else y0)])
        L.window_band(p, path, 0.0, y1 - y0, zd + 0.85, zd + 2.05, 1.9, 0.25, GLASS, 'Rahmen', rs, closed=False, corner=0.1,
                      frame_w=0.05 if lod == 0 else 0)
    idx = [i for i in range(len(O)) if O[i, 1] > ys1 - 3.0]
    L.window_band(p, O, cum[idx[0]] - 0.3, cum[idx[-1]] + 0.3, zd + 0.85, zd + 2.05, 1.2, 0.15, ('FensterWarm', 'FensterHell'),
                  'Rahmen', rs, corner=0.06, frame_w=0.05 if lod == 0 else 0)
    # Tueren an den Seiten (dunkel verglast)
    for s in (-1, 1):
        L.box(p, 'Rahmen', (s * ((B - 1.0) / 2 + 0.01), ys0 + 0.6, zd + 1.0), (0.03, 0.95, 1.95))
        L.box(p, 'FensterDunkel', (s * ((B - 1.0) / 2 + 0.025), ys0 + 0.6, zd + 1.15), (0.02, 0.75, 1.3))
    for s in (-1, 1):
        L.railing(p, 'Weiss', h.edge(ys0 - 1.5, ys1 + 1.8, 0.1, side=s), 1.0, 1.4, lod, post_mat='Edelstahl')
    L.railing(p, 'Weiss', h.bow_loop(ys1 + 1.8, 0.1), 1.0, 1.2, lod, post_mat='Edelstahl')
    L.railing(p, 'Weiss', h.stern_loop(ys0 - 1.5, 0.1), 1.0, 1.2, lod, post_mat='Edelstahl')
    zo = zd + hd
    L.rounded_slab(p, 'Weiss', L.offset2(O, 0.3), zo, zo + 0.16)
    O2 = L.offset2(O, 0.2)
    L.prism(p, 'DeckGrau', L.offset2(O2, -0.15), zo + 0.16, zo + 0.17)
    yst = ys0 - 0.55
    L.stairs(p, (-(B - 1.0) / 2 + 0.2, yst, zd + 0.02), (0.35, yst, zo + 0.16), 0.75, lod)
    L.railing_runs(p, 'Edelstahl', np.array([(x, y, zo + 0.16) for x, y in L.resample_closed(L.offset2(O2, -0.1), 0.3)]),
                   1.0, 1.3, lod, lambda q: q[1] < ys0 + 0.2 and -0.1 < q[0] < 0.9)
    yw = ys1 - 2.0
    wheelhouse(p, (0, yw, zo + 0.16), 2.6, 2.2, 2.1, lod, rs, front_round=0.6, roof_over=0.2)
    zt = zo + 0.16 + 2.1 + 0.14
    nav_lamp(p, (0, yw + 0.6, zt), 'NavWeiss', lod)
    whip(p, (0.8, yw - 0.6, zt), 1.4, lod)
    radar(p, (0, yw - 0.3, zt), lod, 1.0)
    if lod == 0:
        for yy in np.arange(ys0 + 1.0, yw - 2.0, 1.5):
            for s in (-1, 1):
                L.box(p, 'Holzdeck', (s * 1.4, yy, zo + 0.6), (2.0, 0.42, 0.06), bev=0.015)
                L.box(p, 'Holzdeck', (s * 1.4, yy - 0.22, zo + 0.9), (2.0, 0.05, 0.42), rot=L.rot_x(-0.2), bev=0.015)
                for dx in (-0.85, 0.85):
                    L.box(p, 'Dunkel', (s * 1.4 + dx, yy, zo + 0.38), (0.06, 0.38, 0.42))
    for s in (-1, 1):
        if lod < 2:
            L.bollard(p, 'Stahl', (s * (h.hb_deck(ys1 + 2.5) - 0.5), ys1 + 2.5, h.zdeck(ys1 + 2.5)), lod, r=0.1, h=0.3, gap=0.4, yaw=math.pi / 2)
            L.bollard(p, 'Stahl', (s * (B / 2 - 0.5), -Ls / 2 + 1.1, zd), lod, r=0.1, h=0.3, gap=0.4, yaw=math.pi / 2)
            L.lifebuoy(p, (s * ((B - 1.0) / 2 + 0.04), 2.0, zd + 0.5), (s, 0, 0), lod, r_out=0.33, r_in=0.2)
        anchor_pocket(p, h, Ls / 2 - 2.0, s, lod)
    rope_coil(p, (0.9, ys1 + 3.2, h.zdeck(ys1 + 3.2)), lod, r=0.22)
    mast(p, (0, Ls / 2 - 1.8, h.zdeck(Ls / 2 - 1.8)), 2.2, lod, r=0.05)
    nav_lamp(p, (0, Ls / 2 - 1.8, h.zdeck(Ls / 2 - 1.8) + 2.2), 'NavWeiss', lod, r=0.06)
    nav_lamp(p, (0, -Ls / 2 + 0.4, zd + 0.9), 'NavWeiss', lod, r=0.06)
    fenders(p, h, np.linspace(-Ls / 2 + 3, Ls / 2 - 6, 4), zd - 0.45, lod)
    rubbing_strake(p, h, zd - 0.02, -Ls / 2 + 0.4, Ls / 2 - 0.6, lod, r=0.06)
    if lod == 0:
        for s in (-1, 1):
            L.text_part(p, 'SchriftGruen', 'KASTORELLA', 0.38, (s * (h.hb_at(Ls / 2 - 6.5, zd - 0.55) + 0.006), Ls / 2 - 6.5, zd - 0.55),
                        (0, s * 1.0, 0), (0, 0, 1))
    info = dict(length=Ls, beam=B, draft=T, deck=zd, top=zt + 0.5, wheelhouse=[0, yw, zt])
    info['colliders'] = [
        [0, -T / 2 + zd / 2, 0, B, T + zd, Ls - 2.5],
        [0, zd + hd / 2, (ys0 + ys1) / 2, B - 1.0, hd, ys1 - ys0],
        [0, zo + 0.7, (ys0 + ys1) / 2, B - 0.8, 1.1, ys1 - ys0],
        [0, zo + 1.2, yw, 2.6, 2.2, 2.2],
    ]
    return p, info


# ------------------------------------------------------------------ kleine Personenfaehre

def bau_faehre(lod, rng):
    """Kleine Personenfaehre 15 x 4,6 m (etwa 25 Personen): offenes Fahrgastdeck mit Baenken unter einem Sonnendach
    auf Stuetzen, Steuerstand achtern, Reling mit Klappen an beiden Seiten (Ein-/Ausstieg)."""
    p = L.Part('Faehre')
    Ls, B, T = 15.0, 4.6, 0.75
    zd = 0.75
    h = Hull(Ls, B, T, zd, bow_len=3.2, stern_len=1.8, transom=0.85, bow_p=1.6, keel_len=3.0, keel_bow=0.4,
             stern_rise=0.3, stern_rise_len=2.5, bilge=0.3, sheer_bow=0.25, sheer_len=4.0, flare=0.25, camber=0.03)
    stripes = [(0.04, 0.2, 'StreifenBlau'), (zd - 0.22, zd - 0.08, 'StreifenBlau')]
    h.build(p, mat_bands('Unterwasser', 'RumpfWeiss', stripes), lod, band_levels(stripes, (0.5,)), 'DeckGrau')
    rs = np.random.default_rng(int(rng.integers(1 << 30)))
    # Schanzkleid/Reling: Seiten mit Luecke mittschiffs (Klappe), Bug und Heck geschlossen
    yg0, yg1 = -0.9, 0.9
    for s in (-1, 1):
        L.railing_runs(p, 'Edelstahl', h.edge(-Ls / 2 + 0.6, Ls / 2 - 1.6, 0.08, side=s), 1.0, 1.1, lod,
                       lambda q: yg0 < q[1] < yg1)
        if lod < 2:
            for yy in (yg0, yg1):
                L.box(p, 'Gelb', (s * (h.hb_deck(yy) - 0.08), yy, zd + 0.5), (0.06, 0.06, 1.0))
            L.box(p, 'Gelb', (s * (h.hb_deck(0.0) - 0.08), 0.0, zd + 0.98), (0.04, yg1 - yg0, 0.04))
    L.railing(p, 'Edelstahl', h.bow_loop(Ls / 2 - 1.6, 0.08), 1.0, 1.0, lod)
    L.railing(p, 'Edelstahl', h.stern_loop(-Ls / 2 + 0.6, 0.08), 1.0, 1.0, lod)
    # Sonnendach auf sechs Stuetzen ueber dem Fahrgastbereich
    y0, y1 = -3.6, 4.4
    zr = zd + 2.25
    for yy in (y0 + 0.2, (y0 + y1) / 2, y1 - 0.2):
        for s in (-1, 1):
            L.cyl(p, 'Weiss', (s * (B / 2 - 0.55), yy, zd), (s * (B / 2 - 0.55), yy, zr), 0.05, 12 if lod == 0 else 6)
    O = L.rrect2(B - 0.7, y1 - y0 + 0.6, 0.5, 4) + np.array([0.0, (y0 + y1) / 2])
    L.rounded_slab(p, 'DachBlau', O, zr, zr + 0.1)
    if lod == 0:
        L.prism(p, 'Weiss', L.offset2(O, 0.02), zr - 0.12, zr + 0.11, top=False)
    # Baenke laengs (Ruecken zur Bordwand) und quer
    if lod < 2:
        for s in (-1, 1):
            L.box(p, 'Holzdeck', (s * (B / 2 - 0.85), (y0 + y1) / 2 + 0.3, zd + 0.45), (0.42, y1 - y0 - 2.4, 0.06), bev=0.015 if lod == 0 else 0)
            L.box(p, 'Holzdeck', (s * (B / 2 - 0.62), (y0 + y1) / 2 + 0.3, zd + 0.75), (0.05, y1 - y0 - 2.4, 0.4), bev=0.015 if lod == 0 else 0)
            L.box(p, 'Dunkel', (s * (B / 2 - 0.85), (y0 + y1) / 2 + 0.3, zd + 0.22), (0.36, y1 - y0 - 2.6, 0.44))
        L.box(p, 'Holzdeck', (0, y1 - 0.4, zd + 0.45), (B - 1.9, 0.42, 0.06))
        L.box(p, 'Dunkel', (0, y1 - 0.4, zd + 0.22), (B - 2.1, 0.36, 0.44))
    # Steuerstand achtern (kleines Haus), Lichter
    yw = -Ls / 2 + 2.6
    wheelhouse(p, (0, yw, zd), 2.0, 1.7, 2.15, lod, rs, front_round=0.35, roof_over=0.15)
    zt = zd + 2.15 + 0.14
    mast(p, (0, yw - 0.3, zt), 1.0, lod, r=0.04)
    nav_lamp(p, (0, yw - 0.3, zt + 1.0), 'NavWeiss', lod, r=0.06)
    whip(p, (0.6, yw - 0.5, zt), 1.2, lod)
    nav_lamp(p, (0, -Ls / 2 + 0.35, zd + 0.7), 'NavWeiss', lod, r=0.05)
    for s in (-1, 1):
        if lod < 2:
            L.bollard(p, 'Stahl', (s * (h.hb_deck(Ls / 2 - 2.0) - 0.35), Ls / 2 - 2.0, h.zdeck(Ls / 2 - 2.0)), lod, r=0.07, h=0.22, gap=0.3, yaw=math.pi / 2)
            L.bollard(p, 'Stahl', (s * (B / 2 - 0.4), -Ls / 2 + 0.8, zd), lod, r=0.07, h=0.22, gap=0.3, yaw=math.pi / 2)
            L.lifebuoy(p, (s * (h.hb_deck(-2.0) - 0.06), -2.0, zd + 0.65), (s, 0, 0), lod, r_out=0.3, r_in=0.18)
    fenders(p, h, np.linspace(-Ls / 2 + 2.0, Ls / 2 - 3.0, 3), zd - 0.35, lod)
    rubbing_strake(p, h, zd - 0.02, -Ls / 2 + 0.3, Ls / 2 - 0.4, lod, r=0.07)
    if lod == 0:
        for s in (-1, 1):
            L.text_part(p, 'SchriftBlau', 'LINDA', 0.3, (s * (h.hb_at(Ls / 2 - 3.6, zd - 0.42) + 0.006), Ls / 2 - 3.6, zd - 0.42),
                        (0, s * 1.0, 0), (0, 0, 1))
    info = dict(length=Ls, beam=B, draft=T, deck=zd, top=zr + 0.1, wheelhouse=[0, yw, zt])
    info['colliders'] = [
        [0, -T / 2 + zd / 2, 0, B, T + zd, Ls - 1.5],
        [0, zd + 1.1, (y0 + y1) / 2, B - 0.6, 0.1, y1 - y0 + 0.6],
        [0, zd + 1.1, yw, 2.0, 2.2, 1.8],
    ]
    info['colliders'][1][1] = zr + 0.05
    return p, info


# ------------------------------------------------------------------ Motorboot

def bau_motorboot(lod, rng):
    """Sportboot 8,4 x 2,75 m: V-Rumpf, Kajuete vorn mit Windschutzscheibe, offenes Cockpit, Badeplattform,
    Bugkorb, Zweifarbenlaterne am Bug, Rundumlicht achtern auf einem Buegel."""
    p = L.Part('Motorboot')
    Ls, B, T = 8.4, 2.75, 0.55
    zd = 0.75
    h = Hull(Ls, B, T, zd, bow_len=3.2, stern_len=0.8, transom=0.92, bow_p=1.4, keel_len=3.6, keel_bow=0.55,
             stern_rise=0.05, stern_rise_len=1.0, bilge=0.08, sheer_bow=0.32, sheer_len=3.5, flare=0.55,
             deadrise=math.radians(18), camber=0.04)
    stripes = [(0.04, 0.18, 'StreifenBlau'), (zd - 0.2, zd - 0.12, 'StreifenBlau')]
    h.build(p, mat_bands('Unterwasser', 'RumpfWeiss', stripes), lod, band_levels(stripes, (0.4,)), 'DeckWeiss', deck=False)
    ycp0, ycp1 = -Ls / 2 + 0.65, -0.65
    h.deck_patch(p, 'DeckWeiss', -Ls / 2, ycp0, lod)
    h.deck_patch(p, 'DeckWeiss', ycp1, Ls / 2, lod)
    h.deck_patch(p, 'DeckWeiss', ycp0, ycp1, lod, xin=(B - 0.5) / 2)
    # Kajuete
    yk0, yk1 = -0.6, Ls / 2 - 1.3
    Ok = L.outline_ship(B - 0.6, yk0, yk1, 1.8, stern_r=0.25, n=12, bow_pow=1.3)
    L.prism(p, 'DeckWeiss', Ok, zd, zd + 0.42, top=True, inset_top=0.12)
    if lod < 2:
        cum = L.arclen(Ok)
        rs = np.random.default_rng(3)
        for s in (-1, 1):
            x = s * (B - 0.6) / 2
            y0, y1 = 0.3, 1.9
            path = np.array([(x, y0 if s > 0 else y1), (x, y1 if s > 0 else y0)])
            L.window_band(p, path, 0.0, y1 - y0, zd + 0.13, zd + 0.3, 0.55, 0.35, ('FensterDunkel',), 'Rahmen', rs,
                          closed=False, corner=0.07, frame_w=0.0)
    # Windschutzscheibe (schraeg) am hinteren Ende der Kajuete
    yw = yk0 + 0.25
    G = np.array([[(x, yw + 0.2, zd + 0.42), (x * 0.92, yw - 0.15, zd + 0.95)] for x in np.linspace(-(B - 0.7) / 2, (B - 0.7) / 2, 9)])
    L.add_grid(p, 'Steuerglas' if lod == 0 else 'FensterDunkel', G, lambda q: (0, 1, 0.5))
    if lod < 2:
        L.tube(p, 'Edelstahl', np.array([(x * 0.92, yw - 0.15, zd + 0.97) for x in np.linspace(-(B - 0.7) / 2, (B - 0.7) / 2, 9)]),
               0.018, 8)
    # Cockpit: Sitze, Steuer, Konsole
    zc = zd - 0.35
    Oc = L.rrect2(B - 0.5, ycp1 - ycp0, 0.0) + np.array([0, (ycp0 + ycp1) / 2])
    L.cap_poly(p, 'Holzdeck', np.column_stack([Oc, np.full(len(Oc), zc)]), (0, 0, 1))
    L.prism(p, 'DeckWeiss', Oc, zc, zd + 0.01, top=False, inward=True)
    if lod < 2:
        L.box(p, 'Polster', (0, -Ls / 2 + 1.25, zc + 0.25), (B - 0.7, 0.6, 0.45), bev=0.08 if lod == 0 else 0)
        L.box(p, 'Polster', (0, -Ls / 2 + 1.0, zc + 0.6), (B - 0.7, 0.18, 0.5), bev=0.07 if lod == 0 else 0)
        for s in (-1, 1):
            L.box(p, 'Polster', (s * 0.55, yk0 - 0.8, zc + 0.35), (0.55, 0.55, 0.2), bev=0.07 if lod == 0 else 0)
            L.box(p, 'Polster', (s * 0.55, yk0 - 1.05, zc + 0.65), (0.55, 0.12, 0.45), bev=0.05 if lod == 0 else 0)
        L.box(p, 'DeckWeiss', (0.55, yk0 - 0.25, zc + 0.45), (0.6, 0.4, 0.9), bev=0.05 if lod == 0 else 0)
        L.lathe(p, 'Dunkel', [(0.17, -0.015), (0.19, 0.0), (0.17, 0.015), (0.15, 0.0)], 20 if lod == 0 else 10,
                (0.55, yk0 - 0.45, zc + 1.0), (0, 0.6, 0.8), (1, 0, 0))
    # Badeplattform, Motor
    L.box(p, 'Holzdeck', (0, -Ls / 2 - 0.35, 0.12), (B - 0.4, 0.7, 0.06), bev=0.02 if lod == 0 else 0)
    # Bugkorb und Reling
    if lod < 2:
        L.railing(p, 'Edelstahl', h.bow_loop(0.5, 0.08), 0.6, 0.9, lod, mid=1, r_top=0.018, r_post=0.014)
    # Geraeteträger (Buegel) mit Rundumlicht
    yb = -Ls / 2 + 1.6
    arc = np.array([(x, yb, zd + 1.25 * math.sqrt(max(0.0, 1 - (x / ((B - 0.3) / 2)) ** 2)) ** 0.5) for x in np.linspace(-(B - 0.3) / 2, (B - 0.3) / 2, 15)])
    if lod < 2:
        L.tube(p, 'Edelstahl', arc, 0.035, 10 if lod == 0 else 6)
    nav_lamp(p, (0, yb, zd + 1.27), 'NavWeiss', lod, r=0.05, h=0.12)
    whip(p, (0.4, yb, zd + 1.15), 1.4, lod)
    # Zweifarbenlaterne am Bug
    yn = Ls / 2 - 0.35
    zn = h.zdeck(yn) + 0.05
    L.box(p, 'Dunkel', (0, yn, zn), (0.16, 0.12, 0.08))
    L.box(p, 'NavRot', (-0.045, yn + 0.04, zn + 0.06), (0.07, 0.08, 0.06))
    L.box(p, 'NavGruen', (0.045, yn + 0.04, zn + 0.06), (0.07, 0.08, 0.06))
    # Klampen
    if lod == 0:
        for s in (-1, 1):
            for y in (-Ls / 2 + 0.4, 1.0, Ls / 2 - 0.9):
                c = (s * (h.hb_deck(y) - 0.15), y, h.zdeck(y) + 0.03)
                L.box(p, 'Edelstahl', c, (0.04, 0.22, 0.035), bev=0.012)
        L.text_part(p, 'SchriftBlau', 'MOEWE', 0.2, (0, -Ls / 2 - 0.004, 0.45), (1, 0, 0), (0, 0, 1))
        for s in (-1, 1):
            L.text_part(p, 'SchriftBlau', 'MOEWE', 0.16, (s * (h.hb_at(0.6, zd - 0.32) + 0.004), 0.6, zd - 0.32),
                        (0, s * 1.0, 0), (0, 0, 1))
    info = dict(length=Ls, beam=B, draft=T, deck=zd, top=zd + 1.4, wheelhouse=[0.55, yk0 - 0.45, zc + 1.2])
    info['colliders'] = [
        [0, -T / 2 + zd / 2, 0, B, T + zd, Ls - 0.6],
        [0, zd + 0.25, (yk0 + yk1) / 2, B - 0.6, 0.5, yk1 - yk0],
    ]
    return p, info


TYPES = {
    'Frachter': lambda lod, rng: bau_frachter(lod, rng, 'luken'),
    'Containerschiff': lambda lod, rng: bau_frachter(lod, rng, 'container'),
    'Kreuzfahrt': bau_kreuzfahrt,
    'Ausflug': bau_ausflug,
    'Fahrgast': bau_fahrgast,
    'Faehre': bau_faehre,
    'Motorboot': bau_motorboot,
}
