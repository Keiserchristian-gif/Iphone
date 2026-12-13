#!/usr/bin/env python3
"""
Blattbüschel-Atlas der Baumarten (eigene, prozedurale Zeichnung; keine Fotos).

Je Art zwei Zellen (512 x 512): ein Zweig mit Blättern (Nähe, LOD0) und ein dichter Büschel aus mehreren Zweigen
(LOD1/LOD2). Blattformen nach Art: Platane (handförmig 3-5 Lappen), Linde (herzförmig, gesägt, zweizeilig),
Spitzahorn (5 spitze Lappen, gegenständig), Rosskastanie (gefingert, 5-7 Teilblätter), Robinie (gefiedert, kleine
ovale Fiederblätter), Pappel (dreieckig), Weide (lanzettlich, silbrige Unterseite), Eiche (gebuchtet, an den
Triebspitzen gehäuft). Jedes Blatt mit Mittelrippe, Seitennerven, Farbverlauf, Neigung (Verkürzung) und eigener
Normalen (gefaltet an der Mittelrippe); Farbe unter durchsichtigen Pixeln aufgefüllt (keine dunklen Säume in den Mipmaps).

Ausgabe: laub_arten.png (RGBA, A = Blatt), laub_arten_n.png (Tangentenraum-Normalen, OpenGL), 2048 x 2048.
Aufruf: blaetter.py <Ausgabeordner>
"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

CELL = 512
SS = 2                      # zweifach überabgetastet gezeichnet
SPECIES = ['Platane', 'Linde', 'Spitzahorn', 'Rosskastanie', 'Robinie', 'Pappel', 'Weide', 'Eiche']
# Grundfarbe Oberseite (sRGB 0..1), Unterseite, Blattgröße in Zellanteilen (Zweig), Anordnung
LEAF = {
    'Platane':      dict(top=(0.34, 0.47, 0.19), under=(0.45, 0.55, 0.32), size=0.46, kind='palm', lobes=5, opp=False),
    'Linde':        dict(top=(0.38, 0.53, 0.18), under=(0.46, 0.57, 0.30), size=0.22, kind='heart', opp=False),
    'Spitzahorn':   dict(top=(0.35, 0.52, 0.16), under=(0.42, 0.55, 0.26), size=0.36, kind='maple', lobes=5, opp=True),
    'Rosskastanie': dict(top=(0.27, 0.41, 0.14), under=(0.37, 0.48, 0.25), size=0.30, kind='digit', opp=True),
    'Robinie':      dict(top=(0.42, 0.55, 0.2), under=(0.50, 0.58, 0.34), size=0.085, kind='pinnate', opp=False),
    'Pappel':       dict(top=(0.32, 0.47, 0.18), under=(0.44, 0.53, 0.32), size=0.24, kind='delta', opp=False),
    'Weide':        dict(top=(0.40, 0.49, 0.27), under=(0.62, 0.66, 0.56), size=0.24, kind='lance', opp=False),
    'Eiche':        dict(top=(0.28, 0.41, 0.14), under=(0.40, 0.48, 0.25), size=0.27, kind='oak', opp=False),
}


def profile_poly(kind, rng, n=90):
    """Umriss eines Blattes in Blattkoordinaten: Stielansatz (0, 0), Spitze (0, 1), Breite x. Gibt (N, 2) zurück."""
    t = np.linspace(0, 1, n)
    if kind == 'heart':        # Linde: Kardioide, Spitze ausgezogen, leicht schief, fein gesägt
        th = np.linspace(-math.pi, math.pi, 4 * n)
        r = 0.5 * (1 + np.cos(th)) * (1 + 0.35 * np.exp(-(th / 0.22) ** 2))
        r *= 1 + 0.035 * np.abs(np.sin(th * 26))
        r *= np.where(th > 0, 1.0, 0.9)
        x, y = r * np.sin(th) * 0.95, r * np.cos(th) - 0.05
        return np.stack([x, y + 0.08], 1) / 1.1
    if kind in ('palm', 'maple'):
        th = np.linspace(-math.pi, math.pi, 6 * n)
        if kind == 'palm':
            lob = [(0, 1.0, 0.55), (1.0, 0.85, 0.5), (-1.0, 0.85, 0.5), (1.95, 0.5, 0.45), (-1.95, 0.5, 0.45)]
            base = 0.42
        else:
            lob = [(0, 1.0, 0.36), (1.05, 0.9, 0.36), (-1.05, 0.9, 0.36), (2.05, 0.55, 0.34), (-2.05, 0.55, 0.34)]
            base = 0.36
        r = np.full_like(th, base)
        for c, L, w in lob:
            c += rng.normal(0, 0.05)
            r = np.maximum(r, L * np.exp(-np.abs((th - c) / w) ** (1.4 if kind == 'maple' else 2.0)))
        if kind == 'maple':   # wenige spitze Zähne an den Lappen
            r *= 1 + 0.08 * np.maximum(0, np.sin(th * 11)) ** 4
        else:
            r *= 1 + 0.03 * np.abs(np.sin(th * 30))
        r = np.where(np.abs(th) > 2.6, base * 0.7, r)
        x, y = r * np.sin(th), r * np.cos(th)
        return np.stack([x * 0.62, y * 0.62 + 0.38], 1)
    if kind == 'oak':
        w = 0.33 * np.sin(np.pi * t ** 0.75) * (0.55 + 0.45 * t)
        w *= 0.72 + 0.28 * np.abs(np.sin(np.pi * (t * 4.5 + 0.2)))
        w[t < 0.06] *= 0.5
    elif kind == 'delta':
        w = 0.46 * np.sin(np.minimum(1, t * 3.2) * np.pi / 2) * (1 - t) ** 1.15
        w *= 1 + 0.025 * np.abs(np.sin(t * 60))
    elif kind == 'lance':
        w = 0.1 * np.sin(np.pi * t) ** 0.8
        w *= 1 + 0.03 * np.abs(np.sin(t * 70))
    elif kind == 'oval':
        w = 0.3 * np.sin(np.pi * t) ** 0.6
    elif kind == 'obovate':
        w = t ** 0.9 * (1 - t) ** 0.35
        w = 0.17 * w / w.max()
        w *= 1 + 0.03 * np.abs(np.sin(t * 50))
    else:
        w = 0.3 * np.sin(np.pi * t)
    right = np.stack([w, t], 1)
    left = np.stack([-w[::-1] * rng.uniform(0.92, 1.0), t[::-1]], 1)
    return np.concatenate([right, left])


class Canvas:
    def __init__(self, size):
        self.n = size
        self.rgb = np.zeros((size, size, 3), np.float32)
        self.a = np.zeros((size, size), np.float32)
        self.nrm = np.zeros((size, size, 3), np.float32); self.nrm[..., 2] = 1

    def leaf(self, poly, origin, ang, scale, fore, colour, under, rng, vein=True):
        """Ein Blatt: poly in Blattkoordinaten, gedreht um ang (0 = nach oben), Größe scale (Pixel), quer um fore
        verkürzt (geneigt). Farbe mit Verlauf, Nerven und Normalen."""
        ca, sa = math.cos(ang), math.sin(ang)
        P = poly.copy(); P[:, 0] *= fore
        X = origin[0] + (P[:, 0] * ca + P[:, 1] * sa) * scale
        Y = origin[1] - (-P[:, 0] * sa + P[:, 1] * ca) * scale
        x0, x1 = int(max(0, X.min() - 2)), int(min(self.n, X.max() + 3))
        y0, y1 = int(max(0, Y.min() - 2)), int(min(self.n, Y.max() + 3))
        if x1 <= x0 or y1 <= y0:
            return
        m = Image.new('L', (x1 - x0, y1 - y0), 0)
        ImageDraw.Draw(m).polygon(list(zip(X - x0, Y - y0)), fill=255)
        mask = np.asarray(m, np.float32) / 255
        if mask.max() == 0:
            return
        yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
        dx, dy = xx - origin[0], origin[1] - yy
        lu = (dx * ca - dy * sa) / scale / max(fore, 0.2)     # quer
        lt = (dx * sa + dy * ca) / scale                      # längs
        flip = rng.random() < 0.12                            # Unterseite zu sehen
        base = np.array(under if flip else colour, np.float32) * rng.uniform(0.86, 1.12)
        base = base * np.array([rng.uniform(0.95, 1.06), 1, rng.uniform(0.9, 1.1)])
        shade = 0.82 + 0.22 * np.clip(lt, 0, 1) + 0.1 * (1 - np.abs(lu) * 2)
        col = base[None, None, :] * shade[..., None]
        if vein:
            mid = np.exp(-(lu / 0.012) ** 2) * (lt > 0) * (lt < 0.95)
            sec = (np.abs(np.sin((lt - np.abs(lu) * 1.3) * 34)) < 0.16) * np.exp(-(np.abs(lu) / 0.25) ** 2) * 0.6
            v = np.clip(mid + sec, 0, 1)
            col = col * (1 - 0.18 * v[..., None]) + np.array([0.55, 0.62, 0.35]) * 0.18 * v[..., None]
        # Normalen: Neigung des Blattes + Falte an der Mittelrippe + Wölbung
        tilt = np.array([rng.normal(0, 0.35), rng.normal(0, 0.35)])
        fold = np.sign(lu) * 0.35 * np.exp(-np.abs(lu) / 0.25)
        nx = tilt[0] + fold * ca - 0.25 * lu * ca
        ny = tilt[1] - fold * sa + 0.25 * (lt - 0.5) * ca
        nz = np.ones_like(nx)
        l = np.sqrt(nx * nx + ny * ny + nz * nz)
        light = np.clip(0.75 + 0.35 * (nx * -0.4 + ny * 0.6) / l, 0.55, 1.15)
        col = col * light[..., None]
        sel = mask > 0.5
        sl = (slice(y0, y1), slice(x0, x1))
        self.rgb[sl][sel] = col[sel]
        self.a[sl] = np.maximum(self.a[sl], mask)
        nn = np.stack([nx / l, ny / l, nz / l], -1)
        self.nrm[sl][sel] = nn[sel]

    def stem(self, pts, w0, w1, colour):
        img = Image.new('L', (self.n, self.n), 0)
        d = ImageDraw.Draw(img)
        for i in range(len(pts) - 1):
            w = w0 + (w1 - w0) * i / max(1, len(pts) - 2)
            d.line([tuple(pts[i]), tuple(pts[i + 1])], fill=255, width=max(1, int(w)))
            d.ellipse([pts[i][0] - w / 2, pts[i][1] - w / 2, pts[i][0] + w / 2, pts[i][1] + w / 2], fill=255)
        m = np.asarray(img, np.float32) / 255 > 0.5
        self.rgb[m] = colour
        self.a[m] = 1
        self.nrm[m] = (0, 0, 1)


def bezier(p0, p1, p2, n=24):
    t = np.linspace(0, 1, n)[:, None]
    return (1 - t) ** 2 * p0 + 2 * (1 - t) * t * p1 + t ** 2 * p2


def spray(cv, sp, rng, ox, oy, size, ang0, density=1.0):
    """Ein Zweig mit Blättern in der Leinwand ab (ox, oy) nach oben (ang0), Länge size Pixel."""
    L = LEAF[sp]
    n = cv.n
    ca, sa = math.cos(ang0), math.sin(ang0)
    tip = np.array([ox + sa * size, oy - ca * size])
    ctrl = np.array([ox + sa * size * 0.5 + rng.normal(0, size * 0.12), oy - ca * size * 0.5])
    pts = bezier(np.array([ox, oy]), ctrl, tip)
    twig = np.array([0.34, 0.27, 0.18]) * rng.uniform(0.8, 1.1)
    cv.stem(pts, size * 0.022 + 3, 3, twig)
    ls = L['size'] * CELL * SS * (size / (CELL * SS * 0.8))
    kind = L['kind']
    leaves = []          # (Ansatz, Winkel, Größe, Form)
    if kind == 'digit':  # Rosskastanie: gegenständige, langstielige, gefingerte Blätter
        for k, f in enumerate((0.35, 0.62, 0.9)):
            i = int(f * (len(pts) - 1)); p = pts[i]
            for side in (-1, 1):
                a = ang0 + side * rng.uniform(0.7, 1.1) + rng.normal(0, 0.1)
                st = ls * rng.uniform(0.5, 0.75)
                c = p + np.array([math.sin(a), -math.cos(a)]) * st
                cv.stem([p, c], 3, 2, twig * 1.15)
                nf = rng.choice([5, 7])
                for j in range(nf):
                    aa = a + (j - (nf - 1) / 2) * (2.4 / nf) + rng.normal(0, 0.06)
                    sc = ls * (1.0 - 0.45 * abs(j - (nf - 1) / 2) / ((nf - 1) / 2)) * rng.uniform(0.9, 1.1)
                    leaves.append((c, aa, sc, 'obovate'))
    elif kind == 'pinnate':  # Robinie: gefiederte Blätter mit 11-17 Fiedern
        for f in np.linspace(0.12, 0.95, 6):
            i = int(f * (len(pts) - 1)); p = pts[i]
            side = 1 if (i // 4) % 2 else -1
            a = ang0 + side * rng.uniform(0.5, 0.9)
            rl = ls * rng.uniform(4.5, 6.0)
            d = np.array([math.sin(a), -math.cos(a)])
            e = p + d * rl
            cv.stem([p, e], 2, 1, twig * 1.3)
            nfp = int(rng.integers(5, 9))
            for j in range(nfp):
                q = p + d * rl * (0.18 + 0.82 * j / nfp)
                for s2 in (-1, 1):
                    leaves.append((q, a + s2 * 1.25 + rng.normal(0, 0.12), ls * rng.uniform(0.85, 1.1), 'oval'))
            leaves.append((e, a, ls, 'oval'))
    else:
        cnt = {'palm': 6, 'heart': 10, 'maple': 4, 'delta': 10, 'lance': 26, 'oak': 11}[kind]
        cnt = max(2, int(cnt * density * 1.5))
        for j in range(cnt):
            f = 0.15 + 0.85 * (j + 0.5) / cnt
            if kind == 'oak':
                f = 0.65 + 0.35 * (j + 0.5) / cnt       # an der Triebspitze gehäuft
            i = min(len(pts) - 1, int(f * (len(pts) - 1))); p = pts[i]
            sides = (-1, 1) if L['opp'] else ((-1) ** j,)
            for side in sides:
                if kind == 'heart':   # Linde: zweizeilig, Blätter flach seitlich
                    a = ang0 + side * rng.uniform(1.0, 1.5)
                elif kind == 'lance':
                    a = ang0 + side * rng.uniform(0.25, 0.6)
                elif kind == 'oak':
                    a = ang0 + side * rng.uniform(0.2, 1.6) * (j / cnt + 0.3)
                else:
                    a = ang0 + side * rng.uniform(0.6, 1.2)
                petiole = {'palm': 0.3, 'maple': 0.3, 'delta': 0.3, 'heart': 0.15, 'lance': 0.04, 'oak': 0.05}[kind]
                st = ls * petiole * rng.uniform(0.7, 1.2)
                c = p + np.array([math.sin(a), -math.cos(a)]) * st
                if st > 3:
                    cv.stem([p, c], 2, 1.5, twig * 1.2)
                leaves.append((c, a + rng.normal(0, 0.2), ls * rng.uniform(0.75, 1.15), kind))
        if kind != 'lance':
            leaves.append((tip, ang0 + rng.normal(0, 0.2), ls * 0.75, kind))
    order = rng.permutation(len(leaves))
    for k in order:
        c, a, sc, shape = leaves[k]
        poly = profile_poly(shape, rng)
        cv.leaf(poly, c, a, sc, rng.uniform(0.55, 1.0), L['top'], L['under'], rng)


SW = 48   # Kantenlänge des Rindenfelds (Pixel) unten links in jeder Büschelzelle


def bark_colour(folder, sp):
    """Mittlere Farbe der (getönten) Rinde der Art, sonst ein Graubraun."""
    path = os.path.join(folder, 'rinde_%s.jpg' % sp.lower())
    if os.path.exists(path):
        return np.asarray(Image.open(path).convert('RGB').resize((32, 32)), np.float32).reshape(-1, 3).mean(0) / 255
    return np.array([0.33, 0.30, 0.27])


def fill_under(rgb, a):
    """Farbe der nächsten Blattpixel unter die durchsichtigen Pixel (für Mipmaps ohne dunkle Säume)."""
    m = a < 0.5
    if m.all():
        return rgb
    idx = ndi.distance_transform_edt(m, return_distances=False, return_indices=True)
    out = rgb[idx[0], idx[1]]
    # weit weg vom Blatt die Durchschnittsfarbe (die kleinsten Mipmaps)
    d = ndi.distance_transform_edt(m)
    avg = rgb[~m].mean(0)
    w = np.clip((d - 8) / 40, 0, 1)[..., None]
    return out * (1 - w) + avg * w


def draw_cell(sp, kind, seed, f):
    rng = np.random.default_rng(seed)
    n = CELL * SS
    cv = Canvas(n)
    if kind == 0:   # ein Zweig, unten in der Mitte angesetzt, füllt die Zelle
        spray(cv, sp, rng, n * 0.5, n * 0.97, n * 0.78 * f, rng.normal(0, 0.08))
    else:           # Büschel aus mehreren Zweigen, fächerförmig
        k = 9
        for j in range(k):
            a = (j - (k - 1) / 2) * 0.2 + rng.normal(0, 0.06)
            spray(cv, sp, rng, n * 0.5 + rng.normal(0, n * 0.03), n * 0.98, n * rng.uniform(0.5, 0.68) * f, a, density=1.0)
        spray(cv, sp, rng, n * 0.5, n * 0.98, n * 0.8 * f, rng.normal(0, 0.05))
    return cv


def make_cell(sp, kind, seed):
    # so klein, dass kein Blatt am Zellrand abgeschnitten wird (gerade Kanten im Bild)
    f = 1.0
    while True:
        cv = draw_cell(sp, kind, seed, f)
        b = 6 * SS
        border = np.concatenate([cv.a[:b].ravel(), cv.a[:, :b].ravel(), cv.a[:, -b:].ravel()])
        if border.mean() < 0.002 or f < 0.5:
            break
        f *= 0.92
    rgb = fill_under(cv.rgb, cv.a)
    # verkleinern (Überabtastung)
    def down(x):
        return x.reshape(CELL, SS, CELL, SS, *x.shape[2:]).mean((1, 3))
    a = down(cv.a)
    rgb = down(rgb)
    nrm = down(cv.nrm)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    return rgb, a, nrm


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    N = CELL * 4
    col = np.zeros((N, N, 4), np.uint8)
    nor = np.zeros((N, N, 3), np.uint8)
    for s, sp in enumerate(SPECIES):
        for kind in (0, 1):
            rgb, a, nrm = make_cell(sp, kind, 100 + s * 10 + kind)
            if kind == 1:
                # Rindenfeld für die Äste der fernen Stufen (LOD1/LOD2 zeichnen Holz und Laub mit einem Material)
                bc = bark_colour(out, sp)
                rgb[CELL - SW - 4:CELL - 4, 4:SW + 4] = bc
                a[CELL - SW - 4:CELL - 4, 4:SW + 4] = 1.0
                nrm[CELL - SW - 4:CELL - 4, 4:SW + 4] = (0, 0, 1)
            r, c = s // 2, (s % 2) * 2 + kind
            sl = (slice(r * CELL, (r + 1) * CELL), slice(c * CELL, (c + 1) * CELL))
            col[sl][..., :3] = np.clip(rgb * 255, 0, 255).astype(np.uint8)
            col[sl][..., 3] = np.clip(a * 255, 0, 255).astype(np.uint8)
            nor[sl] = np.clip((nrm * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8)
            print(sp, 'Zweig' if kind == 0 else 'Büschel', 'Deckung %.0f %%' % (a.mean() * 100))
    Image.fromarray(col).save(os.path.join(out, 'laub_arten.png'), optimize=True)
    Image.fromarray(nor).save(os.path.join(out, 'laub_arten_n.png'), optimize=True)
    # Vorschau auf Grau
    a = col[..., 3:4] / 255.0
    prev = (col[..., :3] * a + 150 * (1 - a)).astype(np.uint8)
    Image.fromarray(prev).resize((1024, 1024)).save(os.path.join(out, 'laub_arten_vorschau.jpg'), quality=88)


if __name__ == '__main__':
    main()
