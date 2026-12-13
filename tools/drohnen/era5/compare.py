"""Vergleich Modell gegen die vier Nutzerfotos (ERA 5 O4): Kamera je Bild aus der Silhouette loesen (Chamfer-Abstand,
Nelder-Mead), Render gleicher Perspektive (Cycles, weisser Grund), Silhouetten-IoU, Gegenueberstellung und Overlay.
Verfahren wie tools/drohnen/air65ii/compare.py (Kamerasuche uebernommen), Masken und Bildbereiche fuer die ERA-Fotos eigen.

Die Fotos werden nur gelesen (Pfad als Argument), nie kopiert; Gegenueberstellungen mit Fotoausschnitt bleiben im Arbeitsordner
(ausserhalb des Repos); nach out/views kommen nur der Render und der Render mit dem Umriss (rote Linie) der Foto-Silhouette.

  python compare.py tris <master.blend> <arbeit> [--setup kit|build]
  python compare.py solve <arbeit> <foto1> <foto2> <foto3> <foto4>
  python compare.py pnp <arbeit> <foto1> <foto2> <foto3> <foto4>   (Kamera aus Passpunkten, ersetzt solve)
  python compare.py render <master.blend> <arbeit>          (bpy: rendert nutzer1..4 mit den geloesten Kameras)
  python compare.py iou <arbeit> <foto1> <foto2> <foto3> <foto4> [out/views]
Foto 1: Unterseite (Shop-Screenshot), Foto 2: Nutzer-Aufbau auf Holzboden, Foto 3: Rahmen schraeg vorn oben (Shop),
Foto 4: Deckplatte mit Akkupad nah (Shop). Fotos 1, 3, 4 zeigen das Rahmenkit mit anderen Motoren, ohne Akku und Propeller:
dafuer wird das Modell ohne Propeller/Akku/Gurte gerendert (Setup "kit"); Foto 2 mit allem (Setup "build").
"""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

# Bildbereiche (x0, y0, x1, y1) in Originalpixeln: nur die Drohne, ohne Shop-Oberflaeche
ROI = {
    'nutzer1': (0, 1060, 1186, 1960),
    'nutzer2': (0, 0, 1320, 898),
    'nutzer3': (0, 700, 1320, 1620),
    'nutzer4': (30, 925, 1150, 2045),
}
EXCL = {'nutzer1': [(420, 1060, 760, 1340)], 'nutzer2': [(990, 0, 1320, 120), (1010, 780, 1320, 898)], 'nutzer3': [(120, 1080, 230, 1180), (680, 810, 970, 1010)]}
SETUP = {'nutzer1': 'kit', 'nutzer2': 'build', 'nutzer3': 'kit', 'nutzer4': 'kit'}
# erlaubte Blickrichtung (Azimut 0 = von vorn (+Y), Hoehe) je Foto
RANGES = {'nutzer1': ((140, 221), (-80, -30)), 'nutzer2': ((0, 120), (5, 40)), 'nutzer3': ((-70, 11), (12, 50)),
          'nutzer4': ((90, 270), (30, 80))}


def load(path):
    from PIL import Image
    return np.asarray(Image.open(path).convert('RGB'), np.float32)


def roi_mask(shape, key):
    m = np.zeros(shape[:2], bool)
    x0, y0, x1, y1 = ROI[key]
    m[y0:y1, x0:x1] = True
    for (a, b, c, d) in EXCL.get(key, []):
        m[b:d, a:c] = False
    return m


