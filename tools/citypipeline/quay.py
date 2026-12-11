#!/usr/bin/env python3
"""
Quay walls along the rivers (used by streets.py).

The elevation model has the quays of the Altstadt in it: 1.5 to 2.5 m of wall between the promenade and the water,
vertical. A heightmap with a sample every metre cannot hold a vertical wall. It made a ramp of it, one cell wide,
with the paving stretched down it, a saw-toothed water line, and the paths at the edge hanging over the ramp.

So where the bank is steep, the pipeline builds the quay itself:
  - the quay line: the outline of the land (elevation model and the mapped rivers), smoothed, half a metre out;
  - on top a band of `WIDTH` metres: coping stones at the edge, paving behind. The street surfaces are cut off
    at the band, the band joins them without a seam (it is one of streets.py's layers);
  - from the band's outer edge a vertical wall down to well below the water;
  - the terrain under the band: flat at the crown's height in the pipeline's ground (the band and its neighbours
    read their heights there), and in Unity sunk to the river bed for the outer `DEEP` metres (bank_mask.png), so
    no slope of terrain stands out of the wall. Between the sunk samples and the first untouched ones the terrain
    is a ramp, hidden under the band: that is why the band is as wide as two diagonals of a terrain cell.
Where the bank is flat (the far bank of the Rhine, the meadows of the Moselle) nothing changes.

Unity's terrain has 2049 samples a side for 2305 in terrain.raw (CityImporter.BuildTerrain). The mask is written
so that exactly the terrain samples within `DEEP` metres of the wall are sunk; UNITY_N must follow the importer.
"""
import json, os
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
from scipy.spatial import cKDTree
from shapely import (Polygon, MultiPolygon, LineString, LinearRing, STRtree, make_valid, get_parts, union_all,
                     points, contains_xy, prepare)
from shapely.geometry.polygon import orient

UNITY_N = 2049          # heightmap samples a side in Unity
WIDTH = 3.4             # the band on top of the quay, from the wall inland
COPING = 0.6            # of which coping stones
DEEP = 1.6              # Unity's terrain samples this near the wall (inland) are sunk: one cell diagonal
MIN_HEIGHT = 0.8        # a quay: the land behind stands this far above the water
BELOW = 4.5             # the wall reaches this far below the water
LEDGE = 0.9             # the foot of a high wall: a ledge this wide ...
LEDGE_UP = 0.45         # ... this far above the water (Deutsches Eck, Peter-Altmeier-Ufer: wall in two stages)
LEDGE_FROM = 1.5        # walls lower than this above the water have no ledge (it grows to full width over 0.7 m more)


def _polys(g):
    return [p for p in get_parts(g) if p.geom_type == 'Polygon' and not p.is_empty]


def water_level(H):
    """The rivers' surface as CityImporter.BuildTerrain finds it: the tall peak in the lowest 3 m of the terrain."""
    h = H[::4, ::4]
    lo = float(h.min())
    hist = np.bincount(np.clip(((h - lo) / 0.05).astype(int), 0, 60).ravel(), minlength=61)[:60]
    peak = int(hist[1:].argmax()) + 1 if hist[1:].max() > hist[0] else 0
    knee = peak
    while knee < 59 and hist[knee] >= 0.02 * hist[peak]:
        knee += 1
    top = lo + knee * 0.05 + 0.1
    return top, top + 0.08


