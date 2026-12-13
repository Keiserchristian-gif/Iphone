#!/usr/bin/env python3
"""
Festung Ehrenbreitstein und Felsmassiv: Generator.

Liest den Geodaten-Auszug (data/festung/geo.npz, geo.json; tools/festung/geodaten.py) und schreibt nach
data/citydata/festung/:
  festung.bytes      Meshes (Format: tools/festung/fmesh.py), je Gruppe LOD-Stufen und ein Kollider
  festung.json       Gruppen, LOD-Grenzen, Materialien, ersetzte LoD2-Gebäude, Statistik
  terrain_cut.bin    Geländepunkte, die unter Baukörpern und Felsen abgesenkt werden (Format wie terrain_cut.bin)
  maske.bin          Grundrisse (0,5 m): hier stehen keine Bäume
Aufruf: python3 tools/festung/generator.py [--nur bauten|fels]
"""
import gzip, json, math, os, struct, sys, time
import numpy as np
from shapely.geometry import Polygon, LineString, Point, MultiPolygon
from shapely.ops import unary_union, nearest_points
from shapely import contains_xy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fmesh
from fmesh import Mesh
from geo import Geo, tag_h, ROOT
import bauten as BT
from bauten import Body

OUT = os.path.join(ROOT, 'data', 'citydata', 'festung')

# Festungsumrisse (OSM historic=castle): Hauptfestung, Südlicher Abschnitt, Helfenstein, Wache am mittleren Felsenweg
OUTLINES = [658556277, 659514220, 659529024, 114924183]
# keine Baukörper: Umrisse mit Teilen darin, Glas-/Holzpavillons, Dächer ohne Wände
SKIP_TAGS = {('building', 'roof'), ('building', 'bridge'), ('building:material', 'glass'), ('building:material', 'wood'),
             ('building:material', 'metal')}


# Materialien (Nummern: bauten.py). shader: boden = FPVSim/Boden (Scan in echter Größe, Fleckenwechsel, Großvariation;
# uv = Meter längs der Wand und Höhe), lit = URP/Lit (uv in Metern), fels = FPVSim/Fels (triplanar, Weltkoordinaten).
# tex: Datei in Textures/CC0 (ambientCG, CC0), size: Meter, die der Scan abdeckt; tint: Farbfaktor.
MATERIALS = [
    {'name': 'Festung_Bruchstein', 'shader': 'boden', 'tex': 'Bricks096', 'size': [2.4, 1.2], 'worn': 'Bricks098',
     'wornSize': 2.2, 'wornAmount': 0.45, 'tint': [0.98, 0.96, 0.93], 'smooth': 0.14, 'macro': 0.9, 'bump': 1.0},
    {'name': 'Festung_Sandstein', 'shader': 'boden', 'tex': 'Concrete012', 'size': [1.4, 1.4], 'tint': [0.86, 0.52, 0.43],
     'smooth': 0.16, 'macro': 0.6, 'bump': 0.8, 'mix': True},
    {'name': 'Festung_Putz', 'shader': 'boden', 'tex': 'Concrete012', 'size': [2.5, 2.5], 'tint': [1.18, 0.98, 0.62],
     'smooth': 0.12, 'macro': 0.7, 'bump': 0.35, 'mix': True},
    {'name': 'Festung_Glas', 'shader': 'lit', 'color': [0.045, 0.05, 0.055], 'smooth': 0.93, 'metal': 0.0},
    {'name': 'Festung_Holz', 'shader': 'lit', 'tex': 'Wood062', 'size': [1.2, 1.2], 'tint': [0.42, 0.36, 0.30], 'smooth': 0.32, 'bump': 0.6},
    {'name': 'Festung_Dunkel', 'shader': 'lit', 'color': [0.022, 0.021, 0.02], 'smooth': 0.05},
    {'name': 'Festung_Gras', 'shader': 'boden', 'tex': 'Grass004', 'size': [2.0, 2.0], 'worn': 'Ground037', 'wornSize': 3.0,
     'wornAmount': 0.5, 'tint': [0.92, 0.95, 0.85], 'smooth': 0.06, 'macro': 1.0, 'mix': True},
    {'name': 'Festung_Kies', 'shader': 'boden', 'tex': 'Gravel022', 'size': [2.0, 2.0], 'tint': [1.0, 0.98, 0.94], 'smooth': 0.1,
     'macro': 0.8, 'mix': True},
    {'name': 'Festung_Pflaster', 'shader': 'boden', 'tex': 'PavingStones070', 'size': [2.0, 2.0], 'tint': [0.95, 0.93, 0.9],
     'smooth': 0.18, 'macro': 0.6},
    {'name': 'Festung_Schiefer', 'shader': 'lit', 'tex': 'RoofingTiles004', 'size': [2.0, 2.0], 'tint': [0.62, 0.64, 0.68],
     'smooth': 0.32, 'bump': 1.0},
    {'name': 'Festung_Metall', 'shader': 'lit', 'tex': 'Metal009', 'size': [1.0, 1.0], 'tint': [0.22, 0.23, 0.24], 'smooth': 0.42,
     'metal': 0.75, 'bump': 0.3},
    {'name': 'Festung_Fels', 'shader': 'fels', 'tex': 'Rock030', 'size': [3.2, 3.2], 'tex2': 'Rock051', 'size2': 4.5,
     'soil': 'Ground054', 'soilSize': 2.5, 'tint': [1.08, 1.02, 0.95], 'smooth': 0.12, 'bump': 1.2},
    {'name': 'Festung_Teer', 'shader': 'boden', 'tex': 'Asphalt031', 'size': [3.0, 3.0], 'tint': [0.55, 0.55, 0.56], 'smooth': 0.2,
     'macro': 0.5, 'mix': True},
    {'name': 'Festung_Ziegel', 'shader': 'lit', 'tex': 'RoofingTiles014B', 'size': [2.0, 2.0], 'tint': [0.9, 0.85, 0.82], 'smooth': 0.25},
    {'name': 'Festung_Abdeckung', 'shader': 'boden', 'tex': 'Concrete034', 'size': [2.0, 2.0], 'tint': [0.9, 0.86, 0.8],
     'smooth': 0.15, 'macro': 0.5, 'mix': True},
]


