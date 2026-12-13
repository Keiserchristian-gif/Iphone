"""Geometrie-Helfer fuer die Schiffe auf Rhein und Mosel (Blender-Python, bpy 5.x), alles in Metern.

Modellachsen: X nach Steuerbord (rechts in Fahrtrichtung), Y nach vorn (Bug), Z nach oben.
Ursprung: Mitte der Schiffslaenge auf der Konstruktionswasserlinie (Z = 0 ist die Wasseroberflaeche).
Ein Teil (Part) sammelt Stuecke je Material und wird erst am Ende zu einem Blender-Objekt; so bleiben alle Flaechen
eines Materials zusammen (ein Materialslot je Material, in Unity ein Submesh), und die Normalen jedes Stuecks werden
nach einer Hinweisrichtung (nach aussen) gedreht.
Abgeleitet aus tools/seilbahn/sblib.py (gleiche Arbeitsweise), erweitert um Rumpf, Prismen, Fensterbaender,
Relinge und Schrift.
"""
import math

import bmesh
import bpy
import numpy as np

TAU = 2.0 * math.pi
DETAIL = 0          # Detailstufe des gerade gebauten Teils (0 nah .. 2 fern), setzt export_unity.build


# ------------------------------------------------------------------ Sammeln von Geometrie

class Part:
    """Geometrie eines Bauteils nach Material: mat -> [Punktlisten, Flaechen, Info]."""

    def __init__(self, name):
        self.name = name
        self.groups = {}

    def add(self, mat, verts, faces):
        v = np.asarray(verts, dtype=np.float64).reshape(-1, 3)
        g = self.groups.setdefault(mat, [[], [], []])
        base = sum(len(a) for a in g[0])
        g[0].append(v)
        g[1].extend([tuple(int(i) + base for i in f) for f in faces])

    def extend(self, other):
        for mat, (vs, fs, _) in other.groups.items():
            g = self.groups.setdefault(mat, [[], [], []])
            base = sum(len(a) for a in g[0])
            g[0].extend(vs)
            g[1].extend([tuple(i + base for i in f) for f in fs])

    def tris(self):
        return sum(sum(len(f) - 2 for f in g[1]) for g in self.groups.values())

    def transformed(self, M, name=None):
        """Kopie mit 4x4-Matrix M auf allen Punkten (Spiegelungen drehen die Flaechen um)."""
        M = np.asarray(M, dtype=np.float64)
        out = Part(name or self.name)
        flip = np.linalg.det(M[:3, :3]) < 0
        for mat, (vs, fs, _) in self.groups.items():
            V = np.vstack(vs) if vs else np.zeros((0, 3))
            V = V @ M[:3, :3].T + M[:3, 3]
            F = [tuple(reversed(f)) for f in fs] if flip else list(fs)
            out.add(mat, V, F)
        return out


def face_normal(p):
    n = np.cross(p[1] - p[0], p[2] - p[0])
    if len(p) == 4:
        n = n + np.cross(p[2] - p[0], p[3] - p[0])
    return n


def orient(verts, faces, hint):
    """Dreht alle Flaechen so, dass ihre Normalen mehrheitlich zu hint(punkt) zeigen."""
    v = np.asarray(verts, dtype=np.float64).reshape(-1, 3)
    score = 0.0
    for f in faces:
        p = v[list(f)]
        c = p.mean(axis=0)
        h = hint(c) if callable(hint) else np.asarray(hint, dtype=np.float64)
        score += float(np.dot(face_normal(p), h))
    if score < 0.0:
        faces = [tuple(reversed(f)) for f in faces]
    return faces


def orient_each(v, faces, c):
    out = []
    for f in faces:
        p = v[list(f)]
        out.append(f if np.dot(face_normal(p), p.mean(axis=0) - c) >= 0 else tuple(reversed(f)))
    return out


def grid_faces(ni, nj, closed_i=False, closed_j=False):
    faces = []
    for i in range(ni if closed_i else ni - 1):
        for j in range(nj if closed_j else nj - 1):
            a = i * nj + j
            b = ((i + 1) % ni) * nj + j
            c = ((i + 1) % ni) * nj + (j + 1) % nj
            d = i * nj + (j + 1) % nj
            faces.append((a, b, c, d))
    return faces


