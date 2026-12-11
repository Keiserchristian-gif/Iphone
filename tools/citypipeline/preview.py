#!/usr/bin/env python3
"""
Check pictures of the city data without Unity: a small z-buffer renderer.

  preview.py <citydata dir> <out.png> px py pz lx ly lz hfov [agl=1] [width=1280] [reach=300]

The view is given as in PhotoTour.cs (position, look-at, horizontal field of view; y above the terrain when agl).
Drawn: the terrain as Unity builds it (2049 samples, terrain_cut.bin, rivers and banks sunk; coloured from the
aerial image), the water plane, the street surfaces and bridges by sub-mesh colour, the buildings (plaster colour,
dark roofs), the trees as a trunk with a crown. Undersides of street surfaces are magenta: Unity does not draw
them, one sees through there.

This is no picture of the game: no textures, no shadows, no sky. It shows geometry: what floats, what stands in
the water, where a wall is open, where a surface ends.
"""
import glob, json, os, sys
import numpy as np
from PIL import Image

from check_streets import load, unity_heights

Image.MAX_IMAGE_PIXELS = None

COLOURS = {'asphalt': (72, 72, 76), 'sett': (122, 112, 102), 'paving': (176, 170, 156), 'sidewalk': (158, 157, 150),
           'kerb': (205, 205, 208), 'marking': (245, 245, 240), 'concrete': (150, 150, 140), 'stone': (150, 122, 104),
           'square': (132, 118, 100), 'gravel': (172, 152, 122), 'plaza': (214, 208, 196), 'lawn': (78, 122, 52), 'metal': (44, 44, 48),
           'quay': (104, 94, 82), 'coping': (168, 160, 146), 'steps': (186, 178, 160), 'revetment': (92, 88, 82),
           'shingle': (176, 166, 144)}
WATER = (74, 92, 84)
SUN = np.array([0.35, 0.80, -0.48]) / np.linalg.norm([0.35, 0.80, -0.48])


def _near(pos, centre, reach):
    return (np.abs(centre[:, 0] - pos[0]) < reach) & (np.abs(centre[:, 2] - pos[2]) < reach)


