"""Weltkarte (Hintergrund der Akt- und Leveluebersicht) als ein zusammenhaengendes Bild aus Blender.
Eine Landschaft von unten nach oben: Aschenkathedrale, Ertrunkene Gruft, Totenhain, Schlackenschlund.
Eine Strasse windet sich hindurch; die 38 Levelpunkte werden aus der 3D-Strasse durch die Kamera projiziert.
Aufruf in zwei Schritten:
  1) blender -b -P weltkarte.py -- <arbeitsordner mit tex/ und mod/> <zielordner> [spp=48] [skala=1]
     baut die Szene, rechnet <zielordner>/roh.png und schreibt <zielordner>/strasse.json (Strasse und Levelpunkte)
  2) python3 weltkarte.py <zielordner>
     malt nach (Pinselstrich, Nebel, Farbstimmung, ruhige Baender fuer die Namen, dunkler Rand)
     und schreibt worldmap.jpg, nodes.json und preview.png (Karte mit nummerierten Levelpunkten)."""
import math, random, json, os, sys
import numpy as np
try:
    import bpy
    from mathutils import Vector, Matrix, kdtree
except ImportError:
    bpy = None

# ---------------------------------------------------------------- gemeinsame Masse
W, H = 1376, 2039                       # Bildgroesse wie die bisherige Karte
PPM = 30.0                              # Bildpunkte je Meter
EL = math.radians(70)                   # Kamera schaut 70 Grad von oben, orthografisch
SE, CE = math.sin(EL), math.cos(EL)
WM, HM = W / PPM, H / PPM
RW = 1.2                                # halbe Strassenbreite in Metern
ROAD_Z = (0.35, 0.30, 0.40, 1.05)       # Strassenhoehe je Welt
BANDS = (.75, .5, .25)                  # Weltgrenzen als Bildanteil (von oben)
NAMEN = ['Aschenkathedrale', 'Ertrunkene Gruft', 'Totenhain', 'Schlackenschlund']
LABELS = [(.64, .978, NAMEN[0]), (.66, .75, NAMEN[1]), (.66, .50, NAMEN[2]), (.66, .25, NAMEN[3])]
REG = [(0, 10), (10, 20), (20, 29), (29, 38)]   # Level je Welt
# Verlauf der Strasse in Bildanteilen, von unten nach oben
CP = [(0.20, 1.04), (0.22, 0.962), (0.45, 0.952), (0.70, 0.945), (0.84, 0.92), (0.85, 0.885), (0.72, 0.872), (0.50, 0.878), (0.30, 0.872), (0.17, 0.85), (0.13, 0.81), (0.16, 0.775), (0.21, 0.74),
      (0.22, 0.715), (0.40, 0.705), (0.62, 0.708), (0.80, 0.69), (0.86, 0.655), (0.74, 0.64), (0.54, 0.632), (0.36, 0.61), (0.25, 0.58), (0.19, 0.545), (0.20, 0.495),
      (0.22, 0.47), (0.36, 0.455), (0.58, 0.455), (0.78, 0.44), (0.85, 0.405), (0.76, 0.375), (0.55, 0.37), (0.35, 0.36), (0.20, 0.335), (0.16, 0.30), (0.20, 0.27), (0.22, 0.245),
      (0.24, 0.22), (0.40, 0.205), (0.62, 0.205), (0.80, 0.185), (0.84, 0.15), (0.72, 0.125), (0.58, 0.115), (0.50, 0.09), (0.50, 0.062)]
# Lavastroeme im Schlackenschlund und der Graben um die Festung (Bildanteile)
RIVERS = [[(1.08, .05), (.92, .085), (.80, .13), (.68, .17), (.56, .215), (.42, .232), (.26, .222), (.10, .235), (-.08, .228)],
          [(-.08, .05), (.08, .075), (.20, .11), (.26, .15), (.36, .165)]]
# Wahrzeichen: (Bild x, Bild y, Radius m) - der Boden wird dort eingeebnet, Requisiten halten Abstand
MARK = {'kathedrale': (.40, .80, 7.5), 'gruft': (.40, .545, 4.6), 'baum': (.40, .30, 4.0), 'festung': (.53, .028, 9.0)}

def welt(fx, fy, z=0.0):
    """Bildanteil -> Weltpunkt auf der Hoehe z"""
    return (fx - .5) * WM, ((.5 - fy) * HM - z * CE) / SE
def bild(X, Y, Z):
    return X / WM + .5, .5 - (Y * SE + Z * CE) / HM
def catmull(P, n=40):
    P = np.array(P, float); P = np.vstack([P[0] * 2 - P[1], P, P[-1] * 2 - P[-2]]); out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(P[-2]); return np.array(out)
def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
_G = {}
def vnoise(x, y, seed):
    """Wertrauschen auf einem Gitter, weich interpoliert (numpy, ohne Blender)"""
    if seed not in _G: _G[seed] = np.random.default_rng(seed).random((256, 256)) * 2 - 1
    G = _G[seed]; x = np.asarray(x, float); y = np.asarray(y, float); xi = np.floor(x).astype(int); yi = np.floor(y).astype(int); fx = x - xi; fy = y - yi
    u = fx * fx * fx * (fx * (fx * 6 - 15) + 10); v = fy * fy * fy * (fy * (fy * 6 - 15) + 10); x0 = xi & 255; y0 = yi & 255; x1 = (xi + 1) & 255; y1 = (yi + 1) & 255
    a, b, c, d = G[y0, x0], G[y0, x1], G[y1, x0], G[y1, x1]
    return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v
def fbm(x, y, s, seed, octv=4):
    r = 0; amp = 1; tot = 0
    for i in range(octv):
        r = r + amp * vnoise(x * s * 2 ** i + 17.3 * i, y * s * 2 ** i - 9.1 * i, seed + i); tot += amp; amp *= .5
    return r / tot
YB = [welt(.5, b)[1] for b in BANDS]
def gewichte(X, Y):
    """Anteile der vier Welten (Kathedrale, Gruft, Hain, Schlund) an einem Weltpunkt, Grenzen leicht gewellt"""
    X = np.asarray(X, float); Y = np.asarray(Y, float); wob = 2.2 * fbm(X, Y, .07, 5, 3)
    s = [smooth(yb - 2.0, yb + 2.0, Y + wob) for yb in YB]
    return np.stack([1 - s[0], s[0] - s[1], s[1] - s[2], s[2]], -1)

