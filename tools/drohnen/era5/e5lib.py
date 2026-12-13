"""Geometrie-Helfer fuer das Modell ERA 5 O4 MEPS (Blender-Python, bpy 5.x).

Grundstock uebernommen aus tools/drohnen/air65ii/a65lib.py (gleiches Verfahren wie beim Air65 II), hier erweitert um
SDF-Koerper (Marching Cubes), UV-Projektionen, Materialzuweisung nach Flaechennormale und Gewinde.
Alles in Millimetern (1 Blender-Einheit = 1 mm), X rechts, Y vorn (Flugrichtung), Z oben; Export rechnet auf Meter um.
"""
import math

import bpy  # vor bmesh laden
import bmesh  # noqa: E402
import numpy as np
from mathutils import Matrix, Vector

TAU = 2.0 * math.pi


# ------------------------------------------------------------------ Szene, Objekte

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 0.001
    sc.unit_settings.length_unit = 'MILLIMETERS'
    return sc


def link(obj, parent=None, coll=None):
    (coll or bpy.context.scene.collection).objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def empty(name, parent=None, loc=(0, 0, 0), size=2.0):
    o = bpy.data.objects.new(name, None)
    o.empty_display_size = size
    o.location = loc
    return link(o, parent)


def mesh_obj(name, verts, faces, mat=None, parent=None, smooth=True):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(map(float, v)) for v in verts], [], [tuple(int(i) for i in f) for f in faces])
    me.validate(clean_customdata=False)
    me.update()
    o = bpy.data.objects.new(name, me)
    link(o, parent)
    if mat is not None:
        me.materials.append(mat)
    if smooth:
        me.shade_smooth()
    return o


def join(objs, name=None):
    objs = [o for o in objs if o is not None]
    if not objs:
        return None
    ctx = bpy.context
    for o in ctx.scene.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    ctx.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    o = ctx.view_layer.objects.active
    if name:
        o.name = name
        o.data.name = name
    return o


def apply_mods(o):
    ctx = bpy.context
    for x in ctx.scene.objects:
        x.select_set(False)
    o.select_set(True)
    ctx.view_layer.objects.active = o
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o


def transform(o, mat):
    o.data.transform(mat)
    o.data.update()
    return o


def ntris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


# ------------------------------------------------------------------ Profile (2D)

def circle2(r, n=32, start=0.0):
    a = start + np.arange(n) * TAU / n
    return np.stack([r * np.cos(a), r * np.sin(a)], 1)