def add_grid(part, mat, P, hint=None, closed_i=False, closed_j=False):
    """Vierecksgitter P[i][j]; ohne hint bleibt die Orientierung di x dj."""
    P = np.asarray(P, dtype=np.float64)
    ni, nj = P.shape[0], P.shape[1]
    faces = grid_faces(ni, nj, closed_i, closed_j)
    if hint is not None:
        faces = orient(P.reshape(-1, 3), faces, hint)
    part.add(mat, P.reshape(-1, 3), faces)


def quad(part, mat, a, b, c, d, hint=None):
    v = np.array([a, b, c, d], dtype=np.float64)
    f = [(0, 1, 2, 3)]
    if hint is not None:
        f = orient(v, f, hint)
    part.add(mat, v, f)


def cap_fan(part, mat, ring, hint, center=None):
    ring = np.asarray(ring, dtype=np.float64)
    c = ring.mean(axis=0) if center is None else np.asarray(center, dtype=np.float64)
    verts = np.vstack([c[None, :], ring])
    n = len(ring)
    faces = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]
    part.add(mat, verts, orient(verts, faces, hint))


def cap_poly(part, mat, ring, hint):
    """Ebenes Vieleck (auch nicht konvex) als Dreiecke (Ohrenschneiden in der Ebene des Rings)."""
    ring = np.asarray(ring, dtype=np.float64)
    n = len(ring)
    nrm = np.zeros(3)
    for k in range(n):
        nrm += np.cross(ring[k], ring[(k + 1) % n])
    nrm /= np.linalg.norm(nrm) + 1e-12
    e1 = ring[1] - ring[0]
    e1 -= nrm * np.dot(e1, nrm)
    e1 /= np.linalg.norm(e1) + 1e-12
    e2 = np.cross(nrm, e1)
    p2 = np.stack([ring @ e1, ring @ e2], axis=1)
    idx = list(range(n))
    tris = []

    def area(a, b, c):
        return (p2[b, 0] - p2[a, 0]) * (p2[c, 1] - p2[a, 1]) - (p2[c, 0] - p2[a, 0]) * (p2[b, 1] - p2[a, 1])
    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        m = len(idx)
        for k in range(m):
            a, b, c = idx[(k - 1) % m], idx[k], idx[(k + 1) % m]
            if area(a, b, c) <= 1e-12:
                continue
            ok = True
            for q in idx:
                if q in (a, b, c):
                    continue
                if area(a, b, q) >= 0 and area(b, c, q) >= 0 and area(c, a, q) >= 0:
                    ok = False
                    break
            if ok:
                tris.append((a, b, c))
                idx.pop(k)
                break
        else:
            break
    if len(idx) == 3:
        tris.append(tuple(idx))
    part.add(mat, ring, orient(ring, tris, hint))


# ------------------------------------------------------------------ 2D-Umrisse