def material_table():
    """MATERIALS mit der mittleren Helligkeit (linear) jedes Scans (FPVSim/Boden: _Cutoff)."""
    from PIL import Image
    tex = os.path.join(ROOT, 'unity', 'FPVSim', 'Assets', 'FPVSim', 'Textures', 'CC0')
    out = []
    for d in MATERIALS:
        d = dict(d)
        for key, mk in (('tex', 'mean'), ('worn', 'wornMean'), ('tex2', 'mean2')):
            if d.get(key):
                im = np.asarray(Image.open(os.path.join(tex, d[key] + '_Color.jpg')).convert('RGB').resize((128, 128)), float) / 255
                lin = np.where(im <= 0.04045, im / 12.92, ((im + 0.055) / 1.055) ** 2.4)
                d[mk] = round(float((lin @ [0.299, 0.587, 0.114]).mean()), 4)
        out.append(d)
    return out


def roof_kind(t, area):
    shape = t.get('roof:shape', 'flat'); mat = t.get('roof:material', '')
    if shape in ('gabled', 'hipped', 'pyramidal', 'gambrel') and area < 450:
        m = {'roof_tiles': BT.ZIEGEL, 'tar_paper': BT.TEER, 'concrete': BT.BETON, 'metal': BT.SCHIEFER, 'glass': BT.SCHIEFER,
             'grass': BT.GRAS}.get(mat, BT.SCHIEFER)
        return shape, m
    if shape in ('mansard', 'gambrel', 'gabled', 'hipped'):
        return 'mansard', BT.GRAS if mat == 'grass' else BT.SCHIEFER
    m = {'grass': BT.GRAS, 'gravel': BT.KIES, 'compacted': BT.KIES, 'sett': BT.PFLASTER, 'tar_paper': BT.TEER,
         'metal': BT.TEER, 'concrete': BT.KIES, 'stone': BT.PFLASTER}.get(mat)
    return 'flat', m


