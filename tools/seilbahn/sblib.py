"""Geometrie-Helfer fuer die Rheinseilbahn (Blender-Python, bpy 5.x), alles in Metern.

Modellachsen: X nach aussen (rechts in Fahrtrichtung, Tuerseite), Y in Fahrtrichtung, Z nach oben.
Ein Teil wird als Liste von Stuecken (Punkte, Flaechen, Material) gesammelt und erst am Ende zu einem Objekt
zusammengesetzt; so bleiben alle Flaechen eines Materials in einem Objekt und die Normalen werden pro Stueck
richtig orientiert (Hinweisrichtung nach aussen).
"""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

TAU = 2.0 * math.pi


# ------------------------------------------------------------------ Sammeln von Geometrie

class Part:
    """Geometrie eines Spielteils, nach Material getrennt: mat -> (verts list, faces list, sharp edges)."""

    def __init__(self, name):
        self.name = name
        self.groups = {}

    def add(self, mat, verts, faces, smooth=True, sharp_deg=None):
        v = np.asarray(verts, dtype=np.float64).reshape(-1, 3)
        g = self.groups.setdefault(mat, [[], [], []])
        base = sum(len(a) for a in g[0])
        g[0].append(v)
        g[1].extend([tuple(int(i) + base for i in f) for f in faces])
        g[2].append((base, len(v), smooth, sharp_deg))

    def tris(self):
        return sum(sum(len(f) - 2 for f in g[1]) for g in self.groups.values())


def orient(verts, faces, hint):
    """Dreht die Flaechen so, dass ihre Normale mehrheitlich zu hint(punkt) zeigt (hint: Vektor oder Funktion)."""
    v = np.asarray(verts, dtype=np.float64).reshape(-1, 3)
    score = 0.0
    for f in faces:
        p = v[list(f)]
        n = np.cross(p[1] - p[0], p[2] - p[0])
        if len(f) == 4:
            n = n + np.cross(p[2] - p[0], p[3] - p[0])
        c = p.mean(axis=0)
        h = hint(c) if callable(hint) else np.asarray(hint, dtype=np.float64)
        score += float(np.dot(n, h))
    if score < 0.0:
        faces = [tuple(reversed(f)) for f in faces]
    return faces


def orient_each(v, faces, c):
    """Jede Flaeche einzeln vom Punkt c weg drehen (konvexe Koerper)."""
    out = []
    for f in faces:
        p = v[list(f)]
        n = np.cross(p[1] - p[0], p[2] - p[0])
        if len(f) == 4:
            n = n + np.cross(p[2] - p[0], p[3] - p[0])
        out.append(f if np.dot(n, p.mean(axis=0) - c) >= 0 else tuple(reversed(f)))
    return out


def grid_faces(ni, nj, closed_i=False, closed_j=False):
    """Vierecke eines Gitters P[i][j] (flach als i*nj+j), Normale = di x dj."""
    faces = []
    ii = ni if closed_i else ni - 1
    jj = nj if closed_j else nj - 1
    for i in range(ii):
        for j in range(jj):
            a = i * nj + j
            b = ((i + 1) % ni) * nj + j
            c = ((i + 1) % ni) * nj + (j + 1) % nj
            d = i * nj + (j + 1) % nj
            faces.append((a, b, c, d))
    return faces


def add_grid(part, mat, P, hint, closed_i=False, closed_j=False, smooth=True, sharp_deg=None):
    P = np.asarray(P, dtype=np.float64)
    ni, nj = P.shape[0], P.shape[1]
    faces = grid_faces(ni, nj, closed_i, closed_j)
    faces = orient(P.reshape(-1, 3), faces, hint)
    part.add(mat, P.reshape(-1, 3), faces, smooth, sharp_deg)


def cap_fan(part, mat, ring, hint, center=None):
    """Schliesst einen ebenen, konvexen Ring mit einem Faecher."""
    ring = np.asarray(ring, dtype=np.float64)
    c = ring.mean(axis=0) if center is None else np.asarray(center, dtype=np.float64)
    verts = np.vstack([c[None, :], ring])
    n = len(ring)
    faces = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]
    faces = orient(verts, faces, hint)
    part.add(mat, verts, faces, True, 1.0)


# ------------------------------------------------------------------ Profile und Rohre

def rrect2(w, h, r, n=4):
    """Rechteck w x h (Mitte 0) mit Eckradius r, gegen den Uhrzeigersinn; n Punkte je Viertelkreis."""
    r = min(r, 0.5 * w - 1e-5, 0.5 * h - 1e-5)
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0.0), (-w / 2 + r, h / 2 - r, 90.0),
                       (-w / 2 + r, -h / 2 + r, 180.0), (w / 2 - r, -h / 2 + r, 270.0)):
        for k in range(n + 1):
            a = math.radians(a0 + 90.0 * k / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return np.array(pts)


def circle2(r, n):
    a = np.linspace(0.0, TAU, n, endpoint=False)
    return np.stack([r * np.cos(a), r * np.sin(a)], axis=1)


def frames(path, up=(0.0, 0.0, 1.0)):
    """Tangente, Seite, Normale je Pfadpunkt (Seite = T x up, wie ein Lineal)."""
    P = np.asarray(path, dtype=np.float64)
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None] + 1e-12
    up = np.asarray(up, dtype=np.float64)
    S, N = [], []
    for t in T:
        u = up if abs(np.dot(t, up)) < 0.95 else np.array([1.0, 0.0, 0.0])
        s = np.cross(t, u)
        s /= np.linalg.norm(s)
        n = np.cross(s, t)
        S.append(s)
        N.append(n)
    return T, np.array(S), np.array(N)


