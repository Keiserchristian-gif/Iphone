"""Texturen des Air65-II-Modells, selbst gezeichnet (PIL, Vektorformen und Schrift, keine Fotos).

python make_textures.py   -> out/textures/*.png

* battery_albedo.png  (4096 x 4096): Akkufolie, eigene Grafik (Verlauf, Wabenbaender, Blitzlinien, '1S 320mAh 3.8V HV'), Endkappe ohne Schrift
* battery_normal.png  (2048 x 2048): dezente Falten der Schrumpffolie
* pcb_albedo.png / pcb_mr.png (4096 x 2048): Ober- und Unterseite der Flugsteuerung (Loetstopp, Goldpads, Bestueckungsdruck)
* campcb_albedo.png / campcb_mr.png (1024 x 1024): Kameraplatine
* motor_bell_albedo.png / motor_bell_mr.png (2048 x 512): Glockenmantel mit neutraler Beschriftung 0702 / 25000KV und eigener Strichmarke
* propblur.png (512 x 512): Unschaerfescheibe fuer schnell drehende Propeller
Metall/Rauheit-Karten: R = Metallic, G = Rauheit (Blender); fuer Unity wird daraus im Import Metallic + Glaette (A) gemacht.
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from PIL import Image, ImageDraw, ImageFilter, ImageFont  # noqa: E402
import numpy as np  # noqa: E402

import a65dims as dims  # noqa: E402
import a65layout as lay  # noqa: E402

OUT = os.path.join(HERE, 'out', 'textures')
FONT_DIRS = ['/usr/share/fonts/opentype/inter', '/usr/share/fonts/truetype/dejavu', '/usr/share/fonts/truetype/liberation']


def font(names, size):
    for d in FONT_DIRS:
        for n in names:
            p = os.path.join(d, n)
            if os.path.exists(p):
                return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def heavy(size):
    return font(['Inter-ExtraBold.otf', 'Inter-Black.otf', 'DejaVuSans-Bold.ttf', 'LiberationSans-Bold.ttf'], size)


def bold(size):
    return font(['Inter-Bold.otf', 'DejaVuSans-Bold.ttf', 'LiberationSans-Bold.ttf'], size)


def regular(size):
    return font(['Inter-Medium.otf', 'DejaVuSans.ttf', 'LiberationSans-Regular.ttf'], size)


def text_layer(size, txt, fnt, fill, stroke=0, stroke_fill=None, shear=0.0, rotate=0.0, anchor='lt'):
    """Schrift auf eigener RGBA-Ebene, optional geneigt (Kursiv) und gedreht."""
    tmp = Image.new('RGBA', size, (0, 0, 0, 0))
    d = ImageDraw.Draw(tmp)
    d.text((size[0] * 0.1, size[1] * 0.1), txt, font=fnt, fill=fill, stroke_width=stroke, stroke_fill=stroke_fill)
    bb = tmp.getbbox()
    if bb is None:
        return tmp
    tmp = tmp.crop(bb)
    if shear:
        w, h = tmp.size
        dx = abs(shear) * h
        tmp = tmp.transform((int(w + dx), h), Image.AFFINE, (1, shear, -dx if shear > 0 else 0, 0, 1, 0), resample=Image.BICUBIC)
    if rotate:
        tmp = tmp.rotate(rotate, expand=True, resample=Image.BICUBIC)
    return tmp


# ================================================================== Akku

def battery():
    L = dims.v('batt_l')
    pts, s, P, b = dims.batt_section()
    W = 4096
    ppm = W / L                       # Pixel je mm entlang der Laenge
    H = int(round(P * ppm))           # Hoehe des Folienbereichs
    img = Image.new('RGB', (W, 4096), (10, 10, 11))
    face = lambda k: (int(b[k][0] * ppm), int(b[k][1] * ppm))  # noqa: E731

    # ---- Unterseite (zum Boden): eigene Grafik, keine Marke
    y0, y1 = face(0)
    pad = int(1.3 * ppm)                 # Rundung der Kanten mitbedrucken
    fy0, fy1 = max(0, y0 - pad), y1 + pad
    fh = fy1 - fy0
    a = np.zeros((fh, W, 3), np.float32)
    xx, yy = np.meshgrid(np.arange(W), np.arange(fh))
    # Verlauf: gelb (hinten unten) -> neongruen (vorn oben)
    t = np.clip(0.55 * xx / W + 0.45 * (1 - yy / fh), 0, 1)
    c0 = np.array([0.97, 0.93, 0.10])
    c1 = np.array([0.40, 0.86, 0.14])
    a[:] = (c0[None, None] * (1 - t[..., None]) + c1[None, None] * t[..., None])
    f = Image.fromarray((a * 255).astype(np.uint8))
    d = ImageDraw.Draw(f, 'RGBA')
    # Wabenmuster in zwei schraegen Baendern (Sechsecke, dunkel mit gruenen Einzelwaben)
    cell = 1.05 * ppm
    rnd = random.Random(7)

    def band(xc, slope, width):
        hx = cell * math.sqrt(3)
        for gy in range(-14, 15):
            for gx in range(-60, 60):
                cx = xc + gx * hx + (hx / 2 if gy % 2 else 0)
                cy = fh * 0.5 + gy * cell * 1.5
                if abs((cy - fh * 0.5) - slope * (cx - xc)) > width or cx < -hx or cx > W + hx or cy < -cell or cy > fh + cell:
                    continue
                r = rnd.random()
                if r < 0.18:
                    continue
                col = (60, 170, 40, 215) if r > 0.82 else (26, 28, 26, 230)
                poly = [(cx + cell * 0.86 * math.cos(math.radians(30 + 60 * j)), cy + cell * 0.86 * math.sin(math.radians(30 + 60 * j))) for j in range(6)]
                d.polygon(poly, fill=col)
    band(W * 0.40, -1.6, fh * 0.50)
    band(W * 0.97, 1.4, fh * 0.40)
    # oberer Rand: dunkles Band
    d.rectangle([0, 0, W, int(fh * 0.07)], fill=(22, 24, 22, 255))
    # weisse Blitzstreifen (Zickzack)
    for (sx, sy, n) in ((W * 0.07, fh * 0.22, 7), (W * 0.40, fh * 0.10, 6), (W * 0.74, fh * 0.86, 6)):
        p = [(sx, sy)]
        for k in range(n):
            p.append((p[-1][0] + rnd.uniform(70, 130), p[-1][1] + (110 if k % 2 == 0 else -80) * rnd.uniform(0.7, 1.1)))
        d.line(p, fill=(255, 255, 255, 230), width=7, joint='curve')
    # grosse Kennzahl '1S' (gelb, kursiv, schwarzer Rand, weisser Hof) und Werte daneben
    h1 = int(fh * 0.70)
    one = text_layer((W, fh * 2), '1S', heavy(h1), (250, 236, 30, 255), stroke=int(h1 * 0.075), stroke_fill=(15, 15, 15, 255), shear=0.24)
    halo = text_layer((W, fh * 2), '1S', heavy(h1), (255, 255, 255, 255), stroke=int(h1 * 0.12), stroke_fill=(255, 255, 255, 255), shear=0.24)
    lx = int(W * 0.50)
    ly = int((fh - one.size[1]) * 0.5)
    f.paste(halo, (lx - (halo.size[0] - one.size[0]) // 2, ly - (halo.size[1] - one.size[1]) // 2), halo)
    f.paste(one, (lx, ly), one)
    h3 = int(fh * 0.46)
    n320 = text_layer((W, fh * 2), '320', heavy(h3), (250, 236, 30, 255), stroke=int(h3 * 0.09), stroke_fill=(15, 15, 15, 255), shear=0.18)
    f.paste(n320, (int(W * 0.035), int(fh * 0.12)), n320)
    x75 = int(W * 0.035) + n320.size[0] + 10
    mah = text_layer((W, fh), 'mAh', bold(int(h3 * 0.36)), (15, 15, 15, 255), shear=0.18)
    f.paste(mah, (x75, int(fh * 0.20)), mah)
    hv = text_layer((W, fh), '3.8V HV', heavy(int(h3 * 0.40)), (15, 15, 15, 255), shear=0.18)
    f.paste(hv, (lx + one.size[0] + int(W * 0.02), int(fh * 0.30)), hv)
    spec = text_layer((W, fh), 'LiHV  1.22Wh', bold(int(fh * 0.17)), (18, 18, 18, 255), shear=0.10)
    f.paste(spec, (int(W * 0.04), int(fh * 0.70)), spec)
    img.paste(f, (0, fy0))

    # ---- Oberseite (zur Platine, auf den Bildern nicht sichtbar): gleiches Grunddesign, Typenschild
    y0, y1 = face(2)
    fy0, fy1 = y0 - pad, y1 + pad
    fh = fy1 - fy0
    g = Image.new('RGB', (W, fh), (20, 21, 20))
    d = ImageDraw.Draw(g, 'RGBA')
    for k in range(0, W, int(cell * 1.5)):
        d.polygon([(k, 0), (k + int(cell * 1.5), 0), (k + cell * 0.75 + fh * 0.4, fh), (k - cell * 0.75 + fh * 0.4, fh)], fill=(70, 175, 40, 255) if (k // int(cell * 1.5)) % 2 else (22, 24, 22, 255))
    d.rectangle([int(W * 0.06), int(fh * 0.18), int(W * 0.94), int(fh * 0.82)], fill=(235, 238, 230, 255))
    tl = text_layer((W, fh), '1S 320mAh 3.8V HV  LiHV', bold(int(fh * 0.24)), (20, 20, 20, 255))
    g.paste(tl, (int(W * 0.09), int(fh * 0.24)), tl)
    t2 = text_layer((W, fh), '1.22Wh   Nicht kurzschliessen   Nicht durchstechen', regular(int(fh * 0.14)), (40, 40, 40, 255))
    g.paste(t2, (int(W * 0.09), int(fh * 0.58)), t2)
    img.paste(g, (0, fy0))

    # ---- Seiten: schwarz mit weisser Linie an der Kante zur Unterseite
    d = ImageDraw.Draw(img)
    for k in (1, 3):
        y0, y1 = face(k)
        d.rectangle([0, y0, W, y1], fill=(14, 14, 15))
        yl = y0 + 10 if k == 1 else y1 - 18
        d.rectangle([0, yl, W, yl + 7], fill=(235, 235, 235))

    # ---- Endkappe (Bereich ab Zeile 2900): Unterseite der Kappe, x = Breite (von unten gelesen: +x links), y = Laenge
    cap_l = dims.v('batt_cap')
    capw = dims.v('batt_w') + 0.3
    cy0 = 2900
    ch = int(cap_l * ppm)
    cw = int(capw * ppm)
    d.rectangle([0, cy0, W, 4096], fill=(12, 12, 13))
    # Kappe ohne Schrift: zwei feine Griffrillen
    for k in (0.42, 0.58):
        d.rectangle([int(cw * 0.12), cy0 + int(ch * k) - 4, int(cw * 0.88), cy0 + int(ch * k) + 4], fill=(30, 30, 32))
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    img.save(os.path.join(OUT, 'battery_albedo.png'), optimize=True)

    # ---- Faltenkarte: weiche Laengsfalten an den Kanten, ein paar Querfalten
    N = 2048
    hgt = np.zeros((N, N), np.float32)
    rng = np.random.default_rng(3)
    yy = np.arange(N)[:, None] / N
    xx = np.arange(N)[None, :] / N
    for k in range(60):
        cx, cy = rng.uniform(0, 1), rng.uniform(0, 0.75)
        ang = rng.uniform(-0.5, 0.5)
        ln = rng.uniform(0.02, 0.08)
        dd = ((xx - cx) * math.cos(ang) + (yy - cy) * math.sin(ang))
        nn = (-(xx - cx) * math.sin(ang) + (yy - cy) * math.cos(ang))
        hgt += np.exp(-(nn / 0.0018) ** 2) * np.exp(-(dd / ln) ** 2) * rng.uniform(0.3, 1.0)
    hgt = np.asarray(Image.fromarray((hgt / max(hgt.max(), 1e-6) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.0)), np.float32) / 255
    gy, gx = np.gradient(hgt)
    s = 6.0
    nx, ny, nz = -gx * s, gy * s, np.ones_like(gx)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    nrm = np.stack([nx / ln, ny / ln, nz / ln], -1) * 0.5 + 0.5
    Image.fromarray((nrm * 255).astype(np.uint8)).save(os.path.join(OUT, 'battery_normal.png'), optimize=True)


# ================================================================== Flugsteuerung

GOLD = (212, 165, 80)
SILK = (236, 236, 232)
MASK = (12, 12, 14)


def pcb():
    S = lay.SIZE
    N = 2048
    ppm = N / S
    img = Image.new('RGB', (2 * N, N), MASK)
    mr = Image.new('RGB', (2 * N, N), (0, 150, 0))      # R Metall, G Rauheit (0,59: matter Loetstopplack, sonst spiegelt die Platine grau)
    d = ImageDraw.Draw(img)
    dm = ImageDraw.Draw(mr)

    def P(u, w, side):
        # Oberseite: links im Atlas, u nach rechts, w nach oben; Unterseite: rechts im Atlas, gespiegelt (von unten gesehen)
        x = (u + S / 2) * ppm
        y = (S / 2 - w) * ppm
        if side == 'bot':
            x = N + (S / 2 - u) * ppm
        return x, y

    def rect(u, w, lu, lw, side, fill, mrfill=None, outline=None, width=0):
        x0, y0 = P(u - lu / 2, w + lw / 2, side)
        x1, y1 = P(u + lu / 2, w - lw / 2, side)
        xa, xb = sorted((x0, x1))
        d.rectangle([xa, y0, xb, y1], fill=fill, outline=outline, width=width)
        if mrfill:
            dm.rectangle([xa, y0, xb, y1], fill=mrfill)

    def dotted(u, w, lu, lw, side):
        """Bestueckungsrahmen wie auf der Platine: nur Eckwinkel (weisser Siebdruck), keine gestrichelte Linie."""
        x0, y0 = P(u - lu / 2, w + lw / 2, side)
        x1, y1 = P(u + lu / 2, w - lw / 2, side)
        xa, xb = sorted((x0, x1))
        ya, yb = sorted((y0, y1))
        g = 3
        arm = min(0.35 * ppm, (xb - xa) * 0.3, (yb - ya) * 0.3)
        for (cx, cy, sx, sy) in ((xa, ya, 1, 1), (xb, ya, -1, 1), (xa, yb, 1, -1), (xb, yb, -1, -1)):
            d.rectangle(sorted_box(cx - g, cy - g, cx + sx * arm, cy + g), fill=SILK)
            d.rectangle(sorted_box(cx - g, cy - g, cx + g, cy + sy * arm), fill=SILK)
        # Pin-1-Punkt
        d.ellipse([xa + 10, ya + 10, xa + 26, ya + 26], fill=SILK)

    def sorted_box(xa, ya, xb, yb):
        return [min(xa, xb), min(ya, yb), max(xa, xb), max(ya, yb)]

    for side in ('top', 'bot'):
        # Leiterbahnen schwach sichtbar unter dem Loetstopplack
        rnd = random.Random(11 if side == 'top' else 12)
        for k in range(140):
            u, w = rnd.uniform(-12, 12), rnd.uniform(-12, 12)
            pts = [P(u, w, side)]
            for j in range(rnd.randint(2, 5)):
                if rnd.random() < 0.5:
                    u += rnd.uniform(-4, 4)
                else:
                    w += rnd.uniform(-4, 4)
                pts.append(P(max(-13, min(13, u)), max(-13, min(13, w)), side))
            d.line(pts, fill=(17, 17, 19), width=rnd.choice((6, 9, 14)))
        # Bohrungen: Goldring um die vier Befestigungsloecher
        for su in (-1, 1):
            for sw in (-1, 1):
                x, y = P(su * lay.HOLE, sw * lay.HOLE, side)
                r = 1.2 * ppm
                d.ellipse([x - r, y - r, x + r, y + r], fill=GOLD)
                dm.ellipse([x - r, y - r, x + r, y + r], fill=(255, 60, 0))
    # Oberseite: Bauteil-Pads, Rahmen aus Punkten, Pads, Zeichen
    for (k, u, w, lu, lw, h) in lay.TOP:
        if k in ('qfn', 'sot') and lu * lw > 6.0:     # nur grosse Bauteile tragen Eckwinkel (aus der Ferne sonst weisses Flimmern)
            dotted(u, w, lu + 0.6, lw + 0.6, 'top')
        if k == 'solder':
            rect(u, w, lu + 0.5, lw + 0.5, 'top', GOLD, (255, 60, 0))
    for (k, u, w, a, bb) in lay.PADS:
        if k == 'rect':
            rect(u, w, a, bb, 'top', GOLD, (255, 55, 0))
        else:
            x, y = P(u, w, 'top')
            r = a * ppm
            d.ellipse([x - r, y - r, x + r, y + r], fill=GOLD)
            dm.ellipse([x - r, y - r, x + r, y + r], fill=(255, 55, 0))
    for (u, w, rot, k) in lay.SMALL:
        lu, lw = (1.0, 0.5) if rot == 0 else (0.5, 1.0)
        rect(u, w, lu + 0.35, lw + 0.25, 'top', (150, 120, 70), (255, 55, 0))
    # Zeichen: Plus/Minus an den Lotkegeln, Pfeil-Logo (Dreieck), Rechtecke, Beschriftung
    x, y = P(11.1, -2.4, 'top')
    s = 0.9 * ppm
    d.rectangle([x - s, y - s * 0.28, x + s, y + s * 0.28], fill=SILK)
    d.rectangle([x - s * 0.28, y - s, x + s * 0.28, y + s], fill=SILK)
    x, y = P(11.1, 4.0, 'top')
    d.rectangle([x - s, y - s * 0.28, x + s, y + s * 0.28], fill=SILK)
    # kein Logo: an seiner Stelle ein Bestueckungsrahmen mit Pin-1-Punkt
    cx, cy = P(6.8, 4.0, 'top')
    q = 1.0 * ppm
    d.rectangle([cx - q, cy - q, cx + q, cy + q], outline=SILK, width=int(0.12 * ppm))
    d.ellipse([cx - q * 0.75, cy - q * 0.75, cx - q * 0.45, cy - q * 0.45], fill=SILK)
    for (u, w) in ((9.6, 3.0), (9.6, 2.2), (5.0, -0.8), (-0.6, 6.6)):
        rect(u, w, 0.9, 0.5, 'top', SILK)
    fnt = bold(int(0.75 * ppm))
    for txt, u, w, rot in (('FC 1S 5IN1', -3.0, -12.2, 0), ('FC-1S V2.1', 1.5, 12.6, 0), ('M1', 12.4, -12.0, 90), ('ELRS', -5.0, -10.4, 0),
                           ('VTX', 0.8, -1.4, 0), ('BOOT', -11.4, 9.6, 90)):
        t = text_layer((1200, 300), txt, fnt, SILK + (255,), rotate=rot)
        x, y = P(u, w, 'top')
        img.paste(t, (int(x - t.size[0] / 2), int(y - t.size[1] / 2)), t)
    # Unterseite
    for (k, u, w, lu, lw, h) in lay.BOTTOM:
        dotted(u, w, lu + 0.5, lw + 0.5, 'bot')
    for (u, w, rot, k) in lay.BOTTOM_SMALL:
        rect(u, w, 1.3, 0.9, 'bot', (150, 120, 70), (255, 55, 0))
    # Motorstecker-Pads und Beschriftung M1..M4 an den Kantenmitten
    for i, (eu, ew) in enumerate(((0, 1), (1, 0), (0, -1), (-1, 0))):
        u, w = eu * 12.2, ew * 12.2
        for j in (-1, 0, 1):
            du, dw = (j * 1.25, 0) if eu == 0 else (0, j * 1.25)
            rect(u + du, w + dw, 0.7, 0.7, 'bot', GOLD, (255, 55, 0))
        t = text_layer((300, 200), 'M%d' % (i + 1), fnt, SILK + (255,))
        x, y = P(eu * 9.8 + ew * 3.2, ew * 9.8 + eu * 3.2, 'bot')
        img.paste(t, (int(x - t.size[0] / 2), int(y - t.size[1] / 2)), t)
    for txt, u, w in (('+', 10.8, 10.0), ('-', 8.6, 11.6)):
        t = text_layer((300, 300), txt, bold(int(1.4 * ppm)), SILK + (255,))
        x, y = P(u, w, 'bot')
        img.paste(t, (int(x - t.size[0] / 2), int(y - t.size[1] / 2)), t)
    img.save(os.path.join(OUT, 'pcb_albedo.png'), optimize=True)
    mr.resize((2048, 1024), Image.LANCZOS).save(os.path.join(OUT, 'pcb_mr.png'), optimize=True)


def campcb():
    N = 1024
    img = Image.new('RGB', (N, N), MASK)
    mr = Image.new('RGB', (N, N), (0, 150, 0))
    d = ImageDraw.Draw(img)
    dm = ImageDraw.Draw(mr)
    # drei Goldpads oben, Beschriftung laengs, ein paar Pads
    for k in range(3):
        x = 300 + k * 140
        d.ellipse([x - 48, 70, x + 48, 166], fill=GOLD)
        dm.ellipse([x - 48, 70, x + 48, 166], fill=(255, 55, 0))
    t = text_layer((1400, 300), 'CM65-HD 2508', regular(60), SILK + (255,), rotate=90)
    img.paste(t, (N - 160, 260), t)
    for (x, y) in ((200, 520), (260, 520), (200, 640), (420, 700), (520, 380)):
        d.rectangle([x, y, x + 50, y + 26], fill=(150, 120, 70))
    d.rectangle([300, 420, 520, 640], outline=SILK, width=8)
    img.save(os.path.join(OUT, 'campcb_albedo.png'), optimize=True)
    mr.save(os.path.join(OUT, 'campcb_mr.png'), optimize=True)


# ================================================================== Motorglocke

def bell():
    W, H = 2048, 512
    rng = np.random.default_rng(5)
    # gebuerstetes Aluminium: feine waagrechte Riefen (der Mantel wird waagrecht abgerollt)
    base = 214 + rng.normal(0, 7, (H, 1)) * np.ones((1, W)) + rng.normal(0, 3, (H, W))
    a = np.clip(np.stack([base, base + 1, base + 4], -1), 0, 255).astype(np.uint8)
    img = Image.fromarray(a).filter(ImageFilter.GaussianBlur((2.0, 0.4)))
    mr = Image.new('RGB', (W, H), (255, 56, 0))
    d = ImageDraw.Draw(img)
    dm = ImageDraw.Draw(mr)
    ink = (52, 70, 95, 255)          # gelasert, dunkel blaugrau
    t1 = text_layer((3000, 900), '0702', heavy(330), ink, shear=0.2)
    t2 = text_layer((3000, 900), '25000KV', bold(150), ink, shear=0.2)
    # eigene Marke statt Schriftzug: drei schraege Balken (Umriss), wie auf der grossen Drohne
    t3 = Image.new('RGBA', (700, 420), (0, 0, 0, 0))
    dd = ImageDraw.Draw(t3)
    for k in range(3):
        x0 = 40 + k * 190
        dd.polygon([(x0 + 120, 30), (x0 + 220, 30), (x0 + 100, 390), (x0, 390)], outline=ink, width=14)
    x = 120
    img.paste(t1, (x, int(H * 0.5 - t1.size[1] * 0.62)), t1)
    img.paste(t2, (x + 30, int(H * 0.5 + t1.size[1] * 0.42)), t2)
    img.paste(t3, (1160, int(H * 0.5 - t3.size[1] / 2)), t3)
    for t, (px, py) in ((t1, (x, int(H * 0.5 - t1.size[1] * 0.62))), (t2, (x + 30, int(H * 0.5 + t1.size[1] * 0.42))),
                        (t3, (1160, int(H * 0.5 - t3.size[1] / 2)))):
        m = t.split()[3]
        dm.bitmap((px, py), m, fill=(150, 120, 0))
    img.save(os.path.join(OUT, 'motor_bell_albedo.png'), optimize=True)
    mr.save(os.path.join(OUT, 'motor_bell_mr.png'), optimize=True)


def propblur():
    N = 512
    yy, xx = np.mgrid[0:N, 0:N]
    r = np.hypot(xx - N / 2 + 0.5, yy - N / 2 + 0.5) / (N / 2)
    # Blattflaeche ueberstreicht r 0.16..1.0; aussen breiter (Blatttiefe), zur Mitte duenner; weicher Rand
    a = np.clip((r - 0.12) / 0.06, 0, 1) * np.clip((1.0 - r) / 0.035, 0, 1)
    a = a * (0.22 + 0.16 * np.clip(r, 0, 1))
    ang = np.arctan2(yy - N / 2, xx - N / 2)
    a *= 1.0 + 0.10 * np.cos(ang * 3)          # drei Blaetter: leichte Helligkeitsschwankung
    rgb = np.stack([np.full_like(a, 0.92), np.full_like(a, 0.94), np.full_like(a, 0.97)], -1)
    out = np.concatenate([rgb, a[..., None]], -1)
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'propblur.png'), optimize=True)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    battery()
    pcb()
    campcb()
    bell()
    propblur()
    for f in sorted(os.listdir(OUT)):
        print(f, os.path.getsize(os.path.join(OUT, f)) // 1024, 'KB')