def ortho_green(geo, poly, ortho):
    """Anteil grüner Luftbildpixel im Polygon (für Dachflächen ohne Angabe)."""
    if ortho is None:
        return 0.0
    x0, z0, x1, z1 = poly.bounds
    xs = np.arange(x0, x1, 0.5); zs = np.arange(z0, z1, 0.5)
    X, Z = np.meshgrid(xs, zs)
    ins = contains_xy(poly.buffer(-0.8), X.ravel(), Z.ravel())
    if ins.sum() < 4:
        return 0.0
    px = ((X.ravel()[ins] + 1400) * 4).astype(int); py = ((900 - Z.ravel()[ins]) * 4).astype(int)
    c = ortho[np.clip(py, 0, ortho.shape[0] - 1), np.clip(px, 0, ortho.shape[1] - 1)].astype(float)
    g = (c[:, 1] > c[:, 0] * 1.05) & (c[:, 1] > c[:, 2] * 1.1)
    return float(g.mean())


def make_bodies(geo, zone, ortho, log):
    bodies = []
    cands = geo.polygons(lambda t: ('building' in t or 'building:part' in t))
    cands = [(w, p) for w, p in cands if zone.contains(p.representative_point())]
    outl = set(OUTLINES)
    # Umrisse, die andere Teile enthalten, sind keine Körper
    def has_parts(w, p):
        return any(o is not w and p.buffer(0.5).contains(q.representative_point()) and q.area < 0.9 * p.area for o, q in cands)
    for w, p in cands:
        t = w['tags']
        if any(t.get(k) == v for k, v in SKIP_TAGS) or p.area < 8:
            continue
        if w['id'] in outl and has_parts(w, p):
            continue
        p = BT.simplify_ring(p)
        if p.geom_type != 'Polygon' or p.area < 8:
            continue
        ring = np.array(p.exterior.coords)[:-1]
        outside = Polygon(ring).buffer(2.0).exterior
        os_pts = np.array([outside.interpolate(s).coords[0] for s in np.linspace(0, outside.length, 40, endpoint=False)])
        gm = float(np.median(geo.ground(os_pts[:, 0], os_pts[:, 1])))
        h_tag = tag_h(t, 'height'); min_h = tag_h(t, 'min_height')
        kind, top_mat = roof_kind(t, p.area)
        q_top = 25 if kind in ('gabled', 'hipped', 'pyramidal', 'gambrel') else 45
        T = geo.dom_in(p, q_top)
        ridge = geo.dom_in(p, 95)
        if h_tag is not None and (T < gm + 1.2 or T > gm + h_tag + 6):
            T = gm + h_tag
        base = None
        if min_h is not None:
            base = gm + min_h
        roofh = tag_h(t, 'roof:height', 1.0)
        if kind in ('gabled', 'hipped', 'pyramidal', 'gambrel'):
            roofh = float(np.clip(ridge - T, 1.0, 6.0))
        if top_mat is None:
            top_mat = BT.GRAS if ortho_green(geo, p, ortho) > 0.35 else BT.KIES
        colour = 'gold' if t.get('building:colour') in ('gold', 'wheat') else 'tan'
        name = t.get('name', '')
        bodies.append(Body(len(bodies), name, p, T, base, kind if kind != 'flat' else ('flat'), roofh, colour, top_mat,
                           'osm:%d' % w['id']))
    # LoD2-Festungsbauten ohne OSM-Gegenstück
    union = unary_union([b.poly for b in bodies]) if bodies else Polygon()
    for lb in geo.lod2:
        fp = lod2_footprint(lb)
        if fp is None:
            continue
        if not (zone.contains(fp.representative_point()) or lb['gml'] == 'DERPLP050000HiYw'):
            continue
        if fp.intersection(union).area > 0.4 * fp.area:
            continue
        p = BT.simplify_ring(fp)
        ys = [v[1] for part in lb['parts'] for f in part for v in f['e']]
        g0 = min(ys); top = max(ys)
        roofs = [f for part in lb['parts'] for f in part if f['t'] == 'RoofSurface']
        eave = min(v[1] for f in roofs for v in f['e']) if roofs else top
        kind = 'flat' if top - eave < 0.8 else 'mansard'
        name = 'Johannisturm' if lb['gml'] == 'DERPLP050000HiYw' else 'LoD2 ' + lb['gml']
        bodies.append(Body(len(bodies), name, p, eave, None, kind, top - eave, 'tan',
                           BT.SCHIEFER if kind != 'flat' else BT.KIES, 'lod2:' + lb['gml']))
    log('Baukörper', len(bodies))
    return bodies


