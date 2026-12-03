"""Baut den Blender-Bausatz der vier Welten ins Spiel ein.
Schneidet jede Requisite zu, speichert sie als webp in prototype/assets und schreibt ihre Maße in die PDEF-Tabelle
(eine Zeile mit der Markierung /* Welten-Bausatz */, wird bei jedem Lauf ersetzt). Kopiert auch Böden und Mauern.
Aufruf: python3 einbauen.py <kit-ordner> <flaechen-ordner> <repo>"""
import sys, os, json, math, shutil
from PIL import Image
KIT, FL, REPO = sys.argv[1:4]; ASS = os.path.join(REPO, 'prototype', 'assets'); HTML = os.path.join(REPO, 'prototype', 'spieltest.html')
PX = 160 / 48      # Bildpunkte je Welt-Einheit
m = json.load(open(os.path.join(KIT, 'kit.json')))

HOCH = {'k_pillar', 'k_statue', 'k_shelf', 'g_pillar', 'g_cage', 'h_tree1', 'h_tree2', 'h_tree3', 'h_lantern', 'h_angel', 'h_grave2', 's_pillar', 's_trophy', 's_rack'}
FLACH = {'k_rune', 'g_puddle', 'g_puddle2', 'h_mound', 's_lava', 's_lava2', 'x_stairs'}
LICHT = {   # Farbe, Reichweite, Stärke
    'k_candles': ('#ffb35c', 120, .55), 'k_altar': ('#ffb35c', 140, .55), 'k_rune': ('#ff3a2a', 90, .45),
    'g_cage': ('#6fff8a', 125, .5), 'g_sarc_open': ('#5cff7a', 105, .5),
    'h_lantern': ('#ffbe6a', 140, .6),
    's_brazier': ('#ff7a2c', 150, .65), 's_lava': ('#ff5a1c', 135, .55), 's_lava2': ('#ff5a1c', 115, .55)}
STAMM = {'h_tree1': 16, 'h_tree2': 14, 'h_tree3': 18, 'h_lantern': 8, 'g_cage': 10, 's_trophy': 10}
NAMEN = [n for n in m if os.path.exists(os.path.join(KIT, n + '.png')) and n != 'k_chand']

zeilen = []
for n in NAMEN:
    d = m[n]; im = Image.open(os.path.join(KIT, n + '.png')); bb = im.getbbox(); c = im.crop(bb)
    c.save(os.path.join(ASS, n + '.webp'), quality=88, method=6)
    w = round(c.width / PX); e = {'w': w}; b0 = n[:-4] if n.endswith('_aus') else n   # gelöschte Feuer stehen wie ihr Gegenstück
    if n in FLACH: e['flat'] = 1
    else:
        e['py'] = round((d['anker_y'] - bb[1]) / c.height, 2)
        b, t = d['breite_m'] * 48, d['tiefe_m'] * 48
        if b0 in STAMM: e['solid'] = STAMM[b0]
        elif b > t * 1.8:   # längliche Dinge (Bänke, Särge) bekommen mehrere Pfosten statt eines Kreises
            k = math.ceil(b / t); r = round(t * .5); e['posts'] = [[round(-b / 2 + r + i * (b - 2 * r) / max(1, k - 1)), 0, r] for i in range(k)]
        else: e['solid'] = round(min(b, t) * .42)
        if b0 in HOCH: e['tall'] = 1
        e['sh'] = round(w * .5)
    if n in LICHT:
        lc, lr, la = LICHT[n]; e.update(light=1, lc=lc, lr=lr, la=la, ly=0 if n in FLACH else round(min(d['hoehe_m'], 2.2) * 48 * .75))
    def js(v): return '[' + ', '.join(js(x) for x in v) + ']' if isinstance(v, list) else "'" + v + "'" if isinstance(v, str) else str(v)
    zeilen.append('%s: { %s }' % (n, ', '.join('%s: %s' % (k, js(v)) for k, v in e.items())))
    print(n, c.size, os.path.getsize(os.path.join(ASS, n + '.webp')) // 1024, 'KB')

zeile = '  /* Welten-Bausatz */ ' + ', '.join(zeilen) + ','
src = open(HTML, encoding='utf-8').read().split('\n')
i = [k for k, l in enumerate(src) if '/* Welten-Bausatz */' in l]
if i: src[i[0]] = zeile
else:
    k = next(k for k, l in enumerate(src) if l.startswith('const PDEF = {')); src.insert(k + 1, zeile)
open(HTML, 'w', encoding='utf-8').write('\n'.join(src))

for k in range(8, 12):
    for p in ('df', 'dw'): shutil.copy(os.path.join(FL, '%s%d.jpg' % (p, k)), os.path.join(ASS, '%s%d.jpg' % (p, k)))
print('eingebaut:', len(zeilen), 'Requisiten, Böden und Mauern 8 bis 11')