def fg_mask(img, key):
    """Vordergrund. Weisser Grund (1, 3, 4): deutlich nicht weiss. Holzboden (2): dunkel, rosa oder hellgrau-unbunt."""
    from scipy import ndimage
    r, g, b = img[..., 0], img[..., 1], img[..., 2]
    if key == 'nutzer2':
        # Holzboden hat die Farben der Drohne: GrabCut mit festen Vorder-/Hintergrund-Rechtecken (Koerper, nicht die hellen Propeller)
        import cv2
        bgr = np.ascontiguousarray(img[..., ::-1].astype(np.uint8))
        gm = np.full(bgr.shape[:2], cv2.GC_BGD, np.uint8)
        cv2.rectangle(gm, (5, 25), (1305, 790), cv2.GC_PR_BGD, -1)
        cv2.rectangle(gm, (300, 120), (900, 620), cv2.GC_PR_FGD, -1)
        cv2.rectangle(gm, (330, 380), (560, 620), cv2.GC_FGD, -1)
        cv2.rectangle(gm, (530, 130), (840, 370), cv2.GC_FGD, -1)
        gm[0:110, 1000:] = cv2.GC_BGD
        gm[790:, 1020:] = cv2.GC_BGD
        cv2.setRNGSeed(1)
        cv2.grabCut(bgr, gm, None, np.zeros((1, 65)), np.zeros((1, 65)), 8, cv2.GC_INIT_WITH_MASK)
        m = (gm == cv2.GC_FGD) | (gm == cv2.GC_PR_FGD)
    else:
        m = (255 - img.min(2)) > 28
        m = ndimage.binary_opening(m, iterations=1)
    return m & roi_mask(img.shape, key)


def iou(a, b):
    u = (a | b).sum()
    return float((a & b).sum() / u) if u else 0.0


# ------------------------------------------------------------------ 1) Dreiecke (bpy)

HIDE_KIT = ('Propeller_', 'Battery', 'Wiring', 'XT60', 'Capacitor', 'Receiver', 'RX_')


def hidden_for(o, setup):
    if o.hide_render or o.name.startswith(('Collider', 'SRC_')) or 'Broken' in o.name:
        return True
    if setup == 'build':                         # Foto 2: Maske ohne die hellen Propeller
        n = o
        while n is not None:
            if n.name.startswith('Propeller_'):
                return True
            n = n.parent
    if setup == 'kit':
        n = o
        while n is not None:
            if n.name.startswith(HIDE_KIT):
                return True
            n = n.parent
    return False


def export_tris(blend, work, setup):
    import bpy
    bpy.ops.wm.open_mainfile(filepath=blend)
    tris = []
    for o in bpy.data.objects:
        if o.type != 'MESH' or hidden_for(o, setup):
            continue
        mod = o.modifiers.new('dec', 'DECIMATE')
        n = sum(len(p.vertices) - 2 for p in o.data.polygons)
        mod.ratio = min(1.0, max(600, n * 0.02) / max(n, 1))
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        me = ev.to_mesh()
        me.calc_loop_triangles()
        M = o.matrix_world
        V = np.array([tuple(M @ v.co) for v in me.vertices], np.float32)
        T = np.array([t.vertices[:] for t in me.loop_triangles], np.int64)
        if len(T):
            tris.append(V[T])
        ev.to_mesh_clear()
        o.modifiers.remove(mod)
    tris = np.concatenate(tris)
    os.makedirs(work, exist_ok=True)
    np.savez_compressed(os.path.join(work, 'tris_%s.npz' % setup), tris=tris)
    print('Dreiecke', setup, len(tris))


# ------------------------------------------------------------------ 2) Kamera loesen (numpy/scipy)

def rot(rv):
    from scipy.spatial.transform import Rotation
    return Rotation.from_rotvec(rv).as_matrix()


def look_rv(C, T, roll=0.0):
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
    z = -Xc[..., 2]
    z = np.where(z > 1.0, z, np.nan)
    return np.stack([cx + p[6] * Xc[..., 0] / z, cy - p[6] * Xc[..., 1] / z], -1)


