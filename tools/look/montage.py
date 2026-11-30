"""Setzt die Vorschau zusammen: gerenderte Szene + Nachbearbeitung (Leuchten, Randabdunklung, Farbstimmung)
+ die Zauber- und Treffer-Effekte des Spiels + die echte Spielanzeige.
Aufruf: python3 montage.py <render.png> <hud.png> <ziel.jpg> [duester|modern]"""
import sys, os
import numpy as np
from PIL import Image, ImageFilter, ImageChops, ImageEnhance
src, hud, out = sys.argv[1:4]; look = sys.argv[4] if len(sys.argv) > 4 else 'duester'
FX = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../prototype/assets')
im = Image.open(src).convert('RGB'); W, H = im.size; k = W / 844
a = np.asarray(im).astype(np.float32) / 255
# Leuchten: helle Stellen weich überstrahlen lassen
hell = np.clip((a - .62) / .38, 0, 1) ** 1.5
blur = np.asarray(Image.fromarray((hell * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14 * k))).astype(np.float32) / 255
blur2 = np.asarray(Image.fromarray((hell * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(44 * k))).astype(np.float32) / 255
a = 1 - (1 - a) * (1 - blur * .55) * (1 - blur2 * .5)
# Farbstimmung: Schatten kühl, Lichter warm; etwas mehr Kontrast
lum = a.mean(axis=2, keepdims=True); a = (a - .5) * (1.14 if look == 'duester' else 1.1) + .5
a += (1 - lum) * np.array([-.018, 0, .03]) + lum * np.array([.03, .01, -.02])
# Randabdunklung
yy, xx = np.mgrid[0:H, 0:W]; d = np.sqrt(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2); a *= (1 - np.clip(d - .55, 0, 1) ** 2 * (.75 if look == 'duester' else .45))[..., None]
im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
im = ImageEnhance.Color(im).enhance(1.18 if look == 'duester' else 1.3)
# Effekte des Spiels (schwarzer Grund, werden aufaddiert)
def fx(name, cx, cy, size, rot=0, alpha=1.0, tint=None, squash=1.0):
    global im
    f = Image.open(os.path.join(FX, name + '.webp')).convert('RGB'); s = int(size * k); f = f.resize((s, max(2, int(s * squash * f.height / f.width))), Image.LANCZOS)
    if rot: f = f.rotate(rot, expand=True, resample=Image.BICUBIC)
    if tint: f = ImageChops.multiply(f, Image.new('RGB', f.size, tint))
    if alpha < 1: f = ImageEnhance.Brightness(f).enhance(alpha)
    layer = Image.new('RGB', im.size, (0, 0, 0)); layer.paste(f, (int(cx * k - f.width / 2), int(cy * k - f.height / 2))); im = ImageChops.add(im, layer)
fx('fx_slash', 452, 268, 190, rot=-28, alpha=.95)                      # Schwerthieb des Ritters
fx('fx_hit', 498, 252, 110, alpha=1.0)                                 # Treffer am Skelett
fx('fx_arcane', 318, 118, 150, alpha=.85, tint=(120, 255, 150) if look == 'duester' else (120, 170, 255), squash=.5)   # Zauberkreis des Nekromanten
fx('fx_shock', 596, 196, 230, alpha=.5, tint=(255, 120, 90), squash=.45)   # Bodenwelle unter dem Boss
# echte Spielanzeige darüber
h = Image.open(hud).convert('RGBA').resize(im.size, Image.LANCZOS); im.paste(h, (0, 0), h)
im.save(out, quality=93); print(out, im.size)
