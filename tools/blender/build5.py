"""Figuren mit Blender rendern und zu Sprite-Bögen packen.
python3 build5.py render hero|<gegner> ...   -> Einzelbilder in <work>/out (ruft Blender auf)
python3 build5.py pack [hero] [<gegner> ...] -> Bögen in prototype/assets und layers.json
Umgebung: BLENDER (Pfad zum Programm), WORK (Arbeitsordner mit glb/ und out/)"""
import sys, json, math, subprocess, os
HERE = os.path.dirname(os.path.abspath(__file__))
WORK = os.environ.get('WORK', HERE)
BLENDER = os.environ.get('BLENDER', 'blender')
OUT = '/home/user/Iphone/prototype/assets'
ROT = [1.5708, 0, 0]
RUN = 0.7333
D8 = [i * math.pi / 4 for i in range(8)]
D5 = [D8[i] for i in (0, 1, 2, 6, 7)]          # Gegner: fünf Richtungen, die übrigen drei entstehen durch Spiegeln
lin = lambda a, b, n: [round(a + (b - a) * i / (n - 1), 4) for i in range(n)]
cyc = lambda d, n: [round(d * i / n, 4) for i in range(n)]

HPPM = 150
HERO = {   # Name: (Bewegungsdatei, Zelle, Zeiten, Richtungen)
    'run': ('knight_run', 480, cyc(RUN, 12), D8),
    'idle': ('knight_idle', 480, [0, .2, .4, .6, .4, .2], D8),
    'atk': ('knight_atk', 480, lin(0.5, 0.96, 12), D8),
    'atk2': ('knight_atk2', 480, lin(0.9, 1.5, 12), D8),
    'slam': ('knight_slam', 480, lin(0.95, 1.7, 12), D8),
    'leap': ('knight_leap', 600, lin(1.62, 2.5, 7) + [2.66], D8),
    'spin': ('knight_spin', 480, [round(0.36 + i * 0.0664, 4) for i in range(14)], [math.pi / 2]),
}
HERO_EXTRA = json.load(open(os.path.join(WORK, 'hero_extra.json'))) if os.path.exists(os.path.join(WORK, 'hero_extra.json')) else {}
for k, v in HERO_EXTRA.items(): HERO[k] = (v[0], v[1], v[2], D8)
HLAY = {'B': {'mode': 0, 'track': True}, 'H': {'mode': 1, 'samples': 10}, 'P': {'mode': 2, 'plume': True, 'samples': 10}}

FPPM = 140
FOES = json.load(open(os.path.join(WORK, 'foes.json'))) if os.path.exists(os.path.join(WORK, 'foes.json')) else {}
# foes.json: { art: { "model": "x.glb", "cell": 448, "scale": 1, "tint": [..], "emis": [..], "ppm": 140, "anims": { name: ["bewegung.glb", [zeiten]] } } }

CLASSES = json.load(open(os.path.join(WORK, 'classes.json'))) if os.path.exists(os.path.join(WORK, 'classes.json')) else {}
# classes.json: { name: { "model": "x.glb", "hand": "left", "hue": [von, bis], "anims": { name: ["bewegung.glb", [zeiten]] } } }

def blender(tag, sets, samples=20):
    job = os.path.join(WORK, 'job_%s.json' % tag)
    json.dump({'out': os.path.join(WORK, 'out'), 'glb': os.path.join(WORK, 'glb'), 'samples': samples, 'sets': sets}, open(job, 'w'))
    r = subprocess.run([BLENDER, '-b', '-P', os.path.join(HERE, 'brender.py'), '--', job], capture_output=True, text=True)
    ok = r.stdout.count('\nSET ') + r.stdout.startswith('SET ')
    print(tag, 'ok' if ok == len(sets) else 'FEHLER ' + r.stdout[-600:] + r.stderr[-600:], flush=True)

