"""Vergleich Modell gegen die drei Nutzerbilder: Kamera je Bild aus der Silhouette loesen, Renders gleicher Perspektive,
Silhouetten- und Ring-IoU, Gegenueberstellung und Overlay.

Die Referenzbilder werden nur gelesen (Pfad als Argument), nie kopiert; Ausgaben (Masken, Overlays) bleiben ausserhalb des Repos,
nur die Renders des Modells duerfen nach out/views.

Schritte:
  1) python compare.py tris <master.blend> <arbeitsordner>          (bpy) vereinfachte Dreiecke -> tris.npz
  2) python compare.py solve <arbeitsordner> <bild1> <bild2> <bild3>  (numpy) Kameras -> cams.json (fuer render_views.py nutzer1..3)
  3) python render_views.py <master.blend> <arbeitsordner> --views nutzer1,nutzer2,nutzer3
  4) python compare.py iou <arbeitsordner> <bild1> <bild2> <bild3>    -> iou.json, vergleich_nutzerN.jpg, overlay_nutzerN.jpg
Messverfahren wie docs/drohnen/AIR65_MESSUNG.md: feste Farbschwellen fuer Vordergrund (nicht weiss) und Ringblau, beide Bilder gleich
klassifiziert; zusaetzlich die frueher verwendete normierte IoU (Silhouetten auf die Bounding Box gebracht, Massstab/Versatz bestmoeglich).
"""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))

# Bildbereiche, die nicht zur Drohne gehoeren (Text oben in Bild 1; in Bild 2 nur die grosse Drohne rechts oben)
ROI = {
    'nutzer1': (0, 75, 1320, 1149),
    'nutzer2': (560, 175, 1150, 640),
    'nutzer3': (0, 0, 1320, 1027),
}


def load(path):
    from PIL import Image
    return np.asarray(Image.open(path).convert('RGB'), np.float32)


def fg_mask(img, key):
    """Vordergrund: deutlich von Weiss verschieden (Bild 1/3) bzw. blau oder hell/dunkel vor Verlauf (Bild 2: nur Ringblau verlaesslich)."""
    mn = img.min(2)
    m = (255 - mn) > 24
    x0, y0, x1, y1 = ROI[key]
    roi = np.zeros(m.shape, bool)
    roi[y0:y1, x0:x1] = True
    return m & roi


def blue_mask(img, key):
    r, g, b = img[..., 0], img[..., 1], img[..., 2]
    m = (b - r > 28) & (b > 100) & (g > r)
    x0, y0, x1, y1 = ROI[key]
    roi = np.zeros(m.shape, bool)
    roi[y0:y1, x0:x1] = True
    return m & roi


def iou(a, b):
    u = (a | b).sum()
    return float((a & b).sum() / u) if u else 0.0


# ------------------------------------------------------------------ 1) Dreiecke aus dem Master (bpy)

def export_tris(blend, work):
    import bpy
    bpy.ops.wm.open_mainfile(filepath=blend)
    dg = bpy.context.evaluated_depsgraph_get()
    tris, cls = [], []
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.hide_render or o.name.startswith('Collider') or 'Broken' in o.name or 'Blur' in o.name:
            continue
        mod = o.modifiers.new('dec', 'DECIMATE')
        n = sum(len(p.vertices) - 2 for p in o.data.polygons)
        mod.ratio = min(1.0, max(800, n * 0.03) / max(n, 1))
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        me = ev.to_mesh()
        me.calc_loop_triangles()
        M = o.matrix_world
        V = np.array([tuple(M @ v.co) for v in me.vertices], np.float32)
        T = np.array([t.vertices[:] for t in me.loop_triangles], np.int64)
        if len(T):
            tris.append(V[T])
            c = 1 if o.name == 'Frame' else 2 if o.name.startswith('Propeller') else 3 if o.name.startswith('Battery') else 0
            cls.append(np.full(len(T), c, np.int8))
        ev.to_mesh_clear()
        o.modifiers.remove(mod)
    tris = np.concatenate(tris)
    cls = np.concatenate(cls)
    np.savez_compressed(os.path.join(work, 'tris.npz'), tris=tris, cls=cls)
    print('Dreiecke', len(tris))