def lod2_footprint(lb):
    gs = [Polygon([(v[0], v[2]) for v in f['e']]) for part in lb['parts'] for f in part if f['t'] == 'GroundSurface']
    gs = [g if g.is_valid else g.buffer(0) for g in gs]
    gs = [g for g in gs if g.area > 0.5]
    if not gs:
        return None
    u = unary_union(gs)
    if u.geom_type == 'MultiPolygon':
        u = max(u.geoms, key=lambda g: g.area)
    return u if u.area > 4 else None


def add_gates(geo, bodies, zone, log):
    n = 0
    for nd in geo.nodes:
        t = nd['tags']
        if t.get('barrier') not in ('gate', 'sally_port', 'entrance'):
            continue
        p = np.array(nd['p'], float)
        if not zone.contains(Point(p)):
            continue
        best = None
        for b in bodies:
            for i, e in enumerate(b.edges):
                if e is None or e['kind'] not in ('hof', 'aussen', 'niedrig'):
                    continue
                A, B = e['A'], e['B']
                d = (B - A) / e['L']
                u = float(np.clip((p - A) @ d, 0, e['L']))
                dist = np.linalg.norm(A + d * u - p)
                if dist < 3.5 and (best is None or dist < best[0]):
                    best = (dist, b, i, u)
        if best is None:
            continue
        _, b, i, u = best
        e = b.edges[i]
        big = t.get('barrier') == 'gate'
        w = 3.4 if big else 2.2
        h = 4.3 if big else 3.0
        if u - w / 2 - 0.9 < 0 or u + w / 2 + 0.9 > e['L']:
            continue
        gl = float(geo.ground(*(e['A'] + (e['B'] - e['A']) / e['L'] * u + e['n2'] * 1.5)))
        y0 = gl + 0.02
        if y0 + h + 1.2 > b.T:
            continue
        b.gates.append({'edge': i, 'gate': True, 'door': True, 'ring': BT.arch_ring(u - w / 2, u + w / 2, y0, y0 + h, w / 2, 28),
                        'depth': 5.0 if big else 3.5, 'name': t.get('name', '')})
        n += 1
    log('Tore', n)


def write_cut(geo, cut, path, log):
    """Geländepunkte (terrain.raw-Index, Höhe als uint16 wie terrain.raw), die tiefer gelegt werden."""
    tj = json.load(open(os.path.join(ROOT, 'data', 'citydata', 'terrain.json')))
    ny, nx = cut.shape
    rr, cc = np.nonzero(np.isfinite(cut) & (cut < geo.dgm - 0.05))
    x = geo.X0 + cc; z = geo.Z1 - rr
    col = (x - tj['x0']).astype(np.int64); row = (z - tj['z0']).astype(np.int64)
    ok = (col >= 0) & (col < tj['resolution']) & (row >= 0) & (row < tj['resolution'])
    k = (row * tj['resolution'] + col)[ok]
    h = np.clip(np.round((cut[rr, cc][ok] - tj['hmin']) / (tj['hmax'] - tj['hmin']) * 65535), 0, 65535).astype('<u2')
    rec = np.zeros(len(k), np.dtype([('k', '<u4'), ('h', '<u2')]))
    rec['k'] = k; rec['h'] = h
    with open(path, 'wb') as f:
        f.write(struct.pack('<i', len(rec))); f.write(rec.tobytes())
    log('Gelände abgesenkt', len(rec), 'Punkte')