def rrect2(w, h, r, n=8):
    """Abgerundetes Rechteck (Breite w, Hoehe h, Eckradius r), gegen den Uhrzeigersinn, n Punkte je Ecke."""
    r = min(r, w * 0.5 - 1e-6, h * 0.5 - 1e-6)
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0.0), (-w / 2 + r, h / 2 - r, 90.0), (-w / 2 + r, -h / 2 + r, 180.0), (w / 2 - r, -h / 2 + r, 270.0)):
        for k in range(n + 1):
            a = math.radians(a0 + 90.0 * k / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return np.array(pts)


def superellipse2(a, b, p=4.0, n=48):
    t = np.arange(n) * TAU / n
    c, s = np.cos(t), np.sin(t)
    x = a * np.sign(c) * np.abs(c) ** (2.0 / p)
    y = b * np.sign(s) * np.abs(s) ** (2.0 / p)
    return np.stack([x, y], 1)


# ------------------------------------------------------------------ Kurven (3D-Pfade)

def catmull(points, sub=12, closed=False):
    """Catmull-Rom (zentripetal) durch die Punkte, sub Teilpunkte je Abschnitt."""
    P = np.asarray(points, float)
    n = len(P)
    if closed:
        P = np.vstack([P[-1], P, P[0], P[1]])
    else:
        P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out = []
    segs = n if closed else n - 1
    for i in range(segs):
        p0, p1, p2, p3 = P[i], P[i + 1], P[i + 2], P[i + 3]

        def tj(ti, a, b):
            return ti + max(np.linalg.norm(b - a), 1e-9) ** 0.5
        t0 = 0.0
        t1 = tj(t0, p0, p1)
        t2 = tj(t1, p1, p2)
        t3 = tj(t2, p2, p3)
        for k in range(sub):
            t = t1 + (t2 - t1) * k / sub
            a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1
            a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2
            a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
            b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
            b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
            out.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    if not closed:
        out.append(P[-2])
    return np.array(out)


def resample(path, step, closed=False):
    """Gleichmaessige Bogenlaenge (Schritt step)."""
    P = np.asarray(path, float)
    if closed:
        P = np.vstack([P, P[:1]])
    d = np.r_[0.0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    L = d[-1]
    n = max(2, int(math.ceil(L / step)) + 1)
    s = np.linspace(0, L, n)
    if closed:
        s = s[:-1]
    return np.stack([np.interp(s, d, P[:, k]) for k in range(3)], 1)


def arc3(center, r, a0, a1, n, z=0.0):
    a = np.radians(np.linspace(a0, a1, n))
    return np.stack([center[0] + r * np.cos(a), center[1] + r * np.sin(a), np.full(n, z)], 1)


def _frames(P, closed, up):
    n = len(P)
    T = np.zeros_like(P)
    if closed:
        T = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    else:
        T[1:-1] = P[2:] - P[:-2]
        T[0] = P[1] - P[0]
        T[-1] = P[-1] - P[-2]
    T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-12
    if up is not None:
        U0 = np.asarray(up, float)
        if U0.ndim == 1:
            U0 = np.tile(U0, (n, 1))
        S = np.cross(T, U0)
        S /= np.linalg.norm(S, axis=1, keepdims=True) + 1e-12
        U = np.cross(S, T)
        return T, S, U
    # rotationsminimierende Rahmen (double reflection)
    a = np.array([0.0, 0.0, 1.0]) if abs(T[0][2]) < 0.9 else np.array([1.0, 0.0, 0.0])
    S = np.zeros_like(P)
    U = np.zeros_like(P)
    S[0] = np.cross(T[0], a)
    S[0] /= np.linalg.norm(S[0])
    U[0] = np.cross(S[0], T[0])
    for i in range(n - 1):
        v1 = P[i + 1] - P[i]
        c1 = v1 @ v1
        if c1 < 1e-18:
            S[i + 1], U[i + 1] = S[i], U[i]
            continue
        rL = S[i] - (2 / c1) * (v1 @ S[i]) * v1
        tL = T[i] - (2 / c1) * (v1 @ T[i]) * v1
        v2 = T[i + 1] - tL
        c2 = v2 @ v2
        S[i + 1] = rL - (2 / c2) * (v2 @ rL) * v2 if c2 > 1e-18 else rL
        S[i + 1] /= np.linalg.norm(S[i + 1])
        U[i + 1] = np.cross(S[i + 1], T[i + 1])
    return T, S, U


def sweep(name, path, profile, closed=False, up=None, scale=None, mat=None, parent=None, caps='round', cap_steps=5):
    """Profil (2D, x = Seite, y = oben) entlang path. scale: (N,2) Faktoren oder None.
    caps: 'round' (halbe Kuppel), 'flat' oder None (offen)."""
    P = np.asarray(path, float)
    prof = np.asarray(profile, float)
    n, m = len(P), len(prof)
    T, S, U = _frames(P, closed, up)
    sc = np.ones((n, 2)) if scale is None else np.asarray(scale, float)
    rings = []
    for i in range(n):
        rings.append(P[i] + np.outer(prof[:, 0] * sc[i, 0], S[i]) + np.outer(prof[:, 1] * sc[i, 1], U[i]))
    extra_start, extra_end = [], []
    if not closed and caps == 'round':
        rad = 0.5 * min(np.ptp(prof[:, 0]) * sc[0, 0], np.ptp(prof[:, 1]) * sc[0, 1])
        for k in range(1, cap_steps + 1):
            a = k / cap_steps * math.pi / 2
            f = math.cos(a)
            extra_start.append(P[0] - T[0] * rad * math.sin(a) + np.outer(prof[:, 0] * sc[0, 0] * f, S[0]) + np.outer(prof[:, 1] * sc[0, 1] * f, U[0]))
        rad = 0.5 * min(np.ptp(prof[:, 0]) * sc[-1, 0], np.ptp(prof[:, 1]) * sc[-1, 1])
        for k in range(1, cap_steps + 1):
            a = k / cap_steps * math.pi / 2
            f = math.cos(a)
            extra_end.append(P[-1] + T[-1] * rad * math.sin(a) + np.outer(prof[:, 0] * sc[-1, 0] * f, S[-1]) + np.outer(prof[:, 1] * sc[-1, 1] * f, U[-1]))
    allr = list(reversed(extra_start)) + rings + extra_end
    V = np.vstack(allr)
    F = []
    R = len(allr)
    for i in range(R - 1 + (1 if closed else 0)):
        a0, a1 = (i % R) * m, ((i + 1) % R) * m
        for j in range(m):
            j1 = (j + 1) % m
            F.append((a0 + j, a0 + j1, a1 + j1, a1 + j))
    if not closed and caps is not None:
        # Kappen: Faecher zur Mitte (bei runden Kappen ist der letzte Ring fast ein Punkt)
        c0 = len(V)
        V = np.vstack([V, allr[0].mean(0), allr[-1].mean(0)])
        for j in range(m):
            j1 = (j + 1) % m
            F.append((c0, j1, j))
            F.append((c0 + 1, (R - 1) * m + j, (R - 1) * m + j1))
    return mesh_obj(name, V, F, mat, parent)


def lathe(name, prof_rz, n=128, mat=None, parent=None, center=(0, 0, 0), a0=0.0, a1=360.0, closed=False):
    """Drehkoerper aus (r, z)-Punkten (von unten nach oben bzw. aussen nach innen); r == 0 -> Pol. closed: Profil ist ein Ring."""
    prof = np.asarray(prof_rz, float)
    if closed:
        prof = np.vstack([prof, prof[:1]])
    full = abs(a1 - a0) >= 359.999
    seg = n if full else n + 1
    ang = np.radians(a0 + (a1 - a0) * np.arange(seg) / n)
    V, idx = [], []
    for (r, z) in prof:
        if r < 1e-7:
            idx.append([len(V)] * seg)
            V.append((center[0], center[1], center[2] + z))
        else:
            row = []
            for a in ang:
                row.append(len(V))
                V.append((center[0] + r * math.cos(a), center[1] + r * math.sin(a), center[2] + z))
            idx.append(row)
    F = []
    for i in range(len(prof) - 1):
        for j in range(seg if full else seg - 1):
            j1 = (j + 1) % seg
            q = [idx[i][j], idx[i][j1], idx[i + 1][j1], idx[i + 1][j]]
            u = []
            for v in q:
                if v not in u:
                    u.append(v)
            if len(u) >= 3:
                F.append(tuple(u))
    return mesh_obj(name, V, F, mat, parent)


def extrude2d(name, polys, z0, z1, bevel=0.0, mat=None, parent=None, bevel_res=4):
    """Flaechen aus 2D-Umrissen (Liste von (N,2)-Arrays, Loecher als weitere Umrisse) zwischen z0 und z1, Kanten gerundet."""
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '2D'
    cu.fill_mode = 'BOTH'
    h = (z1 - z0) * 0.5
    b = min(bevel, h * 0.98)
    cu.extrude = max(h - b, 0.0)
    cu.bevel_depth = b
    cu.bevel_resolution = bevel_res
    cu.use_fill_caps = True
    for poly in polys:
        sp = cu.splines.new('POLY')
        sp.points.add(len(poly) - 1)
        for k, (x, y) in enumerate(poly):
            sp.points[k].co = (float(x), float(y), 0.0, 1.0)
        sp.use_cyclic_u = True
    o = bpy.data.objects.new(name + '_c', cu)
    link(o)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    bpy.data.objects.remove(o)
    bpy.data.curves.remove(cu)
    me.transform(Matrix.Translation((0, 0, (z0 + z1) * 0.5)))
    ob = bpy.data.objects.new(name, me)
    link(ob, parent)
    if mat is not None:
        me.materials.clear()
        me.materials.append(mat)
    me.shade_smooth()
    merge(ob, 1e-5)
    return ob


def shape_polys(geom, res=0.05):
    """shapely Polygon/MultiPolygon -> Liste von Umrissen (aussen + Loecher), dicht abgetastet."""
    out = []
    geoms = getattr(geom, 'geoms', [geom])
    for g in geoms:
        out.append(np.asarray(g.exterior.coords)[:-1])
        for it in g.interiors:
            out.append(np.asarray(it.coords)[:-1])
    return out


def merge(o, dist=1e-4):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    return o


def boolean(o, cutter, op='DIFFERENCE', solver='EXACT', keep=False):
    m = o.modifiers.new('bool', 'BOOLEAN')
    m.operation = op
    m.solver = solver
    m.object = cutter
    apply_mods(o)
    if not keep:
        bpy.data.objects.remove(cutter, do_unlink=True)
    return o


def remesh(o, voxel, smooth_iter=0, smooth_factor=0.5, corrective=0):
    m = o.modifiers.new('rm', 'REMESH')
    m.mode = 'VOXEL'
    m.voxel_size = voxel
    m.adaptivity = 0.0
    m.use_smooth_shade = True
    apply_mods(o)
    if smooth_iter:
        s = o.modifiers.new('sm', 'SMOOTH')
        s.iterations = smooth_iter
        s.factor = smooth_factor
        apply_mods(o)
    if corrective:
        s = o.modifiers.new('cs', 'CORRECTIVE_SMOOTH')
        s.iterations = corrective
        s.smooth_type = 'LENGTH_WEIGHTED'
        s.use_only_smooth = True
        apply_mods(o)
    return o


def decimate(o, ratio=None, target=None):
    if target is not None:
        ratio = min(1.0, target / max(ntris(o), 1))
    if ratio >= 0.999:
        return o
    m = o.modifiers.new('dec', 'DECIMATE')
    m.decimate_type = 'COLLAPSE'
    m.ratio = ratio
    m.use_collapse_triangulate = True
    apply_mods(o)
    return o


def bevel(o, width, segments=3, angle=35.0, harden=True):
    m = o.modifiers.new('bev', 'BEVEL')
    m.width = width
    m.segments = segments
    m.limit_method = 'ANGLE'
    m.angle_limit = math.radians(angle)
    m.harden_normals = harden
    m.miter_outer = 'MITER_ARC'
    apply_mods(o)
    return o


def weighted_normals(o, keep_sharp=True):
    m = o.modifiers.new('wn', 'WEIGHTED_NORMAL')
    m.keep_sharp = keep_sharp
    m.weight = 50
    apply_mods(o)
    return o


def smooth_by_angle(o, deg=40.0):
    o.data.shade_smooth()
    o.data.set_sharp_from_angle(angle=math.radians(deg))
    return o


def set_mat(o, mat):
    o.data.materials.clear()
    o.data.materials.append(mat)
    return o


def box(name, size, center=(0, 0, 0), mat=None, parent=None, bev=0.0, seg=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    link(o, parent)
    if mat is not None:
        me.materials.append(mat)
    if bev > 0:
        bevel(o, bev, seg, 30.0, harden=True)
    return o


def cyl(name, r, h, center=(0, 0, 0), n=48, mat=None, parent=None, axis='Z', r_top=None, bev=0.0):
    rt = r if r_top is None else r_top
    if bev > 0:
        b = min(bev, h * 0.45, r * 0.45)
        prof = [(0, 0)]
        for k in range(5):
            a = math.pi / 2 * k / 4
            prof.append((r - b + b * math.sin(a), b - b * math.cos(a)))
        for k in range(5):
            a = math.pi / 2 * k / 4
            prof.append((rt - b + b * math.cos(a), h - b + b * math.sin(a)))
        prof.append((0, h))
    else:
        prof = [(0, 0), (r, 0), (rt, h), (0, h)]
    o = lathe(name, prof, n, mat, parent)
    o.data.transform(Matrix.Translation((0, 0, -h / 2)))
    if axis == 'X':
        o.data.transform(Matrix.Rotation(math.pi / 2, 4, 'Y'))
    elif axis == 'Y':
        o.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'X'))
    o.data.transform(Matrix.Translation(center))
    if bev <= 0:
        smooth_by_angle(o, 50)
    return o


def look_rot(direction, up=(0, 0, 1)):
    """Matrix (3x3), die die lokale Z-Achse auf direction dreht."""
    d = Vector(direction).normalized()
    return d.to_track_quat('Z', 'Y').to_matrix().to_4x4()


def place(o, loc=(0, 0, 0), rot=None):
    M = Matrix.Translation(loc)
    if rot is not None:
        M = M @ rot
    o.data.transform(M)
    o.data.update()
    return o


# ------------------------------------------------------------------ Erweiterungen ERA 5 O4 MEPS

def sdf_mesh(name, sdf, lo, hi, step, mat=None, parent=None, smooth_iter=2):
    """Isoflaeche sdf(P)=0 (P: (N,3) Punkte in mm) im Quader lo..hi, Rasterweite step; Marching Cubes (scikit-image).
    Fuer gegossene/gespritzte Teile mit Rundungen (Kamerakaefig, Gehaeuse): weiche Kanten ohne Polygonstufen."""
    from skimage import measure
    lo = np.asarray(lo, float)
    hi = np.asarray(hi, float)
    n = np.ceil((hi - lo) / step).astype(int) + 1
    xs = [lo[k] + np.arange(n[k]) * step for k in range(3)]
    X, Y, Z = np.meshgrid(*xs, indexing='ij')
    P = np.stack([X.ravel(), Y.ravel(), Z.ravel()], 1)
    D = np.empty(len(P))
    B = 400000
    for i in range(0, len(P), B):
        D[i:i + B] = sdf(P[i:i + B])
    D = D.reshape(X.shape)
    v, f, _, _ = measure.marching_cubes(D, 0.0, spacing=(step, step, step))
    v += lo
    o = mesh_obj(name, v, f, mat, parent)   # skimage-Reihenfolge zeigt bei sdf < 0 innen schon nach aussen
    merge(o, step * 0.02)
    if smooth_iter:
        m = o.modifiers.new('cs', 'CORRECTIVE_SMOOTH')
        m.iterations = smooth_iter
        m.smooth_type = 'SIMPLE'
        m.use_only_smooth = True
        m.factor = 0.5
        apply_mods(o)
    o.data.shade_smooth()
    return o


# SDF-Bausteine (alle vektorisiert ueber P (N,3))
def sd_box(P, c, h, r=0.0):
    q = np.abs(P - np.asarray(c, float)) - (np.asarray(h, float) - r)
    return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0) - r


