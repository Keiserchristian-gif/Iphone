#!/usr/bin/env python3
"""
Sand areas of the playgrounds with a natural outline.

The playground spec describes most sand areas as ellipses read by hand from the aerial image (playgrounds_spec.json:
`ellipse`, `circle`). Ellipses look like flat discs on the ground. This module redraws such an area from the 25 cm aerial image:
the pixels that are sand-coloured (beige: red above blue, not green, not grey paving) inside a widened copy of the ellipse,
joined with the middle of the ellipse (sand under trees or shadow does not show its colour), smoothed, form the new outline.
Where the image does not say enough (the result is far from the hand-read size), the ellipse gets an irregular but
deterministic edge instead (a few low harmonics, seeded by position), so that no two areas are the same discs.

  python3 sandshape.py <citydata dir> [--ortho ortho.jpg] [--debug dir]   rewrites the sand floors in playgrounds.json in place

Used by playgrounds.py (`organic_sand`) when it builds the floors, and standalone for a playgrounds.json whose OpenStreetMap
source files are not at hand (the geometry of the other floors is kept, the grass or paving around gets the hole of the new shape).
"""
import json, math, os, sys
import numpy as np
from shapely.geometry import Polygon, Point, MultiPolygon
from shapely.ops import unary_union
from shapely import affinity

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from parking import OX, OY, RX0, RY0, SIZE  # noqa: E402

X0, Z0 = RX0 - OX, RY0 - OY
PX = 0.25                     # metres per aerial pixel
_ORTHO = {}


def ortho(path):
    if path not in _ORTHO:
        from PIL import Image
        Image.MAX_IMAGE_PIXELS = None
        _ORTHO[path] = Image.open(path).convert('RGB')
    return _ORTHO[path]


def crop(path, x0, x1, z0, z1):
    """RGB float array of the aerial image for the Unity rectangle; row 0 = north (z1), column 0 = west (x0), 0.25 m per pixel."""
    im = ortho(path)
    c0, c1 = int(math.floor((x0 - X0) / PX)), int(math.ceil((x1 - X0) / PX))
    r0, r1 = int(math.floor((Z0 + SIZE - z1) / PX)), int(math.ceil((Z0 + SIZE - z0) / PX))
    a = np.asarray(im.crop((c0, r0, c1, r1))).astype(np.float32)
    return a, (X0 + c0 * PX, Z0 + SIZE - r0 * PX)      # west x and north z of pixel (0, 0)


def grassy(a):
    """1 where a pixel is vegetation (grass, shrubs, tree crowns): green above red. Sand and paving are never green."""
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return ((g - r) > 2.5).astype(np.uint8)


def warm(a):
    """1 where a pixel looks like dry sand rather than grey paving or asphalt: red clearly above blue."""
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return (((r - b) / (r + b + 1.0)) > 0.075).astype(np.uint8)


def wobble(poly, seed, amp=0.14):
    """The polygon with an irregular edge: the distance from its centre is scaled by a few low harmonics."""
    rng = np.random.RandomState(abs(int(seed)) % (2 ** 31))
    c = poly.centroid
    pts = list(poly.exterior.coords)[:-1]
    ph = rng.uniform(0, 2 * math.pi, 4)
    am = [amp * rng.uniform(0.5, 1.0) / (k + 1) for k in range(4)]
    out = []
    for (x, z) in pts:
        a = math.atan2(z - c.y, x - c.x)
        s = 1.0 + sum(am[k] * math.sin((k + 2) * a + ph[k]) for k in range(4))
        out.append((c.x + (x - c.x) * s, c.y + (z - c.y) * s))
    p = Polygon(out)
    return p if p.is_valid else p.buffer(0)


