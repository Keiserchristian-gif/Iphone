"""Signed distance fields for the bronze group of the Kaiser-Wilhelm-Denkmal (Agent denkmal3).

The figure is described as a list of primitives (ellipsoids, round cones, rounded boxes, tori, clipped ellipsoid shells),
each in a group; inside a group they are joined with a smooth minimum (or cut away with a smooth maximum), the groups
are joined with a hard minimum (separately cast parts meet in a crease). Surface noise per primitive gives fur, hair
strands and the casting skin. The field is evaluated with numba on a sparse block grid and meshed with marching cubes.

Coordinates are Unity's: x right of the horse, y up, z forward (the horse looks along +z), metres, slab top y = 0.
"""
import math

import numpy as np
from numba import njit, prange

# primitive record layout (float64 x NP)
NP = 40
T_ELL, T_CONE, T_BOX, T_TORUS, T_SHELL = 0, 1, 2, 3, 4
OP_UNION, OP_SUB = 0, 1
F_TYPE, F_GROUP, F_OP, F_K, F_ZONE, F_NAMP, F_NFREQ, F_NSTR = 0, 1, 2, 3, 4, 5, 6, 7
F_A, F_B, F_R1, F_R2, F_FLAT, F_R, F_F, F_NKIND = 8, 11, 14, 15, 16, 17, 26, 29
F_CC, F_CH = 30, 33           # clip box centre and half size (shell), in the shell's local frame
F_AX = 36                     # noise stretch axis (world)
F_CHAIN = 39                  # tube id: its round cones are joined hard, then the tube smoothly with the group (-1: none)
BIG = 1e3


# ------------------------------------------------------------------ noise (gradient noise, deterministic)

def make_perm(seed=7):
    rng = np.random.default_rng(seed)
    p = rng.permutation(256)
    return np.concatenate([p, p]).astype(np.int64)


PERM = make_perm()


@njit(cache=True, fastmath=True)
def _fade(t):
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


@njit(cache=True, fastmath=True)
def _grad(h, x, y, z):
    h = h & 15
    u = x if h < 8 else y
    v = y if h < 4 else (x if (h == 12 or h == 14) else z)
    return (u if (h & 1) == 0 else -u) + (v if (h & 2) == 0 else -v)


@njit(cache=True, fastmath=True)
def noise3(perm, x, y, z):
    fx = math.floor(x); fy = math.floor(y); fz = math.floor(z)
    X = int(fx) & 255; Y = int(fy) & 255; Z = int(fz) & 255
    x -= fx; y -= fy; z -= fz
    u = _fade(x); v = _fade(y); w = _fade(z)
    A = perm[X] + Y; AA = perm[A] + Z; AB = perm[A + 1] + Z
    B = perm[X + 1] + Y; BA = perm[B] + Z; BB = perm[B + 1] + Z
    g0 = _grad(perm[AA], x, y, z); g1 = _grad(perm[BA], x - 1, y, z)
    g2 = _grad(perm[AB], x, y - 1, z); g3 = _grad(perm[BB], x - 1, y - 1, z)
    g4 = _grad(perm[AA + 1], x, y, z - 1); g5 = _grad(perm[BA + 1], x - 1, y, z - 1)
    g6 = _grad(perm[AB + 1], x, y - 1, z - 1); g7 = _grad(perm[BB + 1], x - 1, y - 1, z - 1)
    l0 = g0 + u * (g1 - g0); l1 = g2 + u * (g3 - g2); l2 = g4 + u * (g5 - g4); l3 = g6 + u * (g7 - g6)
    m0 = l0 + v * (l1 - l0); m1 = l2 + v * (l3 - l2)
    return m0 + w * (m1 - m0)


@njit(cache=True, fastmath=True)
def fbm(perm, x, y, z, octaves):
    s = 0.0; a = 1.0; f = 1.0; n = 0.0
    for o in range(octaves):
        s += a * noise3(perm, x * f + o * 17.3, y * f + o * 5.1, z * f + o * 11.7)
        n += a; a *= 0.5; f *= 2.03
    return s / n


# ------------------------------------------------------------------ primitives

