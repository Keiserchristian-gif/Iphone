"""Texturen fuer ERA 5 O4 MEPS, alle prozedural bzw. als selbst gezeichnete Vektorgrafik erzeugt (keine Fotos, nichts
ausgeschnitten). Ausgabe: out/textures/*.png (nicht eingecheckt; reproduzierbar mit diesem Skript).

Aufruf:  python make_textures.py [--scale 0.5]   (--scale verkleinert alles fuer schnelle Proben)

Schriftzuege (Wunsch des Nutzers fuer dieses Modell: Originalbeschriftungen von MEPS und DJI) sind nachgezeichnete Vektor-
formen bzw. Systemschriften (Inter, DejaVu) in Anlehnung an die Produktbilder. Vor einer Veroeffentlichung entfernen
(Markenzeichen Dritter), siehe docs/drohnen/ERA5_MODELL.md.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'out', 'textures')
SC = float(sys.argv[sys.argv.index('--scale') + 1]) if '--scale' in sys.argv else 1.0
RNG = np.random.default_rng(7)

FONT_DIRS = ['/usr/share/fonts/opentype/inter', '/usr/share/fonts/truetype/dejavu', '/usr/share/fonts/truetype/liberation',
             '/System/Library/Fonts', '/Library/Fonts']


def font(names, size):
    for d in FONT_DIRS:
        for n in names:
            p = os.path.join(d, n)
            if os.path.exists(p):
                return ImageFont.truetype(p, int(size))
    return ImageFont.load_default()


def px(n):
    return max(8, int(round(n * SC)))


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    p = os.path.join(OUT, name)
    img.save(p, optimize=True)
    print('  ', name, img.size)
    return p


def to8(a):
    return Image.fromarray(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8))


def normal_from_height(h, strength):
    """Hoehenfeld (0..1, kachelbar) -> Tangentenraum-Normalmap (OpenGL-Konvention, Y nach oben; Unity und Blender)."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    n = np.stack([-dx, dy, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return to8(n * 0.5 + 0.5)


