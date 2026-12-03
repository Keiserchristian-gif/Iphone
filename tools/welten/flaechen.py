"""Boden- und Mauerbilder der vier neuen Welten aus freien Oberflaechen (Poly Haven, CC0).
Die Bilder kacheln nahtlos; das Relief wird aus der Normalenkarte mit schraegem Licht eingerechnet.
Aufruf: python3 flaechen.py <arbeitsordner mit tex/> <ziel-assets>"""
import sys, os
import numpy as np
from PIL import Image
W, OUT = sys.argv[1], sys.argv[2]
def lade(tex, f, size):
    return np.asarray(Image.open(os.path.join(W, 'tex', tex, f)).convert('RGB').resize((size, size), Image.LANCZOS)).astype(np.float32) / 255
def flaeche(tex, rep, tint, hell, relief, sat=.8, size=1024):
    s = 1024; d = lade(tex, 'Diffuse.jpg', s); ao = lade(tex, 'AO.jpg', s)[..., :1]; n = lade(tex, 'nor_gl.jpg', s) * 2 - 1
    L = np.array([-.55, .45, .7]); L /= np.linalg.norm(L)
    sh = np.clip((n * L).sum(axis=2, keepdims=True), 0, 1); sh = .45 + (sh / L[2]) * .55; sh = 1 + (sh - 1) * relief
    c = d * (ao ** 1.3) * sh; g = c.mean(axis=2, keepdims=True); c = g + (c - g) * sat; c = c * np.array(tint) * hell
    t = np.tile(c, (rep, rep, 1)); return Image.fromarray((np.clip(t, 0, 1) * 255).astype(np.uint8)).resize((size, size), Image.LANCZOS)
# (Boden, Wiederholungen, Farbe, Helligkeit, Relief, Saettigung) und (Mauer, ...) je Welt
WELTEN = [
    ('monastery_stone_floor', 2, (1.0, .95, .9), 1.55, 1.3, .7, 'church_bricks_02', (1.0, .94, .9), 1.9, 1.3),       # 8 Aschenkathedrale
    ('mossy_cobblestone', 2, (.72, .84, .7), 1.15, 1.4, .8, 'mossy_stone_wall', (.9, 1.0, .9), 1.9, 1.35),          # 9 Ertrunkene Gruft
    ('leaves_forest_ground', 2, (.95, .92, .9), 1.35, 1.2, .7, 'stacked_stone_wall', (.92, .95, 1.0), 1.9, 1.3),      # 10 Totenhain
    ('burned_ground_01', 2, (1.05, .9, .82), 1.4, 1.4, .85, 'rock_wall_08', (1.0, .9, .85), 1.9, 1.4),           # 11 Schlackenschlund
]
for k, (bt, rep, tint, hell, rel, sat, wt, wtint, whell, wrel) in enumerate(WELTEN):
    i = 8 + k
    flaeche(bt, rep, tint, hell, rel, sat).save(os.path.join(OUT, 'df%d.jpg' % i), quality=80)
    flaeche(wt, 2, wtint, whell, wrel).save(os.path.join(OUT, 'dw%d.jpg' % i), quality=80)
    print('ok', i, os.path.getsize(os.path.join(OUT, 'df%d.jpg' % i)) // 1024, os.path.getsize(os.path.join(OUT, 'dw%d.jpg' % i)) // 1024, 'KB')
