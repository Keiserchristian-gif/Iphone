"""Packt die gerenderten Rüstungsteile zu Bögen: je Teil, Form, Seltenheit und Bewegung ein Bild.
python3 pack.py [ziel] [klasse]   -> <ziel>/pz_<vorsilbe><teil>_<form>_<seite><stufe>_<bewegung>.webp und pz.json (bzw. pz_<klasse>.json)
Krieger: Stahl wird eingefärbt, Gold bleibt. Andere Klassen (Leder, Holz, Stoff): alles außer Gold bekommt die Farbe der Seltenheit."""
import json, os, sys, numpy as np
from PIL import Image, ImageFilter
OUT = sys.argv[1] if len(sys.argv) > 1 else 'pk'
CLS = sys.argv[2] if len(sys.argv) > 2 else 'ritter'
PRE = {'ritter': '', 'jaeger': 'j_', 'magier': 'm_', 'schurke': 'r_', 'daemon': 'd_'}[CLS]
SRC = 'out' if CLS == 'ritter' else 'out_' + CLS
os.makedirs(OUT, exist_ok=True)
ANIMS = [a for a in ['run', 'idle', 'atk', 'atk2', 'slam', 'leap', 'spin', 'roll', 'hit', 'die', 'cast', 'block'] if os.path.exists(f'{SRC}/{a}.json')]
PIECES = os.environ.get('PIECES', 'helm,sh,leg,boot').split(',')
ANIMS = os.environ['ANIMS'].split(',') if os.environ.get('ANIMS') else ANIMS
SRC = os.environ.get('SRC', SRC)

def load(d, info):
    cell = info['cell']; img = np.zeros((info['rows'] * cell, info['cols'] * cell, 4), np.float32)
    for r in range(info['rows']):
        for c in range(info['cols']):
            img[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] = np.asarray(Image.open(f'{d}/r{r}_c{c}.png').convert('RGBA'), np.float32) / 255
    return img

def hsv(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]; mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
    h = np.zeros_like(mx); m = d > 1e-6; rc = m & (mx == r); gc = m & (mx == g) & ~rc; bc = m & ~rc & ~gc
    h[rc] = ((g - b)[rc] / d[rc]) % 6; h[gc] = (b - r)[gc] / d[gc] + 2; h[bc] = (r - g)[bc] / d[bc] + 4
    return h * 60, np.where(mx > 1e-6, d / np.maximum(mx, 1e-6), 0), mx