def sample_points(tris, n=120000, seed=1):
    rng = np.random.default_rng(seed)
    a = 0.5 * np.linalg.norm(np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0]), axis=1)
    idx = rng.choice(len(tris), n, p=a / a.sum())
    r1, r2 = rng.random(n), rng.random(n)
    s = np.sqrt(r1)
    t = tris[idx]
    return (1 - s)[:, None] * t[:, 0] + (s * (1 - r2))[:, None] * t[:, 1] + (s * r2)[:, None] * t[:, 2]


def raster(p, pts, W, H, scale):
    from scipy import ndimage
    w, h = int(W * scale), int(H * scale)
    q = project(p, pts, W / 2, H / 2) * scale
    ok = np.isfinite(q).all(1) & (q[:, 0] >= 0) & (q[:, 0] < w) & (q[:, 1] >= 0) & (q[:, 1] < h)
    m = np.zeros((h, w), bool)
    q = q[ok].astype(int)
    m[q[:, 1], q[:, 0]] = True
    return ndimage.binary_closing(ndimage.binary_dilation(m, iterations=1), iterations=2)


def objective(key, img, pts, scale):
    """Silhouetten-IoU auf kleinem Raster plus Chamfer der Umrisse (glatter Verlauf fuer Nelder-Mead)."""
    from PIL import Image
    from scipy import ndimage
    H, W = img.shape[:2]
    ref = fg_mask(img, key)
    refs = np.asarray(Image.fromarray(ref).resize((int(W * scale), int(H * scale)), Image.NEAREST), bool)
    roi = np.asarray(Image.fromarray(roi_mask(img.shape, key)).resize((int(W * scale), int(H * scale)), Image.NEAREST), bool)
    dt_ref = ndimage.distance_transform_edt(~refs)
    ry, rx = np.nonzero(refs)

    def cost(p):
        m = raster(p, pts, W, H, scale) & roi
        if m.sum() < 30:
            return 1e3
        my, mx = np.nonzero(m)
        d1 = dt_ref[my, mx].mean()
        d2 = ndimage.distance_transform_edt(~m)[ry, rx].mean()
        return d1 + d2 + 40.0 * (1.0 - iou(m, refs))
    return cost


def init_guess(key, img, pts, scale=0.12, top=4):
    from scipy.spatial.transform import Rotation
    H, W = img.shape[:2]
    cost = objective(key, img, pts[::4], scale)
    ref = fg_mask(img, key)
    ys, xs = np.nonzero(ref)
    span = max(xs.max() - xs.min(), ys.max() - ys.min())
    f = 2.0 * W
    ext = 260.0 if key != 'nutzer4' else 110.0
    T = np.array([0, -4, 25.0]) if key != 'nutzer4' else np.array([0, -20, 34.0])
    (a0, a1), (e0, e1) = RANGES[key]
    cand = []
    for el in np.arange(e0, e1 + 1, 8):
        for az in np.arange(a0, a1, 10):
            for roll in range(-40, 41, 10):
                a, e = math.radians(az + 90), math.radians(el)
                dist = f * ext / span
                C = T + np.array([math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)]) * dist
                p = np.r_[look_rv(C, T, math.radians(roll)), C, f]
                Rm = rot(p[:3])
                dx, dy = xs.mean() - W / 2, ys.mean() - H / 2
                d = np.array([dx / f, -dy / f, -1.0])
                d /= np.linalg.norm(d)
                axis = np.cross([0, 0, -1.0], d)
                ang = math.asin(min(1, np.linalg.norm(axis)))
                if ang > 1e-6:
                    Rd = Rotation.from_rotvec(axis / np.linalg.norm(axis) * ang).as_matrix()
                    p[:3] = Rotation.from_matrix(Rd.T @ Rm).as_rotvec()
                cand.append((cost(p), p))
    cand.sort(key=lambda t: t[0])
    print(key, 'Grobsuche', [round(c[0], 2) for c in cand[:top]])
    return [c[1] for c in cand[:top]]