def sd_cyl(P, c, r, h, axis=2, rr=0.0):
    """Zylinder Radius r, halbe Hoehe h um Achse axis durch c, Kanten gerundet (rr)."""
    Q = P - np.asarray(c, float)
    a = Q[:, axis]
    o = [k for k in range(3) if k != axis]
    d = np.stack([np.hypot(Q[:, o[0]], Q[:, o[1]]) - (r - rr), np.abs(a) - (h - rr)], 1)
    return np.linalg.norm(np.maximum(d, 0), axis=1) + np.minimum(d.max(1), 0) - rr


def sd_capsule(P, a, b, r):
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    pa = P - a
    ba = b - a
    h = np.clip(pa @ ba / (ba @ ba), 0, 1)
    return np.linalg.norm(pa - h[:, None] * ba, axis=1) - r


def sd_poly_extrude(P, poly, z0, z1, rr=0.0, plane=(0, 1, 2)):
    """Prisma aus 2D-Umriss (shapely Polygon) zwischen z0 und z1 (Ebene: Achsen plane[0], plane[1], Hoehe plane[2])."""
    import shapely
    from shapely.geometry import Point  # noqa: F401
    x, y, z = P[:, plane[0]], P[:, plane[1]], P[:, plane[2]]
    pts = shapely.points(x, y)
    d2 = shapely.distance(poly.boundary, pts)
    inside = shapely.contains(poly, pts)
    d2 = np.where(inside, -d2, d2) + rr
    dz = np.abs(z - (z0 + z1) * 0.5) - ((z1 - z0) * 0.5 - rr)
    q = np.stack([d2, dz], 1)
    return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0) - rr


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def uv_box(o, scale=1.0, offset=(0.0, 0.0)):
    """Quader-Projektion je Flaeche nach groesster Normalenkomponente; 1 UV-Einheit = 1/scale mm."""
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new(name='UVMap')
    uv = me.uv_layers.active.data
    co = np.array([v.co[:] for v in me.vertices])
    for p in me.polygons:
        n = np.abs(np.array(p.normal[:]))
        ax = int(n.argmax())
        for li in p.loop_indices:
            c = co[me.loops[li].vertex_index]
            if ax == 2:
                u, v = c[0], c[1]
            elif ax == 1:
                u, v = c[0], c[2]
            else:
                u, v = c[1], c[2]
            uv[li].uv = (u * scale + offset[0], v * scale + offset[1])
    return o