# ================================================================ Blender: Szene bauen und rechnen
def blender_main():
    import time; T0 = time.time()
    def tick(m): print('ZEIT', m, round(time.time() - T0, 1), flush=True)
    A = sys.argv[sys.argv.index('--') + 1:]; WORK, OUT = A[0], A[1]; O = dict(a.split('=') for a in A[2:])
    SPP = int(O.get('spp', 48)); SK = float(O.get('skala', 1)); os.makedirs(OUT, exist_ok=True)
    random.seed(3); rng = np.random.default_rng(3)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = SPP; sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 4; sc.cycles.diffuse_bounces = 2; sc.cycles.glossy_bounces = 2; sc.cycles.transmission_bounces = 2; sc.cycles.transparent_max_bounces = 6
    sc.render.resolution_x, sc.render.resolution_y = int(W * SK), int(H * SK)
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = float(O.get('exp', .3))
    col = sc.collection
    PROTO = bpy.data.collections.new('proto')

    # ------------------------------------------------ Strasse in der Welt
    road_img = catmull(CP, 60)
    pts = []
    for fx, fy in road_img:
        k = 0 if fy > .75 else 1 if fy > .5 else 2 if fy > .25 else 3
        X, Y = welt(fx, fy, ROAD_Z[k]); w = gewichte(X, Y); z = float((w * ROAD_Z).sum()); X, Y = welt(fx, fy, z); pts.append((X, Y, z))
    pts = np.array(pts); seg = np.linalg.norm(np.diff(pts[:, :2], axis=0), axis=1); s = np.concatenate([[0], np.cumsum(seg)])
    ss = np.arange(0, s[-1], .12); ROAD = np.stack([np.interp(ss, s, pts[:, i]) for i in range(3)], -1)
    rkd = kdtree.KDTree(len(ROAD))
    for i, p in enumerate(ROAD): rkd.insert((p[0], p[1], 0), i)
    rkd.balance()
    def road_d(x, y):
        c, i, d = rkd.find((x, y, 0)); return d, i
    RIV = []
    for R in RIVERS:
        q = catmull(R, 40); RIV += [welt(fx, fy, -.3) for fx, fy in q]
    RIV = np.array(RIV); vkd = kdtree.KDTree(len(RIV))
    for i, p in enumerate(RIV): vkd.insert((p[0], p[1], 0), i)
    vkd.balance()
    LM = {k: (*welt(fx, fy, .4), .4, r) for k, (fx, fy, r) in MARK.items()}
    fx_, fy_ = MARK['festung'][:2]; FX, FY = welt(fx_, fy_, 1.0)

    # ------------------------------------------------ Gelaende
    X0, X1, Y0, Y1, STEP = -25.0, 25.0, -39.0, 38.5, .12
    xs = np.arange(X0, X1 + 1e-6, STEP); ys = np.arange(Y0, Y1 + 1e-6, STEP); GX, GY = np.meshgrid(xs, ys)
    Wt = gewichte(GX, GY)
    hK = .25 + .35 * fbm(GX, GY, .12, 11) + .12 * fbm(GX, GY, .5, 12)
    hG = -.28 + .6 * fbm(GX, GY, .16, 21) + .15 * fbm(GX, GY, .6, 22)
    hH = .35 + .6 * fbm(GX, GY, .10, 31) + .15 * fbm(GX, GY, .45, 32)
    hS = 1.15 + .55 * fbm(GX, GY, .14, 41) + .3 * np.abs(fbm(GX, GY, .5, 42))
    flat = np.stack([GX.ravel(), GY.ravel()], -1)
    dr = np.array([vkd.find((x, y, 0))[2] for x, y in flat]).reshape(GX.shape)
    # Graben: Abstand zur Ellipse
    ex = (GX - FX) / 11.5; ey = (GY - FY) / 7.0; dm = np.abs(np.sqrt(ex * ex + ey * ey) - 1) * 14.0
    rivw = .85 + .45 * fbm(GX, GY, .2, 43)
    bank = np.minimum(smooth(rivw, rivw + 1.1, dr), smooth(.7, 1.6, dm))
    hS = -.75 + (hS + .75) * bank
    heat = (1 - np.minimum(smooth(rivw, rivw + 2.6, dr), smooth(.7, 3.0, dm)))
    Z = Wt[..., 0] * hK + Wt[..., 1] * hG + Wt[..., 2] * hH + Wt[..., 3] * hS
    heat = heat * Wt[..., 3]
    # Wahrzeichen einebnen
    for k, (lx, ly, lz, r) in LM.items():
        d = np.hypot(GX - lx, GY - ly); t = 1 - smooth(r * .8, r + 2.5, d); zz = {'kathedrale': .4, 'gruft': .35, 'baum': .55, 'festung': 1.5}[k]; Z = Z * (1 - t) + zz * t
    # Strasse einebnen
    dd = np.empty(len(flat)); ii = np.empty(len(flat), int)
    for n, (x, y) in enumerate(flat): c, i, d = rkd.find((x, y, 0)); dd[n] = d; ii[n] = i
    dd = dd.reshape(GX.shape); ii = ii.reshape(GX.shape); zr = ROAD[ii, 2]
    fall = 2.4 - 1.5 * Wt[..., 1]
    t = 1 - smooth(RW + .15, RW + .15 + fall, dd); Z = Z * (1 - t) + (zr - .03) * t
    roadm = 1 - smooth(RW - .3, RW + .25, dd)
    np.save(os.path.join(OUT, 'hoehe.npy'), Z)
    def hgt(x, y):
        fx = (x - X0) / STEP; fy = (y - Y0) / STEP; i = int(np.clip(fx, 0, len(xs) - 2)); j = int(np.clip(fy, 0, len(ys) - 2)); u = fx - i; v = fy - j
        return float(Z[j, i] * (1 - u) * (1 - v) + Z[j, i + 1] * u * (1 - v) + Z[j + 1, i] * (1 - u) * v + Z[j + 1, i + 1] * u * v)
    def rdist(x, y): return rkd.find((x, y, 0))[2]
    def weg(x, y): return [float(v) for v in gewichte(x, y)]
    ny, nx = GX.shape
    me = bpy.data.meshes.new('boden'); verts = np.stack([GX.ravel(), GY.ravel(), Z.ravel()], -1)
    idx = np.arange(nx * ny).reshape(ny, nx); q = np.stack([idx[:-1, :-1], idx[:-1, 1:], idx[1:, 1:], idx[1:, :-1]], -1).reshape(-1, 4)
    me.from_pydata(verts.tolist(), [], q.tolist()); me.update()
    me.polygons.foreach_set('use_smooth', np.ones(len(q), bool))
    a = me.attributes.new('reg', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', Wt.reshape(-1, 4).astype(np.float32).ravel())
    a = me.attributes.new('road', 'FLOAT', 'POINT'); a.data.foreach_set('value', roadm.ravel().astype(np.float32))
    a = me.attributes.new('heat', 'FLOAT', 'POINT'); a.data.foreach_set('value', heat.ravel().astype(np.float32))
    boden = bpy.data.objects.new('boden', me); col.objects.link(boden)

    tick('Materialien')
    # ------------------------------------------------ Materialien
    TEX = os.path.join(WORK, 'tex')
    def node(nt, t, **kw):
        n = nt.nodes.new(t)
        for k, v in kw.items(): n.inputs[k].default_value = v
        return n
    def link(nt, a, b): nt.links.new(a, b)
    def math_(nt, op, a, b=None, clamp=False):
        n = nt.nodes.new('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
        for k, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[k].default_value = v
            else: link(nt, v, n.inputs[k])
        return n.outputs[0]
    def vmath(nt, op, a, b=None, sc_=None):
        n = nt.nodes.new('ShaderNodeVectorMath'); n.operation = op
        if a is not None: link(nt, a, n.inputs[0])
        if b is not None:
            if isinstance(b, tuple): n.inputs[1].default_value = b
            else: link(nt, b, n.inputs[1])
        if sc_ is not None:
            if isinstance(sc_, (int, float)): n.inputs['Scale'].default_value = sc_
            else: link(nt, sc_, n.inputs['Scale'])
        return n.outputs[0] if op != 'DOT_PRODUCT' else n.outputs[1]
    def mixc(nt, f, a, b):
        n = nt.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'
        if isinstance(f, (int, float)): n.inputs[0].default_value = f
        else: link(nt, f, n.inputs[0])
        for k, v in ((6, a), (7, b)):
            if isinstance(v, tuple): n.inputs[k].default_value = v
            else: link(nt, v, n.inputs[k])
        return n.outputs[2]
    IMG = {}
    def img(name):
        if name not in IMG:
            IMG[name] = bpy.data.images.load(name); IMG[name].colorspace_settings.name = 'sRGB' if name.endswith('Diffuse.jpg') else 'Non-Color'
        return IMG[name]
    def texset(nt, vec, tex, scale, tint, rot=0.0):
        """Farbe, Hoehe (aus AO) und Rauheit einer Oberflaeche, planar auf x/y"""
        mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (scale, scale, scale); mp.inputs['Rotation'].default_value = (0, 0, rot); link(nt, vec, mp.inputs['Vector'])
        out = []
        for f in ('Diffuse.jpg', 'AO.jpg', 'Rough.jpg'):
            p = os.path.join(TEX, tex, f)
            if not os.path.exists(p): out.append(None); continue
            n = nt.nodes.new('ShaderNodeTexImage'); n.image = img(p); n.interpolation = 'Linear'; link(nt, mp.outputs[0], n.inputs['Vector']); out.append(n.outputs['Color'])
        c, ao, r = out
        c = vmath(nt, 'MULTIPLY', c, tint)
        c = vmath(nt, 'MULTIPLY', c, vmath(nt, 'ADD', vmath(nt, 'SCALE', ao, None, .65), (.35, .35, .35)))
        return c, ao, r
    def wsum(nt, items):
        acc = None
        for sock, wgt in items:
            t = vmath(nt, 'SCALE', sock, None, wgt); acc = t if acc is None else vmath(nt, 'ADD', acc, t)
        return acc
    def pbr(tex, scale, tint=(1, 1, 1), bump=1.3, rough_add=0.0):
        """Oberflaeche fuer Requisiten, als Wuerfel projiziert (wie kit.py)"""
        key = ('pbr', tex, scale, tint, bump, rough_add)
        if key in MC: return MC[key]
        m = bpy.data.materials.new(tex); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; d = os.path.join(TEX, tex)
        tc = nt.nodes.new('ShaderNodeNewGeometry'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (scale,) * 3; link(nt, tc.outputs['Position'], mp.inputs['Vector'])
        def im(f):
            p = os.path.join(d, f)
            if not os.path.exists(p): return None
            n = nt.nodes.new('ShaderNodeTexImage'); n.image = img(p); n.projection = 'BOX'; n.projection_blend = .25; link(nt, mp.outputs['Vector'], n.inputs['Vector']); return n
        c = im('Diffuse.jpg').outputs['Color']; ao = im('AO.jpg')
        if ao: c = vmath(nt, 'MULTIPLY', c, ao.outputs['Color'])
        c = vmath(nt, 'MULTIPLY', c, tuple(tint)); link(nt, c, b.inputs['Base Color'])
        r = im('Rough.jpg')
        if r: link(nt, math_(nt, 'ADD', r.outputs['Color'], rough_add, True), b.inputs['Roughness'])
        else: b.inputs['Roughness'].default_value = .85
        if ao:
            bu = node(nt, 'ShaderNodeBump', Strength=.5 * bump, Distance=.05); link(nt, ao.outputs['Color'], bu.inputs['Height']); link(nt, bu.outputs['Normal'], b.inputs['Normal'])
        MC[key] = m; return m
    MC = {}
    def flatm(name, c, rough=.7, metal=0.0):
        m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; return m
    def emis(name, c, strength):
        m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = node(nt, 'ShaderNodeEmission', Color=(*c, 1), Strength=strength)
        out = nt.nodes.new('ShaderNodeOutputMaterial'); link(nt, e.outputs[0], out.inputs[0]); return m

    # Bodenmaterial: vier Welten nach Gewicht gemischt, darauf die Strasse
    m = bpy.data.materials.new('boden'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Specular IOR Level'].default_value = .3
    geo = nt.nodes.new('ShaderNodeNewGeometry'); pos = geo.outputs['Position']
    at = nt.nodes.new('ShaderNodeAttribute'); at.attribute_name = 'reg'; sep = nt.nodes.new('ShaderNodeSeparateColor'); link(nt, at.outputs['Color'], sep.inputs[0])
    wK, wG, wH, wS = sep.outputs[0], sep.outputs[1], sep.outputs[2], at.outputs['Alpha']
    nz = node(nt, 'ShaderNodeTexNoise', Scale=.09, Detail=4.0); link(nt, pos, nz.inputs['Vector'])
    patch = math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', nz.outputs['Fac'], .42), 4.0, True)
    def region(tA, sA, cA, tB, sB, cB, rotB=.7):
        a = texset(nt, pos, tA, sA, cA); b_ = texset(nt, pos, tB, sB, cB, rotB)
        c = mixc(nt, patch, a[0], b_[0]); h = mixc(nt, patch, a[1], b_[1])
        r = mixc(nt, patch, a[2] if a[2] else (.85, .85, .85, 1), b_[2] if b_[2] else (.85, .85, .85, 1))
        return c, h, r
    RK = region('burned_ground_01', .30, (.68, .64, .6), 'monastery_stone_floor', .26, (.58, .54, .5))
    RG = region('forest_ground_04', .32, (.30, .38, .27), 'rock_pitted_mossy', .28, (.34, .42, .32))
    RH = region('leaves_forest_ground', .30, (.5, .56, .7), 'forest_ground_04', .34, (.48, .54, .68))
    RS = region('burned_ground_01', .28, (.36, .29, .27), 'cracked_red_ground', .22, (.30, .22, .19))
    gc = wsum(nt, [(RK[0], wK), (RG[0], wG), (RH[0], wH), (RS[0], wS)])
    gh = wsum(nt, [(RK[1], wK), (RG[1], wG), (RH[1], wH), (RS[1], wS)])
    gr = wsum(nt, [(RK[2], wK), (RG[2], wG), (RH[2], wH), (RS[2], wS)])
    # grosse Helligkeitsflecken gegen Wiederholung
    nz2 = node(nt, 'ShaderNodeTexNoise', Scale=.035, Detail=3.0); link(nt, pos, nz2.inputs['Vector'])
    macro = math_(nt, 'ADD', math_(nt, 'MULTIPLY', nz2.outputs['Fac'], 1.1), .45)
    # Strasse
    sK = texset(nt, pos, 'cobblestone_floor_08', .42, (.5, .44, .39)); sG = texset(nt, pos, 'mossy_cobblestone', .42, (.4, .45, .36)); sS = texset(nt, pos, 'volcanic_rock_tiles', .40, (.5, .42, .38))
    sH = texset(nt, pos, 'cobblestone_floor_08', .42, (.27, .29, .33), .5)
    rc = wsum(nt, [(sK[0], wK), (sG[0], wG), (sH[0], wH), (sS[0], wS)]); rh = wsum(nt, [(sK[1], wK), (sG[1], wG), (sH[1], wH), (sS[1], wS)])
    ra = nt.nodes.new('ShaderNodeAttribute'); ra.attribute_name = 'road'
    nz3 = node(nt, 'ShaderNodeTexNoise', Scale=.9, Detail=6.0); link(nt, pos, nz3.inputs['Vector'])
    rm = math_(nt, 'ADD', math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', math_(nt, 'ADD', ra.outputs['Fac'], math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', nz3.outputs['Fac'], .5), 1.3)), .55), 4.0), .5, True)
    nz4 = node(nt, 'ShaderNodeTexNoise', Scale=.35, Detail=4.0); link(nt, pos, nz4.inputs['Vector'])
    dreck = math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', nz4.outputs['Fac'], .52), 3.0, True)
    rm = math_(nt, 'MULTIPLY', rm, math_(nt, 'SUBTRACT', 1.0, math_(nt, 'MULTIPLY', dreck, .55)))
    col_ = mixc(nt, rm, gc, rc); hh = mixc(nt, rm, gh, rh)
    col_ = vmath(nt, 'SCALE', col_, None, macro)
    # Rand der Strasse etwas dunkler (Schmutz, Fugen)
    edge = math_(nt, 'MULTIPLY', math_(nt, 'MULTIPLY', ra.outputs['Fac'], math_(nt, 'SUBTRACT', 1.0, ra.outputs['Fac'])), 2.4, True)
    col_ = vmath(nt, 'SCALE', col_, None, math_(nt, 'SUBTRACT', 1.0, math_(nt, 'MULTIPLY', edge, .55)))
    # nass in Senken (Gruft): dunkler und glaenzend
    sz = nt.nodes.new('ShaderNodeSeparateXYZ'); link(nt, pos, sz.inputs[0]); wet = math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', 1.0, math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', sz.outputs['Z'], .02), 5.0, True)), wG)
    col_ = vmath(nt, 'SCALE', col_, None, math_(nt, 'SUBTRACT', 1.0, math_(nt, 'MULTIPLY', wet, .45)))
    link(nt, col_, b.inputs['Base Color'])
    link(nt, math_(nt, 'SUBTRACT', mixc(nt, rm, gr, (.55, .55, .55, 1)), math_(nt, 'MULTIPLY', wet, .6), True), b.inputs['Roughness'])
    bu = node(nt, 'ShaderNodeBump', Strength=.55, Distance=.08); link(nt, hh, bu.inputs['Height']); link(nt, bu.outputs['Normal'], b.inputs['Normal'])
    # Gluehen am Lavaufer
    ha = nt.nodes.new('ShaderNodeAttribute'); ha.attribute_name = 'heat'
    vo = node(nt, 'ShaderNodeTexVoronoi', Scale=.9); vo.feature = 'DISTANCE_TO_EDGE'; link(nt, pos, vo.inputs['Vector'])
    crack = math_(nt, 'SUBTRACT', 1.0, math_(nt, 'MULTIPLY', vo.outputs['Distance'], 9.0, True))
    hot = math_(nt, 'MULTIPLY', math_(nt, 'POWER', ha.outputs['Fac'], 2.2), math_(nt, 'ADD', math_(nt, 'MULTIPLY', crack, 1.0), math_(nt, 'POWER', ha.outputs['Fac'], 5.0)))
    # Glut in der Asche der Kathedralenwelt
    ne = node(nt, 'ShaderNodeTexNoise', Scale=2.2, Detail=3.0); link(nt, pos, ne.inputs['Vector'])
    ember = math_(nt, 'MULTIPLY', math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', ne.outputs['Fac'], .66), 12.0, True), math_(nt, 'MULTIPLY', wK, math_(nt, 'SUBTRACT', 1.0, rm)))
    link(nt, math_(nt, 'ADD', hot, math_(nt, 'MULTIPLY', ember, 1.6)), b.inputs['Emission Strength']); b.inputs['Emission Color'].default_value = (1, .28, .04, 1)
    boden.data.materials.append(m)

    # Wasser der Gruft
    m = bpy.data.materials.new('wasser'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (.012, .03, .02, 1); b.inputs['Roughness'].default_value = .12; b.inputs['Specular IOR Level'].default_value = .3
    geo = nt.nodes.new('ShaderNodeNewGeometry'); n1 = node(nt, 'ShaderNodeTexNoise', Scale=.18, Detail=5.0); link(nt, geo.outputs['Position'], n1.inputs['Vector'])
    scum = math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', n1.outputs['Fac'], .55), 7.0, True)
    link(nt, mixc(nt, scum, (.012, .03, .02, 1), (.05, .075, .03, 1)), b.inputs['Base Color'])
    link(nt, math_(nt, 'ADD', math_(nt, 'MULTIPLY', scum, .7), .12), b.inputs['Roughness'])
    n2 = node(nt, 'ShaderNodeTexNoise', Scale=3.0, Detail=2.0); link(nt, geo.outputs['Position'], n2.inputs['Vector']); bu = node(nt, 'ShaderNodeBump', Strength=.02); link(nt, n2.outputs['Fac'], bu.inputs['Height']); link(nt, bu.outputs['Normal'], b.inputs['Normal'])
    n3 = node(nt, 'ShaderNodeTexNoise', Scale=.6, Detail=3.0); link(nt, geo.outputs['Position'], n3.inputs['Vector'])
    glow = math_(nt, 'MULTIPLY', math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', n3.outputs['Fac'], .62), 6.0, True), scum)
    link(nt, glow, b.inputs['Emission Strength']); b.inputs['Emission Color'].default_value = (.35, 1, .3, 1)
    WATER = m
    yA, yB = YB[0] - 4.0, YB[1] + 3.0
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, (yA + yB) / 2, 0)); o = bpy.context.object; o.scale = (52, yB - yA, 1); o.data.materials.append(WATER)

    # Lava
    m = bpy.data.materials.new('lava'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); out = nt.nodes.new('ShaderNodeOutputMaterial'); em = nt.nodes.new('ShaderNodeEmission')
    geo = nt.nodes.new('ShaderNodeNewGeometry'); no = node(nt, 'ShaderNodeTexNoise', Scale=.35, Detail=4.0); link(nt, geo.outputs['Position'], no.inputs['Vector'])
    vm = vmath(nt, 'MULTIPLY_ADD', no.outputs['Color'], (.6, .6, .6)); link(nt, geo.outputs['Position'], vm.node.inputs[2])
    def mrange(v, a_, b_, inv=False):
        n = nt.nodes.new('ShaderNodeMapRange'); n.interpolation_type = 'SMOOTHSTEP'; link(nt, v, n.inputs['Value'])
        n.inputs['From Min'].default_value = a_; n.inputs['From Max'].default_value = b_
        if inv: n.inputs['To Min'].default_value = 1; n.inputs['To Max'].default_value = 0
        return n.outputs[0]
    vo = node(nt, 'ShaderNodeTexVoronoi', Scale=1.7); vo.feature = 'DISTANCE_TO_EDGE'; link(nt, vm, vo.inputs['Vector'])
    fl = node(nt, 'ShaderNodeTexNoise', Scale=.16, Detail=3.0, Distortion=1.6); link(nt, geo.outputs['Position'], fl.inputs['Vector'])
    crack = mrange(vo.outputs['Distance'], 0.0, .055, True); flow = mrange(fl.outputs['Fac'], .5, .68)
    glow = math_(nt, 'MAXIMUM', math_(nt, 'MULTIPLY', crack, .85), flow)
    c_ = mixc(nt, glow, (.05, .007, .001, 1), (1, .33, .045, 1)); c_ = mixc(nt, mrange(fl.outputs['Fac'], .64, .78), c_, (1, .6, .2, 1))
    link(nt, c_, em.inputs['Color']); em.inputs['Strength'].default_value = 3.0
    kr = node(nt, 'ShaderNodeBsdfPrincipled', **{'Base Color': (.03, .02, .018, 1), 'Roughness': .9})
    mx = nt.nodes.new('ShaderNodeAddShader'); link(nt, em.outputs[0], mx.inputs[0]); link(nt, kr.outputs[0], mx.inputs[1]); link(nt, mx.outputs[0], out.inputs[0])
    LAVA = m
    yS = YB[2] + 1.0
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, (yS + 40) / 2, -.2)); o = bpy.context.object; o.scale = (52, 40 - yS, 1); o.data.materials.append(LAVA)

    # ------------------------------------------------ Formen und Vorlagen
    import bmesh
    def mk(bm, mat, loc=(0, 0, 0), rot=(0, 0, 0), glatt=False):
        if glatt:
            for f in bm.faces: f.smooth = True
        me = bpy.data.meshes.new('m'); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new('t', me); col.objects.link(o)
        o.location = loc; o.rotation_euler = rot; me.materials.append(mat); return o
    def box(loc, size, mat, rot=(0, 0, 0), bevel=.03):
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); bmesh.ops.scale(bm, vec=size, verts=bm.verts); o = mk(bm, mat, loc, rot)
        if bevel: mm = o.modifiers.new('b', 'BEVEL'); mm.width = bevel; mm.segments = 1
        return o
    def cyl(loc, r, h, mat, v=16, r2=None, rot=(0, 0, 0)):
        bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=v, radius1=r, radius2=r if r2 is None else r2, depth=h)
        return mk(bm, mat, (loc[0], loc[1], loc[2] + h / 2), rot, True)
    def kugel(loc, r, mat, scale=(1, 1, 1), seg=16):
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2, radius=r); o = mk(bm, mat, loc, (0, 0, 0), True); o.scale = scale; return o
    def light(kind, loc, c, power, size=.2, aim=None, spot=None, blend=.5):
        d = bpy.data.lights.new('l', kind); d.color = c; d.energy = power
        if kind in ('POINT', 'SPOT'): d.shadow_soft_size = size
        if kind == 'AREA': d.size = size
        if kind == 'SPOT': d.spot_size = spot or 1.0; d.spot_blend = blend
        o = bpy.data.objects.new('l', d); col.objects.link(o); o.location = loc; o.visible_camera = False
        if aim is not None: o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        return o
    def join(objs, name):
        objs = [o for o in objs if o.type == 'MESH']
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.convert(target='MESH')
        if len(objs) > 1: bpy.ops.object.join()
        o = bpy.context.view_layer.objects.active; o.name = name; bpy.context.view_layer.update(); o.data.transform(o.matrix_world); o.matrix_world = Matrix(); return o
    def vorlage(name, objs):
        """fasst Teile zu einer Vorlage zusammen (nicht gerendert), Ursprung bleibt am Fuss"""
        o = join(objs, name)
        for c in list(o.users_collection): c.objects.unlink(o)
        PROTO.objects.link(o); return o
    def put(p, x, y, z=None, rot=None, s=1.0, tilt=(0, 0), sink=0.0):
        o = bpy.data.objects.new(p.name + '_i', p.data); col.objects.link(o)
        o.location = (x, y, (hgt(x, y) if z is None else z) - sink); o.rotation_euler = (tilt[0], tilt[1], random.uniform(0, math.tau) if rot is None else rot); o.scale = (s, s, s); return o
    def gltf(name, height=None, s=None, mat=None):
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(WORK, 'mod', name, name + '.gltf')); new = [o for o in bpy.data.objects if o not in before]
        bpy.context.view_layer.update(); meshes = [o for o in new if o.type == 'MESH']
        for o in meshes:
            mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
        for o in new:
            if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
        o = join(meshes, name)
        if mat:
            o.data.materials.clear(); o.data.materials.append(mat)
        vs = np.array([v.co[:] for v in o.data.vertices]); lo, hi = vs.min(0), vs.max(0)
        k = s or height / (hi[2] - lo[2]); o.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
        for c in list(o.users_collection): c.objects.unlink(o)
        PROTO.objects.link(o); return o
    FL = {}
    def flamme(loc, h, lp=0, lc=(1, .5, .16), soft=.1):
        if 'a' not in FL: FL['a'] = emis('flamme_a', (1, .3, .04), 3.5); FL['b'] = emis('flamme_b', (1, .5, .12), 6)
        for r, hh, mt in [(h * .3, h, FL['a']), (h * .15, h * .62, FL['b'])]:
            o = cyl(loc, r, hh, mt, 8, 0); o.visible_shadow = False
        if lp: light('POINT', (loc[0], loc[1], loc[2] + h * 1.2), lc, lp, soft)
    def ast(bm, p, d, l, r, tiefe, spread=(.35, .85), seg=7):
        q = p + d * l; M = Matrix.Translation((p + q) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        bmesh.ops.create_cone(bm, cap_ends=False, segments=seg, radius1=r, radius2=r * .62, depth=l * 1.04, matrix=M)
        if tiefe == 0 or r < .012: return
        for k in range(random.choice((2, 2, 3))):
            a = random.uniform(*spread); z = random.uniform(0, math.tau)
            nd = (Matrix.Rotation(z, 3, d) @ (Matrix.Rotation(a, 3, d.orthogonal()) @ d)).normalized(); nd = (nd + Vector((0, 0, random.uniform(-.15, .2)))).normalized()
            ast(bm, q, nd, l * random.uniform(.58, .78), r * .62, tiefe - 1, spread, max(5, seg - 2))
    def baum(h, mat, seed, tiefe=4, dicke=.055, spread=(.35, .85), seg=8, wurzel=.16):
        """toter Baum aus Kegeln, ein Objekt"""
        random.seed(seed); bm = bmesh.new()
        ast(bm, Vector((0, 0, -.2)), Vector((random.uniform(-.12, .12), random.uniform(-.12, .12), 1)).normalized(), h * .4, h * dicke, tiefe, spread, seg)
        for k in range(5):
            a = k * 1.25 + random.uniform(-.3, .3); d = Vector((math.cos(a), math.sin(a), -.45)).normalized(); ast(bm, Vector((0, 0, h * .06)), d, h * wurzel, h * dicke * .7, 1, (.3, .6), 6)
        return [mk(bm, mat, glatt=True)]
    def rinde(name, c1, c2):
        m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .92
        g = nt.nodes.new('ShaderNodeNewGeometry'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (9, 9, 1.4); link(nt, g.outputs['Position'], mp.inputs['Vector'])
        no = node(nt, 'ShaderNodeTexNoise', Scale=3.0, Detail=8.0, Distortion=.6); link(nt, mp.outputs['Vector'], no.inputs['Vector'])
        cr = nt.nodes.new('ShaderNodeValToRGB'); e = cr.color_ramp.elements; e[0].position = .35; e[0].color = (*c1, 1); e[1].position = .7; e[1].color = (*c2, 1); link(nt, no.outputs['Fac'], cr.inputs['Fac']); link(nt, cr.outputs['Color'], b.inputs['Base Color'])
        bu = node(nt, 'ShaderNodeBump', Strength=.9); link(nt, no.outputs['Fac'], bu.inputs['Height']); link(nt, bu.outputs['Normal'], b.inputs['Normal']); return m
    EISEN = flatm('eisen', (.05, .045, .04), .55, .8)

    # Abstandspruefung fuer Streuung
    BELEGT = []
    def frei(x, y, r, road_gap=.7):
        if rdist(x, y) < RW + road_gap + r: return False
        for (lx, ly, lz, lr) in LM.values():
            if math.hypot(x - lx, y - ly) < lr + r: return False
        for (bx, by, br) in BELEGT:
            if (x - bx) ** 2 + (y - by) ** 2 < (r + br) ** 2: return False
        return True
    def streu(n, region, r, tries=40, road_gap=.7, band_ruhe=True, ymin=None, ymax=None):
        """n Orte in einer Welt (0..3), mit Mindestabstand r zu allem anderen"""
        out = []; ya = [-39.5, YB[0], YB[1], YB[2]][region] if ymin is None else ymin; yb = [YB[0], YB[1], YB[2], 38.0][region] if ymax is None else ymax
        for _ in range(n * tries):
            if len(out) >= n: break
            x = random.uniform(-24, 24); y = random.uniform(ya, yb)
            if band_ruhe and min(abs(y - b_) for b_ in YB) < 2.2 and random.random() < .8: continue
            if weg(x, y)[region] < .6 or not frei(x, y, r, road_gap): continue
            BELEGT.append((x, y, r)); out.append((x, y))
        return out

    # ------------------------------------------------ Strassenrand: Steine, Pfosten, Bruecken
    SK_ = pbr('castle_brick_broken_06', .9, (.5, .48, .46)); SG_ = pbr('mossy_stone_wall', .8, (.42, .5, .4)); SH_ = pbr('stacked_stone_wall', .9, (.42, .44, .48)); SS_ = pbr('dark_rock', .9, (.4, .34, .32))
    rand_v = [vorlage('rand%d' % i, [box((0, 0, .12), (random.uniform(.25, .45), random.uniform(.2, .35), random.uniform(.2, .35)), mat, (0, 0, random.uniform(-.3, .3)), .04)]) for i, mat in enumerate((SK_, SG_, SH_, SS_))]
    pfosten = vorlage('pfosten', [box((0, 0, .5), (.16, .16, 1.0), pbr('wood_trunk_wall', 2.5, (.32, .26, .2)), bevel=.01)])
    tang = np.gradient(ROAD[:, :2], axis=0); tang /= np.linalg.norm(tang, axis=1, keepdims=True) + 1e-9; nrm = np.stack([-tang[:, 1], tang[:, 0]], -1)
    k = 0
    while k < len(ROAD):
        p = ROAD[k]; w = weg(p[0], p[1]); reg = int(np.argmax(w))
        for sgn in (-1, 1):
            if random.random() < (.55, .75, .35, .5)[reg]:
                off = RW + random.uniform(.05, .3); x, y = p[0] + nrm[k, 0] * off * sgn, p[1] + nrm[k, 1] * off * sgn
                put(rand_v[reg], x, y, hgt(x, y) - .05, s=random.uniform(.7, 1.3))
        k += random.randint(4, 9)
    # Bruecken ueber Lava und Graben
    BR = pbr('castle_brick_broken_06', .7, (.36, .32, .3))
    inriv = np.array([min(vkd.find((p[0], p[1], 0))[2], abs(math.sqrt(((p[0] - FX) / 11.5) ** 2 + ((p[1] - FY) / 7.0) ** 2) - 1) * 14.0) < 2.6 for p in ROAD])
    k = 0
    while k < len(ROAD):
        if inriv[k] and weg(ROAD[k, 0], ROAD[k, 1])[3] > .5:
            j = k
            while j < len(ROAD) and inriv[j]: j += 1
            for q in range(k, j, 3):
                p = ROAD[q]; ang = math.atan2(tang[q, 1], tang[q, 0])
                for sgn in (-1, 1):
                    x, y = p[0] + nrm[q, 0] * (RW + .05) * sgn, p[1] + nrm[q, 1] * (RW + .05) * sgn
                    box((x, y, p[2] + .15), (.42, .28, .5), BR, (0, 0, ang), .03)
            for q in (k, j - 1):
                p = ROAD[q]
                for sgn in (-1, 1):
                    x, y = p[0] + nrm[q, 0] * (RW + .1) * sgn, p[1] + nrm[q, 1] * (RW + .1) * sgn
                    box((x, y, p[2] + .5), (.4, .4, 1.1), BR, (0, 0, 0), .03); flamme((x, y, p[2] + 1.08), .35, 60, (1, .45, .12))
            k = j
        k += 1

    tick('Aschenkathedrale')
    # ------------------------------------------------ Aschenkathedrale
    WALL = pbr('castle_brick_broken_06', .6, (.6, .56, .53)); PIL = pbr('castle_brick_broken_06', .7, (.64, .6, .56)); FLOOR = pbr('monastery_stone_floor', .3, (.58, .54, .5))
    WAX = flatm('wachs', (.75, .68, .55), .5); KF = emis('kf', (1, .45, .12), 6)
    lx, ly, lz, lr = LM['kathedrale']; z0 = .4
    L, Bq = 12.0, 5.8; x0 = lx - L / 2 - .6; x1 = x0 + L
    box((lx - .2, ly, z0 - .35), (L + 4.4, Bq + 3.4, .5), PIL, bevel=.05); box((lx - .3, ly, z0 - .1), (L + 2.0, Bq + 1.4, .3), FLOOR, bevel=0)
    random.seed(9); n_ = int(L / 1.5)
    for side in (-1, 1):                               # Laengswaende: Pfeiler und Fensterbruestung, nach Osten zerfallen
        for i in range(n_):
            xa = x0 + i * 1.5; decay = 1 - .6 * (i / n_)
            if random.random() < .12: continue
            hp = 5.4 * decay * random.uniform(.7, 1.05); box((xa + .3, ly + side * Bq / 2, z0 + hp / 2), (.6, .7, hp), WALL)
            hs = random.uniform(.8, 1.3); box((xa + 1.05, ly + side * Bq / 2, z0 + hs / 2), (.92, .55, hs), WALL)
            box((xa + .3, ly + side * (Bq / 2 + .6), z0 + hp * .3), (.5, .6, hp * .6), WALL)
    for xx in np.arange(x0 + 1.8, x1 - 1.2, 2.2):       # Pfeilerreihen im Schiff
        for side in (-1, 1):
            hh = random.choice([4.2, 3.0, 1.0, 3.6, .5]); cyl((xx, ly + side * 1.45, z0), .3, hh, PIL, 12); box((xx, ly + side * 1.45, z0 + .12), (.8, .8, .25), PIL)
            if hh < 2 and random.random() < .7:
                for dz in range(3): cyl((xx + .6 + dz * .7, ly + side * 1.0 + random.uniform(-.2, .2), z0 + .3), .3, .65, PIL, 12, rot=(0, math.pi / 2, random.uniform(-.4, .4)))
    light('AREA', (lx, ly, z0 + 8), (1, .55, .25), 2600, 9.0)
    # Westfront mit Portal und zwei Tuermen
    for side in (-1, 1):
        box((x0 - .3, ly + side * 1.75, z0 + 3.2), (.8, 2.0, 6.4), WALL)
        tx, ty = x0 - .4, ly + side * (Bq / 2 + .4); th = 8.5 if side < 0 else 5.2
        box((tx, ty, z0 + th / 2), (2.6, 2.6, th), WALL); box((tx, ty, z0 + th + .15), (3.0, 3.0, .3), PIL)
        if side < 0: cyl((tx, ty, z0 + th + .3), 1.75, 4.5, pbr('castle_wall_slates', .6, (.36, .33, .32)), 4, 0, (0, 0, math.pi / 4))
        else: box((tx + .5, ty + .5, z0 + th + .6), (1.2, 1.0, 1.0), WALL)
    box((x0 - .3, ly, z0 + 5.2), (.8, 1.6, 2.2), WALL)
    # Apsis
    for a in np.linspace(-math.pi / 2, math.pi / 2, 9):
        ax, ay = x1 + math.cos(a) * 2.6, ly + math.sin(a) * 2.6; hh = random.uniform(2.5, 5.0)
        box((ax, ay, z0 + hh / 2), (.6, 1.0, hh), WALL, (0, 0, a))
    # Altar, Kerzen, Bannkreis
    box((x1 - .2, ly, z0 + .5), (1.0, 2.2, 1.0), PIL)
    for i in range(9):
        cx_, cy_ = x1 - .2 + random.uniform(-.35, .35), ly + random.uniform(-.95, .95); h_ = random.uniform(.15, .4); cyl((cx_, cy_, z0 + 1.0), .05, h_, WAX, 8); flamme((cx_, cy_, z0 + 1.0 + h_), .12)
    light('POINT', (x1 - .4, ly, z0 + 2.2), (1, .5, .18), 900, .6)
    RUNE = emis('rune', (1, .07, .02), 2.2)
    for r_, w_ in [(1.9, .05), (1.5, .03)]:
        bpy.ops.mesh.primitive_torus_add(major_radius=r_, minor_radius=w_, location=(lx - .8, ly, z0 + .07)); t_ = bpy.context.object; t_.scale.z = .2; t_.data.materials.append(RUNE)
    for i in range(6):
        a = i / 6 * math.tau; box((lx - .8 + math.cos(a) * 1.7, ly + math.sin(a) * 1.7, z0 + .07), (.34, .07, .02), RUNE, (0, 0, a), 0)
        b_ = i / 3 * math.pi; box((lx - .8 + math.cos(b_) * 1.0, ly + math.sin(b_) * 1.0, z0 + .07), (1.75, .05, .02), RUNE, (0, 0, b_ + math.pi / 2), 0)
    light('POINT', (lx - .8, ly, z0 + .8), (1, .15, .05), 260, 1.2)
    for (xx, yy) in [(x0 - 1.6, ly - 2.2), (x0 - 1.6, ly + 2.2)]:      # Feuerschalen am Portal
        cyl((xx, yy, hgt(xx, yy)), .12, .9, EISEN, 8); cyl((xx, yy, hgt(xx, yy) + .9), .25, .25, EISEN, 12, .5); flamme((xx, yy, hgt(xx, yy) + 1.1), .55, 420, (1, .48, .15), .2)
    # Vorlagen der Kathedralenwelt
    statue = gltf('gothic_statue', 2.4, mat=pbr('castle_brick_broken_06', 1.6, (.42, .4, .38)))
    sockel = vorlage('sockel', [box((0, 0, .3), (1.1, 1.1, .6), PIL)])
    pf_v = [vorlage('pfeiler%d' % i, [box((0, 0, .2), (1.1, 1.1, .4), PIL), cyl((0, 0, .4), .3, h_, PIL, 12)]) for i, h_ in enumerate((1.0, 2.2, 3.6))]
    trommel = vorlage('trommel', [cyl((0, 0, .3), .3, .7, PIL, 12, rot=(0, math.pi / 2, 0))])
    def truemmer(mat, n, spread, seed):
        random.seed(seed); o = []
        for _ in range(n):
            s_ = random.uniform(.15, .4); o.append(box((random.uniform(-spread, spread), random.uniform(-spread * .7, spread * .7), s_ * .3), (s_ * 1.4, s_, s_ * .7), mat, (random.uniform(-.3, .3), random.uniform(-.3, .3), random.uniform(0, 3)), .03))
        return o
    schutt_k = [vorlage('schuttk%d' % i, truemmer(PIL, 9, 1.0, 40 + i)) for i in range(3)]
    mauer_k = []
    for i in range(4):
        random.seed(60 + i); teile = []; x = -1.8
        while x < 1.8:
            hh = random.uniform(.6, 2.8) * (1 - abs(x) / 2.4); teile.append(box((x, 0, hh / 2), (.62, .5, max(.2, hh)), WALL)); x += .6
        mauer_k.append(vorlage('mauerk%d' % i, teile))
    grab_k = vorlage('grabk', [box((0, 0, .15), (.9, 1.9, .3), PIL), box((0, .8, .55), (.8, .2, 1.0), PIL)])
    KOHLE = emis('kohle', (1, .28, .04), 6)
    feuer_k = vorlage('becken', [cyl((math.cos(a) * .22, math.sin(a) * .22, 0), .04, .8, EISEN, 6, rot=(math.cos(a) * .2, -math.sin(a) * .2, 0)) for a in (0, 2.1, 4.2)] + [cyl((0, 0, .75), .2, .3, EISEN, 14, .5), cyl((0, 0, 1.0), .42, .04, KOHLE, 14)])
    asche_baum = [vorlage('ascheb%d' % i, baum(random.uniform(3.5, 5), rinde('kohle%d' % i, (.01, .009, .008), (.05, .045, .04)), 200 + i, 3)) for i in range(3)]
    kerze_v = []
    for i in range(3):
        random.seed(80 + i); teile = []
        for j in range(5):
            cx_, cy_ = random.uniform(-.4, .4), random.uniform(-.4, .4); h_ = random.uniform(.15, .45); teile.append(cyl((cx_, cy_, 0), .06, h_, WAX, 8))
            teile.append(cyl((cx_, cy_, h_), .05, .14, KF, 6, 0))
        kerze_v.append(vorlage('kerzen%d' % i, teile))
    random.seed(5)
    for x, y in streu(20, 0, 1.6): put(random.choice(mauer_k), x, y, rot=random.uniform(-.4, .4) + random.choice((0, math.pi / 2)), s=random.uniform(.8, 1.3))
    for x, y in streu(16, 0, .8): put(random.choice(pf_v), x, y, rot=random.uniform(0, 1))
    for x, y in streu(20, 0, .7): put(random.choice(schutt_k), x, y, s=random.uniform(.7, 1.4))
    for x, y in streu(10, 0, .7): put(trommel, x, y, rot=None)
    for x, y in streu(8, 0, .9): put(sockel, x, y, rot=0); put(statue, x, y, hgt(x, y) + .6, rot=random.uniform(-.6, .6) + math.pi)
    for x, y in streu(14, 0, 1.2): put(grab_k, x, y, rot=random.uniform(-.25, .25))
    for x, y in streu(8, 0, 1.0): put(random.choice(asche_baum), x, y, s=random.uniform(.8, 1.2))
    for x, y in streu(24, 0, .5, road_gap=.15):
        put(random.choice(kerze_v), x, y); light('POINT', (x, y, hgt(x, y) + .6), (1, .5, .17), random.uniform(25, 50), .2)
    for x, y in streu(5, 0, 1.0, road_gap=.3):
        put(feuer_k, x, y); flamme((x, y, hgt(x, y) + 1.02), .55, 0); light('POINT', (x, y, hgt(x, y) + 2.0), (1, .45, .14), 300, .3)

    tick('Gruft')
    k = 30
    while k < len(ROAD) - 30:                                  # Feuerbecken am Weg durch die Asche
        p = ROAD[k]
        if weg(p[0], p[1])[0] > .8 and p[1] > -36:
            sg = 1 if (k // 60) % 2 else -1; x, y = p[0] + nrm[k, 0] * (RW + 1.0) * sg, p[1] + nrm[k, 1] * (RW + 1.0) * sg
            if frei(x, y, .3, -.5): put(feuer_k, x, y); flamme((x, y, hgt(x, y) + 1.02), .75, 0); light('POINT', (x, y, hgt(x, y) + 2.0), (1, .45, .14), 220, .3); BELEGT.append((x, y, .4))
        k += 55
    # ------------------------------------------------ Ertrunkene Gruft
    MOOS = pbr('mossy_stone_wall', .7, (.42, .5, .4)); SARG = pbr('stacked_stone_wall', 1.0, (.42, .45, .4)); MOOSB = pbr('mossy_brick_floor', .6, (.4, .46, .38))
    GLIMM = emis('glimm', (.35, 1, .4), 6)
    lx, ly, lz, lr = LM['gruft']; z0 = .35
    for k_, (s_, h_) in enumerate([(8.4, .5), (7.2, .5), (6.0, .5)]): box((lx, ly, z0 - .6 + h_ * k_ + h_ / 2), (s_, s_ * .9, h_), MOOSB)
    zt = z0 - .6 + 1.5
    box((lx, ly + .2, zt + 1.6), (4.2, 3.8, 3.2), MOOS)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cyl((lx + sx * 2.6, ly + sy * 2.3, zt), .32, 3.6 if sx * sy > 0 else 2.0, MOOS, 10); box((lx + sx * 2.6, ly + sy * 2.3, zt + .2), (.9, .9, .4), MOOS)
    dome = kugel((lx, ly + .2, zt + 3.2), 2.0, MOOS, (1, 1, .85), 20)
    bm = dome.modifiers.new('boo', 'BOOLEAN'); cut = box((lx + 1.4, ly + .9, zt + 4.6), (2.2, 2.2, 2.4), MOOS, (.3, .2, .5), 0); bm.object = cut; bm.operation = 'DIFFERENCE'; cut.hide_render = True; cut.hide_viewport = True
    box((lx - 2.12, ly + .2, zt + .8), (.08, .9, 1.6), emis('tuer', (.35, 1, .4), 3), bevel=0)                 # leuchtende Tuer nach Westen (zur Strasse)
    box((lx - 2.2, ly + .2, zt + 2.2), (.3, 1.9, .4), MOOS)
    light('POINT', (lx - 3.0, ly + .2, zt + 1.2), (.3, 1, .4), 650, .6); light('POINT', (lx + .4, ly + .8, zt + 4.2), (.35, 1, .45), 500, .8)
    sarg_v = []
    for i, offen in enumerate((False, True)):
        t_ = [box((0, 0, .45), (1.1, 2.3, .9), SARG), box((0, 0, .98), (1.25, 2.45, .16), SARG) if not offen else box((.5, -.4, .5), (1.25, 2.45, .16), SARG, (0, -.5, .35))]
        sarg_v.append(vorlage('sarg%d' % i, t_))
    for (dx, dy, r_) in [(-3.8, 3.6, .2), (3.9, 3.2, -.3), (4.2, -2.6, .1), (-3.4, -3.3, .5)]: put(sarg_v[(dx > 0) * 1], lx + dx, ly + dy, rot=r_, sink=.25)
    put(statue, lx - 3.4, ly + 2.0, zt - .9, rot=-math.pi / 2 - .2); put(statue, lx - 3.4, ly - 1.6, zt - .9, rot=-math.pi / 2 + .2)
    wurzel = gltf('root_cluster_01', s=.55); stumpf = gltf('tree_stump_01', s=1.0); moosfels = gltf('rock_moss_set_01', s=.12); stamm = gltf('dead_tree_trunk', 1.2); stamm2 = gltf('dead_tree_trunk_02', 1.0)
    kaefig = gltf('caged_hanging_light', .75)
    put(wurzel, lx + 2.0, ly + 2.4, zt + 2.6, rot=1.0, s=1.4, tilt=(.3, 1.2))
    pf_g = [vorlage('pfeilerg%d' % i, [box((0, 0, .3), (1.1, 1.1, .6), MOOS), box((0, 0, h_ / 2), (.75, .75, h_), MOOS)]) for i, h_ in enumerate((1.4, 2.6, 3.4))]
    schilf_m = flatm('schilf', (.07, .08, .035), .8)
    schilf = []
    for i in range(3):
        random.seed(120 + i); t_ = []
        for j in range(14):
            a = random.uniform(0, math.tau); r_ = random.uniform(0, .45); t_.append(cyl((math.cos(a) * r_, math.sin(a) * r_, 0), .025, random.uniform(.6, 1.4), schilf_m, 4, 0, (random.uniform(-.25, .25), random.uniform(-.25, .25), 0)))
        schilf.append(vorlage('schilf%d' % i, t_))
    tot_g = [vorlage('totg%d' % i, baum(random.uniform(3.5, 5.5), rinde('rindeg%d' % i, (.012, .014, .01), (.06, .07, .05)), 300 + i, 4)) for i in range(4)]
    laterne_g = vorlage('lat_g', [box((0, 0, 1.2), (.14, .14, 2.4), pbr('wood_trunk_wall', 2.5, (.3, .26, .22)), bevel=.01), box((.25, 0, 2.3), (.6, .1, .1), pbr('wood_trunk_wall', 2.5, (.3, .26, .22)), bevel=.01)])
    random.seed(6)
    for x, y in streu(26, 1, .6, road_gap=.25): put(random.choice(schilf), x, y, s=random.uniform(.8, 1.4), sink=.1)
    for x, y in streu(12, 1, 1.0): put(random.choice(pf_g), x, y, rot=random.uniform(0, 1), sink=random.uniform(.0, .8), tilt=(random.uniform(-.12, .12), random.uniform(-.12, .12)))
    for x, y in streu(10, 1, 1.4): put(random.choice(sarg_v), x, y, sink=random.uniform(.2, .6), tilt=(random.uniform(-.15, .15), random.uniform(-.15, .15)))
    for x, y in streu(10, 1, 1.4): put(random.choice(tot_g), x, y, sink=.1, s=random.uniform(.8, 1.2))
    for x, y in streu(6, 1, .8): put(stumpf, x, y, s=random.uniform(.8, 1.3))
    for x, y in streu(6, 1, 1.4): put(random.choice((stamm, stamm2)), x, y, s=random.uniform(.9, 1.3), sink=.2)
    for x, y in streu(10, 1, .9): put(moosfels, x, y, s=random.uniform(.7, 1.4), sink=.1)
    for x, y in streu(5, 1, .9): put(wurzel, x, y, s=random.uniform(.4, .7), sink=.2)
    for x, y in streu(9, 1, .5, road_gap=.1):
        z_ = hgt(x, y); put(laterne_g, x, y, rot=0); put(kaefig, x + .46, y, z_ + 1.6, rot=0)
        kugel((x + .46, y, z_ + 1.85), .09, GLIMM); light('POINT', (x + .46, y, z_ + 1.8), (.35, 1, .45), random.uniform(120, 200), .15)
    for x, y in streu(14, 1, .3, road_gap=.5):                 # Irrlichter ueber dem Wasser
        if hgt(x, y) < -.05: kugel((x, y, .5), .06, GLIMM); light('POINT', (x, y, .55), (.4, 1, .5), 40, .1)

    tick('Totenhain')
    # ------------------------------------------------ Totenhain
    RIN = [rinde('rinde%d' % i, (.006, .006, .008), (.035, .035, .042)) for i in range(3)]
    GRAB = pbr('rock_wall_08', 1.3, (.42, .43, .46), 1.6)
    lx, ly, lz, lr = LM['baum']; z0 = .55
    rr = baum(14.0, RIN[0], 777, 7, .065, (.3, .75), 14, .07)[0]; rr.location = (lx, ly, z0)
    for a in np.linspace(0, math.tau, 9)[:-1]:
        gx, gy = lx + math.cos(a) * 4.4, ly + math.sin(a) * 3.6
        if rdist(gx, gy) > RW + .6: box((gx, gy, hgt(gx, gy) + .6), (.7, .2, 1.2), GRAB, (0, random.uniform(-.15, .15), a + math.pi / 2), .05)
    for (dx, dy, dz) in [(-2.5, 1.0, 5.5), (2.8, -.6, 6.2), (.6, 2.6, 7.0), (-1.4, -2.2, 4.6)]:
        put(kaefig, lx + dx, ly + dy, z0 + dz, rot=random.uniform(0, 3)); kugel((lx + dx, ly + dy, z0 + dz + .25), .09, emis('blassl', (.55, .8, 1), 14)); light('POINT', (lx + dx, ly + dy, z0 + dz + .2), (.55, .8, 1), 160, .15)
        cyl((lx + dx, ly + dy, z0 + dz + .7), .012, 1.6, EISEN, 4)
    light('POINT', (lx, ly - 1.0, z0 + 1.0), (.4, .7, 1), 300, 1.5)
    GEIST = emis('geist', (.55, .8, 1), 8)
    for a in np.linspace(0, math.tau, 14, endpoint=False):
        gx, gy = lx + math.cos(a) * 3.3, ly + math.sin(a) * 2.7
        if rdist(gx, gy) > RW + .3: cyl((gx, gy, hgt(gx, gy)), .05, .3, WAX, 8); cyl((gx, gy, hgt(gx, gy) + .3), .045, .13, GEIST, 6, 0)
    light('POINT', (lx + 1.5, ly - 3.5, z0 + 9.0), (.6, .8, 1), 2500, 2.0)
    baeume = [vorlage('baum%d' % i, baum(random.uniform(4.5, 7.5), RIN[i % 3], 400 + i, 5, .05)) for i in range(7)]
    grab_h = [vorlage('grabh0', [box((0, 0, .55), (.75, .2, 1.1), GRAB, (0, .06, 0), .06), kugel((0, 0, 1.08), .37, GRAB, (1, .27, .9))]),
              vorlage('grabh1', [box((0, 0, .7), (.18, .18, 1.4), GRAB), box((0, 0, 1.05), (.75, .18, .18), GRAB), box((0, 0, .07), (.55, .4, .14), GRAB)]),
              vorlage('grabh2', [box((0, 0, .3), (.75, .22, .6), GRAB, (0, 0, .08), .03), box((.05, -.9, .12), (.9, 1.6, .14), GRAB, (.04, .03, .05), .02)]),
              vorlage('grabh3', [box((0, 0, .9), (1.0, 1.0, .2), GRAB), box((0, 0, .45), (.8, .8, .9), GRAB), box((0, 0, 1.1), (.5, .5, .3), GRAB)])]
    mauer_h = []
    for i in range(3):
        random.seed(140 + i); teile = []; x = -2.0
        while x < 2.0:
            hh = random.uniform(.5, 1.2); teile.append(box((x, 0, hh / 2), (.55, .45, hh), SH_)); x += .52
        mauer_h.append(vorlage('mauerh%d' % i, teile))
    laterne = gltf('Lantern_01', s=2.2)
    pfahl = vorlage('pfahl', [box((0, 0, 1.2), (.13, .13, 2.4), pbr('wood_trunk_wall', 2.5, (.3, .26, .22)), bevel=.01), box((.25, 0, 2.3), (.6, .1, .1), pbr('wood_trunk_wall', 2.5, (.3, .26, .22)), bevel=.01)])
    aeste = gltf('dry_branches_medium_01', s=1.2)
    random.seed(7)
    for x, y in streu(220, 2, .95, road_gap=.9): put(random.choice(baeume), x, y, s=random.uniform(.75, 1.25), tilt=(random.uniform(-.06, .06), random.uniform(-.06, .06)))
    for x, y in streu(60, 2, .55, road_gap=.3): put(random.choice(grab_h), x, y, rot=random.uniform(-.3, .3) + random.choice((0, 0, math.pi)), tilt=(random.uniform(-.12, .12), random.uniform(-.12, .12)))
    for x, y in streu(8, 2, 2.0): put(random.choice(mauer_h), x, y, rot=random.uniform(-.5, .5))
    for x, y in streu(8, 2, .8): put(random.choice((stumpf, aeste)), x, y, s=random.uniform(.8, 1.2))
    for x, y in streu(4, 2, .9): put(sockel, x, y, rot=0); put(statue, x, y, hgt(x, y) + .6, rot=math.pi + random.uniform(-.5, .5))
    for x, y in streu(14, 2, .4, road_gap=.1):
        z_ = hgt(x, y); put(pfahl, x, y, rot=0); put(laterne, x + .46, y, z_ + 1.6, rot=0)
        kugel((x + .46, y, z_ + 1.82), .07, emis('licht', (1, .6, .25), 22)); light('POINT', (x + .46, y, z_ + 1.8), (1, .6, .28), 90, .1)

    tick('Schlackenschlund')
    # ------------------------------------------------ Schlackenschlund
    BAS = pbr('volcanic_rock_tiles', .9, (.42, .37, .34), 1.6); FELS = pbr('dark_rock', .7, (.36, .31, .29), 1.8); FESTW = pbr('rock_wall_08', .5, (.42, .37, .35), 1.6)
    GLUT = emis('fenster', (1, .22, .03), 2.5)
    lx, ly, lz, lr = LM['festung']; z0 = 1.5
    FWx, FWy = 8.0, 4.2
    for (cx_, cy_, sx, sy) in [(lx, ly - FWy, FWx * 2, .9), (lx, ly + FWy, FWx * 2, .9), (lx - FWx, ly, .9, FWy * 2), (lx + FWx, ly, .9, FWy * 2)]:
        if sy < 1:  # Mauer mit Tor in der Vorderseite
            if cy_ < ly:
                for side in (-1, 1): box((cx_ + side * (FWx / 2 + .8), cy_, z0 + 2.2), (FWx - 1.6, .9, 4.4), FESTW)
                box((cx_, cy_, z0 + 3.8), (3.2, .9, 1.2), FESTW); box((cx_, cy_ - .05, z0 + 1.6), (2.0, .2, 3.2), GLUT, bevel=0)
                light('POINT', (cx_, cy_ - 1.6, z0 + 1.6), (1, .4, .1), 700, .8)
            else: box((cx_, cy_, z0 + 2.2), (sx, sy, 4.4), FESTW)
        else: box((cx_, cy_, z0 + 2.2), (sx, sy, 4.4), FESTW)
        n_ = int(max(sx, sy) / .9)
        for i in range(n_):
            if i % 2: continue
            t_ = -max(sx, sy) / 2 + (i + .5) * .9
            if sy < 1 and cy_ < ly and abs(t_) < 1.6: continue
            box((cx_ + (t_ if sy < 1 else 0), cy_ + (0 if sy < 1 else t_), z0 + 4.7), (.6 if sy < 1 else .95, .95 if sy < 1 else .6, .6), FESTW)
    for sx in (-1, 1):
        for sy in (-1, 1):
            tx, ty = lx + sx * FWx, ly + sy * FWy; th = 7.0 if sy < 0 else 8.5
            cyl((tx, ty, z0), 1.7, th, FESTW, 12); cyl((tx, ty, z0 + th), 2.0, .6, FESTW, 12)
            cyl((tx, ty, z0 + th + .6), 2.0, 2.6, pbr('castle_wall_slates', .6, (.2, .18, .18)), 12, 0)
            for k_ in range(3): a = sx * 1.0 + k_ * 2.1; box((tx + math.cos(a) * 1.72, ty + math.sin(a) * 1.72, z0 + th * .6), (.12, .5, .8), GLUT, (0, 0, a), 0)
    box((lx, ly + 1.2, z0 + 4.5), (6.0, 4.2, 9.0), FESTW); box((lx, ly + 1.2, z0 + 9.2), (6.6, 4.8, .5), FESTW)
    for dx in (-1.8, 1.8):
        cyl((lx + dx, ly + 2.2, z0 + 9.4), .6, 3.0, FESTW, 10, .45); cyl((lx + dx, ly + 2.2, z0 + 12.38), .4, .05, GLUT, 10)
        light('POINT', (lx + dx, ly + 2.2, z0 + 13.0), (1, .35, .08), 900, .4)
    for k_ in range(5): box((lx - 2.0 + k_ * 1.0, ly - .92, z0 + 6.5 - (k_ % 2) * 2.5), (.35, .1, .9), GLUT, (0, 0, 0), 0)
    light('POINT', (lx, ly - 2.0, z0 + 7.0), (1, .4, .12), 900, 1.0)
    for dx in (-5.5, -2.8, 2.8, 5.5): flamme((lx + dx, ly - FWy - .7, z0 + 3.2), .45, 260, (1, .45, .12), .2); box((lx + dx, ly - FWy - .55, z0 + 3.0), (.15, .3, .2), EISEN, bevel=0)
    for sx in (-1, 1):
        for sy in (-1, 1): light('POINT', (lx + sx * FWx, ly + sy * FWy - 2.4, z0 + 2.0), (1, .35, .08), 500, .8)
    saeule = []
    for i in range(3):
        random.seed(160 + i); t_ = []
        for (x, y, hh, r) in [(0, 0, 3.4, .42), (.62, .2, 2.4, .36), (-.5, .3, 1.9, .34), (.2, -.48, 1.2, .32), (-.25, -.42, .7, .3)]:
            hh *= random.uniform(.6, 1.3); c = cyl((x, y, 0), r, hh, BAS, 6); c.rotation_euler = (random.uniform(-.05, .05), random.uniform(-.05, .05), random.uniform(0, 1)); t_.append(c)
        saeule.append(vorlage('saeule%d' % i, t_))
    fels = [gltf('namaqualand_boulder_02', s=.5, mat=FELS), gltf('rock_07', 1.4, mat=FELS), gltf('rock_09', 1.2, mat=FELS), gltf('boulder_01', 1.6, mat=FELS)]
    spitze = []
    for i in range(3):
        random.seed(180 + i); t_ = []
        for j in range(5):
            a = random.uniform(0, math.tau); r_ = random.uniform(0, .6); t_.append(cyl((math.cos(a) * r_, math.sin(a) * r_, 0), random.uniform(.25, .45), random.uniform(1.5, 3.5), FELS, 6, .02, (random.uniform(-.2, .2), random.uniform(-.2, .2), 0)))
        spitze.append(vorlage('spitze%d' % i, t_))
    random.seed(8)
    def trocken(x, y): return hgt(x, y) > .2
    for x, y in streu(30, 3, 1.1, road_gap=.6):
        if trocken(x, y): put(random.choice(saeule), x, y, s=random.uniform(.7, 1.4))
    for x, y in streu(30, 3, 1.0, road_gap=.5):
        if trocken(x, y): put(random.choice(fels), x, y, s=random.uniform(.6, 1.3), sink=.1)
    for x, y in streu(24, 3, .9, road_gap=.6):
        if trocken(x, y): put(random.choice(spitze), x, y, s=random.uniform(.7, 1.3))
    for x, y in streu(7, 3, .9, road_gap=.3):
        if trocken(x, y): put(feuer_k, x, y); flamme((x, y, hgt(x, y) + 1.02), .55, 0); light('POINT', (x, y, hgt(x, y) + 2.0), (1, .42, .12), 300, .3)
    for (rx, ry) in RIV[::14]:                                 # Licht der Lavastroeme
        if gewichte(rx, ry)[3] > .5: light('POINT', (rx, ry, .6), (1, .32, .06), 380, 1.5)
    for a in np.linspace(0, math.tau, 12, endpoint=False): light('POINT', (FX + 11.5 * math.cos(a), FY + 7 * math.sin(a), .6), (1, .32, .06), 380, 1.5)

    tick('Kamera')
    # ------------------------------------------------ Licht und Kamera
    def spot(yc, c, e, size=1.2):
        light('SPOT', (-22, yc + 12, 38), c, e, 3.0, (2, yc, 0), size, .9).visible_glossy = False
    spot(YB[0] - 9, (1, .6, .36), 70000); spot((YB[0] + YB[1]) / 2, (.45, .85, .5), 40000); spot((YB[1] + YB[2]) / 2, (.55, .7, 1), 150000); spot(YB[2] + 9, (1, .4, .2), 25000)
    sun = light('SUN', (0, 0, 30), (.6, .7, 1), .35); sun.data.angle = math.radians(4); sun.rotation_euler = (math.radians(38), math.radians(-28), math.radians(20))
    w = bpy.data.worlds.new('welt'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.01, .012, .02, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .6
    cd = bpy.data.cameras.new('kamera'); cd.type = 'ORTHO'; cd.ortho_scale = HM; cd.clip_start = 1; cd.clip_end = 300
    cam = bpy.data.objects.new('kamera', cd); col.objects.link(cam); sc.camera = cam
    cam.location = Vector((0, -CE, SE)) * 120; cam.rotation_euler = (Vector((0, 0, 0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.view_layer.update()

    # ------------------------------------------------ Levelpunkte aus der 3D-Strasse
    from bpy_extras.object_utils import world_to_camera_view
    R3 = np.array([[ROAD[i, 0], ROAD[i, 1], hgt(ROAD[i, 0], ROAD[i, 1]) + .02] for i in range(len(ROAD))])
    proj = np.array([[(v := world_to_camera_view(sc, cam, Vector(p)))[0], 1 - v[1]] for p in R3])
    px = proj * [W, H]; s2 = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(px, axis=0), axis=1))])
    def cross(y):
        i = np.where((px[:-1, 1] > y) & (px[1:, 1] <= y))[0]; return s2[i[0]]
    b = [cross(f * H) for f in BANDS]; s0 = s2[np.where(px[:, 1] <= .962 * H)[0][0]]
    starts = [s0, b[0] + 80, b[1] + 80, b[2] + 80]; ends = [b[0] - 80, b[1] - 80, b[2] - 80, s2[-1] - 25]
    nodes = []
    for k_, (a_, c_) in enumerate(REG):
        for sv in np.linspace(starts[k_], ends[k_], c_ - a_): nodes.append([float(np.interp(sv, s2, proj[:, 0])), float(np.interp(sv, s2, proj[:, 1]))])
    json.dump({'nodes': nodes, 'road': proj[::4].round(5).tolist(), 'labels': [list(l) for l in LABELS], 'rw_px': RW * PPM}, open(os.path.join(OUT, 'strasse.json'), 'w'))
    print('NODES', len(nodes), flush=True)
    if O.get('blend'): bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'karte.blend'))
    sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGB'; sc.render.image_settings.color_depth = '16'; sc.render.filepath = os.path.join(OUT, 'roh.png')
    sc.use_nodes = True; ct = sc.node_tree; rl = ct.nodes.get('Render Layers') or ct.nodes.new('CompositorNodeRLayers')
    cp = ct.nodes.get('Composite') or ct.nodes.new('CompositorNodeComposite'); ct.links.new(rl.outputs['Image'], cp.inputs['Image'])
    kw = ct.nodes.new('CompositorNodeKuwahara'); kw.variation = 'ANISOTROPIC'; kw.inputs['Size'].default_value = max(2, int(round(6 * SK)))
    fo = ct.nodes.new('CompositorNodeOutputFile'); fo.base_path = OUT; fo.file_slots[0].path = 'pinsel_'; fo.format.file_format = 'PNG'; fo.format.color_mode = 'RGB'; fo.format.color_depth = '16'
    ct.links.new(rl.outputs['Image'], kw.inputs[0]); ct.links.new(kw.outputs[0], fo.inputs[0])
    bpy.ops.render.render(write_still=True); print('FERTIG', flush=True)

# ================================================================ Nachbearbeitung (python3 mit PIL/scipy)
def post_main():
    from PIL import Image, ImageDraw, ImageFont
    from scipy import ndimage as nd
    OUT = sys.argv[1]; Q = int(sys.argv[2]) if len(sys.argv) > 2 else 84
    raw = Image.open(os.path.join(OUT, 'roh.png')); a = np.asarray(raw).astype(np.float32) / (65535 if np.asarray(raw).dtype == np.uint16 else 255)
    a = a[..., :3]
    if a.shape[:2] != (H, W): a = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).resize((W, H), Image.LANCZOS)).astype(np.float32) / 255
    S = json.load(open(os.path.join(OUT, 'strasse.json'))); yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # Strassenmaske aus der projizierten Strasse
    rm = Image.new('L', (W, H), 0); dr = ImageDraw.Draw(rm); rp = [(x * W, y * H) for x, y in S['road']]
    dr.line(rp, fill=255, width=int(S['rw_px'] * 2.1), joint='curve'); road = nd.gaussian_filter(np.asarray(rm).astype(np.float32) / 255, 6)
    # 1) Pinselstrich: Kuwahara (vier Quadranten, der ruhigste gewinnt), halb eingemischt
    def kuwahara(img, r):
        lum = img @ np.array([.3, .59, .11], np.float32); k = r + 1; best = None
        for oy in (-(r // 2) - 0, r // 2):
            for ox in (-(r // 2) - 0, r // 2):
                m = np.stack([nd.uniform_filter(img[..., c], k, origin=(oy, ox)) for c in range(3)], -1)
                v = nd.uniform_filter(lum * lum, k, origin=(oy, ox)) - nd.uniform_filter(lum, k, origin=(oy, ox)) ** 2
                if best is None: best, bv = m, v
                else: sel = v < bv; best = np.where(sel[..., None], m, best); bv = np.where(sel, v, bv)
        return best
    import glob
    pf = sorted(glob.glob(os.path.join(OUT, 'pinsel_*.png')))
    if pf:
        k1 = np.asarray(Image.open(pf[-1])).astype(np.float32); k1 = k1[..., :3] / (65535 if k1.max() > 255 else 255)
        if k1.shape[:2] != (H, W): k1 = np.asarray(Image.fromarray((k1 * 255).astype(np.uint8)).resize((W, H), Image.LANCZOS)).astype(np.float32) / 255
    else: k1 = kuwahara(a, 4)
    a = a * .25 + k1 * .75
    a = np.clip(a + .45 * (a - nd.gaussian_filter(a, (1.4, 1.4, 0))), 0, 1)
    # 2) Farbstimmung je Welt, nach Bildhoehe weich verblendet
    fy = yy / H; wob = .012 * fbm(xx / W * 6, fy * 6, 1, 7, 3)
    s_ = [smooth(b - .03, b + .03, fy + wob) for b in BANDS]   # 1 unterhalb der Grenze
    wK = s_[0]; wG = s_[1] - s_[0]; wHn = s_[2] - s_[1]; wS = 1 - s_[2]
    def tone(c): return np.array(c, np.float32)[None, None]
    grade = wK[..., None] * tone((1.07, .99, .9)) + wG[..., None] * tone((.9, 1.06, .9)) + wHn[..., None] * tone((.86, .96, 1.12)) + wS[..., None] * tone((1.1, .93, .85))
    a = a * grade
    # 3) Nebel: Schwaden aus Rauschen, je Welt eigene Farbe und Dichte, ueber der Strasse duenner
    n1 = fbm(xx / W * 5, fy * 12, 1, 101, 5) * .5 + .5; n2 = fbm(xx / W * 11 + 3, fy * 22, 1, 113, 4) * .5 + .5
    mist = np.clip((n1 * .75 + n2 * .35) - .45, 0, 1) * 1.6
    dens = wK * .22 + wG * .38 + wHn * .55 + wS * .3
    fogc = wK[..., None] * tone((.36, .33, .31)) + wG[..., None] * tone((.2, .32, .22)) + wHn[..., None] * tone((.32, .4, .55)) + wS[..., None] * tone((.32, .14, .09))
    f = np.clip(mist * dens * (1 - .55 * road), 0, .7)[..., None]
    a = a * (1 - f) + fogc * f * (.6 + .4 * a.mean(-1, keepdims=True) * 2)
    # 4) Leuchten um helle Stellen
    br = np.clip(a - .55, 0, 1); a = 1 - (1 - a) * (1 - np.clip(nd.gaussian_filter(br, (14, 14, 0)) * 1.4 + nd.gaussian_filter(br, (40, 40, 0)) * 1.0, 0, 1))
    # 5) Strasse etwas heller, damit sie lesbar bleibt
    a = a * (1 + .05 * road[..., None])
    # 6) ruhige, dunklere Baender fuer die Weltnamen und dunkler Rand
    band = np.zeros((H, W), np.float32)
    for (lx, ly, _) in S['labels']:
        band = np.maximum(band, np.exp(-((yy - ly * H) / 42) ** 2) * (.35 + .65 * np.exp(-((xx - lx * W) / 330) ** 2)))
    calm = nd.gaussian_filter(a, (5, 5, 0)); a = a * (1 - band[..., None] * .55) + calm * band[..., None] * .55
    a *= (1 - .42 * band)[..., None]
    ex = np.clip(np.minimum(xx, W - 1 - xx) / 190, 0, 1) ** .7; a *= (.38 + .62 * ex)[..., None]
    ey = np.clip(np.minimum(yy, H - 1 - yy) / 110, 0, 1) ** .7; a *= (.6 + .4 * ey)[..., None]
    # 7) feines Korn wie auf Leinwand
    g = np.random.default_rng(1).normal(0, 1, (H, W)).astype(np.float32); g = nd.gaussian_filter(g, .7) * .012
    a = np.clip(a + g[..., None], 0, 1)
    im = Image.fromarray((a * 255 + .5).astype(np.uint8))
    p = os.path.join(OUT, 'worldmap.jpg'); im.save(p, quality=Q, optimize=True, progressive=True)
    print('worldmap.jpg', os.path.getsize(p) // 1024, 'KB')
    nodes = [[round(x, 4), round(y, 4)] for x, y in S['nodes']]
    json.dump({'nodes': nodes, 'labels': [[l[0], l[1], l[2]] for l in S['labels']]}, open(os.path.join(OUT, 'nodes.json'), 'w'), ensure_ascii=False, indent=1)
    P = np.array(nodes) * [W, H]; d = np.linalg.norm(P[:, None] - P[None], axis=2) + np.eye(len(P)) * 1e9
    print('kleinster Abstand', round(d.min(), 1), 'px; x', P[:, 0].min().round(), P[:, 0].max().round(), 'y', P[:, 1].min().round(), P[:, 1].max().round())
    pv = im.copy(); dr = ImageDraw.Draw(pv)
    try: fnt = ImageFont.truetype('DejaVuSans-Bold.ttf', 26); fl = ImageFont.truetype('DejaVuSans-Bold.ttf', 34)
    except OSError: fnt = fl = ImageFont.load_default()
    dr.line([tuple(q) for q in P], fill=(235, 220, 190), width=3)
    for i, (x, y) in enumerate(P):
        r = 23 if i not in (9, 19, 28, 37) else 28
        dr.ellipse([x - r, y - r, x + r, y + r], fill=(42, 37, 29), outline=(230, 210, 160), width=3); dr.text((x, y), str(i + 1), fill=(240, 232, 214), font=fnt, anchor='mm')
    for (lx, ly, t) in S['labels']: dr.text((lx * W, ly * H), t.upper(), fill=(239, 227, 200), font=fl, anchor='mm', stroke_width=3, stroke_fill=(0, 0, 0))
    pv.save(os.path.join(OUT, 'preview.png'))

if __name__ == '__main__':
    if bpy is not None: blender_main()
    else: post_main()