def solve(work, imgs):
    from scipy.optimize import minimize
    cams = {}
    cj = os.path.join(work, 'cams.json')
    if os.path.exists(cj):
        cams = json.load(open(cj))
    pts_all = {s: sample_points(np.load(os.path.join(work, 'tris_%s.npz' % s))['tris'].astype(np.float64)) for s in ('kit', 'build')}
    for i, path in enumerate(imgs):
        key = 'nutzer%d' % (i + 1)
        only = [a for a in sys.argv if a.startswith('--nur=')]
        if only and key not in only[0][6:].split(','):
            continue
        img = load(path)
        H, W = img.shape[:2]
        pts = pts_all[SETUP[key]]
        starts = init_guess(key, img, pts, top=3)
        best = None
        cost = objective(key, img, pts[::3], 0.14)
        for p0 in starts:
            r = minimize(cost, p0, method='Nelder-Mead', options=dict(maxiter=700, xatol=1e-4, fatol=1e-3))
            if best is None or r.fun < best.fun:
                best = r
        cost = objective(key, img, pts, 0.25)                  # Feinschliff am besten Start
        best = minimize(cost, best.x, method='Nelder-Mead', options=dict(maxiter=500, xatol=1e-5, fatol=1e-4))
        p = best.x
        cams[key] = dict(R=rot(p[:3]).tolist(), C=list(map(float, p[3:6])), f=float(p[6]), w=W, h=H, cost=float(best.fun))
        print(key, 'Kosten', round(best.fun, 3))
        json.dump(cams, open(cj, 'w'), indent=1)
    return cams


# ------------------------------------------------------------------ 2b) Kamera aus Passpunkten (robuster als die reine Silhouette)
# Passpunkte von Hand in den Fotos abgelesen (Pixel im Originalbild) und ihre Lage im Modell (mm). Motoren im Foto sind andere
# (T-Motor 2306.5 im Shop, Axis im Nutzerbild): Wellenspitze/Mutter z 41 mm, Glockenoberkante als Naeherung
# (Shopfotos: T-Motor 2306.5, Spitze z 38..40, Glocke z 32,5 aus dem Abstand Spitze-Glocke im Foto 3).
# Bei Fotos, deren Seitenzuordnung nicht eindeutig ist, wird auch die gespiegelte Zuordnung (L<->R) probiert.
def _m(k, z):
    sx = -77.0 if k[1] == 'L' else 77.0
    sy = 81.5 if k[0] == 'F' else -81.5
    return (sx, sy, z)


PASS = {
    'nutzer1': [(_m('RL', -2.0), (180, 1445)), (_m('RR', -2.0), (1005, 1442)), (_m('FL', -2.0), (213, 1832)),
                (_m('FR', -2.0), (955, 1832)), (_m('FL', 38.0), (235, 1708)), (_m('FR', 38.0), (930, 1700)), ((0.0, 79.8, 0.0), (590, 1866))],
    'nutzer2': [(_m('FL', 41.0), (218, 315)), (_m('FR', 41.0), (712, 520)), (_m('RR', 41.0), (1057, 320)), ((0.0, 77.0, 22.0), (345, 515)),
                (_m('FL', -6.0), (235, 500)), (_m('FR', -6.0), (740, 785)), (_m('RR', -6.0), (1065, 520))],
    'nutzer3': [(_m('FL', 40.0), (163, 1162)), (_m('RL', 40.0), (441, 957)), (_m('RR', 40.0), (1161, 1063)), (_m('FR', 40.0), (1022, 1316)),
                (_m('FL', 32.5), (163, 1201)), (_m('RL', 32.5), (441, 997)), (_m('RR', 32.5), (1161, 1103)), (_m('FR', 32.5), (1022, 1355)),
                ((0.0, 77.0, 22.0), (557, 1302))],
    'nutzer4': [((-13.5, 45.5, 33.5), (115, 1755)), ((13.5, 45.5, 33.5), (338, 1880)), ((-16.5, -24.0, 33.5), (522, 1335)),
                ((16.5, -24.0, 33.5), (757, 1458)), ((-13.0, -70.0, 33.5), (777, 1085)), ((13.0, -70.0, 33.5), (990, 1210))],
}


