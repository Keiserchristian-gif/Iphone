"""
Baukörper, Fassaden, Mauern der Festung Ehrenbreitstein (für tools/festung/generator.py).

Ein Baukörper ist ein Grundriss (OpenStreetMap, sonst LoD2) mit einer Oberkante aus dem DOM1 und einem Fuß auf dem
DGM1. Jede Grundrisskante wird nach dem eingeordnet, was davor liegt:
  aussen   Festungsrand mit tiefem Abfall: Eskarpe mit Böschung (Anlauf), Scharten, Brüstung
  hof      Hof- oder Grabenseite: Fassade mit Fenstern und Türen je Achse und Geschoss, Brüstung auf Flachdächern
  niedrig  Oberkante kaum über dem Gelände davor (Wallgang, Rampe): nur Mauerkante, Brüstung
  innen    davor steht ein anderer Baukörper: schlichte Wand (ist größtenteils verdeckt)
Detailstufen: 0 Öffnungen als Laibungen mit Gewände, Bank, Glas/Tür/Dunkel; 1 Öffnungen als flache Felder;
2 nur Körper (Wände, Dach, Brüstung) – auch der Kollider.
"""
import math
import numpy as np
from shapely.geometry import Polygon, LineString, Point, box
from shapely.geometry.polygon import orient as sh_orient
from shapely.ops import unary_union
from shapely import contains_xy

import fmesh
from fmesh import Mesh, orient
from geo import tag_h

# Materialnummern (Reihenfolge = materials() in generator.py)
MAUER, SANDSTEIN, PUTZ, GLAS, HOLZ, DUNKEL, GRAS, KIES, PFLASTER, SCHIEFER, METALL, FELS, TEER, ZIEGEL, BETON = range(15)

BURY = 0.6          # Wandfuß unter dem Gelände
PARAPET_H = 1.05    # Brüstungshöhe
PARAPET_T = 0.65    # Brüstungsstärke
CORNICE = (0.62, 0.30, 0.16)   # Gesims: Abstand unter der Oberkante, Höhe, Ausladung


def v3(p2, y):
    return np.array([p2[0], y, p2[1]], np.float64)


# ====================================================================== Öffnungen
def arch_ring(ul, ur, yb, yt, rise, seg=16):
    """Öffnung mit Segment- oder Rundbogen in (u, y), gegen den Uhrzeigersinn (u rechts, y oben)."""
    w = ur - ul
    pts = [(ul, yb), (ur, yb)]
    if rise <= 0.01:
        pts += [(ur, yt), (ul, yt)]
        return np.array(pts)
    rise = min(rise, w / 2)
    R = (w * w / 4 + rise * rise) / (2 * rise)
    uc = (ul + ur) / 2; yc = yt - R
    a0 = math.atan2(yt - rise - yc, ur - uc)
    a1 = math.pi - a0
    pts.append((ur, yt - rise))
    for k in range(1, seg):
        a = a0 + (a1 - a0) * k / seg
        pts.append((uc + R * math.cos(a), yc + R * math.sin(a)))
    pts.append((ul, yt - rise))
    return np.array(pts)


def ring_ccw(r):
    a = 0.5 * np.sum(r[:, 0] * np.roll(r[:, 1], -1) - np.roll(r[:, 0], -1) * r[:, 1])
    return r if a > 0 else r[::-1].copy()


class Face:
    """Eine ebene, ggf. geböschte Wandfläche über der Grundrisskante A->B (2D, x/z), außen in Richtung n2."""

    def __init__(self, A, B, n2, T, batter=0.0):
        self.A = np.asarray(A, float); self.B = np.asarray(B, float)
        self.L = float(np.linalg.norm(self.B - self.A))
        self.d2 = (self.B - self.A) / max(self.L, 1e-9)
        self.n2 = np.asarray(n2, float)
        self.T = T; self.batter = batter
        self.du = np.array([self.d2[0], 0, self.d2[1]])
        dv = np.array([-batter * self.n2[0], 1.0, -batter * self.n2[1]])
        self.dv = dv
        nf = np.cross(self.du, dv); nf /= np.linalg.norm(nf)
        if nf @ np.array([self.n2[0], 0, self.n2[1]]) < 0:
            nf = -nf
        self.nf = nf

    def P(self, u, y, off=0.0):
        scalar = np.ndim(u) == 0 and np.ndim(y) == 0
        u, y = np.broadcast_arrays(np.atleast_1d(np.asarray(u, float)), np.atleast_1d(np.asarray(y, float)))
        x2 = self.A[None, :] + u[..., None] * self.d2[None, :] + (self.batter * (self.T - y))[..., None] * self.n2[None, :]
        out = np.stack([x2[..., 0], y, x2[..., 1]], -1) + off * self.nf
        return out[0] if scalar else out

    def vec(self, du, dy):
        """Richtung in der Fläche für einen Schritt (du, dy) in (u, y)."""
        v = du * self.du + dy * self.dv
        return v / max(np.linalg.norm(v), 1e-12)


