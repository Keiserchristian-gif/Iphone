"""Scharfe Heldenbilder für die Heldenauswahl: Ruhehaltung in doppelter Auflösung (300 Bildpunkte je Meter),
acht Blickrichtungen, vier Bilder (das Spiel spielt sie vor und zurück). Für jede Ausrüstungsstufe ein eigener Bogen.

1. Rendern (Blender, etwa 50 Minuten auf vier Kernen):
   blender -b -P brender.py -- job_sel.json     (Sätze S_<klasse>_idle und S_K_B/H/P_idle, Zelle 960, ppm 300)
2. Packen:  python3 selhd.py <ordner mit den gerenderten Sätzen>
   -> prototype/assets/sel_<vorsilbe><stufe>.webp, sel_hh.webp (Krieger-Helme, alle Stufen untereinander)
   -> trägt die Lagedaten zwischen /*SELHD*/ ... /*SELHD*/ in prototype/spieltest.html ein
Die Bögen haben rechteckige Felder (Breite x Höhe der größten Figur), das spart gut ein Drittel Speicher."""
import sys, os, json, math
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = sys.argv[1]
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', 'prototype'))
OUT = os.path.join(ROOT, 'assets')
CLASSES = json.load(open(os.path.join(HERE, 'classes.json')))
PPM = 300; CELL = 960; AY = round(0.9 * math.cos(math.radians(50)) * PPM, 1)

TIERS = [('n', 38, .35, 1.15, (.62, .48, .36)), ('0', 0, .06, .85, (.70, .70, .73)), ('1', 125, .9, .95, (1.0, 1.0, 1.0)), ('2', 215, .95, 1.05, (1.04, 1.1, 1.22)), ('3', 275, .9, 1.0, (.80, .72, .98)), ('4', 42, 1.0, 1.3, (1.32, 1.04, .52)), ('5', 0, 1.05, 1.05, (.40, .34, .38))]
PLUME = {'1': (.30, .80, .35), '2': (.24, .61, 1.0), '3': (.69, .42, .96), '4': (.95, .71, .20), '5': (.94, .27, .25)}
STEEL_S = .34