def pnp(work, imgs):
    import cv2
    cj = os.path.join(work, 'cams.json')
    cams = json.load(open(cj)) if os.path.exists(cj) else {}
    for i, path in enumerate(imgs):
        key = 'nutzer%d' % (i + 1)
        H, W = load(path).shape[:2]
        best = None
        for mirror in (False, True):
            X = np.array([(-x if mirror else x, y, z) for (x, y, z), _ in PASS[key]], np.float64)
            u = np.array([uv for _, uv in PASS[key]], np.float64)
            for f in np.geomspace(0.6 * W, 12 * W, 90):
                K = np.array([[f, 0, W / 2], [0, f, H / 2], [0, 0, 1.0]])
                sols = []
                for flag in (cv2.SOLVEPNP_SQPNP, cv2.SOLVEPNP_IPPE):
                    try:
                        n, rvs, tvs, _ = cv2.solvePnPGeneric(X, u, K, None, flags=flag)
                    except cv2.error:
                        continue
                    for rv, tv in zip(rvs, tvs):
                        try:
                            ok, rv, tv = cv2.solvePnP(X, u, K, None, rv.copy(), tv.copy(), True, flags=cv2.SOLVEPNP_ITERATIVE)
                        except cv2.error:
                            continue
                        sols.append((rv, tv))
                for rv, tv in sols:
                    Rcv = cv2.Rodrigues(rv)[0]
                    if (X @ Rcv.T + tv.ravel())[:, 2].min() <= 0:
                        continue
                    Cz = (-Rcv.T @ tv.ravel())[2]
                    if (Cz > 15.0) != (key != 'nutzer1'):          # Foto 1 von unten, alle anderen von oben
                        continue
                    pr, _ = cv2.projectPoints(X, rv, tv, K, None)
                    err = float(np.sqrt(((pr.reshape(-1, 2) - u) ** 2).sum(1).mean()))
                    if best is None or err < best[0]:
                        best = (err, f, Rcv, tv.ravel(), mirror)
        err, f, Rcv, t, mirror = best
        Rb = np.diag([1.0, -1.0, -1.0]) @ Rcv            # OpenCV-Kamera -> Blender-Kamera (Blick -Z, oben +Y)
        C = -Rcv.T @ t
        # gespiegelt: die Seiten waren im Foto andersherum zugeordnet; die gespiegelten Modellpunkte sind dann die richtigen
        cams[key] = dict(R=Rb.tolist(), C=C.tolist(), f=float(f), w=W, h=H, cost=round(err, 2), passpunkte=len(PASS[key]),
                         gespiegelt=bool(mirror))
        print(key, 'Passpunkte', len(PASS[key]), 'Rest %.1f px' % err, 'f %.0f' % f, 'gespiegelt' if mirror else '')
        X = np.array([(-x if mirror else x, y, z) for (x, y, z), _ in PASS[key]], np.float64)
        K = np.array([[f, 0, W / 2], [0, f, H / 2], [0, 0, 1.0]])
        pr = cv2.projectPoints(X, cv2.Rodrigues(Rcv)[0], t, K, None)[0].reshape(-1, 2)
        print('   je Punkt (Foto -> Modell):', [(tuple(uv), tuple(np.round(q).astype(int).tolist())) for (_, uv), q in zip(PASS[key], pr)])
    json.dump(cams, open(cj, 'w'), indent=1)


# ------------------------------------------------------------------ 3) Rendern mit den Kameras (bpy)

