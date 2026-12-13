"""
Baumgenerator (reines numpy, von baeume_blender.py benutzt): echte Astarchitektur je Art.

Stamm mit Wurzelanlauf (Brettwurzeln, einige Oberflächenwurzeln), Gerüstäste (Ebene 1), Äste (2), Zweige (3),
Blattbüschel-Karten (Atlas laub_arten.png) an den Zweigen, nur in der äußeren Kronenschale (die Krone ist innen
hohl wie ein echter Baum: man sieht beim Durchfliegen Äste statt eines grünen Klumpens). Kronenumriss je Art und
Variante mit Ausbuchtungen und Lücken. Koordinaten wie Unity: y oben, Meter, Stammfuß im Ursprung.

LOD0 nah (alle Zweige, kleine Karten, gefaltet), LOD1 (Ebene 0-2, größere Büschel), LOD2 (Stamm + Gerüstäste,
große Büschel). Vertexfarbe: r = Offenheit (1 außen, dunkel innen/unten), g = Schwankgewicht (0 Stamm .. 1 Zweig-
spitze), b = Phase des Astes, a = Blattflattern (0 Holz).
"""
import math
import numpy as np

SPECIES = ['Platane', 'Linde', 'Spitzahorn', 'Rosskastanie', 'Robinie', 'Pappel', 'Weide', 'Eiche']

# H Höhe, W Kronenbreite/H, bole Stammhöhe bis Krone/H, exc Leittrieb (0 = teilt sich, 1 = durchgehend),
# split Gerüstäste, ang Abgangswinkel Ebene 1 (Grad von der Senkrechten), trop Lichtwendung (+ auf, - hängend),
# twist Krümmung, card Blattkarte (m), dens Blattdichte, shell Blattschale (Anteil des Kronenradius),
# env Kronenform, bark Rindenkachel (m), r0 Stammradius/H
P = {
    'Platane':      dict(H=22, W=0.78, bole=0.22, exc=0.2, split=4, ang=42, trop=0.10, twist=0.35, card=1.0, dens=0.85, shell=0.38, env='dome', bark=1.6, r0=0.026),
    'Linde':        dict(H=18, W=0.62, bole=0.2, exc=0.75, split=5, ang=50, trop=0.12, twist=0.25, card=0.75, dens=1.15, shell=0.42, env='ovoid', bark=1.2, r0=0.024),
    'Spitzahorn':   dict(H=15, W=0.72, bole=0.24, exc=0.35, split=4, ang=44, trop=0.12, twist=0.3, card=0.8, dens=1.05, shell=0.4, env='round', bark=1.2, r0=0.025),
    'Rosskastanie': dict(H=16, W=0.74, bole=0.2, exc=0.4, split=5, ang=56, trop=-0.04, twist=0.3, card=1.1, dens=1.25, shell=0.36, env='dome', bark=1.3, r0=0.028),
    'Robinie':      dict(H=16, W=0.6, bole=0.3, exc=0.3, split=4, ang=36, trop=0.08, twist=0.55, card=0.9, dens=1.0, shell=0.5, env='irregular', bark=1.1, r0=0.022),
    'Pappel':       dict(H=26, W=0.46, bole=0.18, exc=0.95, split=6, ang=32, trop=0.22, twist=0.2, card=0.65, dens=1.0, shell=0.45, env='column', bark=1.5, r0=0.022),
    'Weide':        dict(H=14, W=0.85, bole=0.2, exc=0.1, split=5, ang=38, trop=0.15, twist=0.4, card=0.8, dens=1.1, shell=0.42, env='round', bark=1.3, r0=0.034),
    'Eiche':        dict(H=20, W=0.8, bole=0.24, exc=0.3, split=5, ang=62, trop=0.02, twist=0.7, card=0.8, dens=0.95, shell=0.42, env='irregular', bark=1.5, r0=0.03),
}
# Atlaszellen (4 x 4, 512 px): Art s -> Zeile s // 2, Spalte (s % 2) * 2 + (0 Zweig, 1 Büschel); Zeile 0 oben
def cell_rect(s, cluster):
    r, c = s // 2, (s % 2) * 2 + (1 if cluster else 0)
    return (c * 0.25, 1.0 - (r + 1) * 0.25, 0.25, 0.25)   # u0, v0 (unten), Breite, Höhe in UV (v nach oben)

