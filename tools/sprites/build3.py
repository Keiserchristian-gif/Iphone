"""Rendert den Ritter in Ebenen (Körper, Helm, Federbusch, drei Waffen) für alle Bewegungen.
Schritt 1 (render): python3 build3.py render   -> PNGs in out/layers
Schritt 2 (pack):   python3 build3.py pack     -> fertige Bögen in assets + layers.json"""
import sys, json, math, subprocess, os
HERE = os.path.dirname(os.path.abspath(__file__))
LAY = os.path.join(HERE, 'out')
OUT = '/home/user/Iphone/prototype/assets'
dirs = [i * math.pi / 4 for i in range(8)]
rot = [1.5708, 0, 0]
RUN = 0.7333
ANIMS = {
    'run': ("knight_run", 224, [RUN * i / 8 for i in range(8)], dirs),
    'idle': ("knight_idle", 224, [0, 0.3, 0.6, 0.3], dirs),
    'atk': ("knight_atk", 256, [0.5, 0.57, 0.64, 0.7, 0.76, 0.82, 0.88, 0.96], dirs),
    'atk2': ("knight_atk2", 256, [0.9, 1.0, 1.1, 1.18, 1.26, 1.33, 1.4, 1.5], dirs),
    'slam': ("knight_slam", 256, [0.95, 1.08, 1.2, 1.3, 1.4, 1.5, 1.58, 1.7], dirs),
    'leap': ("knight_leap", 320, [1.62, 1.82, 2.02, 2.22, 2.42, 2.66], dirs),
    'spin': ("knight_spin", 256, [0.36 + i * 0.093 for i in range(10)], [math.pi / 2]),
}
LAYERS = {'B': {"mode": 0}, 'H': {"mode": 1}, 'P': {"mode": 2, "plume": True}, 'Wsword': {"mode": 2, "weapon": "sword"}, 'Waxe': {"mode": 2, "weapon": "axe", "heroAxe": True}, 'Wstaff': {"mode": 2, "weapon": "staff"}}

if sys.argv[1] == 'render':
    only = sys.argv[2:] or list(ANIMS)
    for an in only:
        glb, cell, times, ds = ANIMS[an]
        sets = []
        for ln, extra in LAYERS.items():
            s = {"out": "L_%s_%s.png" % (ln, an), "url": "/glb/%s.glb" % glb, "cell": cell, "times": times, "dirs": ds, "rot": rot, "autoFace": False}
            s.update(extra); sets.append(s)
        job = os.path.join(HERE, 'job_L_%s.json' % an)
        json.dump({"sets": sets}, open(job, 'w'))
        r = subprocess.run(['node', os.path.join(HERE, 'shoot.js'), job], capture_output=True, text=True)
        print(an, 'ok' if r.stdout.count('SET') == len(sets) else 'FEHLER ' + r.stdout[-300:] + r.stderr[-300:], flush=True)
    sys.exit()

import numpy as np
from PIL import Image, ImageFilter

def load(ln, an):
    return np.array(Image.open(os.path.join(LAY, 'L_%s_%s.png' % (ln, an))).convert('RGBA')).astype(np.float32) / 255

