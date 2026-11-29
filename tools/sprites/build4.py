"""Figuren in hoher Auflösung, auf ihren Inhalt zugeschnitten, Waffen als Lage-Daten statt als Bild.
python3 build4.py render [hero|skel]   -> Rohbilder in out/
python3 build4.py pack                 -> fertige Bögen in assets + layers.json"""
import sys, json, math, subprocess, os
HERE = os.path.dirname(os.path.abspath(__file__))
LAY = os.path.join(HERE, 'out')
OUT = '/home/user/Iphone/prototype/assets'
PPM = 120
dirs = [i * math.pi / 4 for i in range(8)]
rot = [1.5708, 0, 0]
RUN = 0.7333
lin = lambda a, b, n: [round(a + (b - a) * i / (n - 1), 4) for i in range(n)]
HERO = {
    'run': ("knight_run", 384, [RUN * i / 10 for i in range(10)], dirs),
    'idle': ("knight_idle", 384, [0, 0.3, 0.6, 0.3], dirs),
    'atk': ("knight_atk", 384, lin(0.5, 0.96, 10), dirs),
    'atk2': ("knight_atk2", 384, lin(0.9, 1.5, 10), dirs),
    'slam': ("knight_slam", 384, lin(0.95, 1.7, 10), dirs),
    'leap': ("knight_leap", 480, lin(1.62, 2.5, 6) + [2.66], dirs),
    'spin': ("knight_spin", 384, [round(0.36 + i * 0.0775, 4) for i in range(12)], [math.pi / 2]),
}
SKEL = {
    'run': ("skel_run", 384, [RUN * i / 10 for i in range(10)], dirs),
    'idle': ("skel_idle", 384, [0, 0.3, 0.6, 0.3], dirs),
    'atk': ("skel_atk", 384, lin(0.5, 0.96, 10), dirs),
    'die': ("skel_die", 448, [1.45, 1.7, 1.9, 2.06, 2.25, 2.5], dirs),
}
HLAY = {'B': {"mode": 0, "track": True}, 'H': {"mode": 1}, 'P': {"mode": 2, "plume": True}}

def run_sets(tag, sets):
    job = os.path.join(HERE, 'job_%s.json' % tag)
    json.dump({"sets": sets}, open(job, 'w'))
    r = subprocess.run(['node', os.path.join(HERE, 'shoot.js'), job], capture_output=True, text=True)
    print(tag, 'ok' if r.stdout.count('SET') == len(sets) else 'FEHLER ' + r.stdout[-300:] + r.stderr[-300:], flush=True)

if sys.argv[1] == 'render':
    what = sys.argv[2:] or ['hero', 'skel']
    if 'hero' in what:
        for an, (glb, cell, times, ds) in HERO.items():
            sets = []
            for ln, extra in HLAY.items():
                s = {"out": "K_%s_%s.png" % (ln, an), "url": "/glb/%s.glb" % glb, "cell": cell, "ppm": PPM, "times": times, "dirs": ds, "rot": rot, "autoFace": False}
                s.update(extra); sets.append(s)
            run_sets('K_' + an, sets)
    if 'skel' in what:
        for an, (glb, cell, times, ds) in SKEL.items():
            run_sets('S_' + an, [{"out": "S_B_%s.png" % an, "url": "/glb/%s.glb" % glb, "cell": cell, "ppm": PPM, "times": times, "dirs": ds, "rot": rot, "autoFace": False, "mode": 0, "track": True}])
    sys.exit()

import numpy as np
from PIL import Image, ImageFilter
sys.path.insert(0, HERE)

def load(name):
    return np.array(Image.open(os.path.join(LAY, name + '.png')).convert('RGBA')).astype(np.float32) / 255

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

TIERS = [('n', 38, .35, 1.15, (.62, .48, .36)), ('0', 0, .06, .85, (.70, .70, .73)), ('1', 125, .9, .95, (1.0, 1.0, 1.0)), ('2', 215, .95, 1.05, (1.04, 1.1, 1.22)), ('3', 275, .9, 1.0, (.80, .72, .98)), ('4', 42, 1.0, 1.3, (1.32, 1.04, .52)), ('5', 0, 1.05, 1.05, (.40, .34, .38))]
PLUME = {'1': (.30, .80, .35), '2': (.24, .61, 1.0), '3': (.69, .42, .96), '4': (.95, .71, .20), '5': (.94, .27, .25)}

def recolor(img, tier, cloth=True):
    _, th, ts, tv, steel = tier
    rgb = img[..., :3]; h, s, v = hsv(rgb); out = rgb.copy()
    st = s < .34; out[st] = np.clip(rgb[st] * np.array(steel, np.float32), 0, 1)
    if cloth:
        tab = (s > .42) & ((h < 18) | (h > 338)) & (v > .06)
        rec = from_hsv(np.full_like(h, th), np.clip(s * ts, 0, 1), np.clip(v * tv, 0, 1)); out[tab] = rec[tab]
    return np.concatenate([out, img[..., 3:]], -1)