def uv_cyl(o, center=(0, 0), z0=0.0, height=1.0, u_flip=False):
    """Zylinder-Abwicklung um die Z-Achse durch center: u = Winkel/2pi, v = (z - z0)/height. Naht bei -X."""
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new(name='UVMap')
    uv = me.uv_layers.active.data
    co = np.array([v.co[:] for v in me.vertices])
    for p in me.polygons:
        cs = [co[me.loops[li].vertex_index] for li in p.loop_indices]
        us = [(math.atan2(c[1] - center[1], c[0] - center[0]) / (2 * math.pi)) % 1.0 for c in cs]
        if max(us) - min(us) > 0.5:
            us = [u + 1.0 if u < 0.5 else u for u in us]
        for li, c, u in zip(p.loop_indices, cs, us):
            uv[li].uv = ((1.0 - u) if u_flip else u, (c[2] - z0) / height)
    return o


def uv_planar(o, axes=(0, 1), scale=1.0, offset=(0.0, 0.0)):
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new(name='UVMap')
    uv = me.uv_layers.active.data
    for li, lp in enumerate(me.loops):
        c = me.vertices[lp.vertex_index].co
        uv[li].uv = (c[axes[0]] * scale + offset[0], c[axes[1]] * scale + offset[1])
    return o


def split_mat_by_normal(o, mat_side, thresh=0.6, axis=2):
    """Flaechen, deren Normale weniger als thresh in Achsrichtung zeigt (Schnittkanten), bekommen mat_side (Slot 1)."""
    me = o.data
    if mat_side.name not in [m.name for m in me.materials if m]:
        me.materials.append(mat_side)
    idx = [m.name for m in me.materials].index(mat_side.name)
    for p in me.polygons:
        if abs(p.normal[axis]) < thresh:
            p.material_index = idx
    return o