def rrect2(w, h, r, n=4):
    """Rechteck w x h (Mitte 0) mit Eckradius r, gegen den Uhrzeigersinn."""
    r = max(0.0, min(r, 0.5 * w - 1e-4, 0.5 * h - 1e-4))
    if r <= 1e-4:
        return np.array([(w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2), (-w / 2, -h / 2)])
    pts = []
    for cx, cy, a0 in ((w / 2 - r, -h / 2 + r, -90.0), (w / 2 - r, h / 2 - r, 0.0),
                       (-w / 2 + r, h / 2 - r, 90.0), (-w / 2 + r, -h / 2 + r, 180.0)):
        for k in range(n + 1):
            a = math.radians(a0 + 90.0 * k / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return np.array(pts)


def circle2(r, n, a0=0.0):
    a = np.linspace(0.0, TAU, n, endpoint=False) + a0
    return np.stack([r * np.cos(a), r * np.sin(a)], axis=1)


def outline_ship(w, y0, y1, bow_len, stern_r=0.5, n=10, bow_pow=2.0):
    """Grundriss eines Aufbaus: hinten gerade mit runden Ecken, vorn ein Bogen ueber bow_len (Ellipse/Spitzbogen),
    gegen den Uhrzeigersinn, Start hinten rechts."""
    hw = w / 2
    pts = []
    r = min(stern_r, hw * 0.9, (y1 - y0) * 0.3)
    for k in range(n // 2 + 1):           # hinten rechts: Viertelkreis
        a = math.radians(-90 + 90 * k / (n // 2))
        pts.append((hw - r + r * math.cos(a), y0 + r + r * math.sin(a)))
    yb = y1 - bow_len
    for k in range(n + 1):                # vorn: Bogen rechts -> Mitte -> links
        t = k / n
        a = t * math.pi
        x = hw * math.cos(a)
        s = math.sin(a)
        y = yb + bow_len * (s ** (1.0 / bow_pow) if bow_pow != 1.0 else s)
        pts.append((x, y))
    for k in range(n // 2 + 1):           # hinten links
        a = math.radians(180 + 90 * k / (n // 2))
        pts.append((-hw + r + r * math.cos(a), y0 + r + r * math.sin(a)))
    out = [pts[0]]
    for p in pts[1:]:
        if math.hypot(p[0] - out[-1][0], p[1] - out[-1][1]) > 1e-4:
            out.append(p)
    if math.hypot(out[0][0] - out[-1][0], out[0][1] - out[-1][1]) < 1e-4:
        out.pop()
    return np.array(out)


def offset2(poly, d):
    """Parallelumriss (d > 0 nach aussen) eines gegen den Uhrzeigersinn laufenden geschlossenen Umrisses."""
    P = np.asarray(poly, dtype=np.float64)
    n = len(P)
    out = []
    for k in range(n):
        a, b, c = P[(k - 1) % n], P[k], P[(k + 1) % n]
        t1 = b - a
        t1 /= np.linalg.norm(t1) + 1e-12
        t2 = c - b
        t2 /= np.linalg.norm(t2) + 1e-12
        n1 = np.array([t1[1], -t1[0]])
        n2 = np.array([t2[1], -t2[0]])
        m = n1 + n2
        m /= np.linalg.norm(m) + 1e-12
        s = 1.0 / max(0.3, np.dot(m, n1))
        out.append(b + m * d * s)
    return np.array(out)


def resample_closed(poly, step):
    """Punkte entlang eines geschlossenen Umrisses mit hoechstens step Abstand (Ecken bleiben erhalten)."""
    P = np.asarray(poly, dtype=np.float64)
    out = []
    n = len(P)
    for k in range(n):
        a, b = P[k], P[(k + 1) % n]
        m = max(1, int(math.ceil(np.linalg.norm(b - a) / step)))
        for i in range(m):
            out.append(a + (b - a) * i / m)
    return np.array(out)


def arclen(poly, closed=True):
    P = np.asarray(poly, dtype=np.float64)
    Q = np.vstack([P, P[:1]]) if closed else P
    seg = np.linalg.norm(np.diff(Q, axis=0), axis=1)
    return np.concatenate([[0.0], np.cumsum(seg)])


def at_len(poly, s, closed=True):
    """Punkt und Tangente bei Bogenlaenge s."""
    P = np.asarray(poly, dtype=np.float64)
    Q = np.vstack([P, P[:1]]) if closed else P
    cum = arclen(P, closed)
    s = s % cum[-1] if closed else min(max(s, 0.0), cum[-1])
    k = int(np.searchsorted(cum, s, side='right') - 1)
    k = min(max(k, 0), len(Q) - 2)
    f = (s - cum[k]) / max(1e-9, cum[k + 1] - cum[k])
    p = Q[k] + (Q[k + 1] - Q[k]) * f
    t = Q[k + 1] - Q[k]
    t = t / (np.linalg.norm(t) + 1e-12)
    return p, t


def sub_path(poly, s0, s1, step, closed=True):
    """Punkte des Umrisses von Bogenlaenge s0 bis s1 (Ecken eingeschlossen), Abstand hoechstens step."""
    P = np.asarray(poly, dtype=np.float64)
    cum = arclen(P, closed)
    pts = [at_len(P, s0, closed)[0]]
    for k in range(len(cum) - 1):
        if s0 < cum[k] < s1:
            pts.append((np.vstack([P, P[:1]]) if closed else P)[k])
    pts.append(at_len(P, s1, closed)[0])
    out = [pts[0]]
    for a, b in zip(pts[:-1], pts[1:]):
        m = max(1, int(math.ceil(np.linalg.norm(b - a) / step)))
        for i in range(1, m + 1):
            out.append(a + (b - a) * i / m)
    return np.array(out)


# ------------------------------------------------------------------ Koerper

def prism(part, mat, outline, z0, z1, top=True, bottom=False, top_mat=None, shift_top=(0.0, 0.0), inset_top=0.0,
          inward=False):
    """Senkrechter Koerper ueber einem geschlossenen Umriss (gegen den Uhrzeigersinn); shift_top neigt ihn (Schornstein)."""
    O = np.asarray(outline, dtype=np.float64)
    n = len(O)
    Ot = offset2(O, -inset_top) if inset_top else O
    lo = np.column_stack([O, np.full(n, z0)])
    hi = np.column_stack([Ot + np.asarray(shift_top), np.full(n, z1)])
    G = np.stack([lo, hi], axis=1)          # i entlang Umriss, j = unten/oben
    c = np.array([O[:, 0].mean(), O[:, 1].mean()])

    sg = -1.0 if inward else 1.0

    def hint(p):
        return sg * np.array([p[0] - c[0], p[1] - c[1], 0.0])
    add_grid(part, mat, G, hint, closed_i=True)
    if top:
        cap_poly(part, top_mat or mat, hi, (0, 0, 1))
    if bottom:
        cap_poly(part, mat, lo, (0, 0, -1))


def rounded_slab(part, mat, outline, z0, z1, r=None):
    """Platte (Dach, Deck) mit gerundeter Aussenkante: Umriss oben und unten, dazwischen ein Halbrund."""
    O = np.asarray(outline, dtype=np.float64)
    t = z1 - z0
    r = t / 2 if r is None else r
    rows = []
    m = 4
    for k in range(m + 1):
        a = -math.pi / 2 + math.pi * k / m
        off = r * math.cos(a) - r
        z = (z0 + z1) / 2 + (t / 2) * math.sin(a)
        rows.append(np.column_stack([offset2(O, off) if abs(off) > 1e-6 else O, np.full(len(O), z)]))
    G = np.stack(rows, axis=1)
    c = np.array([O[:, 0].mean(), O[:, 1].mean(), (z0 + z1) / 2])
    add_grid(part, mat, G, lambda p: p - c, closed_i=True)
    cap_poly(part, mat, rows[-1], (0, 0, 1))
    cap_poly(part, mat, rows[0], (0, 0, -1))


def frames(path, up=(0.0, 0.0, 1.0)):
    P = np.asarray(path, dtype=np.float64)
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None] + 1e-12
    up = np.asarray(up, dtype=np.float64)
    S, N = [], []
    for t in T:
        u = up if abs(np.dot(t, up)) < 0.95 else np.array([1.0, 0.0, 0.0])
        s = np.cross(t, u)
        s /= np.linalg.norm(s)
        S.append(s)
        N.append(np.cross(s, t))
    return T, np.array(S), np.array(N)


def sweep(part, mat, path, profile, up=(0.0, 0.0, 1.0), caps=True, closed=False):
    P = np.asarray(path, dtype=np.float64)
    T, S, N = frames(P, up)
    prof = np.asarray(profile, dtype=np.float64)
    G = np.array([P[i] + np.outer(prof[:, 0], S[i]) + np.outer(prof[:, 1], N[i]) for i in range(len(P))])
    centre = P.copy()

    def hint(c):
        k = int(np.argmin(np.linalg.norm(centre - c, axis=1)))
        return c - centre[k]
    add_grid(part, mat, G, hint, closed_i=closed, closed_j=True)
    if caps and not closed:
        cap_fan(part, mat, G[0], -T[0], P[0])
        cap_fan(part, mat, G[-1], T[-1], P[-1])


def tube(part, mat, path, r, n=12, caps=True, closed=False, up=(0.0, 0.0, 1.0)):
    P = np.asarray(path, dtype=np.float64)
    if len(P) < 2 or np.linalg.norm(P[-1] - P[0]) < 1e-6 and not closed:
        return
    sweep(part, mat, P, circle2(r, n), up=up, caps=caps, closed=closed)


def cyl(part, mat, a, b, r, n=12, caps=True):
    a = np.asarray(a, dtype=np.float64)
    b = np.asarray(b, dtype=np.float64)
    d = b - a
    up = (0, 0, 1) if abs(d[2]) < 0.9 * np.linalg.norm(d) else (1, 0, 0)
    tube(part, mat, np.array([a, b]), r, n, caps, up=up)


def lathe(part, mat, prof_rz, n, axis_o=(0, 0, 0), axis_d=(0, 0, 1), ref=(1, 0, 0), a0=0.0, a1=TAU):
    o = np.asarray(axis_o, dtype=np.float64)
    d = np.asarray(axis_d, dtype=np.float64)
    d /= np.linalg.norm(d)
    e1 = np.asarray(ref, dtype=np.float64)
    e1 = e1 - d * np.dot(e1, d)
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(d, e1)
    full = abs(a1 - a0 - TAU) < 1e-6
    angles = np.linspace(a0, a1, n, endpoint=not full)
    G = np.array([[o + d * z + r * (math.cos(t) * e1 + math.sin(t) * e2) for (r, z) in prof_rz] for t in angles])

    def hint(c):
        q = c - o
        return q - d * np.dot(q, d)
    add_grid(part, mat, G, hint, closed_i=full)


def box(part, mat, center, size, rot=None, bev=0.0, seg=2):
    """Quader, mit bev > 0 gerundete Kanten."""
    c = np.asarray(center, dtype=np.float64)
    hx, hy, hz = 0.5 * np.asarray(size, dtype=np.float64)
    R = np.eye(3) if rot is None else np.asarray(rot, dtype=np.float64)
    if bev <= 0.0:
        v = np.array([[sx * hx, sy * hy, sz * hz] for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)])
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        v = v @ R.T + c
        part.add(mat, v, orient_each(v, faces, c))
        return
    b = min(bev, hx * 0.98, hy * 0.98, hz * 0.98)
    half = np.array([hx, hy, hz])
    inner = half - b
    phi = np.linspace(0.0, math.pi / 2, seg + 1)
    lists = []
    for h in half:
        e = (h - b) + b * np.sin(phi)
        lists.append(np.unique(np.round(np.concatenate([-e, e]), 9)))
    verts, faces = [], []
    for axis in range(3):
        a1, a2 = [x for x in range(3) if x != axis]
        for sgn in (-1.0, 1.0):
            base = len(verts)
            L1, L2 = lists[a1], lists[a2]
            for x1 in L1:
                for x2 in L2:
                    p = np.zeros(3)
                    p[axis] = sgn * half[axis]
                    p[a1] = x1
                    p[a2] = x2
                    q = np.clip(p, -inner, inner)
                    dd = p - q
                    verts.append(q + dd / np.linalg.norm(dd) * b)
            n2 = len(L2)
            for i1 in range(len(L1) - 1):
                for i2 in range(n2 - 1):
                    faces.append((base + i1 * n2 + i2, base + (i1 + 1) * n2 + i2, base + (i1 + 1) * n2 + i2 + 1, base + i1 * n2 + i2 + 1))
    v = np.array(verts) @ R.T + c
    part.add(mat, v, orient_each(v, faces, c))


def rot_z(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.0]])


def rot_x(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[1.0, 0, 0], [0, c, -s], [0, s, c]])


def mat4(R=None, t=(0, 0, 0)):
    M = np.eye(4)
    if R is not None:
        M[:3, :3] = R
    M[:3, 3] = t
    return M


# ------------------------------------------------------------------ Fenster, Relinge, Kleinteile

def window_band(part, outline, s0, s1, z0, z1, pane, gap, glass_mats, frame_mat, rng, out=0.012, corner=0.08,
                step=0.5, frame_w=0.05, closed=True):
    """Fensterreihe auf einer senkrechten Wand ueber dem Umriss (Bogenlaenge s0..s1), buendig verklebt wie im
    Schiffbau: dunkler Rahmen (frame_w breit) als Band etwas vor der Wand, die Scheibe davor. Jede Scheibe bekommt
    zufaellig eines der Glasmaterialien (nachts unterschiedlich hell). Gebogene Wandstuecke werden fein unterteilt.
    pane = Scheibenbreite entlang der Wand; gap = Steg zwischen zwei Scheiben."""
    total = s1 - s0
    if total <= pane * 0.5:
        return
    k = max(1, int((total + gap) // (pane + gap)))
    pw = (total - gap * (k - 1)) / k
    O = np.asarray(outline, dtype=np.float64)
    for i in range(k):
        a = s0 + i * (pw + gap)
        b = a + pw
        mat = glass_mats[rng.integers(len(glass_mats))]
        _pane(part, O, a, b, z0, z1, out, mat, step, corner, closed)
        if frame_w > 0:
            _pane(part, O, a - frame_w, b + frame_w, z0 - frame_w, z1 + frame_w, out * 0.5, frame_mat, step, corner + frame_w, closed)


def _pane(part, O, a, b, z0, z1, out, mat, step, corner, closed=True):
    """Eine Scheibe (oder ihr Rahmen) mit gerundeten Ecken, der Wand entlang gebogen, um out vor die Wand gesetzt."""
    path = sub_path(O, a, b, step, closed)
    cum = arclen(path, closed=False)
    L = cum[-1]
    h = z1 - z0
    r = max(0.0, min(corner, 0.45 * L, 0.45 * h)) if DETAIL < 2 else 0.0
    nk = 4 if DETAIL == 0 else 2
    us = {0.0, L}
    for k in range(1, nk + 1):
        d = r * (1 - math.cos(0.5 * math.pi * k / nk))
        us.add(d)
        us.add(L - d)
    for c in cum:
        us.add(float(c))
    us = np.array(sorted(u for u in us if -1e-9 <= u <= L + 1e-9))
    keep = [0]
    for k in range(1, len(us)):
        if us[k] - us[keep[-1]] > 1e-4:
            keep.append(k)
    us = us[keep]
    cols = []
    for u in us:
        p, t = at_len(path, u, closed=False)
        nrm = np.array([t[1], -t[0]])
        cols.append((p + nrm * out, nrm))
    zs = [z0, z0 + r * (1 - math.cos(math.pi / 8)), z0 + r * (1 - math.cos(math.pi / 4)), z0 + r,
          z1 - r, z1 - r * (1 - math.cos(math.pi / 4)), z1 - r * (1 - math.cos(math.pi / 8)), z1]
    zs = sorted(set(round(z, 6) for z in zs))
    G = []
    for (p, nrm), u in zip(cols, us):
        du = min(u, L - u)
        col = []
        for z in zs:
            zz = z
            if r > 1e-6 and du < r:
                # in der Ecke: auf den Viertelkreis zusammenziehen
                q = r - math.sqrt(max(0.0, r * r - (r - du) ** 2))
                lo, hi = z0 + q, z1 - q
                zz = min(max(z, lo), hi)
            col.append((p[0], p[1], zz))
        G.append(col)
    G = np.array(G)
    mean_n = np.mean([c[1] for c in cols], axis=0)
    add_grid(part, mat, G, lambda p: np.array([mean_n[0], mean_n[1], 0.0]))


def railing(part, mat, path, height, spacing, lod, r_top=0.025, r_post=0.018, closed=False, mid=2, post_mat=None):
    """Reling entlang eines Pfades (Punkte in Deckhoehe): Pfosten im Abstand spacing, Handlauf oben, mid
    Zwischenstaebe. LOD 0: alles rund (12/8 Seiten), LOD 1: Handlauf und jeder zweite Pfosten (6 Seiten)."""
    P = np.asarray(path, dtype=np.float64)
    if lod >= 2:
        return
    nseg_top = 12 if lod == 0 else 6
    nseg_post = 8 if lod == 0 else 5
    top = P + np.array([0, 0, height])
    if closed:
        top = np.vstack([top, top[:1]])
    tube(part, mat, top, r_top, nseg_top, caps=not closed)
    if lod == 0:
        for k in range(mid):
            z = height * (k + 1) / (mid + 1)
            tube(part, mat, (np.vstack([P, P[:1]]) if closed else P) + np.array([0, 0, z]), r_post * 0.6, 6, caps=not closed)
    Q = np.vstack([P, P[:1]]) if closed else P
    cum = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))])
    L = cum[-1]
    m = max(1, int(round(L / (spacing * (1 if lod == 0 else 2)))))
    for i in range(m + (0 if closed else 1)):
        s = L * i / m
        k = int(np.searchsorted(cum, s, side='right') - 1)
        k = min(max(k, 0), len(Q) - 2)
        f = (s - cum[k]) / max(1e-9, cum[k + 1] - cum[k])
        p = Q[k] + (Q[k + 1] - Q[k]) * f
        cyl(part, post_mat or mat, p, p + np.array([0, 0, height]), r_post, nseg_post, caps=True)