def write_mask(geo, bodies, path, extra=None):
    """Grundrisse der Baukörper im 0,5-m-Raster, hier keine Bäume: gzip aus 'FPVM', int32 Breite, int32 Höhe,
    float32 x0, float32 z1, float32 Zelle, dann ein Byte je Zelle (Zeile 0 = Norden, 1 = Baukörper)."""
    from PIL import Image, ImageDraw
    W = int((geo.X1 - geo.X0) * 2); H = int((geo.Z1 - geo.Z0) * 2)
    im = Image.new('L', (W, H), 0); d = ImageDraw.Draw(im)
    for b in bodies:
        r = b.ring()
        d.polygon([((p[0] - geo.X0) * 2, (geo.Z1 - p[1]) * 2) for p in r], fill=1)
    polys = [] if extra is None or extra.is_empty else (list(extra.geoms) if hasattr(extra, 'geoms') else [extra])
    for g in polys:
        if g.geom_type == 'Polygon':
            d.polygon([((p[0] - geo.X0) * 2, (geo.Z1 - p[1]) * 2) for p in g.exterior.coords], fill=1)
    head = b'FPVM' + struct.pack('<iifff', W, H, float(geo.X0), float(geo.Z1), 0.5)
    with gzip.open(path, 'wb', compresslevel=9) as f:
        f.write(head + np.asarray(im, np.uint8).tobytes())


def replaced_buildings(geo, bod_union, zone, log):
    """LoD2-Gebäude, die der Generator ersetzt: zu mindestens 30 % von Baukörpern überdeckt (Index in buildings.json)."""
    blist = json.load(open(os.path.join(ROOT, 'data', 'citydata', 'buildings.json')))
    by_gml = {b['gml']: b['index'] for b in blist}
    out = []
    for lb in geo.lod2:
        fp = lod2_footprint(lb)
        if fp is None or lb['gml'] not in by_gml:
            continue
        if fp.intersection(bod_union).area >= 0.3 * fp.area and (zone.intersects(fp) or lb['gml'] == 'DERPLP050000HiYw'):
            out.append((by_gml[lb['gml']], lb['gml']))
    log('ersetzte LoD2-Gebäude', len(out))
    return sorted(out)