def from_hsv(h, s, v):
    h = (h % 360) / 60; i = np.floor(h); f = h - i; p = v * (1 - s); q = v * (1 - s * f); t = v * (1 - s * (1 - f)); i = i.astype(int) % 6
    out = np.zeros(h.shape + (3,), np.float32)
    for k, (a, b, c) in enumerate([(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]):
        m = i == k; out[m, 0] = a[m]; out[m, 1] = b[m]; out[m, 2] = c[m]
    return out

# Seltenheit: (Farbton, Sättigung Metall, Helligkeit Metall, Gold behalten)
TIER = {0: None, 1: (125, .42, 1.0), 2: (212, .48, 1.05), 3: (278, .45, 1.0), 4: (43, .62, 1.18), 5: (356, .62, .52), 6: (172, .62, 1.12)}   # 6 = Set-Teil: leuchtendes Türkis
def recolor_soft(img, r):
    th, ts, tv = TIER[r]; rgb = img[..., :3]; h, s, v = hsv(rgb); out = rgb.copy()
    gold = (h >= 28) & (h <= 62) & (s > .35) & (v > .42); rest = ~gold
    tone = from_hsv(np.full_like(h, th), np.clip(.25 + .5 * ts + .2 * s, 0, .85), np.clip(v * (.85 + .25 * tv) + .03, 0, 1))
    out[rest] = out[rest] * .35 + tone[rest] * .65
    if r == 5:
        g2 = from_hsv(np.full_like(h, 8), np.full_like(s, .9), np.clip(v * 1.15 + .1, 0, 1)); out[gold] = g2[gold]
        d2 = from_hsv(np.full_like(h, 352), np.full_like(s, .7), v * .62); out[rest] = d2[rest]
    return np.concatenate([out, img[..., 3:]], -1)

def recolor(img, r):
    if TIER[r] is None: return img
    if CLS != 'ritter': return recolor_soft(img, r)
    th, ts, tv = TIER[r]; rgb = img[..., :3]; h, s, v = hsv(rgb); out = rgb.copy()
    gold = (h >= 28) & (h <= 62) & (s > .35) & (v > .42)
    leather = (h >= 5) & (h <= 45) & (s > .3) & (v <= .42)
    steel = ~gold & ~leather
    col = from_hsv(np.full_like(h, th), np.clip(ts * (.55 + .6 * (1 - s)), 0, 1), np.clip(v * tv, 0, 1))
    out[steel] = col[steel]
    if r == 5:   # Mythisch: Gold wird glühendes Rot
        g2 = from_hsv(np.full_like(h, 8), np.full_like(s, .9), np.clip(v * 1.15 + .1, 0, 1)); out[gold] = g2[gold]
        l2 = from_hsv(np.full_like(h, 350), np.full_like(s, .5), v * .7); out[leather] = l2[leather]
    elif r in (1, 2, 3, 6):   # Leder bekommt einen Hauch der Farbe
        l2 = from_hsv(np.full_like(h, th), np.full_like(s, .35), v); out[leather] = (out[leather] * .6 + l2[leather] * .4)
    return np.concatenate([out, img[..., 3:]], -1)

def boxes(alpha, cell, pad=2):
    rows, cols = alpha.shape[0] // cell, alpha.shape[1] // cell; res = []
    for r in range(rows):
        for c in range(cols):
            ys, xs = np.where(alpha[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] > .04)
            res.append(None if len(xs) == 0 else (max(0, xs.min() - pad), max(0, ys.min() - pad), min(cell, xs.max() + 1 + pad), min(cell, ys.max() + 1 + pad)))
    return rows, cols, res

def finish(img):
    im = Image.fromarray((img * 255).clip(0, 255).astype(np.uint8), 'RGBA')
    im = im.filter(ImageFilter.UnsharpMask(radius=1.4, percent=50, threshold=2))
    grown = im.getchannel('A').filter(ImageFilter.MaxFilter(3))
    edge = Image.new('RGBA', im.size, (24, 16, 10, 0)); edge.putalpha(grown.point(lambda v: int(v * .6)))
    edge.alpha_composite(im); return edge

meta = {}; total = 0
KEYS = []
for p in PIECES:
    for f, tiers in (('s', (0, 1, 2)), ('p', (3, 4, 5, 6))):
        KEYS += [(PRE + p + '_' + f, tiers)] if p == 'helm' else [(PRE + p + '_' + f + '_0', tiers), (PRE + p + '_' + f + '_1', tiers)]
for key, tiers in KEYS:
        meta[key] = {}
        for an in ANIMS:
            info = json.load(open(f'{SRC}/{an}.json')); cell = info['cell']; img = load(f'{SRC}/{key[len(PRE):]}/{an}', info)
            rows, cols, bx = boxes(img[..., 3], cell)
            w = max([b[2] - b[0] for b in bx if b] + [8]); h = max([b[3] - b[1] for b in bx if b] + [8])
            w = (w + 3) // 4 * 4; h = (h + 3) // 4 * 4
            parts = []; offs = []
            for i, b in enumerate(bx):
                if b is None: offs.append([0, 0]); continue
                cx, cy = (b[0] + b[2]) // 2, (b[1] + b[3]) // 2
                offs.append([int(min(max(cx - w // 2, 0), cell - w)), int(min(max(cy - h // 2, 0), cell - h))])
            sheet = np.zeros((rows * h, cols * w, 4), np.float32)
            for i, b in enumerate(bx):
                if b is None: continue
                r, c = divmod(i, cols); ox, oy = offs[i]
                sheet[r * h:(r + 1) * h, c * w:(c + 1) * w] = img[r * cell + oy:r * cell + oy + h, c * cell + ox:c * cell + ox + w]
            for t in tiers:
                if os.environ.get('ONLY_T') and str(t) not in os.environ['ONLY_T'].split(','): continue
                fn = f'{OUT}/pz_{key}{t}_{an}.webp'; finish(recolor(sheet, t)).save(fn, quality=84, method=5); total += os.path.getsize(fn)
            meta[key][an] = [int(w), int(h), [[int(a), int(b)] for a, b in offs]]
        print(key, 'ok', flush=True)
json.dump(meta, open(f'{OUT}/pz.json' if CLS == 'ritter' else f'{OUT}/pz_{CLS}.json', 'w'), separators=(',', ':'))
print('gesamt', total // 1024, 'KB')