if sys.argv[1] == 'render':
    for what in sys.argv[2:]:
        if what.startswith('cls:'):
            cn = what.split(':')[1]; C = CLASSES[cn]; only = what.split(':')[2].split(',') if what.count(':') > 1 else list(C['anims']); sets = []
            for an in only:
                glb, times = C['anims'][an][:2]
                s = {'name': 'C_%s_%s' % (cn, an), 'model': C['model'], 'anim': glb, 'cell': C.get('cell', 480 if an not in ('leap', 'die') else 600), 'ppm': HPPM, 'times': times, 'dirs': [math.pi / 2] if an == 'spin' else D8, 'rot': ROT, 'mode': 0, 'track': True}
                if 'hand' in C: s['hand'] = C['hand']
                if 'zone' in C: s['zone'] = C['zone']
                if os.environ.get('DRY'): s['dry'] = True
                sets.append(s)
                if C.get('dual'): sets.append(dict(s, name=s['name'] + '_L', hand='left', dry=True))   # Spur der linken Hand für die zweite Waffe
            blender('C_' + cn, sets); continue
        if what == 'hero' or what.startswith('hero:'):
            only = what.split(':')[1].split(',') if ':' in what else list(HERO)
            for an in only:
                glb, cell, times, ds = HERO[an]; sets = []
                for ln, extra in HLAY.items():
                    if os.environ.get('LAYERS') and ln not in os.environ['LAYERS']: continue
                    s = {'name': 'K_%s_%s' % (ln, an), 'model': 'knight_run.glb', 'anim': glb + '.glb', 'cell': cell, 'ppm': HPPM, 'times': times, 'dirs': ds, 'rot': ROT}
                    s.update(extra)
                    if os.environ.get('DRY'): s['dry'] = True
                    sets.append(s)
                blender('K_' + an, sets)
        else:
            kind = what.split(':')[0]; F = FOES[kind]; only = what.split(':')[1].split(',') if ':' in what else list(F['anims'])
            sets = []
            for an in only:
                glb, times = F['anims'][an][:2]
                s = {'name': 'F_%s_%s' % (kind, an), 'model': F['model'], 'anim': glb, 'cell': F.get('cell', 448), 'ppm': F.get('ppm', FPPM), 'times': times, 'dirs': D5 if F.get('dirs', 5) == 5 else D8, 'rot': ROT, 'mode': F.get('mode', 0), 'track': True}
                for k in ('tint', 'emis', 'scale', 'center', 'hand', 'lift'):
                    if k in F: s[k] = F[k]
                if os.environ.get('DRY'): s['dry'] = True
                sets.append(s)
            blender('F_' + kind, sets)
    sys.exit()

import numpy as np
from PIL import Image, ImageFilter
LAY = os.path.join(WORK, 'out')

def load(name):
    d = os.path.join(LAY, name); info = json.load(open(os.path.join(d, 'set.json'))); cell = info['cell']
    img = np.zeros((info['rows'] * cell, info['cols'] * cell, 4), np.float32)
    for r in range(info['rows']):
        for c in range(info['cols']):
            img[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] = np.asarray(Image.open(os.path.join(d, 'r%d_c%d.png' % (r, c))).convert('RGBA'), np.float32) / 255
    return img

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
STEEL_S = float(os.environ.get('STEEL_S', .34))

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
    """Färbt Stoff ohne eigene Farbe (dunkles Leder) in der Stufenfarbe ein; Haut und Grau bleiben."""
    name, th, ts, tv, _ = tier
    rgb = img[..., :3]; h, s, v = hsv(rgb); lo, hi = D.get('hue', (8, 55))
    tab = (h >= lo) & (h <= hi) & (s >= D.get('smin', .12)) & (v < D.get('vmax', .5)) & (v > .03)
    hh, ss = (D['n'][0], D['n'][1]) if name == 'n' else (th, min(.8, ts * D.get('sat', .62)))
    rec = from_hsv(np.full_like(h, hh), np.full_like(s, ss) * np.clip(.6 + s, 0, 1.2), np.clip(v * D.get('gain', 1.8) * (1 if name == 'n' else tv), 0, 1))
    out = np.clip(rgb * D.get('rest', 1.25), 0, 1); skin = v >= D.get('vmax', .5); out[skin] = rgb[skin]; out[tab] = rec[tab]
    return np.concatenate([out, img[..., 3:]], -1)

def finish(img, outl=True):
    im = Image.fromarray((img * 255).clip(0, 255).astype(np.uint8), 'RGBA')
    im = im.filter(ImageFilter.UnsharpMask(radius=1.4, percent=50, threshold=2))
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

def save(im, name, q=88):
    p = os.path.join(OUT, name + '.webp'); im.save(p, quality=q, method=5); return os.path.getsize(p) // 1024

def track(name):
    return json.load(open(os.path.join(LAY, name, 'track.json')))