def sweep(part, mat, path, profile, up=(0.0, 0.0, 1.0), scale=None, caps=True, closed=False, sharp_deg=None):
    """Profil (x = Seite, y = Normale) entlang eines Pfades; scale[i] = (sx, sy) je Pfadpunkt."""
    P = np.asarray(path, dtype=np.float64)
    T, S, N = frames(P, up)
    prof = np.asarray(profile, dtype=np.float64)
    rings = []
    for i in range(len(P)):
        sx, sy = (1.0, 1.0) if scale is None else scale[i]
        rings.append(P[i] + np.outer(prof[:, 0] * sx, S[i]) + np.outer(prof[:, 1] * sy, N[i]))
    G = np.array(rings)
    centre = P.copy()

    def hint(c):
        k = int(np.argmin(np.linalg.norm(centre - c, axis=1)))
        return c - centre[k]
    add_grid(part, mat, G, hint, closed_i=closed, closed_j=True, sharp_deg=sharp_deg)
    if caps and not closed:
        cap_fan(part, mat, G[0], -T[0], P[0])
        cap_fan(part, mat, G[-1], T[-1], P[-1])


def tube(part, mat, path, r, n=12, caps=True, closed=False, up=(0.0, 0.0, 1.0)):
    sweep(part, mat, path, circle2(r, n), up=up, caps=caps, closed=closed)


def lathe(part, mat, prof_rz, n, axis_o, axis_d, ref, sharp_deg=None):
    """Drehkoerper: prof_rz = [(r, z)], Achse durch axis_o in Richtung axis_d, ref = Richtung r an Winkel 0."""
    o = np.asarray(axis_o, dtype=np.float64)
    d = np.asarray(axis_d, dtype=np.float64)
    d /= np.linalg.norm(d)
    e1 = np.asarray(ref, dtype=np.float64)
    e1 = e1 - d * np.dot(e1, d)
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(d, e1)
    a = np.linspace(0.0, TAU, n, endpoint=False)
    G = np.array([[o + d * z + r * (math.cos(t) * e1 + math.sin(t) * e2) for (r, z) in prof_rz] for t in a])

    def hint(c):
        q = c - o
        q = q - d * np.dot(q, d)
        return q
    add_grid(part, mat, G, hint, closed_i=True, sharp_deg=sharp_deg)


def box(part, mat, center, size, rot=None, bev=0.0, seg=2):
    """Quader mit gerundeten Kanten (bev > 0): ueber eine kleine Kugel-Abbildung erzeugt."""
    c = np.asarray(center, dtype=np.float64)
    hx, hy, hz = 0.5 * np.asarray(size, dtype=np.float64)
    R = np.eye(3) if rot is None else np.asarray(rot, dtype=np.float64)
    if bev <= 0.0:
        v = np.array([[sx * hx, sy * hy, sz * hz] for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)])
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        v = v @ R.T + c
        part.add(mat, v, orient_each(v, faces, c), True, 30.0)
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
                    d = p - q
                    n = np.linalg.norm(d)
                    verts.append(q + d / n * b)
            n2 = len(L2)
            for i1 in range(len(L1) - 1):
                for i2 in range(n2 - 1):
                    faces.append((base + i1 * n2 + i2, base + (i1 + 1) * n2 + i2, base + (i1 + 1) * n2 + i2 + 1, base + i1 * n2 + i2 + 1))
    v = np.array(verts) @ R.T + c
    part.add(mat, v, orient_each(v, faces, c), True, None)


def rot_to(x_axis=None, z_axis=None):
    """Drehmatrix aus Zielachsen (Spalten)."""
    z = np.asarray(z_axis, dtype=np.float64)
    z /= np.linalg.norm(z)
    x = np.asarray(x_axis, dtype=np.float64)
    x = x - z * np.dot(x, z)
    x /= np.linalg.norm(x)
    y = np.cross(z, x)
    return np.stack([x, y, z], axis=1)


# ------------------------------------------------------------------ Blender-Objekte

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
    return sc


def build_object(part, mats, shift=(0.0, 0.0, 0.0), merge_dist=0.0):
    """Ein Objekt je Part, ein Materialslot je Gruppe; Normalen glatt mit scharfen Kanten nach Winkel."""
    verts, faces, mat_idx, sharp_info = [], [], [], []
    names = list(part.groups.keys())
    for mi, mname in enumerate(names):
        vs, fs, info = part.groups[mname]
        base = sum(len(a) for a in verts)
        verts.extend(vs)
        faces.extend([tuple(i + base for i in f) for f in fs])
        mat_idx.extend([mi] * len(fs))
    V = np.vstack(verts) - np.asarray(shift, dtype=np.float64)[None, :]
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
    if merge_dist > 0:
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=merge_dist)
    for f in bm.faces:
        f.smooth = True
    # scharfe Kanten: Winkel zwischen Flaechen ueber 38 Grad (Rundungen sind feiner unterteilt)
    for e in bm.edges:
        if len(e.link_faces) == 2:
            a = e.link_faces[0].normal.angle(e.link_faces[1].normal, 0.0)
            e.smooth = a < math.radians(38.0)
    bm.to_mesh(me)
    bm.free()
    # UV: Boxprojektion in Metern
    uv = me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda k: abs(n[k]))
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            if ax == 0:
                uv.data[li].uv = (p.y, p.z)
            elif ax == 1:
                uv.data[li].uv = (p.x, p.z)
            else:
                uv.data[li].uv = (p.x, p.y)
    return o


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)