@njit(cache=True, fastmath=True)
def smin(a, b, k):
    if k <= 0.0:
        return min(a, b)
    h = max(k - abs(a - b), 0.0) / k
    return min(a, b) - h * h * k * 0.25


@njit(cache=True, fastmath=True)
def smax(a, b, k):
    return -smin(-a, -b, k)


@njit(cache=True, fastmath=True)
def _local(P, i, px, py, pz):
    dx = px - P[i, F_A]; dy = py - P[i, F_A + 1]; dz = pz - P[i, F_A + 2]
    R = F_R
    lx = P[i, R] * dx + P[i, R + 1] * dy + P[i, R + 2] * dz
    ly = P[i, R + 3] * dx + P[i, R + 4] * dy + P[i, R + 5] * dz
    lz = P[i, R + 6] * dx + P[i, R + 7] * dy + P[i, R + 8] * dz
    return lx, ly, lz


@njit(cache=True, fastmath=True)
def _ell(lx, ly, lz, rx, ry, rz):
    k0 = math.sqrt((lx / rx) ** 2 + (ly / ry) ** 2 + (lz / rz) ** 2)
    k1 = math.sqrt((lx / (rx * rx)) ** 2 + (ly / (ry * ry)) ** 2 + (lz / (rz * rz)) ** 2)
    if k1 < 1e-12:
        return -min(rx, min(ry, rz))
    return k0 * (k0 - 1.0) / k1


@njit(cache=True, fastmath=True)
def _boxd(lx, ly, lz, hx, hy, hz, r):
    qx = abs(lx) - hx + r; qy = abs(ly) - hy + r; qz = abs(lz) - hz + r
    ox = max(qx, 0.0); oy = max(qy, 0.0); oz = max(qz, 0.0)
    return math.sqrt(ox * ox + oy * oy + oz * oz) + min(max(qx, max(qy, qz)), 0.0) - r


@njit(cache=True, fastmath=True)
def prim_dist(P, i, px, py, pz):
    t = int(P[i, F_TYPE])
    if t == T_ELL:
        lx, ly, lz = _local(P, i, px, py, pz)
        d = _ell(lx, ly, lz, P[i, F_B], P[i, F_B + 1], P[i, F_B + 2])
    elif t == T_CONE:
        ax = P[i, F_A]; ay = P[i, F_A + 1]; az = P[i, F_A + 2]
        qx = px - ax; qy = py - ay; qz = pz - az
        bx = P[i, F_B] - ax; by = P[i, F_B + 1] - ay; bz = P[i, F_B + 2] - az
        s = P[i, F_FLAT]
        if s < 0.999:
            fx = P[i, F_F]; fy = P[i, F_F + 1]; fz = P[i, F_F + 2]
            c = (qx * fx + qy * fy + qz * fz) * (1.0 / s - 1.0)
            qx += c * fx; qy += c * fy; qz += c * fz
            c = (bx * fx + by * fy + bz * fz) * (1.0 / s - 1.0)
            bx += c * fx; by += c * fy; bz += c * fz
        r1 = P[i, F_R1]; r2 = P[i, F_R2]
        # iq's round cone (sdRoundCone between two points)
        l2 = bx * bx + by * by + bz * bz
        rr = r1 - r2
        a2 = l2 - rr * rr
        il2 = 1.0 / max(l2, 1e-12)
        y = qx * bx + qy * by + qz * bz
        z = y - l2
        wx = qx * l2 - bx * y; wy = qy * l2 - by * y; wz = qz * l2 - bz * y
        x2 = wx * wx + wy * wy + wz * wz
        y2 = y * y * l2
        z2 = z * z * l2
        k = (1.0 if rr > 0 else (-1.0 if rr < 0 else 0.0)) * rr * rr * x2
        if (1.0 if z > 0 else (-1.0 if z < 0 else 0.0)) * a2 * z2 > k:
            d = math.sqrt(x2 + z2) * il2 - r2
        elif (1.0 if y > 0 else (-1.0 if y < 0 else 0.0)) * a2 * y2 < k:
            d = math.sqrt(x2 + y2) * il2 - r1
        else:
            d = (math.sqrt(x2 * a2 * il2) + y * rr) * il2 - r1
        if s < 0.999:
            d *= s
    elif t == T_BOX:
        lx, ly, lz = _local(P, i, px, py, pz)
        d = _boxd(lx, ly, lz, P[i, F_B], P[i, F_B + 1], P[i, F_B + 2], P[i, F_R1])
    elif t == T_TORUS:
        lx, ly, lz = _local(P, i, px, py, pz)
        q = math.sqrt(lx * lx + lz * lz) - P[i, F_R1]
        d = math.sqrt(q * q + ly * ly) - P[i, F_R2]
    else:  # T_SHELL: ellipsoid (solid if thickness <= 0) or shell, clipped by a box in the same local frame
        lx, ly, lz = _local(P, i, px, py, pz)
        de = _ell(lx, ly, lz, P[i, F_B], P[i, F_B + 1], P[i, F_B + 2])
        th = P[i, F_R1]
        if th > 0.0:
            de = abs(de - P[i, F_R2]) - th
        dc = _boxd(lx - P[i, F_CC], ly - P[i, F_CC + 1], lz - P[i, F_CC + 2],
                   P[i, F_CH], P[i, F_CH + 1], P[i, F_CH + 2], 0.0)
        d = max(de, dc)
    return d