MP = os.path.join(WORK, 'layers.json')
meta = json.load(open(MP)) if os.path.exists(MP) else {}
meta.setdefault('an', {}); meta.setdefault('off', {}); meta.setdefault('trk', {}); meta.setdefault('foe', {}); meta.setdefault('cls', {})
for k in ('san', 'w'): meta.pop(k, None) if k == 'san' else None
what = sys.argv[2:] or ['hero'] + list(FOES)
total = 0
if 'hero' in what:
    have = [an for an in HERO if all(os.path.exists(os.path.join(LAY, 'K_%s_%s' % (l, an), 'r0_c0.png')) for l in 'BHP')]
    meta['ppm'] = HPPM; meta['ay'] = round(0.9 * math.cos(math.radians(50)) * HPPM, 1)
    HC = 8; hinfo = {}
    ONE = {'die': 2}                       # nur diese Zeile (Blickrichtung) ablegen
    ONLY = os.environ.get('ONLY', '').split(',') if os.environ.get('ONLY') else None
    def rows_of(img, an, cell): return img[ONE[an] * cell:(ONE[an] + 1) * cell] if an in ONE else img
    for an in have:
        cell = HERO[an][1]; H = rows_of(load('K_H_' + an), an, cell); P = rows_of(load('K_P_' + an), an, cell)
        rows, cols, bx = boxes(np.maximum(H[..., 3], P[..., 3]), cell, 1); hinfo[an] = (H, P, bx); HC = max(HC, small_for(bx, 160))
    meta['hc'] = HC; mp = 0
    for an in have:
        if ONLY and an not in ONLY: continue
        cell = HERO[an][1]; B = rows_of(load('K_B_' + an), an, cell)
        rows, cols, bx = boxes(B[..., 3], cell, 4); bc = small_for(bx, cell)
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
        tk = track('K_B_' + an); meta['trk'][an] = tk[ONE[an] * cols:(ONE[an] + 1) * cols] if an in ONE else tk
        print('held', an, 'zelle', bc, flush=True)
    print('Held', round(mp, 1), 'MP je Satz, Helmfeld', HC)
for w in what:
    if not w.startswith('cls:'): continue
    cn = w.split(':')[1]; C = CLASSES[cn]; cm = {'ppm': HPPM, 'ay': round(0.9 * math.cos(math.radians(50)) * HPPM, 1), 'an': {}, 'off': {}, 'trk': {}}; mp = 0
    for an in C['anims']:
        name = 'C_%s_%s' % (cn, an)
        if not os.path.exists(os.path.join(LAY, name, 'r0_c0.png')): continue
        info = json.load(open(os.path.join(LAY, name, 'set.json'))); cell = info['cell']; B = load(name); tk = track(name)
        if an == 'die': B = B[2 * cell:3 * cell]; tk = tk[2 * info['cols']:3 * info['cols']]
        if os.path.exists(os.path.join(LAY, name + '_L', 'track.json')):
            tl = track(name + '_L'); cm.setdefault('trkl', {})[an] = tl[2 * info['cols']:3 * info['cols']] if an == 'die' else tl
        rows, cols, bx = boxes(B[..., 3], cell, 4); bc = small_for(bx, cell)
        cm['an'][an] = [cols, rows, cell, bc]; sh, offs = pack(B, cell, bc, bx, rows, cols); cm['off'][an] = offs; cm['trk'][an] = tk
        for t in TIERS: total += save(finish(dye(sh, t, C['dye']) if 'dye' in C else recolor(sh, t, cloth=not (t[0] == 'n' and C.get('keepn')), hue=tuple(C.get('hue', (338, 18))), smin=C.get('smin', .42), steel_s=C.get('steel_s'))), 'c_%s%s_%s' % (cn, t[0], an))
        mp += sh.shape[0] * sh.shape[1] / 1e6
    meta['cls'][cn] = cm; print('klasse', cn, list(cm['an']), round(mp, 1), 'MP je Satz', flush=True)
for kind in what:
    if kind == 'hero' or kind not in FOES: continue
    F = FOES[kind]; ppm = F.get('ppm', FPPM); cell = F.get('cell', 448); pk = ppm * F.get('shrink', 1); fm = {'ppm': pk, 'ay': round(0.9 * math.cos(math.radians(50)) * pk, 1), 'an': {}, 'off': {}, 'trk': {}}; mp = 0
    for an in F['anims']:
        name = 'F_%s_%s' % (kind, an)
        if not os.path.exists(os.path.join(LAY, name, 'r0_c0.png')): continue
        B = load(name); rows, cols, bx = boxes(B[..., 3], cell, 4); bc = small_for(bx, cell)
        sh, offs = pack(B, cell, bc, bx, rows, cols); im = finish(sh); k = F.get('shrink', 1)
        if k != 1:   # große Figuren kleiner ablegen, damit sie auf dem Gerät weniger Speicher brauchen
            im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
        fm['an'][an] = [cols, rows, round(cell * k), round(bc * k)]; fm['off'][an] = [[round(o[0] * k, 1), round(o[1] * k, 1)] for o in offs]
        total += save(im, 'f_%s_%s' % (kind, an)); mp += im.width * im.height / 1e6
        fm['trk'][an] = [[round(t[0] * k, 1), round(t[1] * k, 1), round(t[2] * k, 1), round(t[3] * k, 1), t[4], t[5]] for t in track(name)]
    meta['foe'][kind] = fm
    print('gegner', kind, list(fm['an']), round(mp, 1), 'MP', flush=True)
json.dump(meta, open(MP, 'w'), separators=(',', ':'))
print('gesamt', total, 'KB; meta', os.path.getsize(MP) // 1024, 'KB')