def railing_runs(part, mat, path, height, spacing, lod, skip, **kw):
    """Geschlossene Reling mit Luecken: Punkte, fuer die skip(p) wahr ist, unterbrechen sie (Treppenzugang)."""
    P = np.asarray(path, dtype=np.float64)
    n = len(P)
    ok = [not skip(p) for p in P]
    if all(ok):
        railing(part, mat, P, height, spacing, lod, closed=True, **kw)
        return
    start = ok.index(False)
    runs, cur = [], []
    for k in range(1, n + 1):
        i = (start + k) % n
        if ok[i]:
            cur.append(P[i])
        elif cur:
            runs.append(cur)
            cur = []
    if cur:
        runs.append(cur)
    for r in runs:
        if len(r) >= 2:
            railing(part, mat, np.array(r), height, spacing, lod, **kw)


def stairs(part, p0, p1, width, lod, mat='DeckGrau', rail='Edelstahl', side_mat='Weiss'):
    """Treppe von p0 (unten) nach p1 (oben): Stufen, zwei Wangen, Handlaeufe."""
    p0 = np.asarray(p0, dtype=np.float64)
    p1 = np.asarray(p1, dtype=np.float64)
    d = p1 - p0
    run = np.array([d[0], d[1], 0.0])
    lr = np.linalg.norm(run)
    f = run / lr
    sdir = np.array([-f[1], f[0], 0.0])
    n = max(3, int(round(d[2] / 0.22)))
    R = np.stack([f, sdir, [0, 0, 1.0]], axis=1)
    for k in range(n):
        c = p0 + f * (lr * (k + 0.5) / n) + np.array([0, 0, d[2] * (k + 1) / n - 0.03])
        box(part, mat, c, (lr / n + 0.06, width, 0.04), rot=R)
    if lod >= 2:
        return
    ang = math.atan2(d[2], lr)
    Rw = R @ np.array([[math.cos(ang), 0, -math.sin(ang)], [0, 1, 0], [math.sin(ang), 0, math.cos(ang)]])
    L_ = math.hypot(lr, d[2])
    for s in (-0.5, 0.5):
        c = (p0 + p1) / 2 + sdir * (s * (width + 0.04)) + np.array([0, 0, -0.08])
        box(part, side_mat, c, (L_ + 0.1, 0.03, 0.28), rot=Rw)
        a = p0 + sdir * (s * (width + 0.04)) + np.array([0, 0, 0.95])
        b = p1 + sdir * (s * (width + 0.04)) + np.array([0, 0, 0.95])
        tube(part, rail, np.array([a, b]), 0.022, 10 if lod == 0 else 6)
        for q in (a, b):
            cyl(part, rail, q - np.array([0, 0, 0.95]), q, 0.02, 8 if lod == 0 else 5)