def gather(cd, pos, reach, U, trees=True):
    """Triangles (n, 3, 3), colours (n, 3), flag 'cull the back face'."""
    T, C, K = [], [], []
    names = json.load(open(os.path.join(cd, 'streets.json')))['subs']
    for f in sorted(glob.glob(os.path.join(cd, 'street_*.citymesh')) + glob.glob(os.path.join(cd, 'bridge_*.citymesh'))):
        p, nrm, subs = load(f)
        if len(p) == 0 or p[:, 0].min() > pos[0] + reach or p[:, 0].max() < pos[0] - reach \
                or p[:, 2].min() > pos[2] + reach or p[:, 2].max() < pos[2] - reach:
            continue
        for s, I in enumerate(subs):
            if len(I) == 0:
                continue
            t = p[I].astype(np.float64)
            t = t[_near(pos, t.mean(axis=1), reach)]
            T.append(t); K.append(np.ones(len(t), bool))
            C.append(np.tile(np.array(COLOURS.get(names[s].replace('_rim', ''), (255, 0, 0)), float), (len(t), 1)))
    # terrain, coloured from the aerial image
    h, x0, z0, cell, surface = U
    n = h.shape[0]
    c0 = max(int((pos[0] - reach - x0) / cell), 0); c1 = min(int((pos[0] + reach - x0) / cell) + 1, n - 1)
    r0 = max(int((pos[2] - reach - z0) / cell), 0); r1 = min(int((pos[2] + reach - z0) / cell) + 1, n - 1)
    cc, rr = np.meshgrid(np.arange(c0, c1 + 1), np.arange(r0, r1 + 1))
    P = np.dstack([x0 + cc * cell, h[r0:r1 + 1, c0:c1 + 1], z0 + rr * cell])
    a, b, c, d = P[:-1, :-1], P[:-1, 1:], P[1:, :-1], P[1:, 1:]
    terr = np.concatenate([np.stack([a, c, b], 2).reshape(-1, 3, 3), np.stack([b, c, d], 2).reshape(-1, 3, 3)])
    ortho = np.asarray(Image.open(os.path.join(cd, 'ortho.jpg')).convert('RGB').resize((2304, 2304), Image.BILINEAR))
    size = (n - 1) * cell
    m = terr.mean(axis=1)
    ui = np.clip(((m[:, 0] - x0) / size * 2304).astype(int), 0, 2303)
    vi = np.clip(((1 - (m[:, 2] - z0) / size) * 2304).astype(int), 0, 2303)
    tc = ortho[vi, ui].astype(float)
    tc = np.where((m[:, 1] < surface - 0.3)[:, None], np.array([70.0, 66, 58]), tc)        # river bed
    T.append(terr); C.append(tc); K.append(np.zeros(len(terr), bool))
    # water
    q = np.array([[pos[0] - reach, surface, pos[2] - reach], [pos[0] - reach, surface, pos[2] + reach],
                  [pos[0] + reach, surface, pos[2] - reach], [pos[0] + reach, surface, pos[2] + reach]])
    T.append(np.array([[q[0], q[1], q[2]], [q[2], q[1], q[3]]])); C.append(np.tile(np.array(WATER, float), (2, 1)))
    K.append(np.zeros(2, bool))
    # buildings
    city = json.load(open(os.path.join(cd, 'city.json')))
    mats = city.get('building_materials') or []
    for f in sorted(glob.glob(os.path.join(cd, 'tile_*.citymesh'))):
        p, nrm, subs = load(f)
        if len(p) == 0 or p[:, 0].min() > pos[0] + reach or p[:, 0].max() < pos[0] - reach \
                or p[:, 2].min() > pos[2] + reach or p[:, 2].max() < pos[2] - reach:
            continue
        for s, I in enumerate(subs):
            if len(I) == 0:
                continue
            t = p[I].astype(np.float64)
            t = t[_near(pos, t.mean(axis=1), reach)]
            d = mats[s] if s < len(mats) else {}
            kind = d.get('kind', '')
            if kind == 'facade' and d.get('tint'):
                col = np.array(d['tint'][:3], float) ** (1 / 2.2) * 255
            elif kind == 'roof':
                col = np.array([62.0, 64, 70])
            elif kind == 'roof_flat':
                col = np.array([120.0, 118, 112])
            else:
                col = np.array([170.0, 165, 155])
            T.append(t); C.append(np.tile(col, (len(t), 1))); K.append(np.zeros(len(t), bool))
    if trees:
        fe = json.load(open(os.path.join(cd, 'features.json')))
        tr = np.array([t[:4] for t in fe.get('trees', [])], float)
        if len(tr):
            tr = tr[(np.abs(tr[:, 0] - pos[0]) < reach) & (np.abs(tr[:, 2] - pos[2]) < reach)]
            ci = np.clip(((tr[:, 0] - x0) / cell).astype(int), 0, n - 1); ri = np.clip(((tr[:, 2] - z0) / cell).astype(int), 0, n - 1)
            base = h[ri, ci]
            for (x, _, z, hh), y in zip(tr, base):
                s = np.clip(hh / 10.0, 0.35, 3.0)
                w, th, cr = 0.25 * s, 3.2 * s, 2.6 * s
                # trunk: a square post
                c4 = [(x - w, z - w), (x + w, z - w), (x + w, z + w), (x - w, z + w)]
                for i in range(4):
                    (ax, az), (bx, bz) = c4[i], c4[(i + 1) % 4]
                    T.append(np.array([[[ax, y, az], [bx, y, bz], [bx, y + th, bz]], [[ax, y, az], [bx, y + th, bz], [ax, y + th, az]]]))
                    C.append(np.tile(np.array([92.0, 78, 62]), (2, 1))); K.append(np.zeros(2, bool))
                # crown: an octahedron
                cy = y + th + cr * 0.7
                top, bot = [x, cy + cr, z], [x, cy - cr, z]
                ring = [[x + cr, cy, z], [x, cy, z + cr], [x - cr, cy, z], [x, cy, z - cr]]
                oc = []
                for i in range(4):
                    oc.append([ring[i], ring[(i + 1) % 4], top]); oc.append([ring[(i + 1) % 4], ring[i], bot])
                T.append(np.array(oc)); C.append(np.tile(np.array([58.0, 96, 46]), (8, 1))); K.append(np.zeros(8, bool))
    return np.concatenate(T), np.concatenate(C), np.concatenate(K)


