"""Schneidet die gerenderten Requisiten zu, speichert sie als Spielbilder und gibt die Maße für die Tabelle im Spiel aus.
Aufruf: python3 einbauen.py <ordner mit n_*.png und requisiten.json> <ziel-assets>"""
import sys, os, json
from PIL import Image
SRC, OUT = sys.argv[1], sys.argv[2]; PX = 160 / 48      # Bildpunkte je Welt-Einheit
m = json.load(open(os.path.join(SRC, 'requisiten.json'))); zeilen = []
for n in ['n_pillar', 'n_stump', 'n_crate', 'n_statue', 'n_boulder']:
    im = Image.open(os.path.join(SRC, n + '.png')); bb = im.getbbox(); c = im.crop(bb); c.save(os.path.join(OUT, n + '.webp'), quality=90, method=6)
    w = round(c.width / PX); py = round((m[n]['anker_y'] - bb[1]) / c.height, 2); solid = round(min(m[n]['breite_m'], m[n]['tiefe_m']) * 48 * .42)
    zeilen.append("%s: { w: %d, py: %s, solid: %d, sh: %d }" % (n, w, py, solid, round(w * .5))); print(n, c.size, os.path.getsize(os.path.join(OUT, n + '.webp')) // 1024, 'KB')
print(', '.join(zeilen))
