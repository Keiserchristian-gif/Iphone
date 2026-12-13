"""Deutsches Eck: the outline of the tip, its quays and the lower promenades, measured from the official data
(LVermGeo RP: DOP20 aerial image 2025 and DGM1 2024, dl-de/by-2.0), for Unity (Editor/EckAnlage.cs).

Writes data/citydata/eck.json (all in Unity metres: x = east - 400880, z = north - 5580100, y = height - 60 m):
  edge      the upper level's outer edge from the Moselle round bastion round the tip to the Rhine round bastion:
            two straight quays fitted to the water's edge in the aerial image and a round nose (fillet fitted to it)
  rondelle  the four round bastions with their domes (DGM1: a round platform 0.6 m above the paving)
  lower     the lower promenades on both rivers (DGM1: about 2.1 m, 1.3 m above the river): outer edge where the aerial
            image shows water, inner edge under the upper level
Run: python3 tools/eck/eck_geometrie.py <geo dir: dop20rgb_32_400_5580_2_rp_2025.jp2, dgm1_32_400_5580_1_rp_2024.tif> data/citydata
"""
import json, math, os, sys
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
OX, OY, OZ = 400880.0, 5580100.0, 60.0
FACE = 0.75      # the battered quay wall's width seen from above on the Rhine (aerial image)


class Dop:
    """The aerial image around the Eck (0.2 m), x -330..70, z -120..80, and a water mask from its colour."""
    def __init__(self, geo):
        im = Image.open(os.path.join(geo, 'dop20rgb_32_400_5580_2_rp_2025.jp2'))
        self.x0, self.z1 = -330.0, 80.0
        e0, n1 = OX + self.x0, OY + self.z1
        c0, r0 = int((e0 - 400000) / 0.2), int((5582000 - n1) / 0.2)
        a = np.asarray(im.crop((c0, r0, c0 + 2000, r0 + 1000)).convert('RGB')).astype(int)
        R, G, B = a[..., 0], a[..., 1], a[..., 2]
        # the rivers are green-grey; the quay's own shadow on the water is dark (sun from the south-east)
        self.water = (G > R + 6) | ((R + G + B) < 255)
        # the light paving of the upper level (nearly white); the battered quay face, shadows and water are darker
        self.light = (R + G + B) > 560

    def is_water(self, x, z):
        c, r = int(round((x - self.x0) * 5)), int(round((self.z1 - z) * 5))
        if r < 0 or c < 0 or r >= self.water.shape[0] or c >= self.water.shape[1]: return True
        return bool(self.water[r, c])

    def to_dark(self, p, d, reach=30.0, need=1.5):
        """First point from p along d where at least `need` metres follow that are not light paving (the posts'
        shadows on the paving are shorter)."""
        t, run = 0.0, 0.0
        while t < reach:
            x, z = p[0] + d[0] * t, p[1] + d[1] * t
            c, r = int(round((x - self.x0) * 5)), int(round((self.z1 - z) * 5))
            lit = 0 <= r < self.light.shape[0] and 0 <= c < self.light.shape[1] and bool(self.light[r, c])
            if not lit:
                run += 0.1
                if run >= need: return (x - d[0] * (run - 0.1), z - d[1] * (run - 0.1))
            else: run = 0.0
            t += 0.1
        return None

    def to_water(self, p, d, reach=30.0, need=1.0):
        """First point from p along d where at least `need` metres of water follow."""
        t, run = 0.0, 0.0
        while t < reach:
            if self.is_water(p[0] + d[0] * t, p[1] + d[1] * t):
                run += 0.1
                if run >= need: return (p[0] + d[0] * (t - run + 0.1), p[1] + d[1] * (t - run + 0.1))
            else: run = 0.0
            t += 0.1
        return None


class Dgm:
    def __init__(self, geo):
        self.a = np.asarray(Image.open(os.path.join(geo, 'dgm1_32_400_5580_1_rp_2024.tif')), np.float64) - OZ

    def __call__(self, x, z):
        r, c = 900.0 - z, x + 880.0
        r0, c0 = int(math.floor(r)), int(math.floor(c)); fr, fc = r - r0, c - c0
        a = self.a
        return (a[r0, c0] * (1 - fr) * (1 - fc) + a[r0 + 1, c0] * fr * (1 - fc) + a[r0, c0 + 1] * (1 - fr) * fc + a[r0 + 1, c0 + 1] * fr * fc)


def unit(v):
    v = np.asarray(v, float); return v / np.linalg.norm(v)


def fit_line(pts):
    P = np.asarray(pts); m = P.mean(0); _, _, vt = np.linalg.svd(P - m); return m, unit(vt[0])