# Bereich der Büschel innerhalb ihrer Zelle (das Bild füllt die Zelle nicht ganz)
CLUSTER_SUB = (0.1, 0.0, 0.8, 0.8)


def envelope(kind, u):
    """Kronenradius (Anteil) in relativer Kronenhöhe u (0 Kronenansatz, 1 Wipfel)."""
    u = np.clip(u, 0, 1)
    if kind == 'dome':
        return np.sin(np.pi * np.clip(u * 0.85 + 0.15, 0, 1)) ** 0.6 * (u < 1)
    if kind == 'ovoid':
        return np.sin(np.pi * u ** 0.8) ** 0.75
    if kind == 'round':
        return np.sin(np.pi * u) ** 0.55
    if kind == 'column':
        return np.sin(np.pi * u ** 0.75) ** 0.5
    return np.sin(np.pi * u ** 0.9) ** 0.6     # irregular


class Tree:
    def __init__(self, species, variant, seed):
        self.sp = species
        self.p = dict(P[species])
        self.rng = np.random.default_rng(seed)
        rng = self.rng
        p = self.p
        # Varianten: jung/schlank, normal, alt/breit; dazu zufällige Schiefe
        f = [(0.82, 0.92), (1.0, 1.0), (1.12, 1.12), (0.92, 1.06)][variant % 4]
        self.H = p['H'] * f[0] * rng.uniform(0.95, 1.05)
        self.R = self.H * p['W'] * 0.5 * f[1] * rng.uniform(0.92, 1.08)
        self.y0 = self.H * p['bole'] * rng.uniform(0.85, 1.15)          # Kronenansatz
        self.lean = np.array([rng.normal(0, 0.06), 0, rng.normal(0, 0.06)])
        # Kronenumriss: einige Ausbuchtungen über den Umfang, ein- bis zwei Lücken
        self.harm = [(k, rng.normal(0, 0.12 / k ** 0.5), rng.uniform(0, 2 * np.pi)) for k in (1, 2, 3, 5)]
        ng = 1 if self.p['dens'] > 1.1 else int(rng.integers(1, 3))
        self.gaps = [(rng.uniform(0, 2 * np.pi), rng.uniform(0.35, 0.9), rng.uniform(0.25, 0.5) if ng == 1 else rng.uniform(0.3, 0.6)) for _ in range(ng)]
        self.r0 = self.H * p['r0'] * f[1] * rng.uniform(0.9, 1.1)
        self.branches = []     # dicts: pts, r, level, phase, sway0, sway1
        self.cards = []        # (Ansatz, Richtung Zweig, Normale, Größe, Offenheit, Phase)
        self.roots = []

    # ------------------------------------------------------------------ Kronenhülle
    def env_r(self, p):
        """Kronenradius am Punkt p (horizontal), mit Ausbuchtungen nach Azimut."""
        u = (p[1] - self.y0) / (self.H - self.y0)
        az = math.atan2(p[2], p[0])
        k = 1.0 + sum(a * math.cos(n * az + ph) for n, a, ph in self.harm)
        c = self.lean * (p[1] / self.H)
        return float(envelope(self.p['env'], u)) * self.R * k, c

    def inside(self, p, margin=0.0):
        r, c = self.env_r(p)
        d = math.hypot(p[0] - c[0], p[2] - c[2])
        return d <= r + margin and p[1] <= self.H + margin

    def depth(self, p):
        """Wie tief p in der Krone steckt (m, 0 an der Hülle, negativ außen); seitlich und von oben."""
        r, c = self.env_r(p)
        d = math.hypot(p[0] - c[0], p[2] - c[2])
        side = r - d
        # von oben: Hülle als Ellipsoid in der Höhe
        u = (p[1] - self.y0) / (self.H - self.y0)
        top = (1 - u) * (self.H - self.y0) * 0.5
        return min(side, top + 0.5 * side)

    def surface(self, u, az):
        """Punkt auf der Kronenhülle in relativer Höhe u und Richtung az (y = 0)."""
        y = self.y0 + u * (self.H - self.y0)
        r, c = self.env_r(np.array([math.cos(az), y, math.sin(az)]))
        return np.array([c[0] + math.cos(az) * r, 0.0, c[2] + math.sin(az) * r])

    def in_gap(self, p):
        az = math.atan2(p[2], p[0])
        u = (p[1] - self.y0) / (self.H - self.y0)
        for a, uc, w in self.gaps:
            da = abs((az - a + np.pi) % (2 * np.pi) - np.pi)
            if da < w * 0.6 and abs(u - uc) < w * 0.35:
                return True
        return False

    # ------------------------------------------------------------------ Wachstum
    def grow(self, start, d, length, step, trop, twist, stop_outside=True, attract=None, pull=0.25):
        rng = self.rng
        pts = [np.array(start, float)]
        d = np.array(d, float); d /= np.linalg.norm(d)
        n = max(2, int(length / step))
        wob = rng.normal(0, 1, 3)
        for i in range(n):
            # Lichtwendung, Zufall, Ziel
            wob = wob * 0.7 + rng.normal(0, 1, 3) * 0.3
            d = d + np.array([0, trop, 0]) * step / max(length, 1) * 4 + wob * twist * step / max(length, 1) * 2.5
            if attract is not None:
                t = attract - pts[-1]
                tl = np.linalg.norm(t)
                if tl > 1e-3:
                    d = d + t / tl * pull
                    if tl < step * 1.5:
                        pts.append(pts[-1] + t)
                        break
            d /= np.linalg.norm(d)
            q = pts[-1] + d * step
            if stop_outside and i > 1 and not self.inside(q, margin=0.4):
                break
            if q[1] < 0.3:
                break
            pts.append(q)
        return np.array(pts)

    def add(self, pts, r0, r1, level, phase, s0, s1):
        if len(pts) < 2:
            return None
        L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
        f = L / max(L[-1], 1e-6)
        r = r0 + (r1 - r0) * f ** 0.8
        b = dict(pts=pts, r=r, level=level, phase=phase, s0=s0, s1=s1, L=L)
        self.branches.append(b)
        return b

    def build(self):
        rng, p, H, R = self.rng, self.p, self.H, self.R
        # ---- Stamm: leicht gebogen; bei Leittrieb bis fast zum Wipfel, sonst Teilung
        top = H * (0.55 + 0.4 * p['exc'])
        ctrl = [np.zeros(3)]
        n = 10
        bend = rng.normal(0, 1, 3) * np.array([1, 0, 1]) * H * 0.012 * (1 + 3 * p['twist'])
        for i in range(1, n + 1):
            y = top * i / n
            off = self.lean * y + bend * math.sin(math.pi * i / n) + rng.normal(0, 1, 3) * np.array([1, 0, 1]) * H * 0.004 * p['twist']
            ctrl.append(np.array([off[0], y, off[2]]))
        trunk = self.add(np.array(ctrl), self.r0, self.r0 * (0.1 if p['exc'] > 0.6 else 0.45), 0, rng.uniform(), 0.0, 0.05 if p['exc'] < 0.6 else 0.2)
        self.trunk = trunk
        # ---- Gerüstäste
        prim = []
        nsplit = p['split'] + rng.integers(0, 2)
        if p['exc'] < 0.6:
            # Teilung am Stammende in Gerüstäste, dazu einige tiefer am Stamm
            ys = list(np.linspace(self.y0, top * 0.95, max(2, nsplit // 2 + 1)))[:-1] + [top] * nsplit
        else:
            ys = list(np.linspace(self.y0, top * 0.92, int(nsplit * 2.2)))
        az0 = rng.uniform(0, 2 * np.pi)
        for i, y in enumerate(ys):
            az = az0 + i * 2.39996 + rng.normal(0, 0.25)
            k = int(np.searchsorted(trunk['L'] / trunk['L'][-1] * top, y))
            k = min(max(k, 1), len(trunk['pts']) - 1)
            base = trunk['pts'][k]
            rr = trunk['r'][k]
            u = (y - self.y0) / (H - self.y0)
            # Ziel auf der Kronenhülle: höher als der Ansatz, außen; Gerüstäste der Teilung füllen die ganze Krone
            ut = float(np.clip(u + rng.uniform(0.15, 0.55) * (1 - u), 0.25, 0.97))
            if p['exc'] < 0.6 and y >= top * 0.99:
                ut = rng.uniform(0.45, 0.97)
            tgt = self.surface(ut, az) * rng.uniform(0.82, 0.95)
            tgt[1] = self.y0 + ut * (H - self.y0)
            if self.in_gap(tgt):
                continue
            ang = math.radians(p['ang'] * rng.uniform(0.8, 1.15))
            d0 = np.array([math.cos(az) * math.sin(ang), math.cos(ang), math.sin(az) * math.sin(ang)])
            pts = self.grow(base, d0, np.linalg.norm(tgt - base) * 1.25, 0.45, p['trop'], p['twist'], stop_outside=False, attract=tgt, pull=0.18)
            r0 = min(rr * 0.75, self.r0 * 0.62) * (0.75 + 0.25 * (1 - u)) * (1.0 if p['exc'] < 0.6 else 0.6)
            b = self.add(pts, r0, 0.025, 1, rng.uniform(), 0.1, 0.45)
            if b is not None:
                prim.append(b)
        # Leittrieb setzt sich bei durchgehenden Arten bis zum Wipfel fort
        if p['exc'] > 0.6:
            pts = self.grow(trunk['pts'][-1], trunk['pts'][-1] - trunk['pts'][-2], H - top, 0.5, 0.3, p['twist'] * 0.5, stop_outside=False)
            b = self.add(pts, trunk['r'][-1], 0.03, 1, rng.uniform(), 0.2, 0.5)
            if b is not None:
                prim.append(b)
        # ---- Äste (Ebene 2): seitlich von den Gerüstästen, zur Hülle hin
        sec = []
        for b in prim:
            L = b['L'][-1]
            s = rng.uniform(0.8, 1.4)
            side = 1
            while s < L - 0.4:
                k = min(max(int(np.searchsorted(b['L'], s)), 1), len(b['pts']) - 1)
                base = b['pts'][k]
                s += rng.uniform(0.55, 1.0) / max(0.7, p['dens'])
                if base[1] < self.y0 * 0.9:
                    continue
                tdir = b['pts'][k] - b['pts'][k - 1]; tdir /= np.linalg.norm(tdir)
                az = math.atan2(base[2], base[0]) + side * rng.uniform(0.5, 1.3)
                side = -side
                ut = float(np.clip((base[1] - self.y0) / (H - self.y0) + rng.uniform(-0.1, 0.3), 0.1, 0.98))
                tgt = self.surface(ut, az) * rng.uniform(0.9, 1.02)
                tgt[1] = self.y0 + ut * (H - self.y0)
                if self.in_gap(tgt) or rng.random() < 0.07:
                    continue
                dist = np.linalg.norm(tgt - base)
                if dist < 0.6:
                    continue
                d0 = tdir * 0.5 + (tgt - base) / dist
                pts = self.grow(base, d0, dist * 1.1, 0.35, p['trop'] * 1.3, p['twist'], stop_outside=False, attract=tgt, pull=0.22)
                bb = self.add(pts, max(0.018, b['r'][k] * 0.5), 0.01, 2, (b['phase'] + rng.uniform(0, 0.3)) % 1, b['s1'] * 0.8, 0.75)
                if bb is not None:
                    sec.append(bb)
            sec.append(b)
        # ---- Zweige (Ebene 3) mit Blattbüscheln, nur in der äußeren Schale der Krone
        twig_len = {'Weide': 1.4, 'Pappel': 0.6, 'Robinie': 0.8, 'Platane': 0.9, 'Rosskastanie': 0.8}.get(self.sp, 0.7)
        shell = p['shell'] * R + 0.6
        for b in sec:
            L = b['L'][-1]
            s = 0.3
            while s < L:
                k = min(max(int(np.searchsorted(b['L'], s)), 1), len(b['pts']) - 1)
                base = b['pts'][k]
                dep = self.depth(base)
                s += rng.uniform(0.3, 0.46) / p['dens']
                if dep > shell or base[1] < self.y0 * 0.8:
                    continue
                tdir = b['pts'][k] - b['pts'][k - 1]; tdir /= np.linalg.norm(tdir)
                for side in (-1, 1):
                    if rng.random() < 0.25:
                        continue
                    rnd = rng.normal(0, 1, 3); rnd -= tdir * rnd.dot(tdir); rnd /= np.linalg.norm(rnd) + 1e-9
                    out = base.copy(); out[1] = 0; out /= np.linalg.norm(out) + 1e-6
                    rnd = rnd + out * 0.5 + np.array([0, 0.3, 0]); rnd -= tdir * rnd.dot(tdir); rnd /= np.linalg.norm(rnd) + 1e-9
                    ang = math.radians(rng.uniform(30, 65))
                    d = tdir * math.cos(ang) + rnd * math.sin(ang)
                    if self.sp == 'Weide':
                        d = d * 0.35 + np.array([0, -1.0, 0]) * rng.uniform(0.7, 1.0)   # hängende Zweige
                        d /= np.linalg.norm(d)
                    ln = twig_len * rng.uniform(0.6, 1.3)
                    pts = self.grow(base, d, ln, ln / 3, p['trop'] * 2, p['twist'] * 0.5, stop_outside=False)
                    tw = self.add(pts, 0.011, 0.004, 3, (b['phase'] + rng.uniform(0, 0.4)) % 1, b['s1'], 1.0)
                    if tw is None:
                        continue
                    ncard = 1 + int(rng.random() < 0.7 * p['dens']) + int(rng.random() < 0.3 * p['dens'])
                    for j in range(ncard):
                        t = 1.0 if j == 0 else rng.uniform(0.25, 0.75)
                        ii = min(len(pts) - 1, max(1, int(round(t * (len(pts) - 1)))))
                        q, q0 = pts[ii], pts[ii - 1]
                        dirc = (q - q0) / (np.linalg.norm(q - q0) + 1e-9)
                        if j > 0:   # Seitenbüschel schräg vom Zweig weg
                            dirc = dirc + rnd * rng.uniform(0.4, 0.9) * (1 if j == 1 else -1)
                            dirc /= np.linalg.norm(dirc)
                        if self.sp == 'Weide':
                            dirc = dirc + np.array([0, -1.5, 0]); dirc /= np.linalg.norm(dirc)
                        self.add_card(q - dirc * 0.12 * p['card'], dirc, p['card'] * rng.uniform(0.8, 1.25), tw['phase'])
        # ---- Wurzelanlauf: einige Oberflächenwurzeln
        nroot = rng.integers(4, 7)
        for i in range(nroot):
            az = i * 2 * np.pi / nroot + rng.normal(0, 0.3)
            d = np.array([math.cos(az), -0.18, math.sin(az)])
            ln = self.r0 * rng.uniform(3, 6)
            pts = [np.array([math.cos(az) * self.r0 * 0.6, 0.15, math.sin(az) * self.r0 * 0.6])]
            for j in range(5):
                pts.append(pts[-1] + d / np.linalg.norm(d) * ln / 5 + rng.normal(0, 0.03, 3))
            self.roots.append(self.add(np.array(pts), self.r0 * 0.38, self.r0 * 0.06, 0, 0, 0, 0))
        self.prim = prim
        self.sec = sec

    def add_card(self, base, dirc, size, phase):
        rng = self.rng
        out = base - np.array([self.lean[0] * base[1] / self.H, 0, self.lean[2] * base[1] / self.H])
        out[1] = (base[1] - (self.y0 + self.H) * 0.5) * 0.8
        out = out / (np.linalg.norm(out) + 1e-6)
        # Kartennormale: nach oben/außen, senkrecht zum Zweig
        n = out * 0.6 + np.array([0, 0.8, 0]) + rng.normal(0, 0.45, 3)
        n -= dirc * n.dot(dirc)
        if np.linalg.norm(n) < 1e-3:
            n = np.cross(dirc, [1, 0, 0])
        n /= np.linalg.norm(n)
        dep = self.depth(base)
        u = (base[1] - self.y0) / (self.H - self.y0)
        open_ = float(np.clip(1.0 - dep / (self.p['shell'] * self.R + 0.8) * 0.75, 0.2, 1.0) * (0.7 + 0.3 * np.clip(u, 0, 1)))
        self.cards.append((base, dirc, n, size, open_, phase, out))


# ====================================================================== Mesh
class MeshBuf:
    def __init__(self):
        self.v, self.n, self.uv, self.c = [], [], [], []
        self.idx = [[], []]       # Teilmeshes: 0 Rinde, 1 Laub
        self.count = 0

    def add(self, v, n, uv, c, tris, sub):
        v = np.asarray(v, np.float32)
        self.v.append(v); self.n.append(np.asarray(n, np.float32)); self.uv.append(np.asarray(uv, np.float32))
        self.c.append(np.asarray(c, np.uint8))
        self.idx[sub].append(np.asarray(tris, np.int64) + self.count)
        self.count += len(v)

    def arrays(self):
        cat = lambda a, s: np.concatenate(a) if a else np.zeros(s, np.float32)
        return (cat(self.v, (0, 3)), cat(self.n, (0, 3)), cat(self.uv, (0, 2)), cat(self.c, (0, 4)).astype(np.uint8),
                [np.concatenate(i).astype(np.int64) if i else np.zeros((0, 3), np.int64) for i in self.idx])


def resample(pts, seg):
    """Glatter Verlauf (Catmull-Rom, fein) und dann gleichmäßig in Abständen von etwa seg Metern."""
    fine = _catmull(pts, min(seg, 0.2))
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(fine, axis=0), axis=1))]
    n = max(1, int(math.ceil(L[-1] / seg)))
    s = np.linspace(0, L[-1], n + 1)
    return np.stack([np.interp(s, L, fine[:, k]) for k in range(3)], 1)