@njit(cache=True, fastmath=True)
def prim_noise(P, perm, i, px, py, pz):
    amp = P[i, F_NAMP]
    if amp == 0.0:
        return 0.0
    f = P[i, F_NFREQ]; st = P[i, F_NSTR]
    x = px; y = py; z = pz
    if st != 1.0:
        ux = P[i, F_AX]; uy = P[i, F_AX + 1]; uz = P[i, F_AX + 2]
        c = (x * ux + y * uy + z * uz) * (st - 1.0)
        x += c * ux; y += c * uy; z += c * uz
    kind = int(P[i, F_NKIND])
    if kind == 0:
        return amp * fbm(perm, x * f, y * f, z * f, 3)
    elif kind == 1:      # hair: ridged streaks
        n = fbm(perm, x * f, y * f, z * f, 2)
        return amp * (abs(n) * 2.0 - 0.35)
    else:                # leaves / curls: bumpy
        n = fbm(perm, x * f, y * f, z * f, 2)
        return -amp * abs(n) * 1.6


@njit(cache=True, fastmath=True)
def field_at(P, perm, NG, off, idx, gmin, cs, dims, px, py, pz, clampv, gd, gz, gbest):
    cx = int((px - gmin[0]) / cs); cy = int((py - gmin[1]) / cs); cz = int((pz - gmin[2]) / cs)
    if cx < 0 or cy < 0 or cz < 0 or cx >= dims[0] or cy >= dims[1] or cz >= dims[2]:
        return clampv, -1
    c = (cx * dims[1] + cy) * dims[2] + cz
    for g in range(NG):
        gd[g] = clampv; gz[g] = -1; gbest[g] = BIG
    chain = -1; cd = BIG; cg = 0; ck = 0.0; cz = -1
    for j in range(off[c], off[c + 1]):
        i = idx[j]
        g = int(P[i, F_GROUP])
        ch = int(P[i, F_CHAIN])
        if ch != chain and chain >= 0:
            gd[cg] = smin(gd[cg], cd, ck)
            if cd < gbest[cg]:
                gbest[cg] = cd; gz[cg] = cz
            chain = -1
        d = prim_dist(P, i, px, py, pz) + prim_noise(P, perm, i, px, py, pz)
        if ch >= 0:
            if chain < 0:
                chain = ch; cd = d; cg = g; ck = P[i, F_K]; cz = int(P[i, F_ZONE])
            elif d < cd:
                cd = d
            continue
        if int(P[i, F_OP]) == OP_UNION:
            gd[g] = smin(gd[g], d, P[i, F_K])
            if d < gbest[g]:
                gbest[g] = d; gz[g] = int(P[i, F_ZONE])
        else:
            gd[g] = smax(gd[g], -d, P[i, F_K])
    if chain >= 0:
        gd[cg] = smin(gd[cg], cd, ck)
        if cd < gbest[cg]:
            gbest[cg] = cd; gz[cg] = cz
    best = clampv; zone = -1
    for g in range(NG):
        if gd[g] < best:
            best = gd[g]; zone = gz[g]
    return best, zone