# ------------------------------------------------------------------ 2) Kamera loesen

def rot(rv):
    from scipy.spatial.transform import Rotation
    return Rotation.from_rotvec(rv).as_matrix()


def look_rv(C, T=(0, 0, 0.004), roll=0.0):
    from scipy.spatial.transform import Rotation
    f = np.asarray(T, float) - C
    f /= np.linalg.norm(f)
    up = np.array([0, 0, 1.0]) if abs(f[2]) < 0.98 else np.array([0, 1.0, 0])
    r = np.cross(f, up)
    r /= np.linalg.norm(r)
    u = np.cross(r, f)
    Rm = np.stack([r, u, -f])
    Rr = Rotation.from_rotvec(np.array([0, 0, roll])).as_matrix()
    return Rotation.from_matrix(Rr @ Rm).as_rotvec()


def project(p, X, cx, cy):
    Rm = rot(p[:3])
    Xc = (X - p[3:6]) @ Rm.T
    z = np.minimum(-Xc[..., 2], -1e-4) * -1
    z = -Xc[..., 2]
    return np.stack([cx + p[6] * Xc[..., 0] / z, cy - p[6] * Xc[..., 1] / z], -1)


def sample_points(tris, cls, n=90000, seed=1):
    """Flaechengewichtete Punkte auf den Dreiecken (fuer schnelles Rastern der Silhouette)."""
    rng = np.random.default_rng(seed)
    a = 0.5 * np.linalg.norm(np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0]), axis=1)
    idx = rng.choice(len(tris), n, p=a / a.sum())
    r1, r2 = rng.random(n), rng.random(n)
    s = np.sqrt(r1)
    w0, w1, w2 = 1 - s, s * (1 - r2), s * r2
    t = tris[idx]
    P = np.concatenate([w0[:, None] * t[:, 0] + w1[:, None] * t[:, 1] + w2[:, None] * t[:, 2], tris.reshape(-1, 3)[::3]])
    return P, np.concatenate([cls[idx], np.repeat(cls, 3)[::3]])


def raster(p, pts, W, H, scale, sel=None):
    from scipy import ndimage
    w, h = int(W * scale), int(H * scale)
    q = project(p, pts if sel is None else pts[sel], W / 2, H / 2) * scale
    ok = np.isfinite(q).all(1) & (q[:, 0] >= 0) & (q[:, 0] < w) & (q[:, 1] >= 0) & (q[:, 1] < h)
    m = np.zeros((h, w), bool)
    q = q[ok].astype(int)
    m[q[:, 1], q[:, 0]] = True
    return ndimage.binary_closing(ndimage.binary_dilation(m, iterations=1), iterations=2)


def _objective(key, img, pts, cls, scale):
    """Symmetrischer Chamfer-Abstand (Pixel) zwischen Ringblau der Referenz und den projizierten Rahmenpunkten; glatter als IoU."""
    from scipy import ndimage
    from PIL import Image
    H, W = img.shape[:2]
    ref = blue_mask(img, key)
    refs = np.asarray(Image.fromarray(ref).resize((int(W * scale), int(H * scale)), Image.NEAREST), bool)
    dt_ref = ndimage.distance_transform_edt(~refs)
    ry, rx = np.nonzero(refs)
    fr = pts[cls == 1]
    h, w = refs.shape

    def cost(p):
        q = project(p, fr, W / 2, H / 2) * scale
        if not np.isfinite(q).all():
            return 1e6
        qi = np.round(q).astype(int)
        ok = (qi[:, 0] >= 0) & (qi[:, 0] < w) & (qi[:, 1] >= 0) & (qi[:, 1] < h)
        if ok.mean() < 0.5:
            return 1e5
        d1 = np.where(ok, dt_ref[np.clip(qi[:, 1], 0, h - 1), np.clip(qi[:, 0], 0, w - 1)], 60.0).mean()
        m = np.zeros((h, w), bool)
        m[qi[ok, 1], qi[ok, 0]] = True
        dt_m = ndimage.distance_transform_edt(~m)
        d2 = dt_m[ry, rx].mean()
        return d1 + d2
    return cost