def simplify(pts, tol=0.15):
    """Douglas-Peucker."""
    pts = [tuple(p) for p in pts]
    if len(pts) < 3: return pts
    a, b = np.array(pts[0]), np.array(pts[-1]); ab = b - a; L = np.linalg.norm(ab)
    best, bi = 0.0, 0
    for i in range(1, len(pts) - 1):
        p = np.array(pts[i])
        d = abs(ab[0] * (p - a)[1] - ab[1] * (p - a)[0]) / L if L > 1e-9 else np.linalg.norm(p - a)
        if d > best: best, bi = d, i
    if best <= tol: return [pts[0], pts[-1]]
    return simplify(pts[:bi + 1], tol)[:-1] + simplify(pts[bi:], tol)


def main(geo, out):
    dop, dgm = Dop(geo), Dgm(geo)
    # ---- the two straight quays of the tip: probe the water's edge outwards from inside the plaza
    # the edge is the top of the quay wall (outside the railing a strip of light coping, then the wall). The sun is in
    # the south-east: on the Moselle the wall's face lies in its own shadow, so the first dark pixels are the top;
    # on the Rhine the battered face is lit (FACE metres wide in the image) and the dark begins at the water
    mosel = [dop.to_water((x, 0.7715 * x + 32.0), unit((-0.61, 0.79))) for x in np.arange(-40, 2, 1.0)]
    rhein = [dop.to_water((-1.0 + 0.25 * z, z), unit((0.97, -0.25))) for z in np.arange(-10, 34, 1.0)]
    mosel = [p for p in mosel if p]; rhein = [p for p in rhein if p]
    mM, dM = fit_line(mosel); mR, dR = fit_line(rhein)
    if dM[0] < 0: dM = -dM          # towards the tip (north-east)
    if dR[1] < 0: dR = -dR          # towards the tip (north)
    nM = np.array([dM[1], -dM[0]])  # into the land (south-east)
    nR = np.array([-dR[1], dR[0]])  # into the land (west)
    mR = mR + nR * FACE             # from the water's edge to the top of the wall
    # ---- the round nose: a circle touching both quays, its radius fitted to the water's edge round the tip
    c0 = mM + dM * np.dot(np.array([10.0, 40.0]) - mM, dM)
    nose = []
    for a in range(-40, 200, 5):
        u = (math.cos(math.radians(a)), math.sin(math.radians(a)))
        p = dop.to_water((11.0, 40.0), u, need=2.0)
        # facing east and north-east the face is lit: the top is FACE metres inside the water's edge
        if p and a < 95: p = (p[0] - u[0] * FACE, p[1] - u[1] * FACE)
        if p: nose.append(p)
    best = None
    for R in np.arange(4.0, 14.0, 0.1):
        M = np.array([dM, -dR]).T
        s, t = np.linalg.solve(M, (mR + nR * R) - (mM + nM * R))
        C = mM + dM * s + nM * R
        tM, tR = mM + dM * s, mR + dR * t
        err = np.mean([(math.hypot(p[0] - C[0], p[1] - C[1]) - R) ** 2 for p in nose if p[1] > 34.0])
        if best is None or err < best[0]: best = (err, R, C, tM, tR)
    err, R, C, tM, tR = best
    print('Eck: Moselkai Richtung %.3f %.3f, Rheinkai %.3f %.3f, Nase r = %.1f m um (%.2f, %.2f), Abweichung %.2f m'
          % (dM[0], dM[1], dR[0], dR[1], R, C[0], C[1], math.sqrt(err)))

    # ---- the round bastions: the highest DGM point near each blob of the aerial image's survey
    rond = []
    for (x, z) in [(-46.4, 8.0), (-66.0, -7.4), (-0.6, -23.6), (-7.0, -48.4)]:
        best = max(((dgm(x + i * 0.5, z + j * 0.5), x + i * 0.5, z + j * 0.5) for i in range(-6, 7) for j in range(-6, 7)))
        rond.append([round(best[1], 2), round(best[2], 2), round(best[0], 2)])

    # the upper edge from the Moselle bastion to the Rhine bastion, round the nose
    sM = np.dot(np.array(rond[0][:2]) - mM, dM)          # along the Moselle quay, at the bastion
    pM0 = mM + dM * sM
    sR = np.dot(np.array(rond[2][:2]) - mR, dR)
    pR0 = mR + dR * sR
    edge = [tuple(pM0)]
    aM = math.atan2(tM[1] - C[1], tM[0] - C[0]); aR = math.atan2(tR[1] - C[1], tR[0] - C[0])
    while aR > aM: aR -= 2 * math.pi
    n = max(8, int(abs(aM - aR) * R / 0.5))
    for i in range(n + 1):
        a = aM + (aR - aM) * i / n
        edge.append((C[0] + R * math.cos(a), C[1] + R * math.sin(a)))
    edge.append(tuple(pR0))
    edge = [[round(p[0], 3), round(p[1], 3)] for p in edge]

    # ---- the lower promenades: cross-sections every metre from the upper level out over the water. top = where the
    # paving of the upper level ends (DGM falls below plaza - 0.35 m), foot = the bottom of the steps or the wall
    # (DGM below lower + 0.15 m), outer = the quay's edge (Rhine: water in the aerial image; Moselle: DGM below 1.75 m,
    # the aerial image has the wall's shadow there)
    def sections(start, along, out, count, lower_y, use_dop):
        rows = []
        for i in range(count):
            b = np.asarray(start) + np.asarray(along) * i
            def march(cond, t0=0.0, reach=25.0):
                t = t0
                while t < reach and not cond(b + out * t): t += 0.05
                return t
            t_top = march(lambda q: dgm(q[0], q[1]) < plaza - 0.35)
            t_foot = march(lambda q: dgm(q[0], q[1]) < lower_y + 0.15, t_top)
            if use_dop:
                w = dop.to_water(tuple(b + out * t_foot), tuple(out), reach=15, need=1.5)
                t_out = np.dot(np.asarray(w) - b, out) if w else None
            else:
                t_out = march(lambda q: dgm(q[0], q[1]) < 1.75, t_foot)
            if t_out is None or t_out - t_foot < 1.0: continue
            # a narrow ledge just above the water in front of the promenade (Rhine): where the DGM falls again
            t_ledge = min(march(lambda q: dgm(q[0], q[1]) < lower_y - 0.45, t_foot), t_out)
            if t_out - t_ledge < 0.6: t_ledge = t_out
            rows.append((b + out * t_top, b + out * t_foot, b + out * t_out, b + out * t_ledge))
        # smooth each line over five sections (the DGM is 1 m, the aerial image's edge is ragged at the steps' shadows)
        R = np.array([[r[0], r[1], r[2], r[3]] for r in rows])
        S = R.copy()
        for k in range(len(R)):
            lo, hi = max(0, k - 2), min(len(R), k + 3)
            S[k] = R[lo:hi].mean(0)
        S[0], S[-1] = R[0], R[-1]
        return S

    plaza = float(np.median([dgm(x, z) for x, z in [(0, 20), (-10, 25), (5, 35), (-20, 15), (8, 10)]]))
    rh = sections((-9.0, -12.0), (0.0, -1.0), np.array([1.0, 0.0]), 46, 2.22, True)
    mo = sections(np.array(rond[0][:2]) + nM * 6.0 + dM * 3.0, tuple(-dM), -nM, 92, 2.07, False)
    def lower_y(S):
        return float(np.median([dgm(*(0.5 * (r[1] + r[3]))) for r in S]))
    ry, my = lower_y(rh), lower_y(mo)
    print('Eck: Platz %.2f m; unterer Rheinkai %d Schnitte, %.2f m; unterer Moselkai %d Schnitte, %.2f m' % (plaza, len(rh), ry, len(mo), my))
    flat = lambda S, j: [round(float(v), 3) for r in S for v in r[j]]
    data = {
        'source': 'LVermGeo RP DOP20 2025 / DGM1 2024 (dl-de/by-2.0), tools/eck/eck_geometrie.py',
        'plaza': round(plaza, 2),
        'edge': [v for p in edge for v in p], 'nose': [round(C[0], 3), round(C[1], 3), round(R, 2)],
        'moselDir': [round(dM[0], 4), round(dM[1], 4)], 'rheinDir': [round(dR[0], 4), round(dR[1], 4)],
        'rondelle': [v for r in rond for v in r],
        'lower': [
            {'name': 'Rheinkai unten', 'y': round(ry, 2), 'steps': True, 'top': flat(rh, 0), 'foot': flat(rh, 1), 'outer': flat(rh, 2), 'ledge': flat(rh, 3), 'ledgeY': 1.35},
            {'name': 'Moselkai unten', 'y': round(my, 2), 'steps': False, 'top': flat(mo, 0), 'foot': flat(mo, 1), 'outer': flat(mo, 2), 'ledge': flat(mo, 3), 'ledgeY': 1.35},
        ],
    }
    json.dump(data, open(os.path.join(out, 'eck.json'), 'w'), indent=1)
    print('Eck: geschrieben', os.path.join(out, 'eck.json'))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