@njit(parallel=True, cache=True, fastmath=True)
def eval_points(P, perm, NG, off, idx, gmin, cs, dims, pts, clampv):
    n = pts.shape[0]
    out = np.empty(n, np.float32)
    zones = np.empty(n, np.int16)
    for t in prange(n):
        gd = np.empty(NG); gz = np.empty(NG, np.int64); gb = np.empty(NG)
        d, z = field_at(P, perm, NG, off, idx, gmin, cs, dims, pts[t, 0], pts[t, 1], pts[t, 2], clampv, gd, gz, gb)
        out[t] = d; zones[t] = z
    return out, zones


@njit(parallel=True, cache=True, fastmath=True)
def eval_block(P, perm, NG, off, idx, gmin, cs, dims, o, h, n, clampv):
    vol = np.empty((n, n, n), np.float32)
    for i in prange(n):
        gd = np.empty(NG); gz = np.empty(NG, np.int64); gb = np.empty(NG)
        for j in range(n):
            for k in range(n):
                d, z = field_at(P, perm, NG, off, idx, gmin, cs, dims, o[0] + i * h, o[1] + j * h, o[2] + k * h,
                                clampv, gd, gz, gb)
                vol[i, j, k] = d
    return vol


# ------------------------------------------------------------------ acceleration grid

def prim_bounds(P):
    """Conservative axis-aligned bounds of each primitive (before blending and noise)."""
    n = len(P)
    lo = np.zeros((n, 3)); hi = np.zeros((n, 3))
    for i in range(n):
        t = int(P[i, F_TYPE]); a = P[i, F_A:F_A + 3]
        if t == T_CONE:
            b = P[i, F_B:F_B + 3]; r = max(P[i, F_R1], P[i, F_R2])
            lo[i] = np.minimum(a, b) - r; hi[i] = np.maximum(a, b) + r
        elif t in (T_ELL, T_SHELL):
            R = P[i, F_R:F_R + 9].reshape(3, 3)
            rad = P[i, F_B:F_B + 3] + (P[i, F_R2] + P[i, F_R1] if t == T_SHELL and P[i, F_R1] > 0 else 0.0)
            ext = np.abs(R.T) @ rad          # world half extent of the rotated box round the ellipsoid
            lo[i] = a - ext; hi[i] = a + ext
        elif t == T_BOX:
            R = P[i, F_R:F_R + 9].reshape(3, 3)
            ext = np.abs(R.T) @ P[i, F_B:F_B + 3]
            lo[i] = a - ext; hi[i] = a + ext
        else:
            r = P[i, F_R1] + P[i, F_R2]
            lo[i] = a - r; hi[i] = a + r
    pad = P[:, F_K] + np.abs(P[:, F_NAMP]) * 1.2
    return lo - pad[:, None], hi + pad[:, None]