def thread_shaft(name, r_major, pitch, z0, z1, n_ang=192, mat=None, parent=None, depth=None, bore=0.0, chamfer=0.35, per_pitch=24):
    """Echtes ISO-Gewinde (60 Grad, abgeflacht) als Flaeche r(theta, z) zwischen z0 und z1, oben angefast, optional hohl."""
    depth = depth if depth is not None else 0.6134 * pitch
    nz = int((z1 - z0) / pitch * per_pitch) + 1
    zs = np.linspace(z0, z1, nz)
    th = np.arange(n_ang) * 2 * math.pi / n_ang
    V = []
    for z in zs:
        ph = ((z - z0) / pitch - th / (2 * math.pi)) % 1.0
        # Trapezprofil: Kamm 1/8, Flanken, Grund 1/4 der Steigung
        tri = np.clip(np.minimum(ph, 1 - ph) * 2.0, 0, 1)      # 0 am Kamm .. 1 im Grund
        prof = np.clip((tri - 0.125) / 0.625, 0, 1)
        prof = prof * prof * (3 - 2 * prof)                      # weich gerundeter Grund/Kamm
        r = r_major - depth * prof
        top = z1 - z
        if top < chamfer:
            r = np.minimum(r, r_major - depth - 0.05 + (top / chamfer) * (depth + 0.05))
        V.extend(zip(r * np.cos(th), r * np.sin(th), np.full(n_ang, z)))
    F = []
    for i in range(nz - 1):
        for j in range(n_ang):
            j1 = (j + 1) % n_ang
            F.append((i * n_ang + j, i * n_ang + j1, (i + 1) * n_ang + j1, (i + 1) * n_ang + j))
    V = np.array(V)
    top0 = len(V)
    if bore > 0:
        rb = bore
        ring = [(rb * math.cos(t), rb * math.sin(t), z1) for t in th]
        ring2 = [(rb * math.cos(t), rb * math.sin(t), z1 - 3.0) for t in th]
        V = np.vstack([V, ring, ring2, [(0, 0, z1 - 3.0)]])
        a = (nz - 1) * n_ang
        for j in range(n_ang):
            j1 = (j + 1) % n_ang
            F.append((a + j, a + j1, top0 + j1, top0 + j))
            F.append((top0 + j, top0 + j1, top0 + n_ang + j1, top0 + n_ang + j))
            F.append((top0 + n_ang + j, top0 + n_ang + j1, top0 + 2 * n_ang))
    else:
        V = np.vstack([V, [(0, 0, z1)]])
        a = (nz - 1) * n_ang
        for j in range(n_ang):
            F.append((a + j, a + (j + 1) % n_ang, top0))
    return mesh_obj(name, V, F, mat, parent)