def main():
    t0 = time.time()
    log = lambda *a: print('%6.1fs' % (time.time() - t0), *a, flush=True)
    only = sys.argv[sys.argv.index('--nur') + 1] if '--nur' in sys.argv else None
    os.makedirs(OUT, exist_ok=True)
    geo = Geo()
    try:
        from PIL import Image
        Image.MAX_IMAGE_PIXELS = None
        ortho = np.asarray(Image.open(os.path.join(ROOT, 'data', 'citydata', 'ortho.jpg')))
    except Exception:
        ortho = None
    outl = [Polygon(geo.way[i]['pts']) for i in OUTLINES]
    zone = unary_union([o.buffer(0) for o in outl]).buffer(6.0)
    perimeter = unary_union([o.exterior for o in outl])
    bodies = make_bodies(geo, zone, ortho, log)
    BT.classify(bodies, geo, perimeter)
    add_gates(geo, bodies, zone, log)
    rng = np.random.default_rng(7)

    objects = []; groups = []; stats = {}
    def group(name, lods, coll, screen):
        for k, m in enumerate(lods):
            objects.append(('%s_L%d' % (name, k), m))
        objects.append(('%s_K' % name, coll))
        groups.append({'name': name, 'lods': ['%s_L%d' % (name, k) for k in range(len(lods))], 'collider': '%s_K' % name,
                       'screen': screen, 'tris': [m.tris() for m in lods]})

    for b in bodies:
        lods = []
        for lod in range(3):
            mb = Mesh()
            BT.build_body(mb, b, geo, lod, rng)
            lods.append(mb)
        group('Bau_%02d' % b.id, lods, lods[2], [0.22, 0.06, 0.0])
    log('Baukörper gebaut', sum(g['tris'][0] for g in groups), 'Dreiecke L0')

    # OSM-Mauern
    walls = geo.lines(lambda t: t.get('barrier') in ('wall', 'retaining_wall') or t.get('historic') == 'castle_wall')
    wm = [Mesh(), Mesh()]
    nw = 0
    for w, line in walls:
        if not zone.contains(line.centroid):
            continue
        t = w['tags']
        h = tag_h(t, 'height')
        retaining = t.get('barrier') == 'retaining_wall' or t.get('historic') == 'castle_wall'
        thick = 1.2 if t.get('historic') == 'castle_wall' else (0.8 if retaining else 0.5)
        for k in range(2):
            BT.free_wall(wm[k], geo, line, h if not retaining else None, thick, k * 2, retaining)
        nw += 1
    log('Mauern', nw)
    group('Mauern', [wm[0], wm[1]], wm[1], [0.15, 0.0])

    # Festungsrand: Eskarpen, wo kein Baukörper und keine OSM-Mauer steht und es tief hinabgeht
    bod_union = unary_union([b.poly for b in bodies])
    wall_lines = unary_union([l for w, l in walls if zone.contains(l.centroid)])
    em = [Mesh(), Mesh()]
    ne = 0
    esc_lines = []
    for o in outl:
        ring = o.exterior
        L = ring.length
        ss = np.arange(0, L, 1.0)
        pts = np.array([ring.interpolate(s).coords[0] for s in ss])
        covered = np.array([bod_union.exterior.distance(Point(p)) < 2.5 if bod_union.geom_type == 'Polygon' else
                            bod_union.boundary.distance(Point(p)) < 2.5 for p in pts])
        covered |= np.array([wall_lines.distance(Point(p)) < 2.0 for p in pts])
        covered |= contains_xy(bod_union, pts[:, 0], pts[:, 1])
        # Abfall quer zur Linie
        nxt = np.roll(pts, -1, 0); d = nxt - pts; d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
        nrm = np.stack([d[:, 1], -d[:, 0]], 1)
        a = geo.ground(pts[:, 0] + 3 * nrm[:, 0], pts[:, 1] + 3 * nrm[:, 1])
        b_ = geo.ground(pts[:, 0] - 3 * nrm[:, 0], pts[:, 1] - 3 * nrm[:, 1])
        drop = np.abs(a - b_)
        use = (~covered) & (drop > 2.2)
        # Läufe
        k = 0; n = len(pts)
        while k < n:
            if not use[k]:
                k += 1; continue
            j = k
            while j + 1 < n and use[j + 1]:
                j += 1
            if j - k >= 3:
                line = LineString(pts[k:j + 2] if j + 2 <= n else pts[k:j + 1]).simplify(0.25)
                for q in range(2):
                    BT.free_wall(em[q], geo, line, None, 1.6, q * 2, True)
                esc_lines.append(line)
                ne += 1
            k = j + 1
    log('Eskarpen', ne)
    group('Eskarpen', [em[0], em[1]], em[1], [0.12, 0.0])

    # Felsmassiv
    if only != 'bauten':
        import fels as FL
        roads = []
        for w, l in geo.lines(lambda t: 'highway' in t or 'railway' in t):
            t = w['tags']
            hw = t.get('highway', '')
            wdt = {'footway': 1.2, 'path': 1.0, 'steps': 1.5, 'track': 2.0, 'service': 2.6, 'residential': 3.5,
                   'tertiary': 4.0, 'secondary': 4.5, 'primary': 5.0, 'unclassified': 3.0, 'pedestrian': 2.5}.get(hw, 2.0)
            if 'railway' in t:
                wdt = 3.0
            roads.append(l.buffer(wdt))
        rock_osm = unary_union([p.buffer(1.0) for w, p in geo.polygons(lambda t: t.get('natural') in ('bare_rock', 'scree'))] +
                               [l.buffer(5.0) for w, l in geo.lines(lambda t: t.get('natural') == 'cliff')])
        rock = FL.Rock(geo, zone, bod_union, wall_lines.buffer(0.6) if not wall_lines.is_empty else None,
                       unary_union(roads), rock_osm)
        nch = 0
        for (cx, cz) in rock.chunks():
            lods = []
            for lod in range(4):
                mm = rock.chunk_mesh(cx, cz, lod)
                lods.append(mm if mm is not None else Mesh())
            if lods[0].tris() == 0:
                continue
            group('Fels_%d_%d' % (int(cx), int(cz)), lods, lods[1], [0.35, 0.12, 0.03, 0.0])
            nch += 1
            if nch % 10 == 0:
                log('Felskacheln', nch)
        log('Felskacheln', nch, 'Dreiecke L0', sum(g['tris'][0] for g in groups if g['name'].startswith('Fels')))
        stats['fels_m2'] = int(rock.mask.sum())
        cut = rock.cut_targets()
    else:
        cut = np.full(geo.dgm.shape, np.inf)

    # Gelände: unter Baukörpern absenken, vor Wänden auf die Höhe davor (keine Rampe an der Wand)
    ny, nx = geo.dgm.shape
    XX = geo.X0 + np.arange(nx)[None, :].repeat(ny, 0); ZZ = geo.Z1 - np.arange(ny)[:, None].repeat(nx, 1)
    for b in bodies:
        if b.base is not None:
            continue
        inner = b.poly.buffer(-0.3)
        if inner.is_empty:
            continue
        x0, z0, x1, z1 = inner.bounds
        c0, c1 = int(max(0, x0 - geo.X0)), int(min(nx, x1 - geo.X0 + 2)); r0, r1 = int(max(0, geo.Z1 - z1)), int(min(ny, geo.Z1 - z0 + 2))
        sub = contains_xy(inner, XX[r0:r1, c0:c1].ravel(), ZZ[r0:r1, c0:c1].ravel()).reshape(r1 - r0, c1 - c0)
        ring = b.ring()
        lowest = float(np.min(geo.ground(ring[:, 0], ring[:, 1]))) - 1.0
        cut[r0:r1, c0:c1][sub] = np.minimum(cut[r0:r1, c0:c1][sub], lowest)
        for e in b.edges:
            if e is None or e['kind'] == 'innen':
                continue
            A, B, n2 = e['A'], e['B'], e['n2']
            band = Polygon([A, B, B + n2 * 1.7, A + n2 * 1.7])
            go = float(np.median(geo.ground(*(A[None] + np.linspace(0, 1, 6)[:, None] * (B - A)[None] + n2 * 2.8).T)))
            x0, z0, x1, z1 = band.bounds
            c0, c1 = int(max(0, x0 - geo.X0)), int(min(nx, x1 - geo.X0 + 2)); r0, r1 = int(max(0, geo.Z1 - z1)), int(min(ny, geo.Z1 - z0 + 2))
            if c1 <= c0 or r1 <= r0:
                continue
            sub = contains_xy(band, XX[r0:r1, c0:c1].ravel(), ZZ[r0:r1, c0:c1].ravel()).reshape(r1 - r0, c1 - c0)
            cut[r0:r1, c0:c1][sub] = np.minimum(cut[r0:r1, c0:c1][sub], go)
    write_cut(geo, cut, os.path.join(OUT, 'terrain_cut.bin'), log)
    write_mask(geo, bodies, os.path.join(OUT, 'maske.bin'), unary_union(esc_lines + [wall_lines]).buffer(1.0))
    old_png = os.path.join(OUT, 'maske.png')
    if os.path.exists(old_png):
        os.remove(old_png)
    replaced = replaced_buildings(geo, bod_union, zone, log)

    json.dump({'version': 1, 'materials': material_table(), 'groups': groups, 'stats': stats,
               'replaced_index': [r[0] for r in replaced], 'replaced_gml': [r[1] for r in replaced],
               'attribution': geo.attribution,
               'bodies': [{'id': b.id, 'name': b.name, 'source': b.source, 'top': round(b.T, 2), 'roof': b.roof,
                           'edges': [e['kind'] if e else None for e in b.edges], 'gates': len(b.gates)} for b in bodies]}, open(os.path.join(OUT, 'festung.json'), 'w'), indent=1)
    cnt = fmesh.write(os.path.join(OUT, 'festung.bytes'), objects)
    log('geschrieben', cnt, 'Objekte', os.path.getsize(os.path.join(OUT, 'festung.bytes')) // 1024, 'kB')


if __name__ == '__main__':
    main()