def build_grid(P, margin, cs):
    lo, hi = prim_bounds(P)
    lo -= margin; hi += margin
    gmin = lo.min(0) - cs
    gmax = hi.max(0) + cs
    dims = np.ceil((gmax - gmin) / cs).astype(np.int64)
    a = np.floor((lo - gmin) / cs).astype(np.int64); b = np.floor((hi - gmin) / cs).astype(np.int64)
    ext = b - a + 1
    cnt = ext.prod(1)
    prim = np.repeat(np.arange(len(P)), cnt)
    k = np.arange(cnt.sum()) - np.repeat(np.cumsum(cnt) - cnt, cnt)       # index inside each primitive's box
    ez = np.repeat(ext[:, 2], cnt); ey = np.repeat(ext[:, 1], cnt)
    cz = k % ez; cy = (k // ez) % ey; cx = k // (ez * ey)
    cell = ((np.repeat(a[:, 0], cnt) + cx) * dims[1] + np.repeat(a[:, 1], cnt) + cy) * dims[2] + np.repeat(a[:, 2], cnt) + cz
    order = np.lexsort((prim, cell))                                        # by cell, then primitive order
    cell = cell[order]; prim = prim[order]
    off = np.zeros(int(np.prod(dims)) + 1, np.int64)
    np.add.at(off, cell + 1, 1)
    off = np.cumsum(off)
    return dict(off=off, idx=prim.astype(np.int64), gmin=gmin.astype(np.float64), cs=float(cs), dims=dims, margin=margin)


class Field:
    def __init__(self, P, NG, margin=0.6, cs=0.5):
        self.P = np.ascontiguousarray(P, np.float64)
        self.NG = NG
        self.g = build_grid(self.P, margin, cs)

    def __call__(self, pts, clampv=None):
        g = self.g
        pts = np.ascontiguousarray(pts, np.float64)
        return eval_points(self.P, PERM, self.NG, g['off'], g['idx'], g['gmin'], g['cs'], g['dims'], pts,
                           g['margin'] if clampv is None else clampv)

    def grad(self, pts, e=0.004):
        d = np.zeros((len(pts), 3))
        for a in range(3):
            o = np.zeros(3); o[a] = e
            d[:, a] = (self(pts + o)[0] - self(pts - o)[0]) / (2 * e)
        n = np.linalg.norm(d, axis=1, keepdims=True)
        return d / np.maximum(n, 1e-9)

    def project(self, pts, offset=0.0, iters=6):
        """Moves points onto the surface (or to the given distance outside it)."""
        p = np.array(pts, np.float64)
        for _ in range(iters):
            d, _ = self(p)
            n = self.grad(p)
            p -= (d - offset)[:, None] * n
        return p


def mesh_field(P, NG, h, block=32, log=print):
    """Marching cubes over the blocks that the surface passes through. Returns vertices, faces (outward)."""
    from skimage.measure import marching_cubes
    P = np.ascontiguousarray(P, np.float64)
    coarse = Field(P, NG, margin=1.2, cs=0.6)
    fine = Field(P, NG, margin=4 * h, cs=max(0.25, block * h * 0.5))
    lo, hi = prim_bounds(P)
    gmin = lo.min(0) - 2 * h; gmax = hi.max(0) + 2 * h
    bs = block * h
    nb = np.ceil((gmax - gmin) / bs).astype(int)
    centres = np.stack(np.meshgrid(*[gmin[a] + (np.arange(nb[a]) + 0.5) * bs for a in range(3)], indexing='ij'), -1).reshape(-1, 3)
    dc, _ = coarse(centres, 1.2)
    half = 0.5 * bs * math.sqrt(3.0)
    keep = np.nonzero(np.abs(dc) < half * 1.3 + 0.05)[0]
    log(f'blocks {len(keep)} of {len(centres)} (h={h}, block {block})')
    g = fine.g
    V = []; F = []; nv = 0
    for bi, ci in enumerate(keep):
        o = centres[ci] - 0.5 * bs
        vol = eval_block(P, PERM, NG, g['off'], g['idx'], g['gmin'], g['cs'], g['dims'], o, h, block + 1, 4 * h)
        if vol.min() >= 0 or vol.max() <= 0:
            continue
        v, f, _, _ = marching_cubes(vol, level=0.0, spacing=(h, h, h), gradient_direction='ascent', allow_degenerate=False)
        V.append(v + o); F.append(f + nv); nv += len(v)
        if bi % 400 == 0:
            log(f'  block {bi}/{len(keep)}  vertices {nv}')
    V = np.concatenate(V); F = np.concatenate(F)
    # weld the copies on block faces
    key = np.round(V / h * 4096).astype(np.int64)
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    V = V[first]; F = inv.reshape(-1)[F]
    good = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])
    F = F[good][:, [0, 2, 1]]        # counter-clockwise seen from outside (right-handed, as maths)
    log(f'mesh: {len(V)} vertices, {len(F)} triangles')
    return V.astype(np.float32), F.astype(np.int32)


# ------------------------------------------------------------------ scene description helpers