def solve_one(key, img, pts, cls, p0, scale=0.3, iters=900):
    from scipy.optimize import minimize
    cost = _objective(key, img, pts, cls, scale)
    best = minimize(cost, p0, method='Nelder-Mead', options=dict(maxiter=iters, xatol=1e-6, fatol=1e-4))
    best = minimize(cost, best.x, method='Nelder-Mead', options=dict(maxiter=iters, xatol=1e-6, fatol=1e-4))
    print(key, 'Chamfer', round(best.fun, 3))
    return best.x, best.fun


# erlaubte Blickrichtungen (Azimut, Hoehe in Grad) je Bild: Bild 2 zeigt die Drohne von vorn oben (Objektiv zum Betrachter),
# Bild 3 von unten, Bild 1 von oben
RANGES = {'nutzer1': ((0, 360), (30, 85)), 'nutzer2': ((20, 160), (10, 80)), 'nutzer3': ((0, 360), (-88, -30))}


def init_guess(key, img, pts, cls, scale=0.15, top=4):
    from scipy.spatial.transform import Rotation
    H, W = img.shape[:2]
    cost = _objective(key, img, pts[::3], cls[::3], scale)
    ref = blue_mask(img, key)
    ys, xs = np.nonzero(ref)
    span = max(xs.max() - xs.min(), ys.max() - ys.min())
    f = 3500.0
    (a0, a1), (e0, e1) = RANGES[key]
    cand = []
    for el in np.arange(e0, e1 + 1, 10):
        for az in np.arange(a0, a1, 12):
            for roll in range(-180, 180, 12):
                a, e = math.radians(az), math.radians(el)
                dist = f * 0.10 / span
                C = np.array([math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)]) * dist
                p = np.r_[look_rv(C, roll=math.radians(roll)), C, f]
                # Blickrichtung auf den Schwerpunkt der Referenz drehen
                Rm = rot(p[:3])
                dx, dy = xs.mean() - W / 2, ys.mean() - H / 2
                d = np.array([dx / f, -dy / f, -1.0])
                d /= np.linalg.norm(d)
                # Kamera so drehen, dass der Ursprung (bisher Bildmitte) in Richtung d erscheint
                axis = np.cross([0, 0, -1.0], d)
                ang = math.asin(min(1, np.linalg.norm(axis)))
                if ang > 1e-6:
                    Rd = Rotation.from_rotvec(axis / np.linalg.norm(axis) * ang).as_matrix()
                    p[:3] = Rotation.from_matrix(Rd @ Rm).as_rotvec()
                cand.append((cost(p), p))
    cand.sort(key=lambda t: t[0])
    print(key, 'Grobsuche', [round(c[0], 2) for c in cand[:top]])
    return [c[1] for c in cand[:top]]


def cam_spec(p, W, H):
    Rm = rot(p[:3])
    return dict(R=Rm.tolist(), C=list(map(float, p[3:6])), f=float(p[6]), w=W, h=H, cx=W / 2, cy=H / 2)


def solve(work, imgs):
    d = np.load(os.path.join(work, 'tris.npz'))
    tris, cls = sample_points(d['tris'].astype(np.float64), d['cls'])
    cams = {}
    cj = os.path.join(work, 'cams.json')
    if os.path.exists(cj):
        cams = json.load(open(cj))
    for i, path in enumerate(imgs):
        key = 'nutzer%d' % (i + 1)
        img = load(path)
        H, W = img.shape[:2]
        if key in cams and '--neu' not in sys.argv:
            from scipy.spatial.transform import Rotation
            c = cams[key]
            p0 = np.r_[Rotation.from_matrix(np.array(c['R'])).as_rotvec(), c['C'], c['f']]
            starts = [p0]
        else:
            starts = init_guess(key, img, tris, cls)
        res = [solve_one(key, img, tris, cls, p0) for p0 in starts]
        p, s = min(res, key=lambda t: t[1])
        cams[key] = cam_spec(p, W, H)
        cams[key]['chamfer_px'] = s
        json.dump(cams, open(cj, 'w'), indent=1)
    return cams


# ------------------------------------------------------------------ 4) IoU der Renders, Gegenueberstellung, Overlay