def poly_to_mesh(name, geom, z0, z1, bevel=0.0, mat=None, parent=None, bevel_res=4, res=0.05):
    """shapely-Flaeche -> Platte mit gerundeten/gefasten Kanten (ueber Blender-Kurven)."""
    return extrude2d(name, shape_polys(geom, res), z0, z1, bevel, mat, parent, bevel_res)


def densify(geom, step=0.25):
    """Umrisse fein abtasten (gleichmaessige Kurven, keine langen Kanten)."""
    import shapely
    return shapely.segmentize(geom, step)


def bend_z(o, fn):
    """Vertices in Z verformen: z += fn(x, y, z) (vektorisiert)."""
    me = o.data
    co = np.array([v.co[:] for v in me.vertices])
    co[:, 2] += fn(co[:, 0], co[:, 1], co[:, 2])
    me.vertices.foreach_set('co', co.ravel())
    me.update()
    return o


def subdiv(o, levels=1, simple=False):
    m = o.modifiers.new('sub', 'SUBSURF')
    m.levels = levels
    m.render_levels = levels
    m.subdivision_type = 'SIMPLE' if simple else 'CATMULL_CLARK'
    apply_mods(o)
    return o


def copy_obj(o, name, parent=None):
    c = o.copy()
    c.data = o.data.copy()
    c.name = name
    c.data.name = name
    link(c, parent)
    return c


def import_stl(path, name, mat=None, parent=None, M=None):
    bpy.ops.wm.stl_import(filepath=path)
    o = bpy.context.selected_objects[0]
    o.name = name
    o.data.name = name
    if M is not None:
        o.data.transform(M)
    if o.users_collection and o.users_collection[0] != bpy.context.scene.collection:
        pass
    if parent is not None:
        o.parent = parent
    if mat is not None:
        set_mat(o, mat)
    merge(o, 1e-4)
    return o