def finish(img, outl=True):
    im = Image.fromarray((img * 255).clip(0, 255).astype(np.uint8), 'RGBA')
    im = im.filter(ImageFilter.UnsharpMask(radius=1.2, percent=55, threshold=2))
    if not outl: return im
    grown = im.getchannel('A').filter(ImageFilter.MaxFilter(5))
    edge = Image.new('RGBA', im.size, (24, 16, 10, 0)); edge.putalpha(grown.point(lambda v: int(v * .7)))
    edge.alpha_composite(im); return edge

def over(top, bottom):
    a = top[..., 3:]; out = top[..., :3] * a + bottom[..., :3] * bottom[..., 3:] * (1 - a); oa = a + bottom[..., 3:] * (1 - a)
    return np.concatenate([np.where(oa > 1e-6, out / np.maximum(oa, 1e-6), 0), oa], -1)

def boxes(alpha, cell, pad=0):
    rows, cols = alpha.shape[0] // cell, alpha.shape[1] // cell; res = []
    for r in range(rows):
        for c in range(cols):
            ys, xs = np.where(alpha[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] > .04)
            res.append(None if len(xs) == 0 else (max(0, xs.min() - pad), max(0, ys.min() - pad), min(cell, xs.max() + 1 + pad), min(cell, ys.max() + 1 + pad)))
    return rows, cols, res

def small_for(bx, lim):
    m = 8
    for b in bx:
        if b: m = max(m, b[2] - b[0], b[3] - b[1])
    return int(min(lim, (m + 7) // 8 * 8))

def pack(img, cell, small, bx, rows, cols):
    sheet = np.zeros((rows * small, cols * small, 4), np.float32); offs = []
    for i, b in enumerate(bx):
        r, c = divmod(i, cols)
        if b is None: offs.append([0, 0]); continue
        cx, cy = (b[0] + b[2]) // 2, (b[1] + b[3]) // 2
        ox = int(min(max(cx - small // 2, 0), cell - small)); oy = int(min(max(cy - small // 2, 0), cell - small))
        sheet[r * small:(r + 1) * small, c * small:(c + 1) * small] = img[r * cell + oy:r * cell + oy + small, c * cell + ox:c * cell + ox + small]
        offs.append([ox, oy])
    return sheet, offs

def save(im, name, q=90):
    p = os.path.join(OUT, name + '.webp'); im.save(p, quality=q, method=6); return os.path.getsize(p) // 1024

def track(name):
    return json.load(open(os.path.join(LAY, name + '.track.json')))

AY = round(0.9 * math.cos(math.radians(50)) * PPM, 1)   # Fußpunkt unter der Zellmitte
meta = {'ppm': PPM, 'ay': AY, 'an': {}, 'san': {}, 'hc': 0, 'off': {}, 'trk': {}}
total = 0; mp = 0
# Helmfeld
HC = 8
hinfo = {}
for an, (glb, cell, times, ds) in HERO.items():
    H = load('K_H_' + an); P = load('K_P_' + an)
    rows, cols, bx = boxes(np.maximum(H[..., 3], P[..., 3]), cell, 1)
    hinfo[an] = (H, P, bx); HC = max(HC, small_for(bx, 128))
meta['hc'] = HC
for an, (glb, cell, times, ds) in HERO.items():
    B = load('K_B_' + an)
    rows, cols, bx = boxes(B[..., 3], cell, 4)
    bc = small_for(bx, cell)
    meta['an'][an] = [cols, rows, cell, bc]
    sh, offs = pack(B, cell, bc, bx, rows, cols); meta['off']['hb_' + an] = offs
    for t in TIERS: total += save(finish(recolor(sh, t)), 'hb%s_%s' % (t[0], an))
    mp += sh.shape[0] * sh.shape[1] / 1e6
    H, P, hbx = hinfo[an]; parts = []
    for t in TIERS:
        hd = recolor(H, t, cloth=False)
        if t[0] in PLUME:
            pl = P.copy(); lum = P[..., :3].mean(-1, keepdims=True); pl[..., :3] = np.clip(lum * 1.15 * np.array(PLUME[t[0]], np.float32), 0, 1); hd = over(pl, hd)
        hs, hoffs = pack(hd, cell, HC, hbx, rows, cols); parts.append(hs)
    meta['off']['hh_' + an] = hoffs
    total += save(finish(np.concatenate(parts, 0), False), 'hh_' + an)
    meta['trk'][an] = track('K_B_' + an)
    print('held', an, 'zelle', bc, flush=True)
smp = 0
for an, (glb, cell, times, ds) in SKEL.items():
    B = load('S_B_' + an)
    rows, cols, bx = boxes(B[..., 3], cell, 4); bc = small_for(bx, cell)
    meta['san'][an] = [cols, rows, cell, bc]
    sh, offs = pack(B, cell, bc, bx, rows, cols); meta['off']['sb_' + an] = offs
    total += save(finish(sh), 'sb_' + an); smp += sh.shape[0] * sh.shape[1] / 1e6
    meta['trk']['s_' + an] = track('S_B_' + an)
    print('skelett', an, 'zelle', bc, flush=True)
json.dump(meta, open(os.path.join(HERE, 'layers.json'), 'w'), separators=(',', ':'))
print('helmfeld', HC, 'gesamt', total, 'KB; Held', round(mp, 1), 'MP je Satz, Skelett', round(smp, 1), 'MP; meta', os.path.getsize(os.path.join(HERE, 'layers.json')) // 1024, 'KB')