def _clip_near(V, A, near):
    """Clip camera-space triangles V (n,3,3) with attributes index A (n,) at z = near."""
    z = V[:, :, 2]
    inside = z > near
    k = inside.sum(axis=1)
    outV, outA = [V[k == 3]], [A[k == 3]]
    for cnt in (1, 2):
        m = k == cnt
        if not m.any():
            continue
        v, a, ins = V[m], A[m], inside[m]
        # rotate so that the odd vertex is first
        odd = ins if cnt == 1 else ~ins
        first = odd.argmax(axis=1)
        idx = (first[:, None] + np.arange(3)[None, :]) % 3
        v = np.take_along_axis(v, idx[:, :, None], axis=1)
        p0, p1, p2 = v[:, 0], v[:, 1], v[:, 2]
        t1 = ((near - p0[:, 2]) / (p1[:, 2] - p0[:, 2]))[:, None]
        t2 = ((near - p0[:, 2]) / (p2[:, 2] - p0[:, 2]))[:, None]
        q1, q2 = p0 + (p1 - p0) * t1, p0 + (p2 - p0) * t2
        if cnt == 1:      # p0 inside
            outV.append(np.stack([p0, q1, q2], 1)); outA.append(a)
        else:             # p0 outside
            outV.append(np.stack([q1, p1, p2], 1)); outA.append(a)
            outV.append(np.stack([q1, p2, q2], 1)); outA.append(a)
    return np.concatenate(outV), np.concatenate(outA)