def lifebuoy(part, center, normal, lod, r_out=0.36, r_in=0.22, mats=('Rettungsring', 'Weiss')):
    """Rettungsring (Torus), vier orange und vier weisse Abschnitte."""
    R = (r_out + r_in) / 2
    rt = (r_out - r_in) / 2
    nseg = 32 if lod == 0 else 16
    nt = 10 if lod == 0 else 6
    nrm = np.asarray(normal, dtype=np.float64)
    nrm /= np.linalg.norm(nrm)
    e1 = np.cross(nrm, [0, 0, 1.0])
    if np.linalg.norm(e1) < 1e-6:
        e1 = np.array([1.0, 0, 0])
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(nrm, e1)
    c = np.asarray(center, dtype=np.float64)
    for q in range(8):
        a0 = TAU * q / 8
        a1 = TAU * (q + 1) / 8
        G = []
        for k in range(nseg // 8 + 1):
            a = a0 + (a1 - a0) * k / (nseg // 8)
            d = math.cos(a) * e1 + math.sin(a) * e2
            ring = []
            for j in range(nt):
                b = TAU * j / nt
                ring.append(c + d * (R + rt * math.cos(b)) + nrm * rt * math.sin(b))
            G.append(ring)
        G = np.array(G)
        add_grid(part, mats[q % 2], G, lambda p: p - (c + (np.dot(p - c, e1) * e1 + np.dot(p - c, e2) * e2) / (np.linalg.norm(np.dot(p - c, e1) * e1 + np.dot(p - c, e2) * e2) + 1e-9) * R), closed_j=True)


def bollard(part, mat, center, lod, r=0.12, h=0.36, gap=0.5, yaw=0.0):
    """Doppelpoller auf einer Grundplatte."""
    c = np.asarray(center, dtype=np.float64)
    d = np.array([math.cos(yaw), math.sin(yaw), 0.0])
    box(part, mat, c + [0, 0, 0.025], (abs(d[0]) * (gap + 2.6 * r) + abs(d[1]) * 2.4 * r,
                                         abs(d[1]) * (gap + 2.6 * r) + abs(d[0]) * 2.4 * r, 0.05), bev=0.01 if lod == 0 else 0)
    n = 16 if lod == 0 else 8
    for s in (-0.5, 0.5):
        p = c + d * gap * s
        prof = [(0.0, 0.05), (r, 0.05), (r, h * 0.82), (r * 0.88, h * 0.86), (r * 0.88, h * 0.9), (r * 1.25, h * 0.92),
                (r * 1.25, h), (0.0, h)]
        lathe(part, mat, prof, n, p, (0, 0, 1))


def text_part(part, mat, text, size, origin, xdir, ydir, extrude=0.004, align='CENTER'):
    """Schrift als Flaechen (Blenders eingebaute Schrift), in der Ebene origin + x*xdir + y*ydir, leicht erhaben."""
    cu = bpy.data.curves.new('txt', 'FONT')
    cu.body = text
    cu.size = size
    cu.extrude = extrude
    cu.align_x = align
    cu.align_y = 'CENTER'
    cu.resolution_u = 4
    ob = bpy.data.objects.new('txt', cu)
    bpy.context.scene.collection.objects.link(ob)
    dg = bpy.context.evaluated_depsgraph_get()
    me = ob.evaluated_get(dg).to_mesh()
    V = np.array([v.co[:] for v in me.vertices])
    F = [tuple(p.vertices) for p in me.polygons]
    ob.evaluated_get(dg).to_mesh_clear()
    bpy.data.objects.remove(ob)
    bpy.data.curves.remove(cu)
    if len(V) == 0:
        return
    xd = np.asarray(xdir, dtype=np.float64)
    yd = np.asarray(ydir, dtype=np.float64)
    zd = np.cross(xd, yd)
    W = np.asarray(origin, dtype=np.float64) + np.outer(V[:, 0], xd) + np.outer(V[:, 1], yd) + np.outer(V[:, 2] + extrude, zd)
    part.add(mat, W, F)


# ------------------------------------------------------------------ Blender-Objekte

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
    return sc


def build_object(part, mats, weighted=True, sharp_deg=35.0):
    """Ein Objekt je Part, ein Materialslot je Material. Normalen: glatt, Kanten ueber sharp_deg scharf,
    gewichtete Normalen (flache grosse Flaechen bestimmen die Richtung, Rundungen bleiben weich)."""
    verts, faces, mat_idx = [], [], []
    names = [n for n in part.groups.keys() if part.groups[n][1]]
    for mi, mname in enumerate(names):
        vs, fs, _ = part.groups[mname]
        base = sum(len(a) for a in verts)
        verts.extend(vs)
        faces.extend([tuple(i + base for i in f) for f in fs])
        mat_idx.extend([mi] * len(fs))
    V = np.vstack(verts)
    me = bpy.data.meshes.new(part.name)
    me.from_pydata([tuple(p) for p in V.tolist()], [], faces)
    me.validate(clean_customdata=False)
    me.update()
    for mname in names:
        me.materials.append(mats[mname])
    me.polygons.foreach_set('material_index', mat_idx)
    o = bpy.data.objects.new(part.name, me)
    bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    # entartete Flaechen (Bug- und Heckspitzen) entfernen
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2:
            a = e.link_faces[0].normal.angle(e.link_faces[1].normal, 0.0)
            e.smooth = a < math.radians(sharp_deg)
            if e.link_faces[0].material_index != e.link_faces[1].material_index:
                e.smooth = e.smooth and a < math.radians(10.0)
    bm.to_mesh(me)
    bm.free()
    uv = me.uv_layers.new(name='UVMap')
    co = np.zeros(len(me.vertices) * 3)
    me.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3)
    loops_v = np.zeros(len(me.loops), dtype=np.int64)
    me.loops.foreach_get('vertex_index', loops_v)
    nrm = np.zeros(len(me.polygons) * 3)
    me.polygons.foreach_get('normal', nrm)
    nrm = nrm.reshape(-1, 3)
    ls = np.zeros(len(me.polygons), dtype=np.int64)
    lt = np.zeros(len(me.polygons), dtype=np.int64)
    me.polygons.foreach_get('loop_start', ls)
    me.polygons.foreach_get('loop_total', lt)
    ax = np.argmax(np.abs(nrm), axis=1)
    poly_of_loop = np.repeat(np.arange(len(me.polygons)), lt)
    a = ax[poly_of_loop]
    p = co[loops_v]
    u = np.where(a == 0, p[:, 1], p[:, 0])
    v = np.where(a == 2, p[:, 1], p[:, 2])
    uvs = np.stack([u, v], axis=1).reshape(-1)
    uv.data.foreach_set('uv', uvs)
    if weighted:
        mod = o.modifiers.new('WN', 'WEIGHTED_NORMAL')
        mod.keep_sharp = True
        mod.weight = 50
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
            bpy.ops.object.modifier_apply(modifier='WN')
        o.select_set(False)
    return o


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)