class Quay:
    def __init__(self, ground, mask_path, region, buildings=None):
        import cv2
        H = ground.H.astype(np.float64)
        n = ground.n
        self.ground = ground
        self.top, self.surface = water_level(H)
        self.bottom = self.surface - BELOW
        m = np.asarray(Image.open(mask_path).convert('L'))[::-1] > 127          # row 0 = south
        water = m | (H < self.top)
        lab, k = ndi.label(water)
        size = ndi.sum(water, lab, np.arange(1, k + 1))
        river = np.isin(lab, 1 + np.nonzero(size > 20000)[0])
        self.river = river
        land = (~river).astype(np.uint8)
        # outline of the land, through the centres of its outermost samples
        cs, hier = cv2.findContours(land, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
        shells = {}
        for i, c in enumerate(cs):
            if hier[0][i][3] < 0 and len(c) >= 4:
                shells[i] = [c[:, 0, :].astype(np.float64) + (ground.x0, ground.z0), []]
        for i, c in enumerate(cs):
            p = hier[0][i][3]
            if p >= 0 and p in shells and len(c) >= 4:
                shells[p][1].append(c[:, 0, :].astype(np.float64) + (ground.x0, ground.z0))
        raw = [make_valid(Polygon(s, h)) for s, h in shells.values()]
        P = union_all([g for g in raw if g.area > 30])
        # jetties and notches under 3 m are not the bank; then straight runs instead of the raster's steps
        P = P.buffer(-1.5, quad_segs=2).buffer(3.0, quad_segs=2).buffer(-1.5, quad_segs=2)
        P = make_valid(P.simplify(0.8)).buffer(0.5, quad_segs=3).simplify(0.05)
        self.land = MultiPolygon([orient(p, 1.0) for p in _polys(make_valid(P)) if p.area > 30])
        prepare(self.land)

        minx, minz, maxx, maxz = region.bounds
        field_h = _Bilinear(H, ground.x0, ground.z0)
        runs, caps, S_xy, S_n, S_c, S_end, S_u, S_e = [], [], [], [], [], [], [], []
        u0 = 0.0
        for pg in self.land.geoms:
            for ring in [pg.exterior] + list(pg.interiors):
                L = ring.length
                k = int(L / 0.5)
                if k < 80:
                    continue
                d = np.arange(k) * (L / k)
                xy = np.array([ring.interpolate(t).coords[0] for t in d])
                tan = np.roll(xy, -1, axis=0) - np.roll(xy, 1, axis=0)
                tan /= np.maximum(np.linalg.norm(tan, axis=1, keepdims=True), 1e-9)
                nin = np.column_stack([-tan[:, 1], tan[:, 0]])                   # the polygon's inside is on the left
                # the crown: the land 3 to 6.5 m behind the line
                hs = np.stack([field_h(xy[:, 0] + nin[:, 0] * t, xy[:, 1] + nin[:, 1] * t) for t in np.arange(3.0, 6.6, 0.5)])
                c = np.percentile(hs, 70, axis=0)
                c = ndi.median_filter(c, size=17, mode='wrap')
                c = ndi.gaussian_filter1d(c, 10.0, mode='wrap')                  # sigma 5 m
                steep = c > self.surface + MIN_HEIGHT
                edge = (xy[:, 0] < minx + 2) | (xy[:, 0] > maxx - 2) | (xy[:, 1] < minz + 2) | (xy[:, 1] > maxz - 2)
                steep &= ~edge
                # no gaps under 12 m in a quay, no quay under 25 m
                t3 = np.tile(steep, 3)
                t3 = ndi.binary_closing(t3, np.ones(25, bool))
                t3 = ndi.binary_opening(t3, np.ones(51, bool))
                steep = t3[k:2 * k] & ~edge
                if not steep.any():
                    continue
                closed = bool(steep.all())
                if closed:
                    runs.append(LinearRing(xy)); idx = [np.arange(k)]
                else:
                    start = int(np.nonzero(~steep)[0][0])
                    order = (np.arange(k) + start) % k
                    s = steep[order]
                    b = np.diff(np.r_[0, s.astype(int), 0])
                    idx = [order[i0:i1] for i0, i1 in zip(np.nonzero(b == 1)[0], np.nonzero(b == -1)[0]) if i1 - i0 >= 20]
                    for ii in idx:
                        runs.append(LineString(xy[ii]))
                        for e in (ii[0], ii[-1]):
                            caps.append(LineString([xy[e], xy[e] + nin[e] * WIDTH]))
                for ii in idx:
                    S_xy.append(xy[ii]); S_n.append(nin[ii]); S_c.append(c[ii])
                    e = np.zeros(len(ii), bool)
                    if not closed:
                        e[0] = e[-1] = True
                    S_end.append(e)
                    # metres along the wall (the texture's u), and metres to the wall's nearer end
                    a = np.arange(len(ii)) * (L / k)
                    S_u.append(u0 + a)
                    S_e.append(np.full(len(ii), np.inf) if closed else np.minimum(a, a[-1] - a))
                    u0 += a[-1] + 50.0
        self.runs, self.caps = runs, caps
        if not runs:
            self.cut = self.coping = self.paving = MultiPolygon()
            return
        self.S_xy, self.S_n, self.S_c = np.vstack(S_xy), np.vstack(S_n), np.concatenate(S_c)
        self.S_end = np.concatenate(S_end)
        self.S_u, self.S_e = np.concatenate(S_u), np.concatenate(S_e)
        self.run_lines = STRtree(runs)
        self.tree = cKDTree(self.S_xy)
        self.cut = union_all([r.buffer(WIDTH, cap_style='flat', quad_segs=3) for r in runs])
        band = make_valid(self.cut.intersection(self.land))
        cop = make_valid(union_all([r.buffer(COPING, cap_style='flat', quad_segs=3) for r in runs]).intersection(self.land))
        self.coping = MultiPolygon([p for p in _polys(cop) if p.area > 0.05])
        self.paving = MultiPolygon([p for p in _polys(make_valid(band.difference(cop))) if p.area > 0.05])
        self.lines = STRtree(runs + caps)
        self.length = float(sum(r.length for r in runs))
        print('quay: water at %.2f m, %d walls, %.0f m, crown %.1f to %.1f m above the water' %
              (self.surface, len(runs), self.length, float(self.S_c.min() - self.surface), float(self.S_c.max() - self.surface)))

    # ------------------------------------------------------------------------------------------ distances

    def signed(self, x, z, reach=8.0):
        """Distance to the nearest wall, positive inland; np.inf beyond `reach` and past a wall's end.
        Also the crown's height there."""
        x = np.asarray(x, np.float64); z = np.asarray(z, np.float64)
        q = np.column_stack([x.ravel(), z.ravel()])
        d, i = self.tree.query(q, distance_upper_bound=reach)
        ok = np.isfinite(d)
        i = np.where(ok, i, 0)
        # past the end of a wall: the nearest point is the wall's last one and we are beside it, not behind it
        v = q - self.S_xy[i]
        along = np.abs(v[:, 0] * self.S_n[i][:, 1] - v[:, 1] * self.S_n[i][:, 0])
        ok &= ~(self.S_end[i] & (along > 0.3))
        inside = contains_xy(self.land, q[:, 0], q[:, 1])
        return np.where(ok, np.where(inside, d, -d), np.inf).reshape(x.shape), self.S_c[i].reshape(x.shape)

    def is_wall(self, mids):
        """Edge middles (N x 2) lying on the wall line or on a wall's end."""
        hit = self.lines.query(points(np.asarray(mids)), predicate='dwithin', distance=0.15)[0]
        out = np.zeros(len(mids), bool); out[hit] = True
        return out

    def is_run(self, mids):
        """Edge middles (N x 2) lying on the wall line itself (not on a wall's end)."""
        hit = self.run_lines.query(points(np.asarray(mids)), predicate='dwithin', distance=0.15)[0]
        out = np.zeros(len(mids), bool); out[hit] = True
        return out

    def profile(self, pts, top):
        """For points on the wall line (N x 2) with the height of the wall's top there:
        the direction out into the river, metres along the wall (falling along cross(up, outward normal), the
        direction the ground shader takes as the texture's u), the ledge's height and its width.
        All of it depends on the point alone, so two faces sharing a point share the ledge's corner."""
        pts = np.asarray(pts, np.float64)
        _, i = self.tree.query(pts)
        nin = self.S_n[i]
        tan = np.column_stack([nin[:, 1], -nin[:, 0]])
        u = -(self.S_u[i] + np.einsum('ij,ij->i', pts - self.S_xy[i], tan))
        high = np.asarray(top, np.float64) - self.surface
        w = np.clip((high - LEDGE_FROM) / 0.7, 0, 1) * np.clip((self.S_e[i] - 1.0) / 4.0, 0, 1)
        w = w * w * (3 - 2 * w) * LEDGE
        w[w < 0.03] = 0.0
        yl = np.minimum(self.surface + LEDGE_UP, np.asarray(top, np.float64) - 0.3)
        return -nin, u, yl, w

    # ------------------------------------------------------------------------------------------ terrain

    def fill(self, ground):
        """The pipeline's ground behind the wall: flat at the crown's height, back to the real terrain over 3 m.
        ground.H0 keeps the untouched heights (fit_terrain writes the difference for Unity)."""
        if not hasattr(ground, 'H0'):
            ground.H0 = ground.H.copy()
        if not self.runs:
            return
        n = ground.n
        cc, rr = np.meshgrid(np.arange(n), np.arange(n))
        near = np.zeros((n, n), bool)
        ij = np.round(self.S_xy - (ground.x0, ground.z0)).astype(int)
        ok = (ij[:, 0] >= 0) & (ij[:, 0] < n) & (ij[:, 1] >= 0) & (ij[:, 1] < n)
        near[ij[ok, 1], ij[ok, 0]] = True
        near = ndi.binary_dilation(near, iterations=8)
        r, c = np.nonzero(near)
        d, crown = self.signed(c + ground.x0, r + ground.z0)
        # in front of the wall only as far as the band's outer points read the ground (and not at a wall's end,
        # where Unity does not sink the terrain: it would stand out of the water there)
        use = np.isfinite(d) & (d > -1.5) & (d < 5.6)
        use &= ~((d < 0) & (self._to_ends(c + ground.x0, r + ground.z0) < 3.0))
        r, c, d, crown = r[use], c[use], d[use], crown[use]
        t = np.clip((d - 2.6) / 2.8, 0, 1)
        t = t * t * (3 - 2 * t)
        old = ground.H[r, c]
        ground.H[r, c] = (crown * (1 - t) + old * t).astype(ground.H.dtype)
        print('quay: ground set to the crown at %d samples, mean change %.2f m' % (len(r), float(np.abs(ground.H[r, c] - old).mean())))

    def write_mask(self, cd):
        """bank_mask.png (like water_mask.png: 1 m, row 0 = north): the samples Unity sinks to the river bed."""
        n = self.ground.n
        out = np.zeros((n, n), np.uint8)
        if self.runs:
            step = (n - 1.0) / (UNITY_N - 1.0)
            near = np.zeros((UNITY_N, UNITY_N), bool)
            ij = np.round((self.S_xy - (self.ground.x0, self.ground.z0)) / step).astype(int)
            ok = (ij[:, 0] >= 0) & (ij[:, 0] < UNITY_N) & (ij[:, 1] >= 0) & (ij[:, 1] < UNITY_N)
            near[ij[ok, 1], ij[ok, 0]] = True
            near = ndi.binary_dilation(near, iterations=7)
            r, c = np.nonzero(near)
            x, z = self.ground.x0 + c * step, self.ground.z0 + r * step
            d, _ = self.signed(x, z)
            # not the last 1.7 m before a wall's end: the ramp up to the untouched terrain must stay under the band
            dist_end = self._to_ends(x, z)
            deep = np.isfinite(d) & (d < DEEP) & (d > -6.0) & (dist_end > DEEP + 0.1)
            # in front of the wall only what is land now (the rest is river anyway)
            r, c = r[deep], c[deep]
            rr, cc = np.rint(r * step).astype(int), np.rint(c * step).astype(int)   # Mathf.RoundToInt: half to even
            out[rr, cc] = 255
            self.sunk = int(deep.sum())
        Image.fromarray(out[::-1]).save(os.path.join(cd, 'bank_mask.png'), optimize=True)
        print('quay: bank_mask.png, %d terrain samples sunk' % getattr(self, 'sunk', 0))

    def _to_ends(self, x, z):
        ends = [np.asarray(c.coords[0]) for c in self.caps]
        if not ends:
            return np.full(len(x), np.inf)
        d, _ = cKDTree(np.array(ends)).query(np.column_stack([x, z]))
        return d

    # ------------------------------------------------------------------------------------------ trees

    def move_trees(self, trees, ground, blocked):
        """Trees standing in the band move behind it (not into a house: blocked(x, z)); trees in front of the wall or
        in the river go."""
        if not self.runs or not trees:
            return trees, 0, 0
        T = np.array([[t[0], t[2]] for t in trees])
        d, _ = self.signed(T[:, 0], T[:, 1], reach=WIDTH + 2.0)
        n = self.ground.n
        ci = np.clip(np.round(T[:, 0] - self.ground.x0).astype(int), 0, n - 1)
        ri = np.clip(np.round(T[:, 1] - self.ground.z0).astype(int), 0, n - 1)
        wet = self.river[ri, ci] & ~contains_xy(self.land, T[:, 0], T[:, 1])
        out, moved, gone = [], 0, 0
        _, i = self.tree.query(T)
        for k, t in enumerate(trees):
            if (np.isfinite(d[k]) and d[k] < 0.2) or wet[k]:
                gone += 1
                continue
            if np.isfinite(d[k]) and d[k] < WIDTH + 0.5:
                p = T[k] + self.S_n[i[k]] * (WIDTH + 0.9 - d[k])
                if blocked(p[0], p[1]):
                    gone += 1
                    continue
                t = [round(float(p[0]), 2), round(float(ground(p[0], p[1])), 2), round(float(p[1]), 2)] + list(t[3:])
                moved += 1
            out.append(t)
        return out, moved, gone

    def move_props(self, props):
        """Street furniture (type, x, z, yaw) in the band moves just behind it: Unity stands it on the surface
        nearest to the terrain, and under the band the terrain is the river bed."""
        if not self.runs or not props:
            return props, 0, 0
        T = np.array([[p[1], p[2]] for p in props], np.float64)
        d, _ = self.signed(T[:, 0], T[:, 1], reach=WIDTH + 2.0)
        _, i = self.tree.query(T)
        out, moved, gone = [], 0, 0
        for k, p in enumerate(props):
            if np.isfinite(d[k]) and d[k] < 0.0:
                gone += 1
                continue
            if np.isfinite(d[k]) and d[k] < WIDTH + 0.2:
                q = T[k] + self.S_n[i[k]] * (WIDTH + 0.4 - d[k])
                p = (p[0], float(q[0]), float(q[1])) + tuple(p[3:])
                moved += 1
            out.append(p)
        return out, moved, gone


class _Bilinear:
    def __init__(self, A, x0, z0):
        self.A, self.x0, self.z0 = A, x0, z0

    def __call__(self, x, z):
        A = self.A
        c = np.clip(np.asarray(x, np.float64) - self.x0, 0, A.shape[1] - 1.001)
        r = np.clip(np.asarray(z, np.float64) - self.z0, 0, A.shape[0] - 1.001)
        c0, r0 = c.astype(np.int64), r.astype(np.int64)
        tx, ty = c - c0, r - r0
        return ((A[r0, c0] * (1 - tx) + A[r0, c0 + 1] * tx) * (1 - ty)
                + (A[r0 + 1, c0] * (1 - tx) + A[r0 + 1, c0 + 1] * tx) * ty)
