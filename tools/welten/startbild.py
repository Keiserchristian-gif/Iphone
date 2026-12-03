# Setzt die in Blender gerenderten fernen Gebirge (hintergrund.py) hinter die Hügel des Startbilds:
# links die Frostgipfel, rechts der Lavavulkan mit Rauchsäule. Nur der Himmel wird übermalt.
# python3 startbild.py tools/welten/keyart_original.jpg <frost.png> <lava.png> prototype/assets/keyart.jpg
import sys, numpy as np, random
from PIL import Image, ImageFilter, ImageDraw
src, fr, lv, dst = sys.argv[1:5]
K = Image.open(src).convert('RGB'); W, Hh = K.size; A = np.asarray(K).astype(np.float32)
R, G, B = A[..., 0], A[..., 1], A[..., 2]
sky = (R - B > 38) & (R > 180)
# Horizontlinie je Spalte: unterhalb der Wolken von oben nach unten bis zum ersten Land
# (die gelben Felder weiter unten sehen farblich aus wie Himmel, daher nicht von unten suchen)
sil = np.full(W, 0)
for x in range(W):
    y = int(Hh * .333)
    while y < Hh * .45 and sky[y:y + 4, x].any(): y += 1
    sil[x] = y
yy = np.arange(Hh)[:, None]
xx = np.arange(W)[None, :]
m = ((yy < sil[None, :]) & (sky | (xx > 330))).astype(np.float32)   # links hängen Blätter in den Himmel
m = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8))).astype(np.float32) / 255

def solid(im, far):
    # Löcher und den Fuß füllen: unter dem ersten Fels einer Spalte liegt Talnebel
    im = im.filter(ImageFilter.MedianFilter(3))
    a = np.asarray(im).astype(np.float32).copy(); h = a.shape[0]; fc = np.array(far, np.float32)
    for x in range(a.shape[1]):
        col = a[:, x]; on = np.nonzero(col[:, 3] > 128)[0]
        if not len(on): continue
        y0 = on[0]; al = col[y0:, 3:] / 255
        col[y0:, :3] = col[y0:, :3] * al + fc * (1 - al); col[y0:, 3] = 255
    a[..., :3] = np.asarray(Image.fromarray(np.clip(a[..., :3], 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.6))).astype(np.float32)
    pad = np.zeros((70, a.shape[1], 4), np.float32); pad[..., :3] = fc; pad[..., 3] = a[-1:, :, 3]
    return np.concatenate([a, pad])
def layer(png, box, crop, haze, tint, far):
    im = Image.open(png).convert('RGBA').crop(crop); x0, y0, w = box; h0 = round(im.height * w / im.width)
    im = solid(im.resize((w, h0), Image.LANCZOS), far); h = im.shape[0]
    fe = np.clip(np.minimum(np.arange(w), w - 1 - np.arange(w)) / 60, 0, 1) ** 1.5; im[..., 3] *= fe[None, :]
    L = np.zeros((Hh, W, 4), np.float32); ys, xs = slice(max(0, y0), min(Hh, y0 + h)), slice(max(0, x0), min(W, x0 + w))
    L[ys, xs] = im[ys.start - y0:ys.stop - y0, xs.start - x0:xs.stop - x0]
    rel = np.clip((yy - y0) / h0, 0, 1)[..., None] ** 1.6                      # unten dunstiger
    hz = haze[0] + (haze[1] - haze[0]) * rel
    col = L[..., :3] * np.array(tint)
    tg = np.array(far, np.float32) * (1 - rel) + A * rel          # oben Bergdunst, am Fuß der Himmel dahinter
    col = col * (1 - hz) + tg * hz
    return col, L[..., 3:] / 255, L, rel

out = A.copy()
def put(col, al, extra=1):
    global out
    a = al * m[..., None] * extra; out = out * (1 - a) + col * a

# Frostgipfel links (sichtbar auch im Hochformat)
fc, fa, _, _ = layer(fr, (150, 232, 350), (0, 60, 1400, 560), (.16, .95), (.95, 1.0, 1.12), (205, 190, 200)); put(fc, fa)
# Vulkan rechts
lc, la, LL, lr = layer(lv, (430, 258, 270), (300, 280, 1300, 560), (.22, .95), (1.0, 1.0, 1.0), (200, 165, 160)); put(lc, la)
lg = np.clip((LL[..., 0] - LL[..., 2] - 90) / 80, 0, 1)[..., None] * la * m[..., None] * (1 - lr)          # Glut der Lavaadern bleibt sichtbar
out = out + (np.array([255, 120, 40], np.float32) - out) * lg * .75
# Rauchsäule und Glut über dem Krater
cx, cy = 430 + round((795 - 300) * 270 / 1000), 258 + round((292 - 280) * 270 / 1000) + 4
random.seed(3); sm = Image.new('L', (W, Hh), 0); d = ImageDraw.Draw(sm)
for k in range(140):
    t = k / 140; x = cx + t * 150 + 22 * np.sin(t * 7) + random.uniform(-6, 6); y = cy - t * 175 + random.uniform(-5, 5); r = 7 + t * 34 + random.uniform(-3, 3)
    d.ellipse((x - r, y - r * .8, x + r, y + r * .8), fill=int(180 * (1 - t * .55)))
sm = np.asarray(sm.filter(ImageFilter.GaussianBlur(6))).astype(np.float32)[..., None] / 255
nz = np.asarray(Image.effect_noise((W, Hh), 60).filter(ImageFilter.GaussianBlur(3))).astype(np.float32)[..., None] / 255
smoke = np.clip(sm * (.75 + .5 * (nz - .5)), 0, 1)
glowd = np.exp(-(((np.arange(W)[None, :] - cx) / 26.) ** 2 + ((yy - cy + 6) / 18.) ** 2))[..., None]
scol = np.array([78, 62, 60], np.float32) * (1 - glowd * 1.6) + np.array([235, 110, 50], np.float32) * glowd * 1.6
skym = m[..., None]
out = out * (1 - smoke * .85 * skym) + scol * smoke * .85 * skym
out = out + np.array([255, 90, 30], np.float32) * glowd * .55 * skym
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(dst, quality=90)
print('ok', cx, cy)