def hsv(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    rc = m & (mx == r); gc = m & (mx == g) & ~rc; bc = m & ~rc & ~gc
    h[rc] = ((g - b)[rc] / d[rc]) % 6; h[gc] = (b - r)[gc] / d[gc] + 2; h[bc] = (r - g)[bc] / d[bc] + 4
    return h * 60, np.where(mx > 1e-6, d / np.maximum(mx, 1e-6), 0), mx

def from_hsv(h, s, v):
    h = (h % 360) / 60; i = np.floor(h); f = h - i
    p = v * (1 - s); q = v * (1 - s * f); t = v * (1 - s * (1 - f))
    i = i.astype(int) % 6
    out = np.zeros(h.shape + (3,), np.float32)
    for k, (a, b, c) in enumerate([(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]):
        m = i == k; out[m, 0] = a[m]; out[m, 1] = b[m]; out[m, 2] = c[m]
    return out

# Aussehen je Stufe: (Tuch-Farbton, Tuch-Sättigung x, Tuch-Helligkeit x, Stahl-Ton)
TIERS = [
    ('n', 38, .35, 1.15, (.62, .48, .36)),
    ('0', 0, .06, .85, (.70, .70, .73)),
    ('1', 125, .9, .95, (1.0, 1.0, 1.0)),
    ('2', 215, .95, 1.05, (1.04, 1.1, 1.22)),
    ('3', 275, .9, 1.0, (.80, .72, .98)),
    ('4', 42, 1.0, 1.3, (1.32, 1.04, .52)),
    ('5', 0, 1.05, 1.05, (.40, .34, .38)),
]
PLUME = {'1': (.30, .80, .35), '2': (.24, .61, 1.0), '3': (.69, .42, .96), '4': (.95, .71, .20), '5': (.94, .27, .25)}

def recolor(img, tier, cloth=True):
    _, th, ts, tv, steel = tier
    rgb = img[..., :3]; h, s, v = hsv(rgb); out = rgb.copy()
    st = s < .34
    out[st] = np.clip(rgb[st] * np.array(steel, np.float32), 0, 1)
    if cloth:
        tab = (s > .42) & ((h < 18) | (h > 338)) & (v > .06)
        nh = np.full_like(h, th); ns = np.clip(s * ts, 0, 1); nv = np.clip(v * tv, 0, 1)
        rec = from_hsv(nh, ns, nv); out[tab] = rec[tab]
    return np.concatenate([out, img[..., 3:]], -1)

def outline(img, strength=.72, size=5):
    im = Image.fromarray((img * 255).clip(0, 255).astype(np.uint8), 'RGBA')
    grown = im.getchannel('A').filter(ImageFilter.MaxFilter(size))
    edge = Image.new('RGBA', im.size, (26, 18, 10, 0)); edge.putalpha(grown.point(lambda v: int(v * strength)))
    edge.alpha_composite(im); return edge

def over(top, bottom):
    a = top[..., 3:]; out = top[..., :3] * a + bottom[..., :3] * bottom[..., 3:] * (1 - a)
    oa = a + bottom[..., 3:] * (1 - a)
    return np.concatenate([np.where(oa > 1e-6, out / np.maximum(oa, 1e-6), 0), oa], -1)

def boxes(alpha, cell):
    rows, cols = alpha.shape[0] // cell, alpha.shape[1] // cell; res = []
    for r in range(rows):
        for c in range(cols):
            a = alpha[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] > .04
            ys, xs = np.where(a)
            res.append(None if len(xs) == 0 else (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    return rows, cols, res

def pack(img, cell, small, bx, rows, cols):
    """Schneidet jede Zelle auf ein kleines Feld um ihren Inhalt; liefert Bogen und Versatz je Bild."""
    sheet = np.zeros((rows * small, cols * small, 4), np.float32); offs = []
    for i, b in enumerate(bx):
        r, c = divmod(i, cols)
        if b is None: offs.append([0, 0]); continue
        cx, cy = (b[0] + b[2]) // 2, (b[1] + b[3]) // 2
        ox = int(min(max(cx - small // 2, 0), cell - small)); oy = int(min(max(cy - small // 2, 0), cell - small))
        sheet[r * small:(r + 1) * small, c * small:(c + 1) * small] = img[r * cell + oy:r * cell + oy + small, c * cell + ox:c * cell + ox + small]
        offs.append([ox, oy])
    return sheet, offs

def save(arr_or_img, name, q=88):
    im = arr_or_img if isinstance(arr_or_img, Image.Image) else Image.fromarray((arr_or_img * 255).clip(0, 255).astype(np.uint8), 'RGBA')
    p = os.path.join(OUT, name + '.webp'); im.save(p, quality=q, method=6); return os.path.getsize(p) // 1024

meta = {'an': {}, 'hc': 0, 'wc': {}, 'off': {}}
# Feldgrößen über alle Bewegungen bestimmen
HC = 0; WC = {'sword': 0, 'axe': 0, 'staff': 0}
info = {}
for an, (glb, cell, times, ds) in ANIMS.items():
    H = load('H', an); P = load('P', an)
    hp = np.maximum(H[..., 3], P[..., 3]); rows, cols, bx = boxes(hp, cell)
    for b in bx:
        if b: HC = max(HC, b[2] - b[0], b[3] - b[1])
    info[an] = (rows, cols, bx)
    for wt in WC:
        W = load('W' + wt, an); _, _, wb = boxes(W[..., 3], cell)
        for b in wb:
            if b: WC[wt] = max(WC[wt], b[2] - b[0], b[3] - b[1])
HC = int(min(96, (HC + 6 + 7) // 8 * 8)); WC = {k: int(min(176, (v + 8 + 7) // 8 * 8)) for k, v in WC.items()}
meta['hc'] = HC; meta['wc'] = WC
print('Helmfeld', HC, 'Waffenfelder', WC, flush=True)
total = 0
for an, (glb, cell, times, ds) in ANIMS.items():
    rows, cols, bx = info[an]
    meta['an'][an] = [cols, cell, cell // 2 + 46] + ([1] if rows == 1 else [])
    B = load('B', an)
    for t in TIERS:
        total += save(outline(recolor(B, t)), 'hb%s_%s' % (t[0], an))
    H = load('H', an); P = load('P', an)
    parts = []
    for t in TIERS:
        hd = recolor(H, t, cloth=False)
        if t[0] in PLUME:
            pl = P.copy(); lum = P[..., :3].mean(-1, keepdims=True); pl[..., :3] = np.clip(lum * 1.15 * np.array(PLUME[t[0]], np.float32), 0, 1); hd = over(pl, hd)
        sh, offs = pack(hd, cell, HC, bx, rows, cols); parts.append(sh)
    meta['off']['hh_' + an] = offs
    total += save(np.concatenate(parts, 0), 'hh_' + an, 90)
    for wt in WC:
        W = load('W' + wt, an); _, _, wb = boxes(W[..., 3], cell)
        sh, offs = pack(W, cell, WC[wt], wb, rows, cols)
        meta['off']['hw_%s_%s' % (wt, an)] = offs
        total += save(outline(sh, .6, 3), 'hw_%s_%s' % (wt, an), 90)
    print(an, 'fertig', flush=True)
json.dump(meta, open(os.path.join(HERE, 'layers.json'), 'w'), separators=(',', ':'))
print('gesamt', total, 'KB, meta', os.path.getsize(os.path.join(HERE, 'layers.json')) // 1024, 'KB')
