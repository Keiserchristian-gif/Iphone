"""Erzeugt Boden- und Mauerbild für den düsteren Look aus freien Oberflächen (Poly Haven, CC0).
Die Bilder kacheln nahtlos; das Relief wird aus der Normalenkarte mit schrägem Licht eingerechnet.
Aufruf: python3 flaechen.py <arbeitsordner> <ziel-assets>"""
import sys, os
import numpy as np
from PIL import Image
W, OUT = sys.argv[1], sys.argv[2]
def lade(tex, f, size):
    return np.asarray(Image.open(os.path.join(W, 'tex', tex, f)).convert('RGB').resize((size, size), Image.LANCZOS)).astype(np.float32) / 255
def flaeche(tex, rep, tint, hell, relief, sat=.8, size=1024):
    s = size // rep * 2 if size % rep else size // rep        # eine Wiederholung in voller Auflösung, danach gekachelt und verkleinert
    s = 1024
    d = lade(tex, 'Diffuse.jpg', s); ao = lade(tex, 'AO.jpg', s)[..., :1]; n = lade(tex, 'nor_gl.jpg', s) * 2 - 1
    L = np.array([-.55, .45, .7]); L /= np.linalg.norm(L)               # Licht von links oben, flach: Fugen und Kanten treten hervor
    sh = np.clip((n * L).sum(axis=2, keepdims=True), 0, 1); sh = .45 + (sh / L[2]) * .55; sh = 1 + (sh - 1) * relief
    c = d * (ao ** 1.3) * sh; g = c.mean(axis=2, keepdims=True); c = g + (c - g) * sat
    c = c * np.array(tint) * hell
    t = np.tile(c, (rep, rep, 1)); im = Image.fromarray((np.clip(t, 0, 1) * 255).astype(np.uint8)).resize((size, size), Image.LANCZOS)
    return im
# Boden: Fächerpflaster, 2 Wiederholungen auf 320 Welt-Einheiten (etwa 6,7 m), etwas wärmer als die Mauern.
# Bewusst ein anderes Muster als die Mauer: Steinblöcke am Boden sahen von oben genauso aus wie Mauerwerk.
BODEN = 'patterned_cobblestone'
flaeche(BODEN, 2, (1.05, .98, .9), 1.75, 1.3, .75).save(os.path.join(OUT, 'df7.jpg'), quality=80)
# Mauer: 2 Wiederholungen auf 192 Einheiten (4 m)
flaeche('castle_wall_slates', 2, (.95, .93, .95), 2.3, 1.3).save(os.path.join(OUT, 'dw7.jpg'), quality=80)
# Normalenkarte des Bodens für die Echtzeit-3D-Darstellung: Fugen und Kanten fangen dort echtes Licht
n = Image.open(os.path.join(W, 'tex', BODEN, 'nor_gl.jpg')).convert('RGB').resize((1024, 1024), Image.LANCZOS)
t = Image.new('RGB', (2048, 2048))
for i in range(2):
    for j in range(2): t.paste(n, (i * 1024, j * 1024))
t.resize((1024, 1024), Image.LANCZOS).save(os.path.join(OUT, 'df7n.jpg'), quality=80)
print('ok', [(f, os.path.getsize(os.path.join(OUT, f)) // 1024) for f in ('df7.jpg', 'dw7.jpg')])
