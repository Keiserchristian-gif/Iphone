"""Texturen fuer ERA 5 O4 MEPS, alle prozedural bzw. als selbst gezeichnete Vektorgrafik erzeugt (keine Fotos, nichts
ausgeschnitten). Ausgabe: out/textures/*.png (nicht eingecheckt; reproduzierbar mit diesem Skript).

Aufruf:  python make_textures.py [--scale 0.5]   (--scale verkleinert alles fuer schnelle Proben)

Aufdrucke sind neutral (keine Marken, Logos oder Produktnamen Dritter): Motor "2207 · 1750KV" mit eigener Strichmarke,
Videosender "HD VTX" mit Kenndaten, Akku nur mit Zellzahl und Kapazitaet (docs/drohnen/NAMEN.md).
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


# ------------------------------------------------------------------ Carbon (3K-Koeper 2/2, wie auf den Rahmenfotos)

TOW_MM = 1.5            # Rovingbreite 3K (Sichtlage der Platten): 1,5 mm
TILE_MM = 12.0          # Kachel: 8 Rovings = zwei Rapporte der Koeperbindung 2/2 (e5frame.uv_carbon rechnet mit TILE_MM)


def carbon():
    """Kachel 12 x 12 mm, 3K-Koeper 2/2 (jeder Roving geht ueber zwei, unter zwei, je Reihe um einen versetzt: Treppen in der
    Diagonale), 1,5 mm Roving, 2048 px = 171 px/mm. Albedo fast schwarz mit Faserstreifen in Rovingrichtung (Anisotropie: der
    Glanz laeuft laengs der Fasern, Maske A je Richtung verschieden), Hoehe aus Wellung und Einzelfasern, Klarlack."""
    N = px(2048)
    tows = int(round(TILE_MM / TOW_MM))
    t = N / tows
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    cx = (x % t) / t
    cy = (y % t) / t
    ix = np.floor(x / t).astype(int)
    iy = np.floor(y / t).astype(int)
    warp_up = ((ix + iy) % 4) < 2                       # Kette (laeuft in y) oben auf zwei von vier Feldern, je Reihe versetzt
    # Lage im Flottierabschnitt (0..1 ueber zwei Felder): fuer die Kette in y, fuer den Schuss in x
    fw = ((((ix + iy) % 4) + cy) / 2.0) % 1.0
    ff = ((((ix + iy - 2) % 4) + cx) / 2.0) % 1.0
    # Einzelfaserbuendel: feine Riefen laengs der Rovingrichtung (in Kette: laengs y -> Variation ueber x)
    def stria(coord, n_per_tow, seed):
        rng = np.random.default_rng(seed)
        ph = rng.uniform(0, 2 * math.pi, tows + 1)
        k = np.floor(coord / t).astype(int)
        return np.sin(coord / t * n_per_tow * 2 * math.pi + ph[k % (tows + 1)]) * 0.5 + 0.5
    str_w = 0.65 * stria(x, 11, 1) + 0.35 * stria(x, 27, 2)
    str_f = 0.65 * stria(y, 11, 3) + 0.35 * stria(y, 27, 4)
    long_w = blur_wrap(RNG.standard_normal((N, N)), 0.7)
    long_w = np.real(np.fft.ifft2(np.fft.fft2(long_w) * np.exp(-((np.fft.fftfreq(N)[:, None] * 30) ** 2))))
    long_f = blur_wrap(RNG.standard_normal((N, N)), 0.7)
    long_f = np.real(np.fft.ifft2(np.fft.fft2(long_f) * np.exp(-((np.fft.fftfreq(N)[None, :] * 30) ** 2))))
    long_w /= long_w.std() + 1e-9
    long_f /= long_f.std() + 1e-9
    # Rovingquerschnitt flach-linsenfoermig, ueber die Flottierung gewoelbt, an den Bindungspunkten abtauchend
    lens_w = np.sin(np.pi * np.clip(cx, 0, 1)) ** 0.45
    lens_f = np.sin(np.pi * np.clip(cy, 0, 1)) ** 0.45
    h_w = lens_w * (0.55 + 0.45 * np.sin(np.pi * fw) ** 0.7) + 0.06 * str_w + 0.03 * long_w
    h_f = lens_f * (0.55 + 0.45 * np.sin(np.pi * ff) ** 0.7) + 0.06 * str_f + 0.03 * long_f
    h = np.where(warp_up, h_w, h_f)
    h = blur_wrap(h, 0.9)
    edge = np.where(warp_up, np.minimum(cx, 1 - cx), np.minimum(cy, 1 - cy))
    # Helligkeit: unter Klarlack fast schwarz; die zwei Richtungen spiegeln verschieden (diffus wenig Unterschied)
    tone = np.where(warp_up, 0.040, 0.058) + np.where(warp_up, str_w, str_f) * 0.010 + np.where(warp_up, long_w, long_f) * 0.004
    tone = tone * (0.70 + 0.30 * np.clip(edge * 9, 0, 1))      # dunkle Fugen zwischen den Rovings
    alb = np.stack([tone * 0.98, tone, tone * 1.06], -1)
    save(to8(np.clip(alb, 0, 1) ** (1 / 2.2)), 'carbon_albedo.png')
    save(normal_from_height((h - h.min()) / (np.ptp(h) + 1e-9), 4.5), 'carbon_normal.png')
    rough = 0.30 + np.where(warp_up, 0.0, 0.08) + 0.03 * noise(N, N, 3) + 0.10 * (1 - np.clip(edge * 8, 0, 1))
    save(to8(np.clip(rough, 0, 1)), 'carbon_rough.png')
    # Unity-Maske (R: metallic 0, G: AO, A: smoothness), siehe export_game.py; AO in den Fugen
    ao = 0.75 + 0.25 * np.clip(edge * 8, 0, 1)
    m = np.stack([np.zeros_like(rough), ao, np.zeros_like(rough), 1 - np.clip(rough, 0, 1)], -1)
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


# ------------------------------------------------------------------ Motor 2207: neutrale Beschriftung der Glocke

def bell_decal():
    """Abwicklung der Glockenwand (Umfang 90,9 mm x Hoehe 16 mm): 90 px/mm bei 8192 px Breite. Maske weiss = gelasertes,
    blankes Aluminium (graue Schrift), schwarz = gruene Eloxalschicht. u = 0 bei Winkel 0 (+X), gegen den Uhrzeigersinn.
    Neutral: vorn "2207" mit "1750KV" darunter, daneben eine eigene Strichmarke (drei schraege Balken); gegenueber nur die
    Strichmarke. Keine Marke, kein Logo, keine Pruefzeichen."""
    W = px(8192)
    H = int(W * 16.0 / 90.89)
    ss = 2
    img = Image.new('L', (W * ss, H * ss), 0)
    d = ImageDraw.Draw(img)
    mm = W * ss / 90.89
    zf = lambda z: (16.0 - z) * mm          # noqa: E731  z in mm ueber der Glockenunterkante (Abwicklung beginnt dort)
    big = font(['InterDisplay-SemiBold.otf', 'Inter-SemiBold.otf', 'DejaVuSans-Bold.ttf'], 4.2 * mm)

    def word(txt, fnt, cap_mm, stretch=1.0):
        lay = Image.new('L', (int(60 * mm), int(10 * mm)), 0)
        ImageDraw.Draw(lay).text((0, 0), txt, font=fnt, fill=255)
        lay = lay.crop(lay.getbbox())
        return lay.resize((int(lay.width * (cap_mm * mm / lay.height) * stretch), int(cap_mm * mm)), Image.LANCZOS)

    def marks(xc, zc, h_mm):
        """Eigene Strichmarke: drei parallele, nach rechts geneigte Balken, der mittlere laenger."""
        hh = h_mm * mm
        for k, (dx, f) in enumerate(((-0.9, 0.75), (0.0, 1.0), (0.9, 0.75))):
            x = xc + dx * mm
            h2 = hh * f / 2
            sk = 0.35 * hh * f
            d.polygon([(x - 0.22 * mm - sk / 2, zc + h2), (x + 0.22 * mm - sk / 2, zc + h2), (x + 0.22 * mm + sk / 2, zc - h2),
                       (x - 0.22 * mm + sk / 2, zc - h2)], fill=255)
    num = word('2207', big, 3.05, 1.15)
    cx = 0.25 * W * ss
    x0 = int(cx - num.width * 0.62)
    y0 = int(zf(2.9 + 3.05))
    img.paste(255, (x0, y0), num)
    small = font(['Inter-Medium.otf', 'DejaVuSans.ttf'], 1.55 * mm)
    kv = word('1750KV', small, 1.15)
    xr = x0 + num.width + int(0.6 * mm)
    img.paste(255, (xr, y0 + int(0.15 * mm)), kv)
    marks(xr + kv.width * 0.5, y0 + int(2.25 * mm), 1.3)
    # gegenueber: Strichmarke allein, groesser
    d = ImageDraw.Draw(img)
    marks(0.75 * W * ss, zf(2.9 + 1.6), 3.0)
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


# ------------------------------------------------------------------ HD-Videosender und Kamera: neutrale Aufdrucke

def vtx_labels():
    """Atlas 2048 x 2048 (Maske weiss = Aufdruck): Feld A (oben links, 1024 px = 20 mm) Deckel des Senders: eigenes Wellen-
    zeichen, 'HD VTX', '5.8GHz  1080p', USB-Symbol; Feld B (oben rechts) Kamera-Seite '1/1.3 F2.8'; Feld C (unten links)
    frei; Feld D (unten rechts) Seitenaufdruck 'ANTENNA' mit Pfeil."""
    N = px(2048)
    ss = 2
    img = Image.new('RGBA', (N * ss, N * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    Q = N * ss // 2
    mm = Q / 20.0
    W = (255, 255, 255, 255)
    lw = max(2, int(0.16 * mm))
    # A: Deckel: Wellenzeichen (Punkt mit drei Boegen), darunter HD VTX / 5.8GHz 1080p
    ox, oy = Q * 0.5 - 1.6 * mm, Q * 0.5 - 2.2 * mm
    d.ellipse([ox - 0.45 * mm, oy - 0.45 * mm, ox + 0.45 * mm, oy + 0.45 * mm], fill=W)
    for r in (1.2, 2.0, 2.8):
        d.arc([ox - r * mm, oy - r * mm, ox + r * mm, oy + r * mm], -50, 50, fill=W, width=int(0.28 * mm))
    f1 = font(['Inter-SemiBold.otf', 'DejaVuSans-Bold.ttf'], 1.55 * mm)
    f1b = font(['Inter-Medium.otf', 'DejaVuSans.ttf'], 0.95 * mm)
    for i, (t, f) in enumerate((('HD VTX', f1), ('5.8GHz  1080p', f1b))):
        bb = d.textbbox((0, 0), t, font=f)
        d.text((Q * 0.5 - (bb[2] - bb[0]) / 2, Q * 0.5 + 1.2 * mm + i * 1.9 * mm), t, font=f, fill=W)
    # USB-Symbol (Dreizack) rechts im Feld A
    ux, uy = Q * 0.5 + 6.4 * mm, Q * 0.5 + 1.6 * mm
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
    # C: frei (frueher Antennenkappe; die Kappen sind jetzt glatt)
    # D: 'ANTENNA' mit Pfeil
    f3 = font(['Inter-Bold.otf', 'DejaVuSans-Bold.ttf'], 1.0 * mm)
    d.text((Q + Q * 0.5 - 4.0 * mm, Q + Q * 0.5 - 0.6 * mm), 'ANTENNA', font=f3, fill=W)
    d.polygon([(Q + Q * 0.5 + 1.0 * mm, Q + Q * 0.5 + 0.9 * mm), (Q + Q * 0.5 + 1.0 * mm, Q + Q * 0.5 + 1.7 * mm),
               (Q + Q * 0.5 + 1.6 * mm, Q + Q * 0.5 + 1.3 * mm)], fill=W)
    a = np.asarray(img.resize((N, N), Image.LANCZOS))[..., 3]
    save(Image.fromarray(a), 'vtx_labels.png')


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
    jobs = [carbon, carbon_edge, lipo_pad, webbing, fdm_tpu, molded, bell_decal, stator_windings, vtx_labels, battery_wrap,
            lambda: pcb('pcb_fc', 'F7 FC'), lambda: pcb('pcb_esc', '60A 4IN1', True), prop_blur]
    only = sys.argv[sys.argv.index('--only') + 1].split(',') if '--only' in sys.argv else None
    for j in jobs:
        n = getattr(j, '__name__', '')
        if only and n not in only:
            continue
        j()