def blur_wrap(a, r):
    """Kachelbare Weichzeichnung (Gauss ueber FFT)."""
    if r <= 0:
        return a
    H, W = a.shape
    fy = np.fft.fftfreq(H)[:, None]
    fx = np.fft.fftfreq(W)[None, :]
    g = np.exp(-2 * (math.pi * r) ** 2 * (fx ** 2 + fy ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


def noise(H, W, r, rng=RNG):
    n = blur_wrap(rng.standard_normal((H, W)), r)
    return (n - n.mean()) / (n.std() + 1e-9)


# ------------------------------------------------------------------ Carbon (Leinwand-Optik 3K, wie auf den Rahmenfotos)

def carbon():
    """Kachel 16 x 16 mm (8 Rovings je 2 mm), 128 px/mm bei 2048 px. Albedo schwarz/anthrazit mit Faserstreifen, Hoehe aus der
    Wellung der Rovings, Rauheit (Klarlack, leicht matt). Kachelbar."""
    N = px(2048)
    tows = 8
    t = N // tows
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    cx = (x % t) / t
    cy = (y % t) / t
    ix = (x // t).astype(int)
    iy = (y // t).astype(int)
    warp_up = ((ix + iy) % 2 == 0)                         # Leinwandbindung: Kette oben auf jedem zweiten Feld
    # Faserstreifen: feine Linien entlang der Roving-Richtung
    fib_x = noise(N, N, 0.6) * 0.5 + noise(N, N, 2.0) * 0.5
    fib_x = blur_wrap(fib_x, 0)
    fibers_h = np.sin((y / N * tows * 2 * math.pi) * 7.0 + noise(N, N, 6) * 1.5) * 0.15
    fibers_v = np.sin((x / N * tows * 2 * math.pi) * 7.0 + noise(N, N, 6) * 1.5) * 0.15
    streak_h = blur_wrap(RNG.standard_normal((N, N)), 0.8)
    streak_h = np.real(np.fft.ifft2(np.fft.fft2(streak_h) * np.exp(-((np.fft.fftfreq(N)[None, :] * 40) ** 2))))   # lang in x
    streak_v = blur_wrap(RNG.standard_normal((N, N)), 0.8)
    streak_v = np.real(np.fft.ifft2(np.fft.fft2(streak_v) * np.exp(-((np.fft.fftfreq(N)[:, None] * 40) ** 2))))   # lang in y
    streak_h /= streak_h.std() + 1e-9
    streak_v /= streak_v.std() + 1e-9
    # Rovinghoehe: Linse quer zur Faser, Senke an den Kreuzungen
    bulge_h = np.sin(np.pi * cy) ** 0.6 * (0.55 + 0.45 * np.sin(np.pi * cx))
    bulge_v = np.sin(np.pi * cx) ** 0.6 * (0.55 + 0.45 * np.sin(np.pi * cy))
    h = np.where(warp_up, bulge_h, bulge_v)
    h = h + np.where(warp_up, fibers_h + streak_h * 0.04, fibers_v + streak_v * 0.04)
    h = blur_wrap(h, 1.2)
    # Helligkeit: Rovings reflektieren je nach Richtung verschieden (Anisotropie der Fasern) -> Schachbrett schwarz/anthrazit
    base = np.where(warp_up, 0.050, 0.095)
    tone = base + np.where(warp_up, streak_h, streak_v) * 0.010 + (h - h.mean()) * 0.02
    edge = np.minimum(np.minimum(cx, 1 - cx), np.minimum(cy, 1 - cy))
    tone = tone * (0.75 + 0.25 * np.clip(edge * 12, 0, 1))      # dunkle Fugen zwischen den Rovings
    alb = np.stack([tone * 0.98, tone, tone * 1.06], -1)
    save(to8(np.clip(alb, 0, 1) ** (1 / 2.2)), 'carbon_albedo.png')
    save(normal_from_height((h - h.min()) / (np.ptp(h) + 1e-9), 3.0), 'carbon_normal.png')
    rough = 0.34 + 0.06 * noise(N, N, 3) + np.where(warp_up, 0.0, 0.05) + 0.08 * (1 - np.clip(edge * 10, 0, 1))
    save(to8(np.clip(rough, 0, 1)), 'carbon_rough.png')
    # Unity-Maske (R: metallic 0, G: AO 1, A: smoothness), siehe export_game.py
    m = np.stack([np.zeros_like(rough), np.ones_like(rough), np.zeros_like(rough), 1 - np.clip(rough, 0, 1)], -1)
    save(Image.fromarray(np.clip(m * 255, 0, 255).astype(np.uint8), 'RGBA'), 'carbon_mask.png')


def carbon_edge():
    """Schnittkante: Lagen parallel zur Plattenebene (v-Richtung = Dicke), Faserenden als Punkte, gefraeste Riefen. 2 mm Dicke
    entsprechen 1 UV-Einheit / 2 (siehe e5frame: uv_box mit scale 0.5)."""
    N = px(1024)
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    layers = 10
    ly = (y / N * layers) % 1.0
    li = (y / N * layers).astype(int)
    cross = (li % 2 == 0)
    dots = (blur_wrap(RNG.standard_normal((N, N)), 0.7) > 1.2).astype(float) * cross
    tone = np.where(cross, 0.07, 0.11) + 0.02 * noise(N, N, 1.0) + dots * 0.08
    tone *= 0.8 + 0.2 * np.sin(np.pi * ly) ** 0.3
    mill = np.sin(x / N * 2 * math.pi * 90 + noise(N, N, 20) * 2) * 0.5 + 0.5
    tone += mill * 0.012
    alb = np.stack([tone, tone, tone * 1.04], -1)
    save(to8(np.clip(alb, 0, 1) ** (1 / 2.2)), 'carbon_edge_albedo.png')
    h = np.sin(np.pi * ly) * 0.3 + mill * 0.3 + dots * 0.4 + 0.05 * noise(N, N, 1.5)
    save(normal_from_height((h - h.min()) / np.ptp(h), 2.0), 'carbon_edge_normal.png')


def lipo_pad():
    """Ultra-Sticky-Akkupad: weiche Noppen im versetzten Raster (Teilung 1,6 mm), schwarz, gummiartig. Kachel 12,8 mm."""
    N = px(1024)
    pitch = N / 8
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    row = np.floor(y / (pitch * 0.866)).astype(int)
    yy = (y / (pitch * 0.866)) % 1.0 * pitch * 0.866
    xx = (x + (row % 2) * pitch * 0.5) % pitch
    d = np.hypot(xx - pitch * 0.5, yy - pitch * 0.866 * 0.5) / (pitch * 0.33)
    h = np.clip(1 - d * d, 0, 1) ** 0.6
    h = h + 0.03 * noise(N, N, 1)
    save(normal_from_height(h, 6.0), 'pad_normal.png')
    tone = 0.035 + 0.02 * h
    save(to8(np.stack([tone, tone, tone * 1.05], -1) ** (1 / 2.2)), 'pad_albedo.png')


def webbing():
    """Nylon-Kevlar-Gurtband (Koeperbindung) und Flauschseite des Klettbands. Kachel 8 mm."""
    N = px(1024)
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    k = 40
    tw = ((x + y) / N * k) % 1.0
    weft = np.sin(y / N * 2 * math.pi * k) * 0.5 + 0.5
    h = 0.6 * np.sin(np.pi * tw) + 0.4 * weft + 0.05 * noise(N, N, 1)
    save(normal_from_height(h, 4.0), 'strap_normal.png')
    tone = 0.03 + 0.025 * h + 0.004 * noise(N, N, 4)
    save(to8(np.stack([tone, tone, tone * 1.08], -1) ** (1 / 2.2)), 'strap_albedo.png')
    # Klett (Haken-/Flauschseite): wirre Schlingen
    hl = np.zeros((N, N))
    for _ in range(int(2600 * SC * SC) + 200):
        cx, cy = RNG.uniform(0, N, 2)
        r = RNG.uniform(6, 16) * SC + 2
        a0 = RNG.uniform(0, 2 * math.pi)
        for t in np.linspace(0, math.pi * 1.2, 24):
            xx = int(cx + r * math.cos(a0 + t)) % N
            yy = int(cy + r * math.sin(a0 + t)) % N
            hl[yy, xx] += 1
    hl = blur_wrap(hl, 1.0)
    hl = hl / (hl.max() + 1e-9)
    save(normal_from_height(hl, 8.0), 'velcro_normal.png')


def fdm_tpu():
    """Gedrucktes TPU (Antennenhalter, Kamera-Einsaetze, Kabelhalter): Schichtlinien 0,2 mm, matt. Kachel 4 mm (v = Hoehe)."""
    N = px(512)
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    lay = np.sin(y / N * 2 * math.pi * 20) * 0.5 + 0.5
    h = lay ** 0.7 + 0.08 * noise(N, N, 2)
    save(normal_from_height(h, 2.5), 'tpu_normal.png')


def molded():
    """Spritzguss-Nylon und eloxiertes Alu: feine Erodierstruktur (VDI 27 aehnlich). Kachel 4 mm."""
    N = px(512)
    h = noise(N, N, 1.2) * 0.6 + noise(N, N, 3.0) * 0.4
    save(normal_from_height((h - h.min()) / np.ptp(h), 1.2), 'grain_normal.png')


# ------------------------------------------------------------------ Motor MEPS SZ2207 V2: Beschriftung der Glocke

def meps_logo(d, x, y, h, fill):
    """MEPS-Schriftzug nach dem Produktbild nachgezeichnet: kantige, leicht geneigte Buchstaben; M aus zwei Schraegbalken mit
    Mittelspitze, E mit kurzem Mittelstrich, P mit offener Schale, S aus Schraegsegmenten. h = Versalhoehe in Pixeln."""
    s = h / 10.0
    sk = 0.18                                        # Neigung
    w = 1.9 * s                                       # Strichstaerke

    def P(px_, py_):
        return (x + (px_ + (10 - py_) * sk) * s, y + py_ * s)

    def poly(pts):
        d.polygon([P(a, b) for a, b in pts], fill=fill)
    # M
    poly([(0, 10), (2.2, 0), (4.0, 0), (5.0, 4.2), (7.0, 0), (9.0, 0), (6.8, 10), (5.0, 10), (6.2, 4.8), (4.6, 7.8), (3.6, 7.8), (2.9, 4.8), (1.8, 10)])
    ox = 10.6
    # E
    poly([(ox + 0.0, 10), (ox + 2.2, 0), (ox + 8.2, 0), (ox + 7.8, 1.9), (ox + 3.9, 1.9), (ox + 3.6, 4.0), (ox + 7.0, 4.0), (ox + 6.6, 5.9),
          (ox + 3.2, 5.9), (ox + 2.8, 8.1), (ox + 6.9, 8.1), (ox + 6.5, 10)])
    ox = 19.6
    # P
    poly([(ox + 0.0, 10), (ox + 2.2, 0), (ox + 7.8, 0), (ox + 9.2, 1.2), (ox + 8.4, 4.8), (ox + 6.6, 6.0), (ox + 3.0, 6.0), (ox + 2.1, 10)])
    d.polygon([P(ox + 3.6, 4.1), P(ox + 4.1, 1.9), P(ox + 6.8, 1.9), P(ox + 7.0, 2.4), P(ox + 6.6, 3.7), P(ox + 6.1, 4.1)], fill=(0, 0, 0, 0))
    ox = 29.6
    # S
    poly([(ox + 0.0, 10), (ox + 0.4, 8.1), (ox + 5.6, 8.1), (ox + 6.0, 6.0), (ox + 1.9, 6.0), (ox + 0.6, 4.8), (ox + 1.4, 1.2), (ox + 2.8, 0),
          (ox + 9.4, 0), (ox + 9.0, 1.9), (ox + 3.9, 1.9), (ox + 3.5, 4.0), (ox + 7.4, 4.0), (ox + 8.8, 5.2), (ox + 8.0, 8.8), (ox + 6.6, 10)])
    return x + 41 * s


def bell_decal():
    """Abwicklung der Glockenwand (Umfang 90,9 mm x Hoehe 16 mm): 90 px/mm bei 8192 px Breite. Maske weiss = gelasertes,
    blankes Aluminium (graue Schrift), schwarz = gruene Eloxalschicht. u = 0 bei Winkel 0 (+X), gegen den Uhrzeigersinn.
    Lage auf dem Motor (Produktbild): SZ2207 vorn unterhalb der Ringnut, rechts daneben ein II-Kasten, KV1750 und Pruefzeichen;
    MEPS gegenueber."""
    W = px(8192)
    H = int(W * 16.0 / 90.89)
    ss = 2
    img = Image.new('L', (W * ss, H * ss), 0)
    d = ImageDraw.Draw(img)
    mm = W * ss / 90.89
    zf = lambda z: (16.0 - z) * mm          # noqa: E731  z in mm ueber der Glockenunterkante (Abwicklung beginnt dort)
    big = font(['InterDisplay-SemiBold.otf', 'Inter-SemiBold.otf', 'DejaVuSans-Bold.ttf'], 4.2 * mm)
    # SZ2207: Mitte bei u = 0.25 (Winkel 90 Grad), Versalhoehe 3,05 mm, untere Kante 1,0 mm ueber der Glockenkante
    txt = 'SZ2207'
    lay = Image.new('L', (int(40 * mm), int(8 * mm)), 0)
    ld = ImageDraw.Draw(lay)
    ld.text((0, 0), txt, font=big, fill=255)
    bb = lay.getbbox()
    lay = lay.crop(bb)
    capw = lay.width * (3.05 * mm / lay.height)
    lay = lay.resize((int(capw * 1.22), int(3.05 * mm)), Image.LANCZOS)    # breiter: auf dem Produktbild ~15 mm Bogen
    cx = 0.25 * W * ss
    x0 = int(cx - lay.width * 0.78)
    y0 = int(zf(2.9 + 3.05))
    img.paste(255, (x0, y0), lay)
    # II-Kasten + KV1750 (kursiv) und Pruefzeichen
    xr = x0 + lay.width + int(0.45 * mm)
    bx = int(1.05 * mm)
    yt = y0 + int(0.05 * mm)
    d.rectangle([xr, yt, xr + bx, yt + int(1.15 * mm)], fill=255)
    d.rectangle([xr + int(0.28 * mm), yt + int(0.22 * mm), xr + int(0.40 * mm), yt + int(0.93 * mm)], fill=0)
    d.rectangle([xr + int(0.62 * mm), yt + int(0.22 * mm), xr + int(0.74 * mm), yt + int(0.93 * mm)], fill=0)
    small = font(['Inter-LightItalic.otf', 'Inter-Italic.otf', 'DejaVuSans-Oblique.ttf'], 1.55 * mm)
    d.text((xr + bx + int(0.25 * mm), yt - int(0.30 * mm)), 'KV1750', font=small, fill=255)
    tiny = font(['Inter-Regular.otf', 'DejaVuSans.ttf'], 0.95 * mm)
    d.text((xr, yt + int(1.55 * mm)), 'FC CE', font=tiny, fill=255)
    d.text((xr + int(2.6 * mm), yt + int(1.55 * mm)), 'RoHS ♻', font=font(['DejaVuSans.ttf'], 0.85 * mm), fill=255)
    # MEPS gegenueber (u = 0.75), Hoehe 3,0 mm, mit (R)
    hcap = 3.6 * mm
    lw = 41 * hcap / 10
    xm = 0.75 * W * ss - lw / 2
    ym = zf(2.7 + 3.6)
    tmp = Image.new('RGBA', img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    meps_logo(td, xm, ym, hcap, (255, 255, 255, 255))
    a = np.asarray(tmp)[..., 3]
    img = Image.fromarray(np.maximum(np.asarray(img), a))
    d = ImageDraw.Draw(img)
    rr = 0.45 * mm
    cxr, cyr = xm + lw + 0.5 * mm, ym + 0.1 * mm
    d.ellipse([cxr - rr, cyr - rr, cxr + rr, cyr + rr], outline=255, width=max(1, int(0.07 * mm)))
    d.text((cxr - rr * 0.55, cyr - rr * 0.9), 'R', font=font(['Inter-Bold.otf', 'DejaVuSans-Bold.ttf'], 0.6 * mm), fill=255)
    img = img.resize((W, H), Image.LANCZOS)
    save(img, 'motor_bell_decal.png')


def stator_windings():
    """Fuer die LOD-Stufen: Kupferwicklung als Normal-/Albedo-Streifen (Draht 0,4 mm). Kachel 4 x 4 mm."""
    N = px(512)
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    k = 10
    w = (y / N * k + 0.08 * np.sin(x / N * 2 * math.pi)) % 1.0
    h = np.sqrt(np.clip(1 - (2 * w - 1) ** 2, 0, 1))
    save(normal_from_height(h, 5.0), 'copper_normal.png')


# ------------------------------------------------------------------ DJI O4 Air Unit Pro: Aufdrucke

def dji_logo(d, x, y, h, fill):
    """Kleinbuchstaben 'dji' wie im DJI-Logo nachgezeichnet: fette, geneigte Formen, d mit runder Schale und hohem Stamm,
    j mit Unterlaenge nach links, i kurz; Punkte als Parallelogramme. h = Hoehe des Stamms von d."""
    s = h / 10.0
    sk = 0.22

    def P(a, b):
        return (x + (a + (10 - b) * sk) * s, y + b * s)
    # d: Stamm
    d.polygon([P(5.2, 0), P(7.4, 0), P(7.4, 10), P(5.2, 10)], fill=fill)
    # d: Schale (Rechteck mit runder linker Seite)
    for k in range(40):
        a = math.pi / 2 + math.pi * k / 39
        pass
    pts = [P(5.6, 3.4)]
    for k in range(25):
        a = math.pi / 2 + math.pi * k / 24
        pts.append(P(2.9 + 2.9 * math.cos(a), 6.7 - 3.3 * math.sin(a)))
    pts.append(P(5.6, 10))
    d.polygon(pts, fill=fill)
    pts = []
    for k in range(25):
        a = math.pi / 2 + math.pi * k / 24
        pts.append(P(3.2 + 1.2 * math.cos(a), 6.7 - 1.45 * math.sin(a)))
    pts += [P(5.25, 8.15), P(5.25, 5.25)]
    d.polygon(pts, fill=(0, 0, 0, 0))
    # j: Stamm mit Unterlaenge
    d.polygon([P(8.1, 3.4), P(10.3, 3.4), P(10.3, 11.0), P(9.2, 12.6), P(6.9, 12.6), P(7.3, 10.9), P(8.1, 10.9)], fill=fill)
    d.polygon([P(8.1, 0.2), P(10.3, 0.2), P(10.3, 2.4), P(8.1, 2.4)], fill=fill)
    # i
    d.polygon([P(11.0, 3.4), P(13.2, 3.4), P(13.2, 10), P(11.0, 10)], fill=fill)
    d.polygon([P(11.0, 0.2), P(13.2, 0.2), P(13.2, 2.4), P(11.0, 2.4)], fill=fill)


def o4_labels():
    """Atlas 2048 x 2048 (Maske weiss = Aufdruck): Feld A (oben links, 1024 px = 20 mm) Deckel der Air Unit: dji-Logo,
    O4 AIR UNIT / PRO, USB-Symbol; Feld B (oben rechts) Kamera-Seite '1/1.3 F2.8'; Feld C (unten links) Antennenkappe 'dji';
    Feld D (unten rechts) Seitenaufdruck 'ANTENNA' mit Pfeil."""
    N = px(2048)
    ss = 2
    img = Image.new('RGBA', (N * ss, N * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    Q = N * ss // 2
    mm = Q / 20.0
    W = (255, 255, 255, 255)
    # A: Deckel-Label (Mittelfeld 14 x 12 mm um die Mitte)
    dji_logo(d, Q * 0.5 - 2.35 * mm, Q * 0.5 - 4.6 * mm, 3.4 * mm, W)
    f1 = font(['Inter-SemiBold.otf', 'DejaVuSans-Bold.ttf'], 1.15 * mm)
    for i, t in enumerate(['O4 AIR UNIT', 'PRO']):
        bb = d.textbbox((0, 0), t, font=f1)
        d.text((Q * 0.5 - (bb[2] - bb[0]) / 2, Q * 0.5 + 0.6 * mm + i * 1.45 * mm), t, font=f1, fill=W)
    # USB-Symbol (Dreizack) rechts unten im Feld A
    ux, uy = Q * 0.5 + 6.4 * mm, Q * 0.5 + 1.6 * mm
    lw = max(2, int(0.16 * mm))
    d.line([(ux, uy + 1.6 * mm), (ux, uy - 1.2 * mm)], fill=W, width=lw)
    d.polygon([(ux - 0.3 * mm, uy - 1.0 * mm), (ux + 0.3 * mm, uy - 1.0 * mm), (ux, uy - 1.5 * mm)], fill=W)
    d.line([(ux, uy + 0.9 * mm), (ux - 0.7 * mm, uy + 0.3 * mm), (ux - 0.7 * mm, uy - 0.2 * mm)], fill=W, width=lw)
    d.ellipse([ux - 0.95 * mm, uy - 0.45 * mm, ux - 0.45 * mm, uy + 0.05 * mm], fill=W)
    d.line([(ux, uy + 0.5 * mm), (ux + 0.7 * mm, uy - 0.1 * mm), (ux + 0.7 * mm, uy - 0.5 * mm)], fill=W, width=lw)
    d.rectangle([ux + 0.5 * mm, uy - 0.75 * mm, ux + 0.9 * mm, uy - 0.35 * mm], fill=W)
    d.ellipse([ux - 0.3 * mm, uy + 1.45 * mm, ux + 0.3 * mm, uy + 2.05 * mm], fill=W)
    # B: Kamera '1/1.3' 'F2.8' (zweizeilig, 1,6 mm Schrift)
    f2 = font(['Inter-Medium.otf', 'DejaVuSans.ttf'], 1.7 * mm)
    d.text((Q + Q * 0.5 - 2.2 * mm, Q * 0.5 - 2.4 * mm), '1/1.3', font=f2, fill=W)
    d.text((Q + Q * 0.5 - 2.2 * mm, Q * 0.5 - 0.2 * mm), 'F2.8', font=f2, fill=W)
    # C: Antennenkappe (geprägtes 'dji', 5 mm hoch)
    dji_logo(d, Q * 0.5 - 3.5 * mm, Q + Q * 0.5 - 2.5 * mm, 5.0 * mm, W)
    # D: 'ANTENNA' mit Pfeil
    f3 = font(['Inter-Bold.otf', 'DejaVuSans-Bold.ttf'], 1.0 * mm)
    d.text((Q + Q * 0.5 - 4.0 * mm, Q + Q * 0.5 - 0.6 * mm), 'ANTENNA', font=f3, fill=W)
    d.polygon([(Q + Q * 0.5 + 1.0 * mm, Q + Q * 0.5 + 0.9 * mm), (Q + Q * 0.5 + 1.0 * mm, Q + Q * 0.5 + 1.7 * mm),
               (Q + Q * 0.5 + 1.6 * mm, Q + Q * 0.5 + 1.3 * mm)], fill=W)
    a = np.asarray(img.resize((N, N), Image.LANCZOS))[..., 3]
    save(Image.fromarray(a), 'o4_labels.png')


# ------------------------------------------------------------------ Akku 6S 1300 (neutrale Beispielbeschriftung)

def battery_wrap():
    """Schrumpfschlauch-Abwicklung 2048 x 1024: oben (v 0.5..1) Etikett der Oberseite, unten Seitenflaechen mit den sechs
    Zellkanten. Keine Marke: nur Zellzahl, Kapazitaet, Spannung, C-Rate (Beispielkonfiguration)."""
    W, H = px(2048), px(1024)
    img = Image.new('RGB', (W, H), (18, 18, 20))
    d = ImageDraw.Draw(img)
    # Seiten: sechs Zellen als leicht hellere Baender (Folie liegt auf den Pouch-Zellen)
    for i in range(6):
        y0 = H * 0.5 + i * (H * 0.5 / 6)
        d.rectangle([0, y0 + 3, W, y0 + H * 0.5 / 6 - 3], fill=(30, 30, 33))
    # Oberseite: Etikett
    d.rectangle([W * 0.06, H * 0.06, W * 0.94, H * 0.44], fill=(26, 26, 29))
    f = font(['InterDisplay-Bold.otf', 'Inter-Bold.otf', 'DejaVuSans-Bold.ttf'], H * 0.11)
    d.text((W * 0.10, H * 0.10), '6S 1300mAh', font=f, fill=(225, 225, 228))
    f2 = font(['Inter-Medium.otf', 'DejaVuSans.ttf'], H * 0.06)
    d.text((W * 0.10, H * 0.26), '22.2V  150C  28.86Wh', font=f2, fill=(200, 200, 205))
    d.rectangle([W * 0.70, H * 0.12, W * 0.90, H * 0.22], fill=(210, 40, 40))
    d.text((W * 0.72, H * 0.135), 'LiPo', font=f2, fill=(255, 255, 255))
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    save(img, 'battery_wrap.png')


# ------------------------------------------------------------------ Leiterplatten (Beispiel-Stack, Lack schwarz, Pads gold)

def pcb(name, title, esc=False):
    """Platine 36 x 36 mm, 56 px/mm. Albedo: schwarzer Loetstopplack, Bestueckungsdruck weiss, Pads ENIG-gold; Maske A =
    metallisch (Pads). Die grossen Bauteile sind echte Geometrie (e5elec.py), hier nur Lack, Leiterbahnen, Druck, Pads."""
    N = px(2048)
    mm = N / 36.0
    img = Image.new('RGB', (N, N), (14, 15, 16))
    met = Image.new('L', (N, N), 0)
    d = ImageDraw.Draw(img)
    dm = ImageDraw.Draw(met)
    rng = np.random.default_rng(3 if esc else 5)
    # Leiterbahnen (unter Lack, nur leicht sichtbar)
    for _ in range(140):
        x, y = rng.uniform(4, 32, 2) * mm
        pts = [(x, y)]
        for _k in range(4):
            if rng.random() < 0.5:
                x += rng.uniform(-6, 6) * mm
            else:
                y += rng.uniform(-6, 6) * mm
            pts.append((x, y))
        d.line(pts, fill=(22, 23, 25), width=max(1, int(0.25 * mm)))
    gold = (196, 160, 82)

    def pad(x, y, w, h, r=0.0):
        box = [x * mm, y * mm, (x + w) * mm, (y + h) * mm]
        if r > 0:
            d.rounded_rectangle(box, radius=r * mm, fill=gold)
            dm.rounded_rectangle(box, radius=r * mm, fill=255)
        else:
            d.rectangle(box, fill=gold)
            dm.rectangle(box, fill=255)
    # Befestigungsloecher 30,5 mm mit Kupferring
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = 18 + sx * 15.25, 18 + sy * 15.25
            r1, r2 = 2.6, 1.6
            d.ellipse([(cx - r1) * mm, (cy - r1) * mm, (cx + r1) * mm, (cy + r1) * mm], fill=gold)
            dm.ellipse([(cx - r1) * mm, (cy - r1) * mm, (cx + r1) * mm, (cy + r1) * mm], fill=255)
            d.ellipse([(cx - r2) * mm, (cy - r2) * mm, (cx + r2) * mm, (cy + r2) * mm], fill=(5, 5, 5))
    if esc:
        # Motorpads an den Ecken (je drei), Akkupads hinten
        for (cx, cy, ang) in ((4.2, 9.5, 0), (31.8, 9.5, 0), (4.2, 26.5, 0), (31.8, 26.5, 0)):
            for k in range(3):
                pad(cx - 1.4, cy - 4.2 + k * 2.9, 2.8, 2.1, 0.4)
        pad(12.5, 31.2, 4.6, 3.4, 0.6)
        pad(19.0, 31.2, 4.6, 3.4, 0.6)
    else:
        # FC: Loetpads am Rand (UART, 5V/9V, GND, Kamera, Empfaenger)
        for k in range(8):
            pad(6.5 + k * 2.9, 1.6, 1.6, 2.2, 0.3)
            pad(6.5 + k * 2.9, 32.2, 1.6, 2.2, 0.3)
        for k in range(5):
            pad(1.6, 9.5 + k * 3.4, 2.2, 1.6, 0.3)
            pad(32.2, 9.5 + k * 3.4, 2.2, 1.6, 0.3)
    # Bestueckungsdruck
    f = font(['Inter-Bold.otf', 'DejaVuSans-Bold.ttf'], 1.5 * mm)
    fs = font(['Inter-Medium.otf', 'DejaVuSans.ttf'], 0.8 * mm)
    d.text((10.5 * mm, (29.4 if esc else 27.0) * mm), title, font=f, fill=(232, 232, 232))
    labels = ['M1', 'M2', 'M3', 'M4'] if esc else ['5V', 'G', 'R2', 'T2', 'SDA', 'SCL', '9V', 'CAM', 'LED', 'BZ-']
    for i, t in enumerate(labels):
        if esc:
            x, y = ((5.8, 4.2), (27.6, 4.2), (5.8, 31.0), (27.6, 31.0))[i]
        else:
            x, y = 6.4 + i * 2.9 * 0.8, 4.3
        d.text((x * mm, y * mm), t, font=fs, fill=(225, 225, 225))
    d.text((3.0 * mm, 3.0 * mm), '▲', font=fs, fill=(225, 225, 225))
    save(img, name + '_albedo.png')
    save(met, name + '_metal.png')


# ------------------------------------------------------------------ Propeller-Unschaerfe (drei Drehzahlstufen)

def prop_blur():
    """Radiale Alpha-Verlaeufe fuer die Unschaerfe-Scheibe: 3 Blaetter, Breite und Dichte je Stufe (niedrig: Blaetter als
    Schlieren, mittel: Wischer, hoch: fast gleichmaessige Scheibe). RGBA 1024, rauchschwarz."""
    N = px(1024)
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    cx = cy = (N - 1) / 2
    r = np.hypot(x - cx, y - cy) / (N / 2)
    a = np.arctan2(y - cy, x - cx)
    for lvl, (smear, dens) in enumerate(((0.55, 0.85), (1.3, 0.55), (2.3, 0.34))):
        chord = np.clip(0.16 * (1 - r) + 0.05, 0.02, 1)          # Blatttiefe (Bogenmass) nimmt nach aussen ab
        ph = (a * 3 / (2 * math.pi)) % 1.0
        width = chord * 3 / (2 * math.pi) + smear / 6
        t = np.clip(1 - np.minimum(ph, 1 - ph) / width, 0, 1) ** 1.5
        alpha = dens * (t * (1 - lvl * 0.25) + lvl * 0.18)
        alpha *= (r > 0.11) * np.clip((0.985 - r) * 40, 0, 1)
        alpha *= 0.65 + 0.35 * (1 - r)
        tip = np.exp(-((r - 0.94) / 0.025) ** 2) * 0.35 * lvl / 2   # helle Kante an den Spitzen
        rgb = np.stack([0.06 + tip, 0.065 + tip, 0.07 + tip], -1)
        img = np.concatenate([rgb, alpha[..., None]], -1)
        Image.fromarray(np.clip(img * 255, 0, 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'prop_blur_%d.png' % lvl))
        print('   prop_blur_%d.png' % lvl)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    jobs = [carbon, carbon_edge, lipo_pad, webbing, fdm_tpu, molded, bell_decal, stator_windings, o4_labels, battery_wrap,
            lambda: pcb('pcb_fc', 'F7 FC'), lambda: pcb('pcb_esc', '60A 4IN1', True), prop_blur]
    only = sys.argv[sys.argv.index('--only') + 1].split(',') if '--only' in sys.argv else None
    for j in jobs:
        n = getattr(j, '__name__', '')
        if only and n not in only:
            continue
        j()
