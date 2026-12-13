"""
Felsmassiv unter der Festung: Mesh aus dem DGM1, verfeinert (bmesh) und mit Schichtung, Klüften und Überhängen
verschoben; LOD-Stufen je 32-m-Kachel, Schürzen an den Kachelrändern, Kollider aus LOD 1.

Läuft im bpy-Python (bmesh für die Kantenteilung an Steilstufen).
"""
import math
import numpy as np
from scipy import ndimage as ndi
from shapely.geometry import Polygon, Point, box
from shapely.ops import unary_union
from shapely import contains_xy

import fmesh
from fmesh import Mesh

CHUNK = 32.0
FELS = 11            # Materialnummer (bauten.FELS)
LODS = [(0.5, 0.7), (1.0, 1.6), (2.0, None), (4.0, None)]   # Rasterweite, Kanten länger als ... werden geteilt
SINK = 0.35          # am Rand der Felszone liegt der Fels so tief unter dem Gelände


# ---------------------------------------------------------------------- Rauschen
class Noise:
    def __init__(self, seed=3):
        rng = np.random.default_rng(seed)
        self.perm = np.concatenate([rng.permutation(256)] * 2)
        g = rng.normal(size=(256, 3)); self.grad = g / np.linalg.norm(g, axis=1, keepdims=True)

    def __call__(self, p):
        p = np.asarray(p, np.float64)
        i = np.floor(p).astype(np.int64); f = p - i
        i &= 255
        u = f * f * f * (f * (f * 6 - 15) + 10)
        P = self.perm
        res = 0.0
        for dx in (0, 1):
            for dy in (0, 1):
                for dz in (0, 1):
                    h = P[P[P[i[:, 0] + dx] + i[:, 1] + dy] + i[:, 2] + dz]
                    g = self.grad[h]
                    d = f - np.array([dx, dy, dz])
                    w = (np.where(dx, u[:, 0], 1 - u[:, 0]) * np.where(dy, u[:, 1], 1 - u[:, 1]) *
                         np.where(dz, u[:, 2], 1 - u[:, 2]))
                    res = res + w * np.einsum('ij,ij->i', g, d)
        return res

    def fbm(self, p, octaves, lac=2.07, gain=0.5):
        a = 1.0; s = 0.0; q = np.asarray(p, float)
        for _ in range(octaves):
            s = s + a * self(q); q = q * lac + 17.3; a *= gain
        return s


def worley_edge(p, cell, seed=5):
    """Abstand zur nächsten Zellgrenze (F2 - F1) eines Voronoi-Musters in 3D, Zellgröße cell."""
    q = np.asarray(p, float) / cell
    i = np.floor(q).astype(np.int64)
    best1 = np.full(len(q), 1e9); best2 = np.full(len(q), 1e9)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                c = i + np.array([dx, dy, dz])
                h = (c[:, 0] * 73856093) ^ (c[:, 1] * 19349663) ^ (c[:, 2] * 83492791) ^ seed
                h = (h * 2654435761) & 0xffffffff
                fp = np.stack([(h & 1023) / 1023.0, ((h >> 10) & 1023) / 1023.0, ((h >> 20) & 1023) / 1023.0], 1)
                d = np.linalg.norm(q - (c + fp), axis=1)
                upd = d < best1
                best2 = np.where(upd, best1, np.minimum(best2, d))
                best1 = np.where(upd, d, best1)
    return (best2 - best1) * cell