def rot_axes(x=None, y=None, z=None):
    """Local frame (columns x, y, z in world) from one or two given axes."""
    def nz(v):
        v = np.asarray(v, float); return v / np.linalg.norm(v)
    if z is not None and y is not None:
        z = nz(z); x = nz(np.cross(y, z)); y = np.cross(z, x)
    elif z is not None and x is not None:
        z = nz(z); y = nz(np.cross(z, x)); x = np.cross(y, z)
    elif y is not None and x is not None:
        y = nz(y); z = nz(np.cross(x, y)); x = np.cross(y, z)
    elif y is not None:
        y = nz(y); t = np.array([0, 0, 1.0]) if abs(y[2]) < 0.9 else np.array([1.0, 0, 0])
        x = nz(np.cross(y, t)); z = np.cross(x, y)
    elif z is not None:
        z = nz(z); t = np.array([0, 1.0, 0]) if abs(z[1]) < 0.9 else np.array([1.0, 0, 0])
        x = nz(np.cross(t, z)); y = np.cross(z, x)
    else:
        return np.eye(3)
    return np.stack([x, y, z], 1)


def euler(rx=0.0, ry=0.0, rz=0.0):
    """Rotation matrix from degrees about x, then y, then z (applied in that order)."""
    a, b, c = np.radians([rx, ry, rz])
    Rx = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    Ry = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Rz = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return Rz @ Ry @ Rx


def catmull(pts, step):
    """Centripetal-ish Catmull-Rom through the points, resampled about every `step` metres; returns points and t in 0..1."""
    pts = np.asarray(pts, float)
    if len(pts) < 3:
        n = max(1, int(np.ceil(np.linalg.norm(pts[-1] - pts[0]) / step)))
        t = np.linspace(0, 1, n + 1)
        return pts[0] + (pts[-1] - pts[0]) * t[:, None], t
    P = np.vstack([2 * pts[0] - pts[1], pts, 2 * pts[-1] - pts[-2]])
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        n = max(2, int(np.ceil(np.linalg.norm(p2 - p1) / step)))
        for s in np.linspace(0, 1, n, endpoint=False):
            s2, s3 = s * s, s * s * s
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s2 + (-p0 + 3 * p1 - 3 * p2 + p3) * s3))
    out.append(pts[-1])
    out = np.array(out)
    seg = np.linalg.norm(np.diff(out, axis=0), axis=1)
    t = np.concatenate([[0], np.cumsum(seg)]); t /= max(t[-1], 1e-9)
    return out, t


