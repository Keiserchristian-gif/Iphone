#!/usr/bin/env python3
"""
Checks of the street meshes streets.py wrote, without Unity.

  check_streets.py seams <citydata dir>
      Measures the seams between neighbouring surface pieces: where two pieces meet in x/z but not in height.
      Pavement against its own kerb stones and any two surfaces without a pavement must be flush (no face is built
      there): a step is a slit one looks into from a whoop's height, under the surface (back faces are not drawn).
      Pavement against a lower surface is a kerb, closed by a face.

  check_streets.py view <citydata dir> <out.png> px py pz lx ly lz hfov [agl=1] [width=400] [reach=40]
      Ray-casts a view as PhotoTour.cs defines it (position, look-at, horizontal field of view; y above the
      terrain when agl): street surfaces by sub-mesh colour, the terrain as Unity builds it (2049 samples, fitted
      with terrain_cut.bin, the rivers sunk as the importer does it) in green, the water in blue, undersides of
      surfaces in magenta (Unity does not draw them: one sees through).
      No buildings or trees. Prints how many pixels show an underside.
"""
import glob, gzip, json, math, os, struct, sys
import numpy as np


def load(path):
    """A citymesh file: positions, normals, list of triangle index arrays per sub-mesh."""
    raw = open(path, 'rb').read()
    if raw[:2] == b'\x1f\x8b':
        raw = gzip.decompress(raw)
    assert raw[:4] == b'FPVC'
    ver, nv, ns = struct.unpack('<iii', raw[4:16])
    o = 16
    counts = struct.unpack('<%di' % ns, raw[o:o + 4 * ns]); o += 4 * ns
    pos = np.frombuffer(raw, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12
    nrm = np.frombuffer(raw, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12
    o += nv * 8 * (2 if ver >= 2 else 1)                        # uv, uv2
    subs = []
    for c in counts:
        subs.append(np.frombuffer(raw, '<u4', c, o).reshape(-1, 3)); o += c * 4
    return pos, nrm, subs


def fitted_terrain(cd):
    """The terrain after terrain_cut.bin: heights H[row, col] at 1 m, and the corner x0, z0."""
    t = json.load(open(os.path.join(cd, 'terrain.json')))
    n = t['resolution']
    raw = np.fromfile(os.path.join(cd, 'terrain.raw'), '<u2').astype(np.int64)
    cut = os.path.join(cd, 'terrain_cut.bin')
    if os.path.exists(cut):
        b = gzip.decompress(open(cut, 'rb').read())
        rec = np.frombuffer(b, dtype=[('i', '<u4'), ('h', '<u2')], count=struct.unpack('<i', b[:4])[0], offset=4)
        raw[rec['i']] = rec['h']
    return t['hmin'] + raw.reshape(n, n) / 65535.0 * (t['hmax'] - t['hmin']), t['x0'], t['z0']


# ------------------------------------------------------------------------------------------- seams

def seams(cd):
    from shapely import STRtree, LineString, points
    names = json.load(open(os.path.join(cd, 'streets.json')))['subs']
    # 'quay': the wall's faces and the ledge at its foot, which lies under the quay's edge on purpose
    flat = [i for i, n in enumerate(names) if n not in ('marking', 'metal', 'quay') and not n.endswith('_rim')]
    rows = []
    for f in sorted(glob.glob(os.path.join(cd, 'street_*.citymesh'))):
        pos, nrm, subs = load(f)
        E, Es = [], []
        for s in flat:
            I = subs[s]
            if len(I) == 0:
                continue
            I = I[nrm[I[:, 0], 1] > 0.5]                         # upward faces
            for k in range(3):
                E.append(np.column_stack([I[:, k], I[:, (k + 1) % 3]])); Es.append(np.full(len(I), s))
        if not E:
            continue
        E = np.vstack(E).astype(np.int64); Es = np.concatenate(Es)
        # weld by position (0.1 mm): an edge used once in the welded mesh is open
        _, inv = np.unique(np.round(pos.astype(np.float64) * 1e4).astype(np.int64), axis=0, return_inverse=True)
        a, b = inv[E[:, 0]], inv[E[:, 1]]
        code = np.minimum(a, b) * (inv.max() + 1) + np.maximum(a, b)
        u, cnt = np.unique(code, return_counts=True)
        op = np.isin(code, u[cnt == 1])
        Eo, So = E[op], Es[op]
        # a seam: the middle of an open edge lies on another open edge in x/z (2 mm)
        P = pos.astype(np.float64)
        tree = STRtree([LineString([P[i][[0, 2]], P[j][[0, 2]]]) for i, j in Eo])
        mid = (P[Eo[:, 0]] + P[Eo[:, 1]]) / 2
        qi, si = tree.query(points(mid[:, [0, 2]]), predicate='dwithin', distance=2e-3)
        m = qi != si
        qi, si = qi[m], si[m]
        A, B = P[Eo[si, 0]], P[Eo[si, 1]]
        d = B[:, [0, 2]] - A[:, [0, 2]]
        t = np.clip(np.einsum('ij,ij->i', mid[qi][:, [0, 2]] - A[:, [0, 2]], d) / np.maximum(np.einsum('ij,ij->i', d, d), 1e-12), 0, 1)
        step = np.abs(A[:, 1] + t * (B[:, 1] - A[:, 1]) - mid[qi, 1])
        L = np.linalg.norm(P[Eo[qi, 0]] - P[Eo[qi, 1]], axis=1) / 2     # every seam is found from both sides
        rows.append(np.column_stack([step, L, mid[qi, 0], mid[qi, 2], np.minimum(So[qi], So[si]), np.maximum(So[qi], So[si])]))
    T = np.vstack(rows)
    sw = [names.index('sidewalk'), names.index('kerb')]
    a_sw, b_sw = np.isin(T[:, 4], sw), np.isin(T[:, 5], sw)
    result = {}
    for nm, m in (('pavement against its kerb stones', a_sw & b_sw), ('surfaces without a pavement', ~a_sw & ~b_sw),
                  ('pavement against another surface (kerb, has a face)', a_sw ^ b_sw)):
        g = T[m]
        big = g[g[:, 0].argmax()] if len(g) else np.zeros(6)
        result[nm] = (g[:, 1].sum() / 1000, g[g[:, 0] > 0.003, 1].sum() / 1000, g[g[:, 0] > 0.02, 1].sum() / 1000)
        print('%-52s %6.1f km of seam | step over 3 mm: %6.2f km | over 20 mm: %6.2f km | largest %.3f m at (%.1f, %.1f)'
              % ((nm,) + result[nm] + (big[0], big[2], big[3])))
    return result


# ------------------------------------------------------------------------------------------- view

COLOURS = {'asphalt': (70, 70, 75), 'sett': (120, 110, 100), 'paving': (190, 185, 170), 'sidewalk': (160, 160, 150),
           'kerb': (220, 220, 225), 'marking': (250, 250, 250), 'concrete': (150, 150, 140), 'stone': (150, 120, 100),
           'square': (130, 115, 95), 'gravel': (170, 150, 120), 'plaza': (214, 208, 196), 'lawn': (78, 122, 52), 'metal': (40, 40, 45), 'terrain': (60, 140, 60),
           'quay': (95, 90, 80), 'coping': (205, 200, 190), 'water': (50, 90, 170)}


def unity_heights(cd):
    """Unity's terrain samples as CityImporter.BuildTerrain makes them: 2049 a side, bilinear from the 1 m raster
    (fitted with terrain_cut.bin), the rivers sunk (water_mask.png, bank_mask.png, low ground).
    Returns (heights[row, col], x0, z0, cell, water surface)."""
    from PIL import Image
    H, x0, z0 = fitted_terrain(cd)
    R = H.shape[0]; n = 2049
    step = (R - 1.0) / (n - 1.0)
    rr, cc = np.meshgrid(np.arange(n), np.arange(n), indexing='ij')
    fr, fc = rr * step, cc * step
    a0 = np.minimum(fr.astype(int), R - 2); b0 = np.minimum(fc.astype(int), R - 2)
    tr, tc = fr - a0, fc - b0
    h = (H[a0, b0] * (1 - tc) + H[a0, b0 + 1] * tc) * (1 - tr) + (H[a0 + 1, b0] * (1 - tc) + H[a0 + 1, b0 + 1] * tc) * tr
    sub = h[::4, ::4]
    lo = float(sub.min())
    hist = np.bincount(np.clip(((sub - lo) / 0.05).astype(int), 0, 60).ravel(), minlength=61)[:60]
    peak = 0
    for i in range(1, 60):
        if hist[i] > hist[peak]:
            peak = i
    knee = peak
    while knee < 59 and hist[knee] >= 0.02 * hist[peak]:
        knee += 1
    top = lo + knee * 0.05 + 0.1
    surface = top + 0.08
    mapped = np.zeros((n, n), bool)
    for name in ('water_mask.png', 'bank_mask.png'):
        f = os.path.join(cd, name)
        if os.path.exists(f):
            m = np.asarray(Image.open(f).convert('L'))[::-1] > 127          # row 0 = south
            mapped |= m[np.rint(fr).astype(int), np.rint(fc).astype(int)]
    h = np.where(mapped, np.minimum(h, surface - 3.5), np.where(h < top, top - 1.2, h))
    return h, x0, z0, step, surface


def unity_terrain(U, x, z, r):
    """Triangles of Unity's terrain around x/z, and two of the water plane."""
    h, x0, z0, cell, surface = U
    n = h.shape[0]
    c0 = max(int((x - r - x0) / cell), 0); c1 = min(int((x + r - x0) / cell) + 1, n - 1)
    r0 = max(int((z - r - z0) / cell), 0); r1 = min(int((z + r - z0) / cell) + 1, n - 1)
    cc, rr = np.meshgrid(np.arange(c0, c1 + 1), np.arange(r0, r1 + 1))
    P = np.dstack([x0 + cc * cell, h[r0:r1 + 1, c0:c1 + 1], z0 + rr * cell])
    a, b, c, d = P[:-1, :-1], P[:-1, 1:], P[1:, :-1], P[1:, 1:]
    T = np.concatenate([np.stack([a, c, b], 2).reshape(-1, 3, 3), np.stack([b, c, d], 2).reshape(-1, 3, 3)])
    q = [[x - r, surface, z - r], [x - r, surface, z + r], [x + r, surface, z - r], [x + r, surface, z + r]]
    W = np.array([[q[0], q[1], q[2]], [q[2], q[1], q[3]]], float)
    return T, W


def view(cd, out, pos, look, hfov, agl=True, W=400, reach=40.0):
    from PIL import Image
    names = json.load(open(os.path.join(cd, 'streets.json')))['subs']
    U = unity_heights(cd)
    H, x0, z0, cell = U[0], U[1], U[2], U[3]
    pos = np.array(pos, float); look = np.array(look, float)
    if agl:
        c, r = (pos[0] - x0) / cell, (pos[2] - z0) / cell
        ci, ri = int(c), int(r); tx, ty = c - ci, r - ri
        g = (H[ri, ci] * (1 - tx) + H[ri, ci + 1] * tx) * (1 - ty) + (H[ri + 1, ci] * (1 - tx) + H[ri + 1, ci + 1] * tx) * ty
        pos[1] += g; look[1] += g
    T, S = [], []
    for f in sorted(glob.glob(os.path.join(cd, 'street_*.citymesh')) + glob.glob(os.path.join(cd, 'bridge_*.citymesh'))):
        p, nrm, subs = load(f)
        if len(p) == 0 or p[:, 0].min() > pos[0] + reach or p[:, 0].max() < pos[0] - reach \
                or p[:, 2].min() > pos[2] + reach or p[:, 2].max() < pos[2] - reach:
            continue
        for s, I in enumerate(subs):
            if len(I):
                t = p[I]
                c = t.mean(axis=1)
                t = t[(np.abs(c[:, 0] - pos[0]) < reach) & (np.abs(c[:, 2] - pos[2]) < reach)]
                T.append(t); S += [names[s].replace('_rim', '')] * len(t)
    terr, wat = unity_terrain(U, pos[0], pos[2], reach)
    T = np.concatenate(T + [terr, wat]).astype(np.float64); S = np.array(S + ['terrain'] * len(terr) + ['water'] * len(wat))
    fwd = look - pos; fwd /= np.linalg.norm(fwd)
    # only what can be in the picture
    cen = T.mean(axis=1) - pos
    dist = np.linalg.norm(cen, axis=1)
    rad = np.linalg.norm(T - T.mean(axis=1, keepdims=True), axis=2).max(axis=1)
    lim = math.cos(min(math.radians(hfov) * 0.5 * 1.35 + 0.1, 3.1))
    keep = (dist < rad + 1.0) | (((cen @ fwd) / np.maximum(dist, 1e-6) > lim - rad / np.maximum(dist, 1e-6)) & (dist < reach))
    T, S = T[keep], S[keep]
    right = np.cross([0, 1, 0], fwd); right /= np.linalg.norm(right)
    up = np.cross(fwd, right)
    Hh = int(W * 900 / 1440)
    th = math.tan(math.radians(hfov) / 2)
    U, V = np.meshgrid(((np.arange(W) + 0.5) / W * 2 - 1) * th, (1 - (np.arange(Hh) + 0.5) / Hh * 2) * th * Hh / W)
    D = fwd[None, None] + U[..., None] * right + V[..., None] * up
    D = (D / np.linalg.norm(D, axis=2, keepdims=True)).reshape(-1, 3)
    best = np.full(len(D), np.inf); idx = np.full(len(D), -1)
    A = T[:, 0]; E1 = T[:, 1] - A; E2 = T[:, 2] - A
    for k0 in range(0, len(T), 400):                             # Möller-Trumbore, all rays against 400 triangles
        a, e1, e2 = A[k0:k0 + 400], E1[k0:k0 + 400], E2[k0:k0 + 400]
        Pv = np.cross(D[:, None, :], e2[None])
        det = np.einsum('rti,ti->rt', Pv, e1)
        ok = np.abs(det) > 1e-12
        inv = 1.0 / np.where(ok, det, 1.0)
        tv = pos[None] - a
        u = np.einsum('rti,ti->rt', Pv, tv) * inv
        Q = np.cross(tv, e1)
        v = (D @ Q.T) * inv
        t = np.einsum('ti,ti->t', e2, Q)[None] * inv
        t = np.where(ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0.03), t, np.inf)
        j = t.argmin(axis=1); tm = t[np.arange(len(D)), j]
        better = tm < best
        best[better] = tm[better]; idx[better] = j[better] + k0
    img = np.zeros((len(D), 3), np.uint8); img[:] = (150, 190, 240)
    nrm = np.cross(E1, E2); nrm /= np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-12
    hit = idx >= 0
    col = np.array([COLOURS.get(s, (255, 0, 0)) for s in S[idx[hit]]], float)
    col *= (0.55 + 0.45 * np.abs(nrm[idx[hit]] @ np.array([0.3, 0.9, 0.3])))[:, None]
    under = (np.einsum('ri,ri->r', nrm[idx[hit]], D[hit]) > 0) & (S[idx[hit]] != 'terrain') & (S[idx[hit]] != 'water')
    col[under] = (255, 0, 255)
    img[hit] = np.clip(col, 0, 255)
    Image.fromarray(img.reshape(Hh, W, 3)).resize((W * 2, Hh * 2), Image.NEAREST).save(out)
    print('%s: %d of %d pixels show the underside of a surface' % (out, int(under.sum()), len(D)))
    return int(under.sum())


if __name__ == '__main__':
    a = sys.argv
    if len(a) >= 3 and a[1] == 'seams':
        seams(a[2])
    elif len(a) >= 11 and a[1] == 'view':
        f = [float(v) for v in a[4:11]]
        view(a[2], a[3], f[0:3], f[3:6], f[6], agl=(a[11] != '0') if len(a) > 11 else True,
             W=int(a[12]) if len(a) > 12 else 400, reach=float(a[13]) if len(a) > 13 else 40.0)
    else:
        print(__doc__)