def _catmull(pts, seg):
    pts = np.asarray(pts, float)
    if len(pts) < 2:
        return pts
    P = np.vstack([2 * pts[0] - pts[1], pts, 2 * pts[-1] - pts[-2]])
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        n = max(1, int(math.ceil(np.linalg.norm(p2 - p1) / seg)))
        for k in range(n):
            t = k / n
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    return np.array(out)


def tube(mb, tree, b, sides, seg, bark_m, flare=False, minlen=0.0, cap_rings=None):
    pts0 = b['pts']
    L0 = b['L']
    if L0[-1] < minlen:
        return
    pts = resample(pts0, seg)
    if cap_rings is not None and len(pts) > cap_rings + 1:
        idx = np.linspace(0, len(pts) - 1, cap_rings + 1).round().astype(int)
        pts = pts[idx]
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    f = L / max(L[-1], 1e-6)
    r = np.interp(f, L0 / max(L0[-1], 1e-6), b['r'])
    # parallel transportierte Rahmen
    T = np.gradient(pts, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-9
    ref = np.array([1.0, 0, 0]) if abs(T[0][1]) > 0.9 or b['level'] > 0 and abs(T[0][0]) < 0.9 else np.array([0, 0, 1.0])
    N = np.cross(T[0], ref); N /= np.linalg.norm(N)
    Ns = [N]
    for i in range(1, len(pts)):
        N = N - T[i] * N.dot(T[i]); N /= np.linalg.norm(N) + 1e-9
        Ns.append(N)
    Ns = np.array(Ns); Bs = np.cross(T, Ns)
    ang = np.linspace(0, 2 * np.pi, sides + 1)
    circ = 2 * np.pi * max(r[0], 0.02)
    urep = max(1, round(circ / bark_m))
    V, Nn, UV, C = [], [], [], []
    H = tree.H
    for i in range(len(pts)):
        rr = r[i]
        for k, a in enumerate(ang):
            d = Ns[i] * math.cos(a) + Bs[i] * math.sin(a)
            rad = rr
            if flare:
                y = pts[i][1]
                fl = math.exp(-max(y, 0) / (tree.r0 * 2.2))
                lobes = 0.5 + 0.5 * math.cos(5 * a + tree.r0 * 7)
                rad = rr * (1 + 0.55 * fl + 0.45 * fl * lobes ** 3)
            V.append(pts[i] + d * rad)
            Nn.append(d)
            UV.append((k / sides * urep, L[i] / bark_m))
            u = (pts[i][1] - tree.y0) / (H - tree.y0)
            dep = tree.depth(pts[i]) if pts[i][1] > tree.y0 else 0
            open_ = float(np.clip(0.55 + 0.45 * (1 - np.clip(dep / (tree.R * 0.8), 0, 1)) * (0.4 + 0.6 * np.clip(u, 0, 1)), 0.35, 1))
            if b['level'] == 0:
                open_ = 0.75 + 0.25 * min(1, pts[i][1] / max(tree.y0, 1))
            sway = b['s0'] + (b['s1'] - b['s0']) * f[i]
            C.append((int(open_ * 255), int(np.clip(sway, 0, 1) * 255), int(b['phase'] * 255) % 256, 0))
    w = sides + 1
    tris = []
    for i in range(len(pts) - 1):
        for k in range(sides):
            a0 = i * w + k; a1 = a0 + 1; b0 = a0 + w; b1 = b0 + 1
            # Cross(b - a, c - a) zeigt nach außen = Vorderseite in Unity
            tris += [a0, a1, b0, a1, b1, b0]
    tris = np.array(tris).reshape(-1, 3)
    # Ausrichtung prüfen und ggf. umdrehen (Ebene 0 ist maßgebend)
    V = np.array(V); Nn = np.array(Nn)
    t0 = tris[0]
    cr = np.cross(V[t0[1]] - V[t0[0]], V[t0[2]] - V[t0[0]])
    if cr.dot(Nn[t0[0]]) < 0:
        tris = tris[:, [0, 2, 1]]
    mb.add(V, Nn, UV, C, tris, 0)


def card(mb, tree, c, rect, size_mul=1.0, fold=True, sub=None):
    base, dirc, n, size, open_, phase, out = c
    size *= size_mul
    side = np.cross(n, dirc); side /= np.linalg.norm(side)
    u0, v0, uw, vh = rect
    if sub is not None:
        u0, v0, uw, vh = u0 + sub[0] * uw, v0 + sub[1] * vh, uw * sub[2], vh * sub[3]
    hw = size * 0.5
    # gefaltet entlang des Zweiges: Mitte etwas angehoben
    lift = n * size * (0.12 if fold else 0.0)
    if fold:
        P = [base - side * hw, base + lift * 0.4, base + side * hw,
             base - side * hw + dirc * size, base + dirc * size + lift, base + side * hw + dirc * size]
        U = [(u0, v0), (u0 + uw * 0.5, v0), (u0 + uw, v0), (u0, v0 + vh), (u0 + uw * 0.5, v0 + vh), (u0 + uw, v0 + vh)]
        T = [[0, 3, 1], [1, 3, 4], [1, 4, 2], [2, 4, 5]]
        flut = [90, 40, 90, 255, 200, 255]
    else:
        P = [base - side * hw, base + side * hw, base - side * hw + dirc * size, base + side * hw + dirc * size]
        U = [(u0, v0), (u0 + uw, v0), (u0, v0 + vh), (u0 + uw, v0 + vh)]
        T = [[0, 2, 1], [1, 2, 3]]
        flut = [90, 90, 255, 255]
    # Normalen zur Kronenaußenseite geneigt: die Krone schattiert als Volumen
    nn = n * 0.45 + out * 0.55
    nn /= np.linalg.norm(nn)
    N = [nn] * len(P)
    col = [(int(open_ * 255), 255, int(phase * 255) % 256, f) for f in flut]
    mb.add(P, N, U, col, T, 1)


CARD_MAX = 2400


def lod_mesh(tree, level):
    mb = MeshBuf()
    twig_rng = np.random.default_rng(3)
    s = SPECIES.index(tree.sp)
    bark = tree.p['bark']
    sides0 = [20, 9, 6][level]
    for b in [tree.trunk]:
        tube(mb, tree, b, sides0, [0.5, 1.2, 2.5][level], bark, flare=True)
    for b in tree.roots:
        if level < 2:
            tube(mb, tree, b, [7, 4, 0][level] or 3, 0.4, bark * 0.7)
    for b in tree.branches:
        lv = b['level']
        if lv == 0:
            continue
        if lv == 1:
            sides = [8 if b['r'][0] > 0.12 else 6, 4, 3][level]
            tube(mb, tree, b, sides, [0.7, 1.6, 3.0][level], bark, cap_rings=[None, None, 3][level])
        elif lv == 2 and level <= 1:
            if level == 1 and b['L'][-1] < 1.2:
                continue
            tube(mb, tree, b, [5 if b['r'][0] > 0.05 else 4, 3][level], [1.0, 2.2][level], bark * 0.8, cap_rings=[None, 2][level])
        elif lv == 3 and level == 0 and twig_rng.random() < 0.35:
            # nur ein Teil der Zweige als Geometrie: das Büschelbild zeichnet seinen Zweig selbst
            tube(mb, tree, b, 3, 1.0, bark * 0.5, cap_rings=1)
    rng = np.random.default_rng(7 + level)
    if level == 0:
        rect = cell_rect(s, False)
        cards = tree.cards
        mul = 1.0
        if len(cards) > CARD_MAX:   # zu viele: zufällig ausdünnen, die übrigen größer
            mul = min(1.35, math.sqrt(len(cards) / CARD_MAX))
            cards = [cards[i] for i in rng.permutation(len(cards))[:CARD_MAX]]
        rc = cell_rect(s, True)
        for i, c in enumerate(cards):
            # jede dritte Karte ein dichter Büschel (füllt die Krone), die übrigen einzelne Zweige
            if i % 3 == 0:
                card(mb, tree, c, rc, size_mul=mul * 1.45, fold=True, sub=CLUSTER_SUB)
            else:
                card(mb, tree, c, rect, size_mul=mul * 1.1, fold=True)
    else:
        # Büschel: Karten zusammenfassen, je Gruppe eine größere Karte
        rect = cell_rect(s, True)
        k = [1, 6, 26][level]
        cards = tree.cards
        idx = rng.permutation(len(cards))[: max(12, len(cards) // k)]
        mul = [1, 2.1, 3.6][level] * (1.0 if level == 1 else 1.0)
        for i in idx:
            card(mb, tree, cards[i], rect, size_mul=mul * rng.uniform(0.85, 1.15), fold=(level == 1), sub=CLUSTER_SUB)
    return mb.arrays()


def colliders(tree):
    """Kapseln: Stamm und die dicken Gerüstäste (r > 9 cm), je (p0, p1, r)."""
    out = []
    t = tree.trunk
    pts = resample(t['pts'], 2.0)
    for i in range(len(pts) - 1):
        f = i / max(1, len(pts) - 1)
        out.append((pts[i], pts[i + 1], float(np.interp(f, t['L'] / t['L'][-1], t['r']))))
    for b in tree.prim:
        if b['r'][0] < 0.09:
            continue
        pts = resample(b['pts'], 2.5)
        n = min(len(pts) - 1, 3)
        for i in range(n):
            out.append((pts[i], pts[i + 1], float(b['r'][min(len(b['r']) - 1, i * 3)])))
    return out[:12]


def make(species, variant, seed=None):
    t = Tree(species, variant, seed if seed is not None else 1000 + SPECIES.index(species) * 37 + variant * 7)
    t.build()
    return t


def swatch_uv(s):
    """Mitte des Rindenfelds der Art im Atlas (siehe blaetter.py: 48 px unten links in der Büschelzelle)."""
    u0, v0, w, h = cell_rect(s, True)
    return (u0 + (4 + 24) / 512 * w, v0 + (4 + 24) / 512 * h)


def single_submesh(arrays, s):
    """LOD1/LOD2: Holz und Laub in einem Teilmesh mit dem Laubmaterial. Holz bekommt die Farbe des Rindenfelds;
    sein u ist um 2 verschoben, daran erkennt der Shader Holz (kein Alpha-Schnitt, kein Flattern)."""
    v, n, uv, c, idx = arrays
    uv = uv.copy()
    wood = np.unique(np.asarray(idx[0]).reshape(-1)) if len(idx[0]) else np.zeros(0, int)
    su, sv = swatch_uv(s)
    uv[wood] = (2.0 + su, sv)
    return v, n, uv, c, [np.zeros((0, 3), np.int64), np.concatenate([np.asarray(idx[0]).reshape(-1, 3), np.asarray(idx[1]).reshape(-1, 3)])]