def render(T, C, K, pos, look, hfov, W=1280, ss=2, near=0.08, fog=0.0006):
    Wd, Hd = W * ss, (W * 9 // 16) * ss
    f = look - pos; f /= np.linalg.norm(f)
    r = np.cross([0.0, 1.0, 0.0], f); r /= np.linalg.norm(r)
    u = np.cross(f, r)
    # face normals and shading in world space
    nrm = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    ln = np.linalg.norm(nrm, axis=1)
    ok = ln > 1e-12
    T, C, K, nrm = T[ok], C[ok], K[ok], nrm[ok] / ln[ok][:, None]
    toward = np.einsum('ij,ij->i', nrm, T.mean(axis=1) - pos) < 0           # front face (Unity: clockwise = front; the meshes' normals point out)
    # the meshes are wound so that the geometric normal computed here points to the back for Unity's front faces
    # or to the front, depending on the writer: take the side the stored winding of flat surfaces shows upward
    shade = 0.42 + 0.58 * np.clip(np.abs(nrm @ SUN), 0, 1)
    cam = np.stack([(T - pos) @ r, (T - pos) @ u, (T - pos) @ f], axis=2)
    idx = np.arange(len(T))
    V, A = _clip_near(cam, idx, near)
    fx = (Wd / 2) / np.tan(np.radians(hfov) / 2)
    sx = Wd / 2 + V[:, :, 0] / V[:, :, 2] * fx
    sy = Hd / 2 - V[:, :, 1] / V[:, :, 2] * fx
    iz = 1.0 / V[:, :, 2]
    x0 = np.floor(sx.min(axis=1)).astype(int); x1 = np.ceil(sx.max(axis=1)).astype(int)
    y0 = np.floor(sy.min(axis=1)).astype(int); y1 = np.ceil(sy.max(axis=1)).astype(int)
    vis = (x1 >= 0) & (x0 < Wd) & (y1 >= 0) & (y0 < Hd)
    sx, sy, iz, A, x0, x1, y0, y1 = sx[vis], sy[vis], iz[vis], A[vis], x0[vis], x1[vis], y0[vis], y1[vis]
    x0c, y0c = np.clip(x0, 0, Wd - 1), np.clip(y0, 0, Hd - 1)
    x1c, y1c = np.clip(x1, 0, Wd - 1), np.clip(y1, 0, Hd - 1)
    span = np.maximum(x1c - x0c, y1c - y0c) + 1
    zbuf = np.zeros(Wd * Hd)                # 1/z: larger is nearer
    ibuf = np.full(Wd * Hd, -1, np.int64)

    def commit(pix, depth, tri):
        if len(pix) == 0:
            return
        o = np.lexsort((-depth, pix))
        pix, depth, tri = pix[o], depth[o], tri[o]
        first = np.r_[True, pix[1:] != pix[:-1]]
        pix, depth, tri = pix[first], depth[first], tri[first]
        better = depth > zbuf[pix]
        zbuf[pix[better]] = depth[better]; ibuf[pix[better]] = tri[better]

    def batch(sel, Kp):
        oy, ox = np.meshgrid(np.arange(Kp), np.arange(Kp), indexing='ij')
        ox, oy = ox.ravel(), oy.ravel()
        step = max(1, int(6_000_000 // (Kp * Kp)))
        for s in range(0, len(sel), step):
            i = sel[s:s + step]
            px = x0c[i][:, None] + ox[None, :]; py = y0c[i][:, None] + oy[None, :]
            cx, cy = px + 0.5, py + 0.5
            ax, ay, bx, by, cx2, cy2 = sx[i, 0, None], sy[i, 0, None], sx[i, 1, None], sy[i, 1, None], sx[i, 2, None], sy[i, 2, None]
            area = (bx - ax) * (cy2 - ay) - (by - ay) * (cx2 - ax)
            w0 = ((bx - cx) * (cy2 - cy) - (by - cy) * (cx2 - cx)) / np.where(area == 0, 1, area)
            w1 = ((cx2 - cx) * (ay - cy) - (cy2 - cy) * (ax - cx)) / np.where(area == 0, 1, area)
            w2 = 1 - w0 - w1
            ins = (w0 >= 0) & (w1 >= 0) & (w2 >= 0) & (area != 0) & (px <= x1c[i][:, None]) & (py <= y1c[i][:, None]) & (px < Wd) & (py < Hd)
            d = w0 * iz[i, 0, None] + w1 * iz[i, 1, None] + w2 * iz[i, 2, None]
            tri = np.broadcast_to(A[i][:, None], px.shape)
            commit((py * Wd + px)[ins], d[ins], tri[ins])

    for Kp in (2, 4, 8, 16, 32, 64, 128):
        sel = np.nonzero((span <= Kp) & (span > Kp // 2 if Kp > 2 else span <= 2))[0]
        if len(sel):
            batch(sel, Kp)
    big = np.nonzero(span > 128)[0]
    for i in big:
        xs = np.arange(x0c[i], x1c[i] + 1); ys = np.arange(y0c[i], y1c[i] + 1)
        px, py = np.meshgrid(xs, ys)
        cx, cy = px + 0.5, py + 0.5
        ax, ay, bx, by, cx2, cy2 = sx[i, 0], sy[i, 0], sx[i, 1], sy[i, 1], sx[i, 2], sy[i, 2]
        area = (bx - ax) * (cy2 - ay) - (by - ay) * (cx2 - ax)
        if area == 0:
            continue
        w0 = ((bx - cx) * (cy2 - cy) - (by - cy) * (cx2 - cx)) / area
        w1 = ((cx2 - cx) * (ay - cy) - (cy2 - cy) * (ax - cx)) / area
        w2 = 1 - w0 - w1
        ins = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        d = w0 * iz[i, 0] + w1 * iz[i, 1] + w2 * iz[i, 2]
        commit((py * Wd + px)[ins], d[ins], np.full(int(ins.sum()), A[i]))

    img = np.zeros((Wd * Hd, 3))
    yy = np.arange(Hd)[:, None] / Hd
    sky = (np.array([150.0, 180, 220]) * (1 - yy) + np.array([215.0, 225, 235]) * yy)
    img[:] = np.repeat(sky, Wd, axis=0)
    hit = ibuf >= 0
    t = ibuf[hit]
    col = C[t] * shade[t][:, None]
    # undersides of street surfaces: Unity culls them
    back = K[t] & ~toward[t]
    under = int(back.sum())
    col[back] = (255, 0, 255)
    dist = 1.0 / zbuf[hit]
    fg = 1 - np.exp(-dist * fog)
    col = col * (1 - fg[:, None]) + np.array([205.0, 215, 225]) * fg[:, None]
    img[hit] = col
    img = img.reshape(Hd, Wd, 3)
    if ss > 1:
        img = img.reshape(Hd // ss, ss, Wd // ss, ss, 3).mean(axis=(1, 3))
    return np.clip(img, 0, 255).astype(np.uint8), under / float(ss * ss)


def view(cd, out, pos, look, hfov, agl=True, W=1280, reach=300.0, U=None, trees=True):
    U = U or unity_heights(cd)
    H, x0, z0, cell = U[0], U[1], U[2], U[3]
    pos = np.array(pos, float); look = np.array(look, float)
    if agl:
        c, r = (pos[0] - x0) / cell, (pos[2] - z0) / cell
        ci, ri = int(c), int(r); tx, ty = c - ci, r - ri
        g = (H[ri, ci] * (1 - tx) + H[ri, ci + 1] * tx) * (1 - ty) + (H[ri + 1, ci] * (1 - tx) + H[ri + 1, ci + 1] * tx) * ty
        pos[1] += g; look[1] += g
    T, C, K = gather(cd, pos, reach, U, trees)
    img, under = render(T, C, K, pos, look, hfov, W)
    Image.fromarray(img).save(out)
    print('%s: %d triangles, undersides of street surfaces visible: %.0f pixels' % (os.path.basename(out), len(T), under))
    return under


if __name__ == '__main__':
    a = sys.argv
    if len(a) < 10:
        print(__doc__); sys.exit(1)
    v = [float(x) for x in a[3:10]]
    view(a[1], a[2], v[0:3], v[3:6], v[6], agl=(len(a) < 11 or a[10] != '0'),
         W=int(a[11]) if len(a) > 11 else 1280, reach=float(a[12]) if len(a) > 12 else 300.0)