def from_aerial(shape, ortho_path, debug=None, tag=''):
    """Organic outline of a hand-read sand area from the aerial image, or None where the image gives no usable one."""
    import cv2
    minx, minz, maxx, maxz = shape.bounds
    pad = max(2.5, 0.35 * max(maxx - minx, maxz - minz))
    a, (wx, nz) = crop(ortho_path, minx - pad, maxx + pad, minz - pad, maxz + pad)
    h, w = a.shape[:2]
    # pixel <-> Unity
    def tox(c): return wx + (c + 0.5) * PX
    def toz(r): return nz - (r + 0.5) * PX
    def raster(g):
        m = np.zeros((h, w), np.uint8)
        polys = [g] if g.geom_type == 'Polygon' else list(g.geoms)
        for p in polys:
            pts = np.array([[(x - wx) / PX, (nz - z) / PX] for x, z in p.exterior.coords], np.float32)
            cv2.fillPoly(m, [np.round(pts).astype(np.int32)], 1)
        return m
    # inside the hand-read area every pixel stays sand unless the image shows vegetation there (a lawn that bites into
    # the area, a shrub); outside it (at most 1 m) a pixel joins only if it is warm sand-coloured and not green. The middle
    # of the area is always sand (under a tree crown the colour says nothing).
    a = cv2.GaussianBlur(a, (0, 0), 1.0)
    inside, reach = raster(shape), raster(shape.buffer(1.0))
    core = shape.buffer(-0.35 * math.sqrt(shape.area / math.pi)) if shape.area > 4 else shape
    if core.is_empty: core = shape
    green = grassy(a)
    m = ((inside & (1 - green)) | (reach & warm(a) & (1 - green))).astype(np.uint8)
    m = np.maximum(m, raster(core))
    k = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, k(5))
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, k(4))
    n, lab, st, cen = cv2.connectedComponentsWithStats(m)
    cx, cz = shape.centroid.x, shape.centroid.y
    ci, ri = int((cx - wx) / PX), int((nz - cz) / PX)
    if not (0 <= ri < h and 0 <= ci < w) or lab[ri, ci] == 0:
        return None
    m = (lab == lab[ri, ci]).astype(np.uint8)
    m = cv2.GaussianBlur(m.astype(np.float32), (0, 0), 3.0)
    m8 = (m > 0.5).astype(np.uint8)
    cs, _ = cv2.findContours(m8, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    if not cs:
        return None
    c = max(cs, key=cv2.contourArea)
    pts = [(tox(p[0][0]), toz(p[0][1])) for p in c]
    if len(pts) < 8:
        return None
    poly = Polygon(pts)
    if not poly.is_valid:
        poly = poly.buffer(0)
    if poly.geom_type != 'Polygon':
        poly = max(poly.geoms, key=lambda q: q.area)
    poly = poly.simplify(0.12)
    ratio = poly.area / max(shape.area, 0.1)
    if debug:
        d = np.clip(a, 0, 255).astype(np.uint8).copy()
        for g, col in ((shape, (255, 0, 0)), (poly, (0, 255, 255))):
            q = np.array([[(x - wx) / PX, (nz - z) / PX] for x, z in g.exterior.coords], np.int32)
            cv2.polylines(d, [q], True, col, 1)
        d = cv2.resize(d, None, fx=3, fy=3, interpolation=cv2.INTER_NEAREST)
        cv2.imwrite(os.path.join(debug, 'sand_%s.png' % tag), d[..., ::-1])
        print('  ', tag, 'area ratio %.2f' % ratio)
    if not (0.65 <= ratio <= 1.5):
        return None
    # the outline may reach out of the hand-read area, but not far: the widened copy is the limit
    poly = poly.intersection(shape.buffer(1.2))
    if poly.geom_type != 'Polygon':
        poly = max(poly.geoms, key=lambda q: q.area)
    return poly


def organic_sand(shape, seed, ortho_path=None, debug=None, tag=''):
    """The hand-read sand area `shape` with a natural outline (from the aerial image where it fits, else an irregular edge)."""
    if shape.geom_type != 'Polygon':
        shape = max(shape.geoms, key=lambda q: q.area)
    out = None
    if ortho_path and os.path.exists(ortho_path):
        try:
            out = from_aerial(shape, ortho_path, debug, tag)
        except Exception as e:      # never let a bad crop stop the pipeline
            print('sandshape: aerial outline failed for', tag, e)
    if out is None:
        out = wobble(shape.simplify(0.05), seed, 0.15)
    else:
        out = wobble(out, seed, 0.05)
    return out


# ------------------------------------------------------------------------------------ standalone: rewrite playgrounds.json

def floor_polygons(fl):
    v, t = fl['v'], fl['t']
    tris = [Polygon([(v[2 * t[i + k]], v[2 * t[i + k] + 1]) for k in range(3)]) for i in range(0, len(t) - 2, 3)]
    tris = [p for p in tris if p.area > 1e-9]
    return unary_union(tris).buffer(0)


def main(cd, ortho_path, debug=None):
    from playgrounds import floor_record
    path = os.path.join(cd, 'playgrounds.json')
    data = json.load(open(path))
    spec = json.load(open(os.path.join(HERE, 'playgrounds_spec.json'), encoding='utf-8')).get('playgrounds', {})
    changed = 0
    for g in data['playgrounds']:
        floors = g.get('floors', [])
        if not any(f['kind'] == 'sand' for f in floors):
            continue
        geoms = [floor_polygons(f) for f in floors]
        base_i = 0 if floors and floors[0]['kind'] in ('rasen', 'pflaster', 'asphalt', 'erde', 'beton', 'tartan', 'kunstrasen') and floors[0]['source'] != 'geschaetzt' else None
        # old sand and the ground it may grow into (the base floor, other sand)
        sand_i = [i for i, f in enumerate(floors) if f['kind'] == 'sand']
        # the spec's sand floors (in order) are the hand-read ones; an OpenStreetMap way (P1) already has its real outline and its
        # own timber edge, estimated fall-protection pads (source geschaetzt) stay as they are (no border: they are a guess)
        spec_sand = [f for f in spec.get(g['id'], {}).get('floors', []) if f['kind'] == 'sand']
        read_i = [i for i in sand_i if floors[i]['source'] != 'geschaetzt']
        edge_of = {}
        if len(spec_sand) == len(read_i):
            for i, f in zip(read_i, spec_sand):
                edge_of[i] = None if 'osm_way' in f else f.get('edge', 'holz')
        else:
            print('  ', g['id'], 'spec and data disagree on the sand floors, left as they are')
            continue
        sand_old = unary_union([geoms[i] for i in sand_i])
        base_old = geoms[base_i] if base_i is not None else None
        others = unary_union([geoms[i] for i in range(len(floors)) if i not in sand_i and i != base_i]) if len(floors) > len(sand_i) + (base_i is not None) else None
        room = unary_union([sand_old] + ([base_old] if base_old is not None else []))
        new_sand = {}
        for k, i in enumerate(sand_i):
            geo = geoms[i]
            if i not in edge_of or edge_of[i] is None or geo.area < 3:
                continue
            seed = int(round(geo.centroid.x * 31.7 + geo.centroid.y * 17.3 + k))
            new = organic_sand(geo, seed, ortho_path, debug, '%s_%d' % (g['id'], k))
            new = new.intersection(room)
            if others is not None:
                new = new.difference(others)
            if new.is_empty or new.area < 0.5 * geo.area:
                continue
            new_sand[i] = new
        if not new_sand:
            continue
        # a sand area on top of another one keeps its place in the stack: later areas cut earlier ones, as in playgrounds.py
        order = sorted(new_sand)
        final = {}
        for n, i in enumerate(order):
            above = unary_union([new_sand[j] for j in order[n + 1:]]) if n + 1 < len(order) else None
            final[i] = new_sand[i].difference(above) if above is not None else new_sand[i]
        newsand_union = unary_union(list(final.values()))
        for i, geo in final.items():
            floors[i] = floor_record('sand', floors[i]['source'], geo, edge_of[i])
        if base_old is not None:
            nb = unary_union([base_old, sand_old]).difference(newsand_union)
            if others is not None:
                nb = nb.difference(others) if False else nb      # base never lay under the other floors anyway
            floors[base_i] = floor_record(floors[base_i]['kind'], floors[base_i]['source'], nb, None)
        changed += len(final)
        print(g['id'], 'sand areas redrawn:', len(final))
    json.dump(data, open(path, 'w'), separators=(',', ':'))
    print('sand areas rewritten:', changed)


if __name__ == '__main__':
    args = sys.argv[1:]
    dbg = None
    op = None
    if '--debug' in args:
        i = args.index('--debug'); dbg = args[i + 1]; os.makedirs(dbg, exist_ok=True); del args[i:i + 2]
    if '--ortho' in args:
        i = args.index('--ortho'); op = args[i + 1]; del args[i:i + 2]
    cd = args[0]
    main(cd, op or os.path.join(cd, 'ortho.jpg'), dbg)
