"""Setzt die Weltkarte aus vier Blender-Bildern zusammen (unten Akt I, oben Akt IV).
Die Bilder gehen weich ineinander über, der Rand wird dunkel. Ergebnis 1376 x 2039 wie die bisherige Karte.
Bilder vorher mit stimmung.py ... welt=<name> karte=1 w=1376 h=620 rechnen.
Aufruf: python3 karte.py <ordner mit kathedrale.png gruft.png hain.png schlund.png> <ziel.jpg>"""
import sys, os
import numpy as np
from PIL import Image
SRC, OUT = sys.argv[1], sys.argv[2]; W, H = 1376, 2039
REIHE = ['schlund', 'hain', 'gruft', 'kathedrale']      # von oben nach unten
FARBE = {'schlund': (1.0, 1.0, 1.0), 'hain': (1.55, 1.75, 2.05), 'gruft': (.95, 1.3, 1.0), 'kathedrale': (1.08, 1.05, 1.08)}   # Helligkeit je Farbkanal
band = H / 4; ueber = 110                                # Überblendung zwischen zwei Welten in Bildpunkten
acc = np.zeros((H, W, 3), np.float32); wsum = np.zeros((H, W, 1), np.float32)
for k, n in enumerate(REIHE):
    im = Image.open(os.path.join(SRC, n + '.png')).convert('RGB')
    hh = int(band + ueber); im = im.resize((W, int(im.height * W / im.width)), Image.LANCZOS)
    top = (im.height - hh) // 2; a = np.asarray(im.crop((0, top, W, top + hh))).astype(np.float32) / 255 * np.array(FARBE[n], np.float32)
    y0 = int(round(k * band - ueber / 2)); ys = np.arange(hh) + y0
    w = np.ones(hh, np.float32)
    r = np.clip(np.arange(hh) / ueber, 0, 1); w = np.minimum(w, r) if k > 0 else w                  # oben einblenden
    r2 = np.clip((hh - 1 - np.arange(hh)) / ueber, 0, 1); w = np.minimum(w, r2) if k < 3 else w     # unten ausblenden
    ok = (ys >= 0) & (ys < H); acc[ys[ok]] += a[ok] * w[ok, None, None]; wsum[ys[ok]] += w[ok, None, None]
img = acc / np.maximum(wsum, 1e-4)
# Übergänge zusätzlich etwas abdunkeln, dort stehen die Namen der Welten
yy = np.arange(H)[:, None, None].astype(np.float32)
for k in range(1, 4):
    img *= 1 - .45 * np.exp(-((yy - k * band) / 55) ** 2)
img *= 1 - .4 * np.exp(-((yy - H) / 70) ** 2)
# dunkler Rand
xx = np.arange(W)[None, :, None].astype(np.float32)
v = np.clip(np.minimum(xx, W - 1 - xx) / 140, 0, 1) ** .6; img *= .45 + .55 * v
img = np.clip(img * 1.08, 0, 1)
Image.fromarray((img * 255).astype(np.uint8)).save(OUT, quality=84, optimize=True)
print('Karte', OUT, os.path.getsize(OUT) // 1024, 'KB')