def _poly2d_faces(m, mat, face, rings, off, n, uv0, flip=False):
    """Polygon (Liste von Ringen in (u, y), erster = außen) auf der Fläche im Abstand off, Normale n."""
    P2 = np.vstack(rings)
    cnt = np.cumsum([len(r) for r in rings]).astype(np.uint32)
    idx = fmesh.ec.triangulate_float64(P2.astype(np.float64), cnt)
    if len(idx) == 0:
        return
    I = idx.reshape(-1, 3).astype(np.int64)
    P = face.P(P2[:, 0], P2[:, 1], off)
    orient(P, I, n)
    m.add(mat, P, np.tile(n, (len(P), 1)), np.stack([P2[:, 0] + uv0, P2[:, 1]], 1), I)


def _band(m, mat, face, ring, off0, off1, uv0, inward=True, smooth_deg=35, closed=True, skip=None):
    """Mantelflächen längs eines Rings (u, y) zwischen den Abständen off0 und off1 (Laibung, Rahmenkante).
    inward: Normalen zur Ringmitte (Laibung), sonst nach außen."""
    r = ring
    n = len(r)
    segs = range(n) if closed else range(n - 1)
    # Kantennormalen in der Fläche
    en = []
    for i in range(n):
        a, b = r[i], r[(i + 1) % n]
        du, dy = b[0] - a[0], b[1] - a[1]
        v = face.vec(-dy, du)           # links von der Kante = Innenseite eines Rings gegen den Uhrzeigersinn
        en.append(v if inward else -v)
    cos_lim = math.cos(math.radians(smooth_deg))
    depth_len = abs(off1 - off0)
    for i in segs:
        if skip is not None and skip(i):
            continue
        a, b = r[i], r[(i + 1) % n]
        na = en[i]; nb = en[i]
        pa = en[i - 1] if (closed or i > 0) else None
        nn = en[(i + 1) % n] if (closed or i + 1 < n - 1) else None
        if pa is not None and pa @ en[i] > cos_lim:
            na = pa + en[i]; na /= np.linalg.norm(na)
        if nn is not None and nn @ en[i] > cos_lim:
            nb = nn + en[i]; nb /= np.linalg.norm(nb)
        F = face.P(np.array([a[0], b[0]]), np.array([a[1], b[1]]), off0)
        K = face.P(np.array([a[0], b[0]]), np.array([a[1], b[1]]), off1)
        P = np.array([F[0], F[1], K[1], K[0]])
        I = np.array([[0, 1, 2], [0, 2, 3]])
        orient(P, I, en[i])
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        m.add(mat, P, [na, nb, nb, na], [(uv0 + a[0], a[1]), (uv0 + a[0] + L, b[1]), (uv0 + a[0] + L, b[1] + depth_len),
                                          (uv0 + a[0], a[1] + depth_len)], I)