def hsv(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
    h = np.zeros_like(mx); m = d > 1e-6
    rc = m & (mx == r); gc = m & (mx == g) & ~rc; bc = m & ~rc & ~gc
    h[rc] = ((g - b)[rc] / d[rc]) % 6; h[gc] = (b - r)[gc] / d[gc] + 2; h[bc] = (r - g)[bc] / d[bc] + 4
    return h * 60, np.where(mx > 1e-6, d / np.maximum(mx, 1e-6), 0), mx

def from_hsv(h, s, v):
    h = (h % 360) / 60; i = np.floor(h); f = h - i
    p = v * (1 - s); q = v * (1 - s * f); t = v * (1 - s * (1 - f)); i = i.astype(int) % 6
    out = np.zeros(h.shape + (3,), np.float32)
    for k, (a, b, c) in enumerate([(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)]):
        m = i == k; out[m, 0] = a[m]; out[m, 1] = b[m]; out[m, 2] = c[m]
    return out

def recolor(img, tier, cloth=True, hue=(338, 18), smin=.42, steel_s=None):
    _, th, ts, tv, steel = tier
    rgb = img[..., :3]; h, s, v = hsv(rgb); out = rgb.copy()
    st = s < (STEEL_S if steel_s is None else steel_s); out[st] = np.clip(rgb[st] * np.array(steel, np.float32), 0, 1)
    if cloth:
        inh = ((h >= hue[0]) | (h <= hue[1])) if hue[0] > hue[1] else ((h >= hue[0]) & (h <= hue[1]))
        tab = (s > smin) & inh & (v > .06)
        rec = from_hsv(np.full_like(h, th), np.clip(s * ts, 0, 1), np.clip(v * tv, 0, 1)); out[tab] = rec[tab]
    return np.concatenate([out, img[..., 3:]], -1)

def dye(img, tier, D):
    name, th, ts, tv, _ = tier
    rgb = img[..., :3]; h, s, v = hsv(rgb); lo, hi = D.get('hue', (8, 55))
    tab = (h >= lo) & (h <= hi) & (s >= D.get('smin', .12)) & (v < D.get('vmax', .5)) & (v > .03)
    hh, ss = (D['n'][0], D['n'][1]) if name == 'n' else (th, min(.8, ts * D.get('sat', .62)))
    rec = from_hsv(np.full_like(h, hh), np.full_like(s, ss) * np.clip(.6 + s, 0, 1.2), np.clip(v * D.get('gain', 1.8) * (1 if name == 'n' else tv), 0, 1))
    out = np.clip(rgb * D.get('rest', 1.25), 0, 1); skin = v >= D.get('vmax', .5); out[skin] = rgb[skin]; out[tab] = rec[tab]
    return np.concatenate([out, img[..., 3:]], -1)

def finish(img, outl=True):
    im = Image.fromarray((img * 255).clip(0, 255).astype(np.uint8), 'RGBA')
    im = im.filter(ImageFilter.UnsharpMask(radius=1.6, percent=45, threshold=2))
    if not outl: return im
    grown = im.getchannel('A').filter(ImageFilter.MaxFilter(7))
    edge = Image.new('RGBA', im.size, (24, 16, 10, 0)); edge.putalpha(grown.point(lambda v: int(v * .7)))
    edge.alpha_composite(im); return edge

def over(top, bottom):
    a = top[..., 3:]; out = top[..., :3] * a + bottom[..., :3] * bottom[..., 3:] * (1 - a); oa = a + bottom[..., 3:] * (1 - a)
    return np.concatenate([np.where(oa > 1e-6, out / np.maximum(oa, 1e-6), 0), oa], -1)

def load(name):
    d = os.path.join(SRC, name); info = json.load(open(os.path.join(d, 'set.json'))); cell = info['cell']
    img = np.zeros((info['rows'] * cell, info['cols'] * cell, 4), np.float32)
    for r in range(info['rows']):
        for c in range(info['cols']):
            img[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] = np.asarray(Image.open(os.path.join(d, 'r%d_c%d.png' % (r, c))).convert('RGBA'), np.float32) / 255
    return img, info['rows'], info['cols']

def boxes(alpha, rows, cols, pad):
    res = []
    for r in range(rows):
        for c in range(cols):
            ys, xs = np.where(alpha[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL] > .04)
            res.append(None if len(xs) == 0 else (max(0, xs.min() - pad), max(0, ys.min() - pad), min(CELL, xs.max() + 1 + pad), min(CELL, ys.max() + 1 + pad)))
    cw = max(b[2] - b[0] for b in res if b); ch = max(b[3] - b[1] for b in res if b)
    return res, (cw + 7) // 8 * 8, (ch + 7) // 8 * 8

def pack(img, bx, rows, cols, cw, ch):
    sheet = np.zeros((rows * ch, cols * cw, 4), np.float32); offs = []
    for i, b in enumerate(bx):
        r, c = divmod(i, cols)
        if b is None: offs.append([0, 0]); continue
        cx, cy = (b[0] + b[2]) // 2, (b[1] + b[3]) // 2
        ox = int(min(max(cx - cw // 2, 0), CELL - cw)); oy = int(min(max(cy - ch // 2, 0), CELL - ch))
        sheet[r * ch:(r + 1) * ch, c * cw:(c + 1) * cw] = img[r * CELL + oy:r * CELL + oy + ch, c * CELL + ox:c * CELL + ox + cw]
        offs.append([ox, oy])
    return sheet, offs

def save(im, name, q=86):
    p = os.path.join(OUT, name + '.webp'); im.save(p, quality=q, method=5); return os.path.getsize(p) // 1024

meta = {}; total = 0
for cn, C in CLASSES.items():
    name = 'S_%s_idle' % cn
    if not os.path.exists(os.path.join(SRC, name, 'r0_c0.png')): print('fehlt', name); continue
    B, rows, cols = load(name); bx, cw, ch = boxes(B[..., 3], rows, cols, 8)
    sh, offs = pack(B, bx, rows, cols, cw, ch)
    for t in TIERS:
        im = dye(sh, t, C['dye']) if 'dye' in C else recolor(sh, t, cloth=not (t[0] == 'n' and C.get('keepn')), hue=tuple(C.get('hue', (338, 18))), smin=C.get('smin', .42), steel_s=C.get('steel_s'))
        total += save(finish(im), 'sel_c_%s%s' % (cn, t[0]))
    meta[cn] = {'cols': cols, 'rows': rows, 'cw': cw, 'ch': ch, 'off': offs}
    print('klasse', cn, cw, ch, flush=True)
if os.path.exists(os.path.join(SRC, 'S_K_B_idle', 'r0_c0.png')):
    B, rows, cols = load('S_K_B_idle'); bx, cw, ch = boxes(B[..., 3], rows, cols, 8)
    sh, offs = pack(B, bx, rows, cols, cw, ch)
    for t in TIERS: total += save(finish(recolor(sh, t)), 'sel_hb%s' % t[0])
    Hh, _, _ = load('S_K_H_idle'); P, _, _ = load('S_K_P_idle')
    hbx, hcw, hch = boxes(np.maximum(Hh[..., 3], P[..., 3]), rows, cols, 2); parts = []
    for t in TIERS:
        hd = recolor(Hh, t, cloth=False)
        if t[0] in PLUME:
            pl = P.copy(); lum = P[..., :3].mean(-1, keepdims=True); pl[..., :3] = np.clip(lum * 1.15 * np.array(PLUME[t[0]], np.float32), 0, 1); hd = over(pl, hd)
        hs, hoffs = pack(hd, hbx, rows, cols, hcw, hch); parts.append(hs)
    total += save(finish(np.concatenate(parts, 0), False), 'sel_hh')
    meta['ritter'] = {'cols': cols, 'rows': rows, 'cw': cw, 'ch': ch, 'off': offs, 'hcw': hcw, 'hch': hch, 'hoff': hoffs}
    print('krieger', cw, ch, 'helm', hcw, hch, flush=True)
for m in meta.values(): m.update({'ppm': PPM, 'cell': CELL, 'ay': AY})
p = os.path.join(ROOT, 'spieltest.html'); s = open(p, encoding='utf-8').read(); a = s.index('/*SELHD*/'); b = s.index('/*SELHD*/', a + 1)
s = s[:a] + '/*SELHD*/' + json.dumps(meta, separators=(',', ':'), default=int) + s[b:]
open(p, 'w', encoding='utf-8').write(s)
print('gesamt', total, 'KB')