class Scene:
    def __init__(self):
        self.rows = []
        self.stack = [(np.eye(3), np.zeros(3), 1.0)]
        self.groups = {}
        self.zones = {}
        self.chain = -1
        self.nchain = 0

    # transforms: x_world = s * Q x + t
    def push(self, Q=None, t=(0, 0, 0), s=1.0):
        Q0, t0, s0 = self.stack[-1]
        Q = np.eye(3) if Q is None else np.asarray(Q, float)
        self.stack.append((Q0 @ Q, t0 + s0 * (Q0 @ np.asarray(t, float)), s0 * s))

    def pop(self):
        self.stack.pop()

    def begin_chain(self):
        self.chain = self.nchain; self.nchain += 1

    def end_chain(self):
        self.chain = -1

    def X(self, p):
        Q, t, s = self.stack[-1]
        return s * (np.asarray(p, float) @ Q.T) + t

    def gid(self, name):
        return self.groups.setdefault(name, len(self.groups))

    def zid(self, name):
        return self.zones.setdefault(name, len(self.zones))

    def _row(self, typ, group, zone, k, op, noise):
        r = np.zeros(NP)
        Q, t, s = self.stack[-1]
        r[F_TYPE] = typ; r[F_GROUP] = self.gid(group); r[F_ZONE] = self.zid(zone); r[F_K] = k * s
        r[F_OP] = OP_SUB if op == 'sub' else OP_UNION
        r[F_NSTR] = 1.0
        r[F_CHAIN] = self.chain
        if noise:
            amp, freq = noise[0], noise[1]
            r[F_NAMP] = amp * s; r[F_NFREQ] = freq / s
            if len(noise) > 2:
                r[F_NSTR] = noise[2]
            if len(noise) > 3:
                r[F_NKIND] = noise[3]
        return r

    def _frame(self, r, R):
        Q, t, s = self.stack[-1]
        Rw = Q @ (np.eye(3) if R is None else np.asarray(R, float))
        r[F_R:F_R + 9] = Rw.T.reshape(-1)          # world -> local
        r[F_AX:F_AX + 3] = Rw[:, 2]

    def ell(self, c, rad, R=None, group='horse', zone='horse', k=0.0, op='add', noise=None):
        r = self._row(T_ELL, group, zone, k, op, noise)
        Q, t, s = self.stack[-1]
        r[F_A:F_A + 3] = self.X(c); r[F_B:F_B + 3] = np.asarray(rad, float) * s
        self._frame(r, R)
        self.rows.append(r)

    def shell(self, c, rad, R=None, thick=0.0, offset=0.0, clip_c=(0, 0, 0), clip_h=(9, 9, 9), group='horse', zone='horse',
              k=0.0, op='add', noise=None):
        r = self._row(T_SHELL, group, zone, k, op, noise)
        Q, t, s = self.stack[-1]
        r[F_A:F_A + 3] = self.X(c); r[F_B:F_B + 3] = np.asarray(rad, float) * s
        r[F_R1] = thick * s; r[F_R2] = offset * s
        r[F_CC:F_CC + 3] = np.asarray(clip_c, float) * s; r[F_CH:F_CH + 3] = np.asarray(clip_h, float) * s
        self._frame(r, R)
        self.rows.append(r)

    def box(self, c, half, R=None, rnd=0.0, group='horse', zone='horse', k=0.0, op='add', noise=None):
        r = self._row(T_BOX, group, zone, k, op, noise)
        Q, t, s = self.stack[-1]
        r[F_A:F_A + 3] = self.X(c); r[F_B:F_B + 3] = np.asarray(half, float) * s; r[F_R1] = rnd * s
        self._frame(r, R)
        self.rows.append(r)

    def torus(self, c, R_major, r_minor, R=None, group='horse', zone='horse', k=0.0, op='add', noise=None):
        r = self._row(T_TORUS, group, zone, k, op, noise)
        Q, t, s = self.stack[-1]
        r[F_A:F_A + 3] = self.X(c); r[F_R1] = R_major * s; r[F_R2] = r_minor * s
        self._frame(r, R)
        self.rows.append(r)

    def cone(self, a, b, r1, r2, group='horse', zone='horse', k=0.0, op='add', noise=None, flat=1.0, fdir=None, world=False):
        r = self._row(T_CONE, group, zone, k, op, noise)
        Q, t, s = self.stack[-1]
        if world:
            A = np.asarray(a, float); B = np.asarray(b, float); sc = 1.0; Qd = np.eye(3)
            r[F_K] = k
            if noise:
                r[F_NAMP] = noise[0]; r[F_NFREQ] = noise[1]
        else:
            A = self.X(a); B = self.X(b); sc = s; Qd = Q
        r[F_A:F_A + 3] = A; r[F_B:F_B + 3] = B
        r[F_R1] = r1 * sc; r[F_R2] = r2 * sc
        r[F_FLAT] = flat
        ax = B - A; ax /= max(np.linalg.norm(ax), 1e-9)
        if flat < 0.999:
            f = Qd @ np.asarray(fdir, float)
            f -= ax * np.dot(f, ax); f /= max(np.linalg.norm(f), 1e-9)
            r[F_F:F_F + 3] = f
        r[F_AX:F_AX + 3] = ax
        self.rows.append(r)

    def tube(self, pts, radii, step=None, world=False, **kw):
        """Round cones along a Catmull-Rom curve; radii given per control point (or a scalar), interpolated by length."""
        pts = np.asarray(pts, float)
        rad = np.broadcast_to(np.asarray(radii, float), (len(pts),))
        rmin = float(rad.min())
        if step is None:
            step = max(float(rad.mean()) * 1.1, 0.04)
        curve, t = catmull(pts, step)
        # radius along the curve by control point arc length
        seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
        tc = np.concatenate([[0], np.cumsum(seg)]); tc /= max(tc[-1], 1e-9)
        rr = np.interp(t, tc, rad)
        fd = kw.pop('fdirs', None)
        sub = kw.get('op', 'add') == 'sub'
        if not sub:
            self.chain = self.nchain; self.nchain += 1
        for i in range(len(curve) - 1):
            if fd is not None:
                kw['fdir'] = np.asarray(fd(t[i]) if callable(fd) else fd, float)
            self.cone(curve[i], curve[i + 1], rr[i], rr[i + 1], world=world, **kw)
        self.chain = -1
        return curve

    def array(self):
        return np.array(self.rows)