def render(blend, work):
    import bpy
    from mathutils import Matrix
    import e5render as R
    bpy.ops.wm.open_mainfile(filepath=blend)
    cams = json.load(open(os.path.join(work, 'cams.json')))
    only = [a for a in sys.argv if a.startswith('--nur=')]
    for key, c in cams.items():
        if only and key not in only[0][6:].split(','):
            continue
        setup = SETUP[key]
        vis = {o.name: o.hide_render for o in bpy.data.objects}
        for o in bpy.data.objects:
            if o.type == 'MESH' and hidden_for(o, setup):
                o.hide_render = True
        R.studio(scale=900, target=(0, 0, 25))
        cam = R.camera((0, 0, 0), (0, 0, -1), lens=50, name='CmpCam')
        Rm = np.array(c['R'])
        M = np.eye(4)
        M[:3, :3] = Rm.T                         # Kamera->Welt
        M[:3, 3] = c['C']
        cam.matrix_world = Matrix(M.tolist())
        cam.data.sensor_fit = 'HORIZONTAL'
        cam.data.angle = 2 * math.atan(c['w'] / 2 / c['f'])
        R.render(os.path.join(work, key + '.png'), c['w'], c['h'], samples=24)
        for o in bpy.data.objects:
            o.hide_render = vis.get(o.name, o.hide_render)


# ------------------------------------------------------------------ 4) IoU, Gegenueberstellung, Overlay

def report(work, imgs, outviews=None):
    from PIL import Image, ImageFilter
    res = {}
    for i, path in enumerate(imgs):
        key = 'nutzer%d' % (i + 1)
        rp = os.path.join(work, key + '.png')
        if not os.path.exists(rp):
            continue
        ref = load(path)
        ren = load(rp)
        fr = fg_mask(ref, key)
        fm = ((255 - ren.min(2)) > 28) & roi_mask(ren.shape, key)
        res[key] = dict(silhouette_iou=round(iou(fr, fm), 3), kamera_kosten=round(json.load(open(os.path.join(work, 'cams.json')))[key]['cost'], 2))
        x0, y0, x1, y1 = ROI[key]
        A = Image.fromarray(ref.astype(np.uint8)).crop((x0, y0, x1, y1))
        B = Image.fromarray(ren.astype(np.uint8)).crop((x0, y0, x1, y1))
        sbs = Image.new('RGB', (A.width * 2 + 10, A.height), 'white')
        sbs.paste(A, (0, 0))
        sbs.paste(B, (A.width + 10, 0))
        sbs.save(os.path.join(work, 'vergleich_' + key + '.jpg'), quality=88)
        # Overlay: Umriss der Foto-Silhouette (rot) ueber dem Render, ohne Bildinhalt des Fotos
        e = np.asarray(Image.fromarray(fr.astype(np.uint8) * 255).filter(ImageFilter.FIND_EDGES).crop((x0, y0, x1, y1))) > 0
        e = np.asarray(Image.fromarray(e).filter(ImageFilter.MaxFilter(3)))
        ov = np.asarray(B).copy()
        ov[e] = (230, 20, 20)
        Image.fromarray(ov).save(os.path.join(work, 'overlay_' + key + '.jpg'), quality=88)
        if outviews:
            B.save(os.path.join(outviews, 'perspektive_' + key + '.jpg'), quality=86)
            Image.fromarray(ov).save(os.path.join(outviews, 'overlay_' + key + '.jpg'), quality=82)
    json.dump(res, open(os.path.join(work, 'iou.json'), 'w'), indent=1)
    print(json.dumps(res, indent=1))
    return res


if __name__ == '__main__':
    a = [x for x in sys.argv[1:] if not x.startswith('--nur=')]
    if a[0] == 'tris':
        setup = a[a.index('--setup') + 1] if '--setup' in a else 'kit'
        export_tris(a[1], a[2], setup)
    elif a[0] == 'solve':
        solve(a[1], a[2:6])
    elif a[0] == 'pnp':
        pnp(a[1], a[2:6])
    elif a[0] == 'render':
        render(a[1], a[2])
    elif a[0] == 'iou':
        report(a[1], a[2:6], a[6] if len(a) > 6 else None)