def opening(m, face, op, uv0, lod):
    """Fenster, Tür, Scharte oder Tor in der Fläche."""
    ring = ring_ccw(np.asarray(op['ring'], float))
    back = op['back']
    if lod >= 1:
        _poly2d_faces(m, back if back != GLAS else DUNKEL, face, [ring], 0.03, face.nf, uv0)
        return
    depth = op['depth']; fw = op.get('frame', 0.0); fp = op.get('proud', 0.05)
    front = fp if fw > 0 else 0.0
    _band(m, op.get('reveal', MAUER), face, ring, front, -depth, uv0)
    _poly2d_faces(m, back, face, [ring], -depth, face.nf, uv0)
    if back == GLAS:
        # Fensterkreuz/Sprossen aus Holz vor dem Glas
        ul, ur = ring[:, 0].min(), ring[:, 0].max(); yb, yt = ring[:, 1].min(), ring[:, 1].max()
        uc = (ul + ur) / 2; t = 0.05
        for (a0, a1, b0, b1) in [(uc - t, uc + t, yb, yt - 0.05), (ul, ur, yb + (yt - yb) * 0.58 - t, yb + (yt - yb) * 0.58 + t)]:
            r2 = np.array([(a0, b0), (a1, b0), (a1, b1), (a0, b1)])
            r2 = _clip_ring(r2, ring)
            if r2 is not None:
                _poly2d_faces(m, HOLZ, face, [r2], -depth + 0.06, face.nf, uv0)
    if fw > 0:
        op_poly = Polygon(ring)
        outer = op_poly.buffer(fw, join_style=2, mitre_limit=3.0)
        fr = outer.difference(op_poly)
        if op.get('door'):
            yb = ring[:, 1].min()
            fr = fr.intersection(box(-1e4, yb, 1e4, 1e4))
        for g in getattr(fr, 'geoms', [fr]):
            if g.geom_type != 'Polygon' or g.area < 1e-3:
                continue
            g = sh_orient(g, 1.0)
            ext = np.array(g.exterior.coords)[:-1]
            holes = [np.array(h.coords)[:-1] for h in g.interiors]
            _poly2d_faces(m, SANDSTEIN, face, [ext] + holes, fp, face.nf, uv0)
            on_open = op_poly.exterior
            yb = ring[:, 1].min()
            def skip(i, ext=ext):
                a, b = ext[i], ext[(i + 1) % len(ext)]
                mid = Point((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
                if on_open.distance(mid) < 1e-4:
                    return True
                return bool(op.get('door')) and abs(a[1] - yb) < 1e-4 and abs(b[1] - yb) < 1e-4
            _band(m, SANDSTEIN, face, ext, 0.0, fp, uv0, inward=False, smooth_deg=40, skip=skip)
    if op.get('sill'):
        ul, ur = ring[:, 0].min(), ring[:, 0].max(); yb = ring[:, 1].min()
        panel(m, face, ul - fw - 0.08, ur + fw + 0.08, yb - fw - 0.10, yb - fw + 0.03, fp + 0.09, SANDSTEIN, uv0, top_slope=0.02)


def _clip_ring(r2, ring):
    g = Polygon(r2).intersection(Polygon(ring))
    if g.is_empty or g.geom_type != 'Polygon' or g.area < 1e-4:
        return None
    return ring_ccw(np.array(sh_orient(g, 1.0).exterior.coords)[:-1])


def panel(m, face, ul, ur, yb, yt, proud, mat, uv0, top_slope=0.0, sides=True):
    """Vorgesetzte Platte (Lisene, Band, Bank) auf der Fläche: Front + Seiten."""
    ring = np.array([(ul, yb), (ur, yb), (ur, yt), (ul, yt)], float)
    _poly2d_faces(m, mat, face, [ring], proud, face.nf, uv0)
    if sides:
        _band(m, mat, face, ring, 0.0, proud, uv0, inward=False, smooth_deg=5)


# ====================================================================== Wandfläche mit Öffnungen
def wall(m, face, bottom, top_y, openings, mat, uv0, lod):
    """Wandfläche: unten der Geländeverlauf bottom [(u, y)...] (u aufsteigend 0..L), oben top_y (Zahl oder
    [(u, y)] absteigend), Öffnungen als Löcher (lod 0)."""
    L = face.L
    top = [(L, top_y), (0.0, top_y)] if np.isscalar(top_y) else list(top_y)
    outer = np.array(list(bottom) + top, float)
    outer = ring_ccw(outer)
    holes = []
    if lod == 0:
        holes = [ring_ccw(np.asarray(o['ring'], float))[::-1] for o in openings]
    _poly2d_faces(m, mat, face, [outer] + holes, 0.0, face.nf, uv0)
    for o in openings:
        if o.get('gate'):
            gate_portal(m, face, o, uv0, lod)
        else:
            opening(m, face, o, uv0, lod)


# ====================================================================== Baukörper
class Body:
    def __init__(self, bid, name, poly, T, base, roof, roofh, colour, top_mat, source):
        self.id = bid; self.name = name
        self.poly = sh_orient(poly, 1.0)     # gegen den Uhrzeigersinn in (x, z): außen rechts der Kanten
        self.T = T; self.base = base; self.roof = roof; self.roofh = roofh
        self.colour = colour; self.top_mat = top_mat; self.source = source
        self.edges = []
        self.gates = []

    def ring(self):
        return np.array(self.poly.exterior.coords)[:-1]


def simplify_ring(poly, tol=0.12, min_edge=0.5):
    p = poly.simplify(tol, preserve_topology=True)
    r = np.array(sh_orient(p, 1.0).exterior.coords)[:-1]
    # sehr kurze Kanten zusammenlegen
    keep = [r[0]]
    for q in r[1:]:
        if np.linalg.norm(q - keep[-1]) >= min_edge:
            keep.append(q)
    if len(keep) > 3 and np.linalg.norm(keep[0] - keep[-1]) < min_edge:
        keep.pop()
    if len(keep) < 3:
        return poly
    return Polygon(keep)


def classify(bodies, geo, perimeter):
    """Kantenarten (siehe Kopf) und Geländeverlauf vor jeder Kante."""
    polys = [(b, b.poly) for b in bodies]
    for b in bodies:
        r = b.ring(); n = len(r)
        b.edges = []
        for i in range(n):
            A, B = r[i], r[(i + 1) % n]
            d = B - A; L = np.linalg.norm(d)
            if L < 1e-6:
                b.edges.append(None); continue
            d /= L
            n2 = np.array([d[1], -d[0]])     # außen (Ring gegen den Uhrzeigersinn in x/z)
            ts = np.linspace(0.15, 0.85, 5)
            mids = A[None] + ts[:, None] * (B - A)[None]
            probe = mids + 2.0 * n2[None]
            neigh = None
            for ob, op in polys:
                if ob is b:
                    continue
                if contains_xy(op, probe[:, 0], probe[:, 1]).sum() >= 3:
                    if neigh is None or ob.T > neigh.T:
                        neigh = ob
            go = float(np.min(geo.ground(probe[:, 0] + n2[0], probe[:, 1] + n2[1])))
            drop = b.T - go
            on_perim = perimeter is not None and LineString([A, B]).buffer(0.1).intersection(perimeter.buffer(3.5)).length > 0.5 * L \
                if perimeter is not None else False
            if neigh is not None and neigh.T >= b.T - 0.5:
                kind = 'innen'
            elif on_perim and drop > 4:
                kind = 'aussen'
            elif drop > 2.6:
                kind = 'hof'
            else:
                kind = 'niedrig'
            b.edges.append({'A': A, 'B': B, 'n2': n2, 'L': L, 'kind': kind, 'drop': drop, 'neigh': neigh})


def ground_line(geo, A, B, n2, step=2.0, bury=BURY):
    """Fußlinie der Wand: Gelände an der Kante und 1,5 m davor, das tiefere, minus bury."""
    L = float(np.linalg.norm(B - A))
    k = max(2, int(math.ceil(L / step)) + 1)
    us = np.linspace(0, L, k)
    d = (B - A) / max(L, 1e-9)
    pts = A[None] + us[:, None] * d[None]
    g0 = geo.ground(pts[:, 0], pts[:, 1])
    g1 = geo.ground(pts[:, 0] + 1.5 * n2[0], pts[:, 1] + 1.5 * n2[1])
    return us, np.minimum(g0, g1) - bury


def window_layout(L, ylo, T, kind, gold, rng):
    """Öffnungen einer Hof- oder Außenfassade: Liste von Öffnungsbeschreibungen in (u, y)."""
    ops = []
    h = T - ylo
    if kind == 'aussen':
        # Scharten in Reihen, mit Gewände (Foto Kurtine, Verteidigungsseite)
        rows = []
        y = ylo + 3.2
        while y + 0.9 < T - 1.6:
            rows.append(y); y += 3.6
        nb = int((L - 2.0) // 3.4)
        if nb < 1:
            return ops
        sp = (L - 2.0) / nb
        for y in rows:
            for k in range(nb):
                uc = 1.0 + sp * (k + 0.5)
                ops.append({'ring': arch_ring(uc - 0.22, uc + 0.22, y, y + 0.62, 0.0), 'back': DUNKEL, 'depth': 0.9,
                            'frame': 0.16, 'proud': 0.03})
        return ops
    floors = max(1, int(round((h - 0.6) / 4.3)))
    fh = (h - 0.6) / floors
    if fh < 3.0:
        floors = max(1, floors - 1); fh = (h - 0.6) / floors
    if fh < 2.9:
        return ops
    bay = 4.6 if not gold else 3.9
    nb = int((L - 1.6) // bay)
    if nb < 1:
        return ops
    sp = (L - 1.6) / nb
    door_every = 3 if nb >= 3 else 99
    for f in range(floors):
        y0 = ylo + 0.3 + f * fh
        for k in range(nb):
            uc = 0.8 + sp * (k + 0.5)
            if f == 0 and (k % door_every == 1 or (nb <= 2 and k == 0 and L > 6)):
                w, hh = (1.7, min(3.0, fh - 0.6))
                if gold:
                    w, hh = 2.4, min(3.4, fh - 0.4)
                ops.append({'ring': arch_ring(uc - w / 2, uc + w / 2, y0, y0 + hh, w / 2 if gold else 0.35, 20),
                            'back': HOLZ, 'depth': 0.45, 'frame': 0.2, 'proud': 0.05, 'door': True, 'reveal': SANDSTEIN})
            else:
                w, hh = (1.2, min(1.95, fh - 1.4))
                if gold:
                    w, hh = 1.5, min(2.4, fh - 1.1)
                if hh < 0.8:
                    continue
                yb = y0 + 0.95
                ops.append({'ring': arch_ring(uc - w / 2, uc + w / 2, yb, yb + hh, w / 2 if gold else 0.22, 16),
                            'back': GLAS, 'depth': 0.32, 'frame': 0.17, 'proud': 0.05, 'sill': True})
    return ops


def fits(op, us, ys, T, margin=0.25):
    r = op['ring']
    ul, ur = r[:, 0].min(), r[:, 0].max()
    yb = np.interp([ul - 0.3, (ul + ur) / 2, ur + 0.3], us, ys).max() + BURY
    return r[:, 1].min() - op.get('frame', 0) > yb + (0.02 if op.get('door') else margin) and r[:, 1].max() + op.get('frame', 0) < T - 0.35


def miter_offsets(ring, dist, flags=None):
    """Nach innen versetzte Punkte je Ecke (Gehrung) für einen Ring gegen den Uhrzeigersinn (außen rechts)."""
    n = len(ring); out = np.zeros_like(ring)
    for i in range(n):
        a, p, b = ring[i - 1], ring[i], ring[(i + 1) % n]
        d0 = p - a; d0 /= max(np.linalg.norm(d0), 1e-9)
        d1 = b - p; d1 /= max(np.linalg.norm(d1), 1e-9)
        n0 = np.array([-d0[1], d0[0]]); n1 = np.array([-d1[1], d1[0]])   # innen = links
        bis = n0 + n1
        if np.linalg.norm(bis) < 1e-6:
            out[i] = p + n1 * dist; continue
        bis /= np.linalg.norm(bis)
        s = dist / max(bis @ n1, 0.3)
        out[i] = p + bis * s
    return out


def build_body(mb, b, geo, lod, rng):
    """Ein Baukörper in Detailstufe lod in den Mesh-Baukasten mb."""
    r = b.ring(); n = len(r)
    flat = b.roof in ('flat', 'earth')
    stone_mat = PUTZ if b.colour == 'gold' else MAUER
    u_acc = 0.0
    parapet = [False] * n
    for i, e in enumerate(b.edges):
        if e is None:
            continue
        parapet[i] = flat and e['kind'] in ('aussen', 'hof', 'niedrig') and e['drop'] > 1.5
    for i, e in enumerate(b.edges):
        if e is None:
            continue
        A, B, n2, L = e['A'], e['B'], e['n2'], e['L']
        kind = e['kind']
        batter = 0.07 if kind == 'aussen' else 0.0
        face = Face(A, B, n2, b.T, batter)
        us, ys = ground_line(geo, A, B, n2)
        if b.base is not None:
            ys = np.maximum(ys, b.base - 0.05)
        mat = MAUER if kind in ('aussen', 'niedrig', 'innen') else stone_mat
        top = b.T + (PARAPET_H if parapet[i] else 0.0)
        ops = []
        if lod <= 1 and kind in ('hof', 'aussen') and L > 3.5:
            gold = b.colour == 'gold' and kind == 'hof'
            ylo = float(np.max(ys)) + BURY
            ops = [o for o in window_layout(L, ylo, b.T, kind, gold, rng) if fits(o, us, ys, b.T)]
            ops += [g for g in b.gates if g['edge'] == i]
        # Türen auf das Gelände davor setzen (am Hang nicht in der Luft)
        ok = []
        for o in ops:
            if o.get('door') and not o.get('gate'):
                r = o['ring']; uc = (r[:, 0].min() + r[:, 0].max()) / 2
                gl = float(np.interp(uc, us, ys)) + BURY + 0.12
                dy = gl - r[:, 1].min()
                if dy > 0.0 or dy < -1.2:
                    continue
                o = dict(o); o['ring'] = r + np.array([0.0, dy])
                if o['ring'][:, 1].max() + o.get('frame', 0) > b.T - 0.4:
                    continue
            ok.append(o)
        ops = ok
        bottom = list(zip(us, ys))
        wall(mb, face, bottom, top, ops, mat, u_acc, lod)
        # Gesims
        if lod <= 1 and kind != 'innen' and b.T - float(np.max(ys)) > 4.0:
            cy = b.T - CORNICE[0]
            panel(mb, face, 0.0, L, cy, cy + CORNICE[1], CORNICE[2], SANDSTEIN if kind == 'hof' else MAUER, u_acc, sides=False)
            # Ober- und Unterseite des Gesimses
            for yy, nn in ((cy + CORNICE[1], np.array([0, 1.0, 0])), (cy, np.array([0, -1.0, 0]))):
                P = np.array([face.P(0, yy), face.P(L, yy), face.P(L, yy, CORNICE[2]), face.P(0, yy, CORNICE[2])])
                mb.quad(SANDSTEIN if kind == 'hof' else MAUER, *P, uv=[(u_acc, 0), (u_acc + L, 0), (u_acc + L, 0.2), (u_acc, 0.2)], n=nn)
        # Lisenen an den Ecken der Hoffassaden (roter Sandstein, Foto Ravelin Innenseite)
        if lod == 0 and kind == 'hof' and L > 6 and b.T - float(np.max(ys)) > 4.5:
            ytop = b.T - CORNICE[0] - 0.02
            ybot = float(np.min(ys)) + BURY - 0.3
            for (u0, u1) in ((0.0, 0.55), (L - 0.55, L)):
                panel(mb, face, u0, u1, ybot, ytop, 0.06, SANDSTEIN, u_acc)
        u_acc += L
    # Brüstungen
    if any(parapet):
        inner = miter_offsets(r, PARAPET_T)
        y0, y1 = b.T, b.T + PARAPET_H
        for i in range(n):
            if not parapet[i]:
                continue
            j = (i + 1) % n
            a_o, b_o, a_i, b_i = r[i], r[j], inner[i], inner[j]
            # ohne Nachbarbrüstung: gerade Stirn
            e = b.edges[i]
            if not parapet[i - 1]:
                a_i = a_o - e['n2'] * PARAPET_T
            if not parapet[j]:
                b_i = b_o - e['n2'] * PARAPET_T
            mb.quad(MAUER, v3(b_i, y0), v3(a_i, y0), v3(a_i, y1), v3(b_i, y1), n=np.array([-e['n2'][0], 0, -e['n2'][1]]),
                    uv=[(0, y0), (e['L'], y0), (e['L'], y1), (0, y1)])
            # Abdeckung (Sandstein), leicht überstehend
            ov = 0.06
            ao = a_o + e['n2'] * ov; bo = b_o + e['n2'] * ov
            ai = a_i - e['n2'] * ov; bi = b_i - e['n2'] * ov
            yc = y1 + 0.12
            top = [v3(ao, yc), v3(bo, yc), v3(bi, yc + 0.02), v3(ai, yc + 0.02)]
            mb.quad(BETON if b.colour != 'gold' else SANDSTEIN, *top, n=np.array([0, 1.0, 0]),
                    uv=[(ao[0], ao[1]), (bo[0], bo[1]), (bi[0], bi[1]), (ai[0], ai[1])])
            for (p, q, nn) in ((ao, bo, e['n2']), (bi, ai, -e['n2'])):
                mb.quad(BETON if b.colour != 'gold' else SANDSTEIN, v3(p, y1), v3(q, y1), v3(q, yc), v3(p, yc),
                        n=np.array([nn[0], 0, nn[1]]))
            if lod <= 1:
                mb.quad(BETON if b.colour != 'gold' else SANDSTEIN, v3(ao, y1), v3(bo, y1), v3(bi, y1), v3(ai, y1), n=np.array([0, -1.0, 0]))
            for (p_o, p_i, ok, sgn) in ((ao, ai, parapet[i - 1], -1), (bo, bi, parapet[j], 1)):
                if not ok:
                    dd = (b_o - a_o) / e['L'] * sgn
                    mb.quad(MAUER, v3(p_o, y0), v3(p_i, y0), v3(p_i, yc), v3(p_o, yc), n=np.array([dd[0], 0, dd[1]]))
    roof(mb, b, lod)


def roof(mb, b, lod):
    r = b.ring(); T = b.T
    if b.roof in ('flat', 'earth'):
        mb.poly(b.top_mat, [v3(p, T) for p in r], n=np.array([0, 1.0, 0]), uvf=lambda P: P[:, [0, 2]])
        return
    rh = max(0.8, b.roofh)
    if b.roof in ('gabled', 'hipped', 'pyramidal', 'gambrel') and b.poly.area / b.poly.minimum_rotated_rectangle.area > 0.9:
        rect = np.array(b.poly.minimum_rotated_rectangle.exterior.coords)[:-1]
        e0 = rect[1] - rect[0]; e1 = rect[2] - rect[1]
        if np.linalg.norm(e0) < np.linalg.norm(e1):
            rect = np.roll(rect, -1, 0); e0, e1 = e1, -e0
        Lx = np.linalg.norm(e0); W = np.linalg.norm(e1)
        ax = e0 / Lx
        c = rect.mean(0)
        ov = 0.35   # Dachüberstand
        eav = [c - ax * (Lx / 2 + ov) - (e1 / W) * (W / 2 + ov), c + ax * (Lx / 2 + ov) - (e1 / W) * (W / 2 + ov),
               c + ax * (Lx / 2 + ov) + (e1 / W) * (W / 2 + ov), c - ax * (Lx / 2 + ov) + (e1 / W) * (W / 2 + ov)]
        rh = min(rh, W * 0.6) if b.roof != 'pyramidal' else rh
        inset = 0.0 if b.roof in ('gabled', 'gambrel') else (W / 2 + ov if b.roof == 'hipped' else Lx / 2 + ov)
        inset = min(inset, Lx / 2 + ov - 0.01)
        r0 = c - ax * (Lx / 2 + ov - inset); r1 = c + ax * (Lx / 2 + ov - inset)
        yr = T + rh; ye = T - 0.1
        E = [v3(p, ye) for p in eav]; R0 = v3(r0, yr); R1 = v3(r1, yr)
        mat = b.top_mat
        # zwei Dachflächen (Trapeze), zwei Walmflächen oder Giebel
        quad_up(mb, mat, E[0], E[1], R1, R0)
        quad_up(mb, mat, E[2], E[3], R0, R1)
        if inset > 0.02:
            _tri(mb, mat, E[1], E[2], R1)
            _tri(mb, mat, E[3], E[0], R0)
        else:
            # Giebelwände bis zum Dach (Mauerwerk), auf der Wandflucht
            for (pa, pb, rr) in ((rect[1], rect[2], r1), (rect[3], rect[0], r0)):
                G = [v3(pa, T), v3(pb, T), v3((pa + pb) / 2, T + rh * (W / 2) / (W / 2 + ov))]
                _tri(mb, MAUER if b.colour != 'gold' else PUTZ, *G, outward=np.array([*(rr - c), ])[[0, 1]])
        # Traufkasten unten
        mb.poly(BETON, [E[3], E[2], E[1], E[0]], n=np.array([0, -1.0, 0]), uvf=lambda P: P[:, [0, 2]])
        if lod == 0 and b.top_mat == SCHIEFER:
            chimneys(mb, c, ax, e1 / W, Lx, W, T, rh, ov)
        return
    # Mansard/Erdabdeckung: geneigter Rand bis zur eingerückten Deckfläche
    d = min(max(rh * 1.4, 1.2), 3.0)
    if b.poly.buffer(-d).area < 0.25 * b.poly.area:
        mb.poly(b.top_mat, [v3(p, T) for p in r], n=np.array([0, 1.0, 0]), uvf=lambda P: P[:, [0, 2]])
        return
    inner = miter_offsets(r, d)
    yt = T + rh
    n = len(r)
    for i in range(n):
        j = (i + 1) % n
        P = [v3(r[i], T), v3(r[j], T), v3(inner[j], yt), v3(inner[i], yt)]
        nn = np.cross(P[1] - P[0], P[3] - P[0])
        if nn[1] < 0:
            nn = -nn
        mb.quad(b.top_mat, *P, n=nn / np.linalg.norm(nn), uv=[(p[0], p[2]) for p in P])
    mb.poly(b.top_mat, [v3(p, yt) for p in inner], n=np.array([0, 1.0, 0]), uvf=lambda P: P[:, [0, 2]])


def quad_up(mb, mat, a, b, c, d):
    """Viereck mit der Vorderseite nach oben (Dachfläche), uv in Metern längs der Traufe und der Neigung."""
    P = np.array([a, b, c, d], float)
    n = np.cross(P[1] - P[0], P[3] - P[0])
    if n[1] < 0:
        n = -n
    n /= max(np.linalg.norm(n), 1e-12)
    ax = P[1] - P[0]; ax /= max(np.linalg.norm(ax), 1e-12)
    up = np.cross(n, ax)
    uv = [((p - P[0]) @ ax, (p - P[0]) @ up) for p in P]
    mb.quad(mat, *P, n=n, uv=uv)


def _tri(mb, mat, a, b, c, outward=None):
    P = np.array([a, b, c]); n = np.cross(P[1] - P[0], P[2] - P[0])
    if outward is None:
        if n[1] < 0:
            n = -n
    else:
        o = np.array([outward[0], 0, outward[1]])
        if n @ o < 0:
            n = -n
    n /= max(np.linalg.norm(n), 1e-12)
    I = np.array([[0, 1, 2]]); orient(P, I, n)
    mb.add(mat, P, [n] * 3, [(p[0] + p[2], p[1]) for p in P], I)


def box_mesh(mb, mat, c, hx, hy, hz, rot=None, bottom=True):
    """Quader um c (Halbmaße), rot: 2D-Richtung der x-Achse."""
    ax = np.array([1.0, 0, 0]) if rot is None else np.array([rot[0], 0, rot[1]])
    az = np.array([-ax[2], 0, ax[0]])
    ay = np.array([0, 1.0, 0])
    c = np.asarray(c, float)
    for (n, u, v, hu, hv, hn) in ((ax, az, ay, hz, hy, hx), (-ax, az, ay, hz, hy, hx), (az, ax, ay, hx, hy, hz),
                                  (-az, ax, ay, hx, hy, hz), (ay, ax, az, hx, hz, hy), (-ay, ax, az, hx, hz, hy)):
        if not bottom and n[1] < -0.5:
            continue
        o = c + n * hn
        P = [o - u * hu - v * hv, o + u * hu - v * hv, o + u * hu + v * hv, o - u * hu + v * hv]
        mb.quad(mat, *P, n=n, uv=[(0, 0), (2 * hu, 0), (2 * hu, 2 * hv), (0, 2 * hv)])


def chimneys(mb, c, ax, ay, Lx, W, T, rh, ov):
    for s in (-0.28, 0.3):
        p = c + ax * (Lx * s) + ay * (W * 0.12)
        ytop = T + rh + 1.1
        box_mesh(mb, MAUER, (p[0], (T + ytop) / 2, p[1]), 0.32, (ytop - T) / 2, 0.42, rot=ax)
        box_mesh(mb, SANDSTEIN, (p[0], ytop + 0.06, p[1]), 0.4, 0.06, 0.5, rot=ax)


# ====================================================================== Tore
def gate_portal(mb, face, g, uv0, lod):
    """Torbogen: Rundbogen mit Sandsteingewände, Durchfahrt als dunkle Tiefe (Foto Grabentor/Felsentor)."""
    ring = ring_ccw(np.asarray(g['ring'], float))
    o = dict(g)
    o['frame'] = 0.45; o['proud'] = 0.1; o['back'] = DUNKEL; o['reveal'] = MAUER
    opening(mb, face, o, uv0, lod)
    if lod == 0:
        # Schlussstein
        uc = (ring[:, 0].min() + ring[:, 0].max()) / 2; yt = ring[:, 1].max()
        panel(mb, face, uc - 0.3, uc + 0.3, yt - 0.05, yt + 0.55, 0.16, SANDSTEIN, uv0)


# ====================================================================== freistehende Mauern (OSM)
def free_wall(mb, geo, line, height, thick, lod, retaining, coping=True):
    """Mauer längs einer Linie: Stützmauer (Krone auf der hohen Seite, Front zur tiefen) oder freistehend."""
    pts = np.array(line.coords)
    if len(pts) < 2:
        return 0
    segs = 0
    for k in range(len(pts) - 1):
        A, B = pts[k], pts[k + 1]
        L = np.linalg.norm(B - A)
        if L < 0.3:
            continue
        d = (B - A) / L; n2 = np.array([d[1], -d[0]])
        # tiefe Seite bestimmen
        mids = A[None] + np.linspace(0.2, 0.8, 4)[:, None] * (B - A)[None]
        gl = geo.ground(mids[:, 0] + 2.5 * n2[0], mids[:, 1] + 2.5 * n2[1]).mean()
        gr = geo.ground(mids[:, 0] - 2.5 * n2[0], mids[:, 1] - 2.5 * n2[1]).mean()
        if gr < gl:
            A, B = B, A; d = -d; n2 = -n2; gl, gr = gr, gl
        us = np.linspace(0, L, max(2, int(math.ceil(L / 2)) + 1))
        P2 = A[None] + us[:, None] * d[None]
        g_lo = np.minimum(geo.ground(P2[:, 0] + 1.2 * n2[0], P2[:, 1] + 1.2 * n2[1]), geo.ground(P2[:, 0], P2[:, 1]))
        g_hi = np.maximum(geo.ground(P2[:, 0] - 1.5 * n2[0], P2[:, 1] - 1.5 * n2[1]), geo.ground(P2[:, 0], P2[:, 1]))
        step = float(np.median(g_hi - g_lo))
        if retaining and step > 0.6:
            crest = g_hi + (height if height else 0.9)
        else:
            crest = g_lo + (height if height else 1.2)
        # Krone glatt (gleitender Mittelwert), mindestens 0,4 m über dem tiefen Gelände
        crest = np.maximum(np.convolve(np.pad(crest, 1, mode='edge'), np.ones(3) / 3, mode='valid'), g_lo + 0.4)
        t = thick
        face = Face(A, B, n2, float(crest.max()), 0.04 if retaining and step > 3 else 0.0)
        bottom = list(zip(us, g_lo - BURY))
        top = list(zip(us[::-1], crest[::-1]))
        wall(mb, face, bottom, top, [], MAUER, 0.0, lod)
        bb = list(zip(us, (g_hi - BURY if retaining else g_lo - BURY)[::-1]))
        tt = list(zip(us[::-1], crest))
        # Rückseite um t versetzt
        Bk = Face(B - n2 * t, A - n2 * t, -n2, float(crest.max()))
        wall(mb, Bk, bb, tt, [], MAUER, 0.0, lod)
        # Krone (Abdeckung)
        for q in range(len(us) - 1):
            pa = P2[q]; pb = P2[q + 1]
            ya, yb = crest[q], crest[q + 1]
            ov = 0.05 if coping else 0.0
            P = [v3(pa + n2 * ov, ya), v3(pb + n2 * ov, yb), v3(pb - n2 * (t + ov), yb), v3(pa - n2 * (t + ov), ya)]
            mb.quad(BETON if coping else MAUER, *P, n=np.array([0, 1.0, 0]), uv=[(p[0], p[2]) for p in P])
        for (p, sgn) in ((P2[0], -1), (P2[-1], 1)):
            y0 = min(g_lo[0], g_lo[-1]) - BURY; y1 = crest[0] if sgn < 0 else crest[-1]
            mb.quad(MAUER, v3(p, y0), v3(p - n2 * t, y0), v3(p - n2 * t, y1), v3(p, y1), n=np.array([d[0] * sgn, 0, d[1] * sgn]))
        segs += 1
    return segs
