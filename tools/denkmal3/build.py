"""Meshes the bronze group (figur.py) and works out the patina per vertex.

    python tools/denkmal3/build.py --h 0.015 --out <dir>       (numpy, numba, scikit-image; the bpy venv has them)

Writes <dir>/hoch.npz: vertices (Unity axes, metres over the slab), triangles, vertex normals, zone per vertex, and the
patina inputs per vertex: ambient occlusion, cavity, convexity, sky exposure, and the colour/metal/smoothness worked out
from them (see patina()). export.py turns this into the game model.
"""
import argparse
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sdf  # noqa: E402
import figur  # noqa: E402


def vertex_normals(V, F):
    a, b, c = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
    fn = np.cross(b - a, c - a)
    n = np.zeros_like(V)
    for k in range(3):
        np.add.at(n, F[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def occlusion(field, fine, V, N, sub=6):
    """Ambient occlusion along the normal and towards the sky (on every `sub`-th vertex, spread to the others by the
    nearest ones), cavity and convexity on every vertex, all from the distance field."""
    from scipy.spatial import cKDTree
    pick = np.arange(0, len(V), sub)
    Vs, Ns = V[pick], N[pick]
    ao = np.zeros(len(Vs), np.float32)
    w = 0.0
    for t, wt in ((0.05, 1.0), (0.12, 0.8), (0.25, 0.6), (0.5, 0.4)):
        d, _ = field(Vs + Ns * t, 0.6)
        ao += wt * np.clip((t - d) / t, 0, 1); w += wt
    ao = 1.0 - ao / w
    sky = np.zeros(len(Vs), np.float32)
    dirs = [np.array([0, 1.0, 0]), np.array([0.5, 0.85, 0]), np.array([-0.5, 0.85, 0]), np.array([0, 0.85, 0.5]), np.array([0, 0.85, -0.5])]
    for dv in dirs:
        dv = dv / np.linalg.norm(dv)
        free = np.ones(len(Vs), np.float32)
        for t in (0.15, 0.4, 0.9, 1.6):
            d, _ = field(Vs + Ns * 0.03 + dv * t, 0.6)
            free = np.minimum(free, np.clip(d / (0.35 * t), 0, 1))
        sky += free / len(dirs)
    tree = cKDTree(Vs)
    dist, nn = tree.query(V, k=4)
    wgt = 1.0 / np.maximum(dist, 1e-4); wgt /= wgt.sum(1, keepdims=True)
    # do not mix through thin parts: only neighbours whose normal agrees
    agree = np.clip(np.einsum('ij,ikj->ik', N, Ns[nn]), 0.05, 1.0)
    wgt *= agree; wgt /= wgt.sum(1, keepdims=True)
    ao = (ao[nn] * wgt).sum(1).astype(np.float32)
    sky = (sky[nn] * wgt).sum(1).astype(np.float32)
    e = 0.035
    d1, _ = fine(V + N * e, 0.1)
    cav = np.clip((e - d1) / e, 0, 1)           # 0 on open surface, 1 in a crease
    d2, _ = fine(V - N * e, 0.1)
    conv = np.clip((d2 + e) / e, 0, 1)          # > 0 on convex ridges
    return ao, sky, cav.astype(np.float32), conv.astype(np.float32)


# colours (linear RGB) of the bronze and its patina, from the daylight photos: grey-green to dark olive, verdigris in
# runs under the upper surfaces, reddish brown on the horse where the rain washes it, almost black in the folds
BRONZE = {
    'horse': (0.052, 0.040, 0.030), 'hair': (0.040, 0.034, 0.026), 'hoof': (0.045, 0.036, 0.028), 'tack': (0.045, 0.042, 0.032),
    'uniform': (0.040, 0.046, 0.036), 'skin': (0.046, 0.050, 0.040), 'boot': (0.036, 0.034, 0.028), 'braid': (0.050, 0.052, 0.038),
    'helmet': (0.045, 0.050, 0.040), 'cloak': (0.034, 0.038, 0.030), 'gskin': (0.048, 0.054, 0.044), 'gown': (0.040, 0.048, 0.040),
    'ghair': (0.040, 0.044, 0.036), 'wing': (0.040, 0.046, 0.038), 'crown': (0.050, 0.050, 0.036), 'wreath': (0.045, 0.050, 0.036),
    'plinth': (0.040, 0.040, 0.034),
}
GREEN = {'horse': 0.55, 'hair': 0.7, 'hoof': 0.5, 'tack': 0.8, 'uniform': 1.0, 'skin': 1.1, 'boot': 0.8, 'braid': 1.1, 'helmet': 1.15,
         'cloak': 0.95, 'gskin': 1.1, 'gown': 1.0, 'ghair': 1.0, 'wing': 1.0, 'crown': 1.0, 'wreath': 1.0, 'plinth': 0.7}
VERDIGRIS = np.array([0.11, 0.30, 0.22])      # light blue-green copper carbonate
VERDI_DARK = np.array([0.035, 0.085, 0.065])
GRIME = np.array([0.012, 0.012, 0.010])


def patina(V, N, zone_names, zones, ao, sky, cav, conv):
    """Colour, metal and smoothness per vertex.
    - verdigris where the surface faces the sky and in runs below such surfaces (streaks stretched downwards)
    - dark grime in creases and where nothing washes (low sky exposure, deep occlusion)
    - exposed convex edges a little lighter and glossier (rubbed by weather)"""
    n = len(V)
    base = np.zeros((n, 3), np.float32); gmul = np.ones(n, np.float32)
    for zi, name in enumerate(zone_names):
        m = zones == zi
        base[m] = BRONZE.get(name, (0.045, 0.045, 0.036))
        gmul[m] = GREEN.get(name, 1.0)
    x, y, z = V[:, 0], V[:, 1], V[:, 2]
    perm = sdf.PERM
    streak = np.empty(n, np.float32); blot = np.empty(n, np.float32)
    _noise_fields(V.astype(np.float64), perm, streak, blot)
    up = np.clip(N[:, 1], -1, 1)
    top = np.clip(up, 0, 1) ** 1.5 * sky
    runs = np.clip(streak * 1.6 + 0.15, 0, 1) * np.clip(1 - np.abs(up), 0, 1) * (0.35 + 0.65 * sky)
    green = np.clip((0.75 * top + 0.85 * runs + 0.25 * blot) * gmul, 0, 1)
    green *= np.clip(ao * 1.25, 0, 1)
    col = base * (1 - green[:, None]) + (VERDIGRIS * (0.55 + 0.45 * blot[:, None]) * green[:, None] +
                                         VERDI_DARK * (1 - green[:, None]) * green[:, None] * 2.0) * 0.9
    dark = np.clip(cav * 0.9 + (1 - ao) * 0.9 + (1 - sky) * 0.25, 0, 1)
    col = col * (1 - 0.75 * dark[:, None]) + GRIME * 0.75 * dark[:, None]
    rub = np.clip(conv * 1.4 - 0.3, 0, 1) * (1 - green) * 0.6
    col = col * (1 + 0.5 * rub[:, None])
    metal = np.clip(0.55 * (1 - green) * (1 - 0.5 * dark) + 0.25 * rub, 0, 1)
    smooth = np.clip(0.32 + 0.22 * rub - 0.18 * green - 0.12 * dark, 0.08, 0.7)
    return col.astype(np.float32), metal.astype(np.float32), smooth.astype(np.float32), green.astype(np.float32)


def _noise_fields(V, perm, streak, blot):
    from numba import njit, prange

    @njit(parallel=True, cache=False)
    def run(V, perm, streak, blot):
        for i in prange(V.shape[0]):
            x, y, z = V[i, 0], V[i, 1], V[i, 2]
            streak[i] = sdf.fbm(perm, x * 5.0, y * 0.35, z * 5.0, 3)
            blot[i] = 0.5 + 0.5 * sdf.fbm(perm, x * 0.9 + 3.1, y * 0.9, z * 0.9, 3)
    run(V, perm, streak, blot)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--h', type=float, default=0.04)
    ap.add_argument('--block', type=int, default=32)
    ap.add_argument('--out', default=os.path.join(HERE, 'out'))
    ap.add_argument('--noao', action='store_true')
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    t0 = time.time()
    P, S = figur.build()
    V, F = sdf.mesh_field(P, len(S.groups), a.h, block=a.block)
    print(f'meshed in {time.time() - t0:.0f} s')
    top = float(V[:, 1].max())
    scale = figur.TOP / top
    print(f'top {top:.3f} m -> scale {scale:.4f}')
    V = V * scale
    P = figur.finish(P, scale, 0.0)
    field = sdf.Field(P, len(S.groups), margin=0.6, cs=0.3)
    fine = sdf.Field(P, len(S.groups), margin=0.12, cs=0.25)
    d, zones = fine(V.astype(np.float64), 0.1)
    N = vertex_normals(V, F)
    zone_names = [None] * len(S.zones)
    for k, v in S.zones.items():
        zone_names[v] = k
    out = dict(V=V.astype(np.float32), F=F.astype(np.int32), N=N.astype(np.float32), zones=zones.astype(np.int16),
               zone_names=np.array(zone_names), scale=scale)
    if not a.noao:
        t1 = time.time()
        ao, sky, cav, conv = occlusion(field, fine, V.astype(np.float64), N.astype(np.float64))
        col, metal, smooth, green = patina(V, N, zone_names, zones, ao, sky, cav, conv)
        out.update(ao=ao, sky=sky, cav=cav, conv=conv, col=col, metal=metal, smooth=smooth, green=green)
        print(f'patina in {time.time() - t1:.0f} s')
    np.savez(os.path.join(a.out, 'hoch.npz'), **out)
    print(f'{len(V)} vertices, {len(F)} triangles, done in {time.time() - t0:.0f} s')


if __name__ == '__main__':
    main()