def norm_iou(a, b, n=280):
    """Frueheres Verfahren: beide Silhouetten auf die Bounding Box, Breite n, Massstab/Versatz in kleinen Schritten gesucht."""
    from PIL import Image

    def crop(m):
        ys, xs = np.nonzero(m)
        return m[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    A, B = crop(a), crop(b)
    A = np.asarray(Image.fromarray(A).resize((n, max(1, int(A.shape[0] * n / A.shape[1]))), Image.NEAREST), bool)
    best = 0
    for sc in np.linspace(0.9, 1.1, 9):
        w = int(n * sc)
        Bs = np.asarray(Image.fromarray(B).resize((w, max(1, int(B.shape[0] * w / B.shape[1]))), Image.NEAREST), bool)
        Hh, Ww = max(A.shape[0], Bs.shape[0]) + 20, max(A.shape[1], Bs.shape[1]) + 20
        for dy in range(-6, 7, 2):
            for dx in range(-6, 7, 2):
                ca = np.zeros((Hh, Ww), bool)
                cb = np.zeros((Hh, Ww), bool)
                ca[10:10 + A.shape[0], 10:10 + A.shape[1]] = A
                y, x = 10 + dy, 10 + dx
                cb[y:y + Bs.shape[0], x:x + Bs.shape[1]] = Bs[:Hh - y, :Ww - x]
                best = max(best, iou(ca, cb))
    return best


def report(work, imgs, outviews=None):
    from PIL import Image, ImageDraw, ImageFilter
    res = {}
    for i, path in enumerate(imgs):
        key = 'nutzer%d' % (i + 1)
        rp = os.path.join(work, key + '.png')
        if not os.path.exists(rp):
            continue
        ref = load(path)
        ren = load(rp)
        r = {}
        mr, mm = blue_mask(ref, key), blue_mask(ren, key)
        r['ring_iou'] = round(iou(mr, mm), 3)
        if key != 'nutzer2':
            fr, fm = fg_mask(ref, key), fg_mask(ren, key)
            r['silhouette_iou'] = round(iou(fr, fm), 3)
            r['silhouette_iou_normiert'] = round(norm_iou(fr, fm), 3)
            r['ring_iou_normiert'] = round(norm_iou(mr, mm), 3)
        res[key] = r
        # Gegenueberstellung (Referenz links nur im Arbeitsordner) und Overlay: Kanten der Referenz rot ueber dem Render
        A = Image.fromarray(ref.astype(np.uint8))
        B = Image.fromarray(ren.astype(np.uint8))
        x0, y0, x1, y1 = ROI[key]
        A, B = A.crop((x0, y0, x1, y1)), B.crop((x0, y0, x1, y1))
        sbs = Image.new('RGB', (A.width * 2 + 10, A.height), 'white')
        sbs.paste(A, (0, 0))
        sbs.paste(B, (A.width + 10, 0))
        sbs.save(os.path.join(work, 'vergleich_' + key + '.jpg'), quality=88)
        edge = Image.fromarray((fg_mask(ref, key) if key != 'nutzer2' else blue_mask(ref, key)).astype(np.uint8) * 255).filter(ImageFilter.FIND_EDGES)
        e = np.asarray(edge.crop((x0, y0, x1, y1))) > 0
        e = np.asarray(Image.fromarray(e).filter(ImageFilter.MaxFilter(3)))
        ov = np.asarray(B).copy()
        ov[e] = (230, 20, 20)
        Image.fromarray(ov).save(os.path.join(work, 'overlay_' + key + '.jpg'), quality=88)
        if outviews:
            B.save(os.path.join(outviews, 'perspektive_' + key + '.jpg'), quality=86)
    json.dump(res, open(os.path.join(work, 'iou.json'), 'w'), indent=1)
    print(json.dumps(res, indent=1))
    return res


if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    a = [x for x in a if x != '--neu']
    if a[0] == 'tris':
        export_tris(a[1], a[2])
    elif a[0] == 'solve':
        solve(a[1], a[2:5])
    elif a[0] == 'iou':
        report(a[1], a[2:5], a[5] if len(a) > 5 else None)