# ---------------------------------------------------------------------- Felszone
class Rock:
    def __init__(self, geo, zone, bodies_union, walls_union, roads_union, rock_osm):
        self.geo = geo
        self.noise = Noise(3)
        D = geo.dgm
        Ds = ndi.gaussian_filter(D, 1.0)
        gy, gx = np.gradient(Ds)
        slope = np.degrees(np.arctan(np.hypot(gx, gy)))
        ny, nx = D.shape
        X = geo.X0 + np.arange(nx)[None, :].repeat(ny, 0)
        Z = geo.Z1 - np.arange(ny)[:, None].repeat(nx, 1)
        region = unary_union([zone.buffer(95).intersection(box(-1e4, -1e4, 590, 1e4)), zone.buffer(22)])
        inreg = contains_xy(region, X.ravel(), Z.ravel()).reshape(ny, nx)
        osm = contains_xy(rock_osm, X.ravel(), Z.ravel()).reshape(ny, nx) if rock_osm is not None else np.zeros_like(inreg)
        m = ((slope > 40) & inreg) | (osm & (slope > 25))
        excl = unary_union([g for g in (bodies_union.buffer(0.4) if bodies_union else None,
                                        walls_union.buffer(1.0) if walls_union else None,
                                        roads_union) if g is not None])
        ex = contains_xy(excl, X.ravel(), Z.ravel()).reshape(ny, nx)
        m &= ~ex
        m = ndi.binary_opening(m, iterations=1)
        m = ndi.binary_closing(m, iterations=2) & ~ex
        lab, n = ndi.label(m)
        if n:
            sizes = ndi.sum(m, lab, range(1, n + 1))
            m = np.isin(lab, np.nonzero(sizes > 60)[0] + 1)
        self.mask = m
        # Stärke der Verformung: 0 am Rand, 1 ab 3 m innen
        dist = ndi.distance_transform_edt(m)
        self.amp = np.clip((dist - 0.5) / 3.0, 0, 1)
        self.amp = self.amp * self.amp * (3 - 2 * self.amp)
        self.Dsm = ndi.gaussian_filter(D, 2.2)
        print('Felszone', int(m.sum()), 'm²', flush=True)

    # Abtastung im Raster (Spielkonvention wie geo.ground)
    def _bil(self, A, x, z):
        return self.geo._bil(A, x, z)

    def base(self, x, z):
        """Gelände bikubisch (glatter als bilinear, gleiche Stützwerte)."""
        c = np.asarray(x, float) - self.geo.X0; r = self.geo.Z1 - np.asarray(z, float)
        return ndi.map_coordinates(self.geo.dgm, [r, c], order=3, mode='nearest')

    def amplitude(self, x, z):
        return np.clip(self._bil(self.amp, x, z), 0, 1)

    def inside(self, x, z):
        return self._bil(self.mask.astype(float), x, z) > 0.02

    def smooth_normal(self, x, z):
        e = 1.0
        hx = (self._bil(self.Dsm, x + e, z) - self._bil(self.Dsm, x - e, z)) / (2 * e)
        hz = (self._bil(self.Dsm, x, z + e) - self._bil(self.Dsm, x, z - e)) / (2 * e)
        n = np.stack([-hx, np.ones_like(hx), -hz], 1)
        return n / np.linalg.norm(n, axis=1, keepdims=True)

    def displacement(self, P, n, lod):
        """Verschiebung längs n: blockige Großform (Terrassen), Schichtpakete in Flecken (steil einfallendes
        Unterdevon, Dicke 1,4 bis 3,5 m, Stufen mit kleinen Überhängen), Klüfte, feines Relief."""
        N = self.noise
        # Großform: in Stufen gebrochenes Rauschen (Bruchflächen statt Hügel)
        big = 1.25 * N.fbm(P / 15.0, 3)
        q = big / 0.55
        fq = q - np.floor(q)
        sm = np.clip((fq - 0.62) / 0.38, 0, 1); sm = sm * sm * (3 - 2 * sm)
        blocks = (np.floor(q) + sm) * 0.55
        # Schichtung: Ebenen mit Normale bed, verbogen; Dicke je Paket verschieden
        bed = np.array([0.42, 0.62, -0.66]); bed /= np.linalg.norm(bed)
        s = (P @ bed + 1.6 * N.fbm(P / 21.0 + 3.1, 2)) / 2.3
        idx = np.floor(s); fr = s - idx
        jit = 0.6 + 0.8 * ((np.sin(idx * 12.9898) * 43758.5453) % 1.0)
        rise = np.clip(fr / 0.06, 0, 1); rise = rise * rise * (3 - 2 * rise)
        bedd = 0.42 * jit * rise * (1 - fr) ** 0.8
        patch = np.clip((N(P / 26.0 + 9.0) + 0.1) / 0.35, 0, 1)
        d = blocks + bedd * patch
        d = d + 0.22 * N.fbm(P / 3.4 + 1.3, 2)
        if lod <= 1:
            d = d + 0.07 * N.fbm(P / 0.9 + 7.7, 2)
        # Klüfte: senkrechte Trennflächen (Voronoi-Kanten), schmal
        if lod <= 2:
            qv = P * np.array([1.0, 0.3, 1.0])
            ed = worley_edge(qv, 7.0)
            d = d - 0.3 * np.clip(1 - ed / 0.22, 0, 1) ** 2
        return np.clip(d - 0.25, -1.3, 1.6)

    def surface(self, x, z, lod):
        """Felsoberfläche (Punkte, Unity) an (x, z)."""
        x = np.asarray(x, float); z = np.asarray(z, float)
        y = self.base(x, z)
        P0 = np.stack([x, y, z], 1)
        n = self.smooth_normal(x, z)
        A = self.amplitude(x, z)
        d = self.displacement(P0, n, lod)
        return P0 + n * (A * (d + SINK) - SINK)[:, None]

    def surface_normal(self, x, z, lod, h=0.08):
        px = self.surface(x + h, z, lod) - self.surface(x - h, z, lod)
        pz = self.surface(x, z + h, lod) - self.surface(x, z - h, lod)
        n = np.cross(pz, px)
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        return np.where(n[:, 1:2] < 0, -n, n)

    # ------------------------------------------------------------------ Meshes
    def chunk_mesh(self, cx, cz, lod):
        import bpy  # noqa: F401  (bmesh braucht bpy)
        import bmesh
        step, split = LODS[lod]
        n = int(round(CHUNK / step)) + 1
        xs = cx + np.arange(n) * step; zs = cz + np.arange(n) * step
        X, Z = np.meshgrid(xs, zs)
        # Zelle gehört dazu, wenn eine ihrer Ecken in der Felszone (um 1 m erweitert) liegt
        ins = self.inside(X.ravel(), Z.ravel()).reshape(n, n)
        ins = ndi.binary_dilation(ins, iterations=max(1, int(round(1.0 / step))))
        cell = ins[:-1, :-1] | ins[1:, :-1] | ins[:-1, 1:] | ins[1:, 1:]
        if not cell.any():
            return None
        bm = bmesh.new()
        vid = {}
        def V(i, j):
            k = (i, j)
            if k not in vid:
                vid[k] = bm.verts.new((xs[j], zs[i], 0.0))
            return vid[k]
        for i, j in zip(*np.nonzero(cell)):
            bm.faces.new((V(i, j), V(i, j + 1), V(i + 1, j + 1), V(i + 1, j)))
        bm.verts.ensure_lookup_table()
        # Basishöhe setzen, dann lange Kanten (Steilstufen) teilen
        co = np.array([v.co[:2] for v in bm.verts])
        y = self.base(co[:, 0], co[:, 1])
        for v, yy in zip(bm.verts, y):
            v.co.z = yy
        if split:
            for _ in range(3):
                long_e = [e for e in bm.edges if e.calc_length() > split]
                if not long_e:
                    break
                bmesh.ops.subdivide_edges(bm, edges=long_e, cuts=1, use_grid_fill=True)
                co = np.array([v.co[:2] for v in bm.verts])
                y = self.base(co[:, 0], co[:, 1])
                for v, yy in zip(bm.verts, y):
                    v.co.z = yy
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.verts.ensure_lookup_table(); bm.verts.index_update()
        co = np.array([v.co[:2] for v in bm.verts])
        tris = np.array([[v.index for v in f.verts] for f in bm.faces], np.int64)
        boundary = []
        for e in bm.edges:
            if e.is_boundary and e.link_faces:
                f = e.link_faces[0]
                other = [v.index for v in f.verts if v not in e.verts]
                boundary.append((e.verts[0].index, e.verts[1].index, other[0] if other else e.verts[0].index))
        bm.free()
        P = self.surface(co[:, 0], co[:, 1], lod)
        Nn = self.surface_normal(co[:, 0], co[:, 1], lod)
        m = Mesh()
        uvs = self.uv(co, P)
        I = tris.copy()
        fmesh.orient(P, I, np.array([0, 1.0, 0]))   # erst nach oben, dann je Dreieck nach seiner Normalen prüfen
        a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
        fn = np.cross(b - a, c - a)
        nav = Nn[I[:, 0]] + Nn[I[:, 1]] + Nn[I[:, 2]]
        flip = np.einsum('ij,ij->i', fn, nav) < 0
        I[flip] = I[flip][:, [0, 2, 1]]
        m.add(FELS, P, Nn, uvs, I)
        # Schürze an den Kachelrändern und am freien Rand: 1,2 m nach unten
        if boundary:
            sk = Mesh()
            for (ia, ib, ic) in boundary:
                pa, pb = P[ia], P[ib]
                qa, qb = pa - np.array([0, 1.2, 0]), pb - np.array([0, 1.2, 0])
                mid = (pa + pb) / 2
                # außen = weg vom dritten Punkt des Randdreiecks
                out = mid - P[ic]; out[1] = 0
                nn = np.cross(pb - pa, np.array([0, -1.0, 0]))
                if nn @ out < 0:
                    nn = -nn
                nn /= max(np.linalg.norm(nn), 1e-9)
                sk.quad(FELS, pa, pb, qb, qa, n=nn, uv=[uvs[ia], uvs[ib], uvs[ib] + [0, 1.2], uvs[ia] + [0, 1.2]])
            m.merge(sk)
        return m

    def uv(self, co, P):
        """uv.x: Höhlung/Abschattung (0 offen .. 1 tief), uv.y: Übergang zu Boden und Bewuchs (0 Fels .. 1 Boden);
        FPVSim/Fels liest die Texturen aus den Weltkoordinaten (triplanar)."""
        A = self.amplitude(co[:, 0], co[:, 1])
        base = self.base(co[:, 0], co[:, 1])
        cav = np.clip((base + 0.25 - P[:, 1]) / 0.8, 0, 1)
        soil = np.clip(1 - A * 1.4, 0, 1)
        return np.stack([cav, soil], 1)

    def chunks(self):
        ny, nx = self.mask.shape
        out = []
        x0 = math.floor(self.geo.X0 / CHUNK) * CHUNK; z0 = math.floor(self.geo.Z0 / CHUNK) * CHUNK
        for cz in np.arange(z0, self.geo.Z1, CHUNK):
            for cx in np.arange(x0, self.geo.X1, CHUNK):
                c0 = int(max(0, cx - self.geo.X0 - 2)); c1 = int(min(nx, cx + CHUNK - self.geo.X0 + 2))
                r0 = int(max(0, self.geo.Z1 - (cz + CHUNK) - 2)); r1 = int(min(ny, self.geo.Z1 - cz + 2))
                if c1 > c0 and r1 > r0 and self.mask[r0:r1, c0:c1].any():
                    out.append((float(cx), float(cz)))
        return out

    def cut_targets(self):
        """Zielhöhen für das Gelände unter dem Fels (1-m-Raster des Auszugs), sonst +inf. Senkrechtes Absenken
        allein schiebt eine steile Wand kaum zurück; deshalb zuerst Minimum im Umkreis von 2,5 m (die Wand weicht
        waagrecht zurück), dann je nach Verformungsstärke tiefer, damit Klüfte und Mulden des Felses nie Gelände
        durchscheinen lassen."""
        t = np.full(self.geo.dgm.shape, np.inf)
        yy, xx = np.mgrid[-3:4, -3:4]
        ero = ndi.grey_erosion(self.geo.dgm, footprint=(xx * xx + yy * yy) <= 6.5)
        a = self.amp
        sel = a > 0.05
        t[sel] = np.minimum(self.geo.dgm[sel] - 0.5 - 1.9 * a[sel], ero[sel] - 0.3 - 1.2 * a[sel])
        return t
