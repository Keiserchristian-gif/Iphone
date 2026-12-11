#!/usr/bin/env python3
"""
Playgrounds (Spielplätze) of the map as data records.

  playgrounds.py <geo dir> <citydata dir> [--ortho <ortho.jpg>]

Reads geo/osm_full.json (OpenStreetMap), playgrounds_spec.json (next to this file: ids, the hand-read details per
playground) and citydata/ortho.jpg (the 25 cm aerial image, for the small posts of the water playground). Writes
citydata/playgrounds.json, which Editor/PlaygroundImporter.cs and Runtime/Game/PlaygroundGeo.cs read:

  {"playgrounds": [{"id": "P1", "name": ..., "osm": "way/4745759", "surface": ..., "outline": [x, z, ...],
                    "floors": [{"kind", "source", "v": [x, z, ...], "t": [i, j, k, ...]}],
                    "items":  [{"type", "x", "z", "yaw", "s", "a": [...], "source", "yaw_source", "note"}],
                    "fences": [{"p": [x, z, ...], "h", "kind", "source"}],
                    "furniture": ["bench@x,z", ...]}]}

Coordinates are Unity metres (x east, z north, origin near the Deutsches Eck), see export_unity.py.

Where each fact comes from (field `source` of an item, a floor or a fence):
  osm         the object is mapped in OpenStreetMap (position and kind; the model is ours)
  luftbild    read from the 25 cm aerial image (shapes, positions); the kind of equipment is a reading, not a fact
  foto        read from a free photo
  geschaetzt  assumed (typical for such playgrounds), marked so the importer and the report can say it
`yaw_source` says the same for the direction an item faces (OpenStreetMap has no direction for a point).

A playground is therefore a plain data record: outline, floors, items, fences. A new block adds its playgrounds
to playgrounds_spec.json (id and hand-read details); OpenStreetMap supplies the rest automatically.
"""
import json, math, os, sys
import numpy as np
from shapely.geometry import Polygon, Point, LineString, MultiPolygon, box
from shapely.ops import unary_union
from shapely import make_valid, get_parts
import mapbox_earcut as ec

from parking import load_osm, to_u, OX, OY, RX0, RY0, SIZE

HERE = os.path.dirname(os.path.abspath(__file__))
X0, Z0 = RX0 - OX, RY0 - OY
CELL = 1.5

# OpenStreetMap playground=* -> model type (see PlaygroundGeo.cs). None = no model (reported as unsupported).
OSM_TYPES = {
    'swing': 'swing', 'basketswing': 'swing', 'slide': 'slide', 'springy': 'springy', 'sandpit': 'sandpit',
    'seesaw': 'seesaw', 'balance_beam': 'balance', 'roundabout': 'roundabout', 'structure': 'tower',
    'climbingframe': 'tower', 'playhouse': 'tower',
}
FENCE_TAGS = {'fence', 'wall', 'hedge'}


def poly_of(nodes, way):
    pts = [to_u(*nodes[n]) for n in way['nodes'] if n in nodes]
    return Polygon(pts) if len(pts) >= 4 else None


def pieces(geom):
    return [p for p in get_parts(make_valid(geom)) if p.geom_type == 'Polygon' and not p.is_empty and p.area > 1e-4]


def grid_cut(geom, cell=CELL):
    """The polygon cut into cells of `cell` metres aligned to the map corner (so neighbours share their vertices)."""
    out = []
    for pg in pieces(geom):
        minx, minz, maxx, maxz = pg.bounds
        for cx in range(int(math.floor((minx - X0) / cell)), int(math.ceil((maxx - X0) / cell))):
            for cz in range(int(math.floor((minz - Z0) / cell)), int(math.ceil((maxz - Z0) / cell))):
                part = pg.intersection(box(X0 + cx * cell, Z0 + cz * cell, X0 + (cx + 1) * cell, Z0 + (cz + 1) * cell))
                out.extend(pieces(part))
    return out


def triangulate(geom, cell=CELL):
    """Floor mesh of a region: vertices (x, z) and counter-clockwise triangles (seen from above, x east, z north)."""
    index, verts, tris = {}, [], []

    def vid(x, z):
        k = (round(x, 3), round(z, 3))
        if k not in index:
            index[k] = len(verts)
            verts.append(k)
        return index[k]

    for pg in grid_cut(geom, cell):
        rings = [np.asarray(pg.exterior.coords)[:-1]] + [np.asarray(r.coords)[:-1] for r in pg.interiors]
        rings = [r for r in rings if len(r) >= 3]
        V = np.vstack(rings)[:, :2]
        ends = np.cumsum([len(r) for r in rings]).astype(np.uint32)
        I = np.asarray(ec.triangulate_float64(V.astype(np.float64), ends), np.int64).reshape(-1, 3)
        for a, b, c in I:
            pa, pb, pc = V[a], V[b], V[c]
            cross = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0])   # > 0: counter-clockwise in x/z
            if abs(cross) < 1e-9:
                continue
            ids = [vid(*pa), vid(*pb), vid(*pc)]
            if cross < 0:
                ids[1], ids[2] = ids[2], ids[1]
            tris.append(ids)
    return verts, tris


def floor_record(kind, source, geom):
    v, t = triangulate(geom)
    return {'kind': kind, 'source': source, 'area': round(float(geom.area), 1),
            'v': [c for p in v for c in p], 't': [i for tr in t for i in tr]}


def long_axis_deg(poly):
    """Heading (degrees, 0 = north/+z, 90 = east/+x) of the long side of the polygon's minimum rotated rectangle."""
    r = poly.minimum_rotated_rectangle
    c = list(r.exterior.coords)
    e1 = (c[1][0] - c[0][0], c[1][1] - c[0][1]); e2 = (c[2][0] - c[1][0], c[2][1] - c[1][1])
    e = e1 if math.hypot(*e1) >= math.hypot(*e2) else e2
    return math.degrees(math.atan2(e[0], e[1])) % 180.0


def snap(a, step=45.0):
    return (round(a / step) * step) % 360.0


def default_yaw(kind, x, z, poly):
    """Facing of an item OpenStreetMap only knows as a point: sliders and riders look into the playground (towards its
    middle, snapped to 45 degrees), swings and sandpits follow the playground's long side. All of it is a guess."""
    c = poly.centroid
    toward = math.degrees(math.atan2(c.x - x, c.y - z))
    if kind in ('slide', 'springy', 'tower', 'seesaw'):
        return snap(toward)
    return snap(long_axis_deg(poly), 90.0) % 180.0 if kind in ('swing', 'sandpit', 'balance') else 0.0


def detect_dots(ortho_path, region, exclude, scene=(-215, -160, -180, -120)):
    """Small dark spots (posts, stumps with their shadow) on a light surface of the aerial image, as x/z in Unity metres.
    Difference of Gaussians at 4x upsampling; spots that fall inside `exclude` circles (x, z, r) are dropped."""
    import cv2
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None
    x0, x1, z0, z1 = scene
    im = Image.open(ortho_path)
    # ortho.jpg: 0.25 m per pixel, row 0 = north edge (z = Z0 + SIZE), column 0 = west edge (x = X0)
    col0, col1 = int((x0 - X0) * 4), int((x1 - X0) * 4)
    row0, row1 = int((Z0 + SIZE - z1) * 4), int((Z0 + SIZE - z0) * 4)
    crop = np.asarray(im.crop((col0, row0, col1, row1))).astype(np.float32).mean(2)
    g4 = cv2.resize(crop, None, fx=4, fy=4, interpolation=cv2.INTER_CUBIC)
    d = cv2.GaussianBlur(g4, (0, 0), 3) - cv2.GaussianBlur(g4, (0, 0), 9)
    n, lab, st, cen = cv2.connectedComponentsWithStats((d < -8).astype(np.uint8))
    out = []
    for i in range(1, n):
        area = st[i, 4]
        X = x0 + cen[i][0] / 16.0; Z = z1 - cen[i][1] / 16.0
        if not (10 < area < 200) or not region.buffer(-0.3).contains(Point(X, Z)):
            continue
        if any(math.hypot(X - ex, Z - ez) < er for ex, ez, er in exclude):
            continue
        out.append((round(X, 2), round(Z, 2)))
    return sorted(out)


def main(geo, cd, ortho=None):
    spec = json.load(open(os.path.join(HERE, 'playgrounds_spec.json'), encoding='utf-8'))
    nodes, ntags, ways = load_osm(os.path.join(geo, 'osm_full.json'))
    wmap = {w['id']: w for w in ways}
    region = box(X0, Z0, X0 + SIZE, Z0 + SIZE)
    ids = spec.get('ids', {})
    details = spec.get('playgrounds', {})
    result, unsupported = [], []

    # all playground=* equipment nodes
    equip = [(nid, tg, to_u(*nodes[nid])) for nid, tg in ntags.items() if 'playground' in tg]

    for w in ways:
        tg = w.get('tags', {})
        if tg.get('leisure') != 'playground':
            continue
        poly = poly_of(nodes, w)
        if poly is None:
            continue
        poly = make_valid(poly) if not poly.is_valid else poly
        if poly.geom_type != 'Polygon':
            poly = max(pieces(poly), key=lambda p: p.area)
        if not region.contains(poly.representative_point()):
            continue
        if str(w['id']) not in ids:
            continue          # only the playgrounds of the blocks that are built (ids in playgrounds_spec.json)
        pid = ids[str(w['id'])]
        det = details.get(pid, {})
        c = poly.centroid
        rec = {'id': pid, 'name': tg.get('name', det.get('name', '')), 'osm': 'way/%d' % w['id'],
               'surface': tg.get('surface', det.get('surface', '')), 'access': tg.get('access', ''),
               'op': tg.get('operator', ''), 'cx': round(c.x, 2), 'cz': round(c.y, 2), 'area': round(poly.area, 0),
               'outline': [round(v, 2) for p in list(poly.exterior.coords)[:-1] for v in p],
               'floors': [], 'items': [], 'fences': [], 'furniture': []}

        # ---- equipment mapped as points inside (or at the edge of) the outline
        zone = poly.buffer(2.5)
        skip = set(det.get('skip_nodes', []))
        for nid, etg, (x, z) in equip:
            if nid in skip or not zone.contains(Point(x, z)):
                continue
            kind = OSM_TYPES.get(etg['playground'])
            if kind is None:
                unsupported.append((pid, etg['playground'], x, z))
                continue
            over = det.get('node_overrides', {}).get(str(nid), {})
            yaw = over.get('yaw', default_yaw(kind, x, z, poly))
            item = {'type': kind, 'x': round(x, 2), 'z': round(z, 2), 'yaw': round(yaw, 1), 's': 1.0,
                    'a': over.get('a', []), 'source': 'osm', 'yaw_source': 'osm' if 'yaw' in over else 'geschaetzt',
                    'note': 'OSM playground=%s node %d' % (etg['playground'], nid)}
            rec['items'].append(item)

        # ---- details read by hand from the aerial image / photos (playgrounds_spec.json)
        for it in det.get('items', []):
            item = {'type': it['type'], 'x': it['x'], 'z': it['z'], 'yaw': it.get('yaw', 0.0), 's': it.get('s', 1.0),
                    'a': it.get('a', []), 'source': it.get('source', 'luftbild'),
                    'yaw_source': it.get('yaw_source', it.get('source', 'luftbild')), 'note': it.get('note', '')}
            rec['items'].append(item)
        dots = det.get('dots')
        if dots and ortho:
            ex = [(i['x'], i['z'], PlayRadius(i) + 0.4) for i in rec['items']]
            ex += [tuple(e) for e in dots.get('exclude', [])]
            for (x, z) in detect_dots(ortho, poly, ex, tuple(dots['scene'])):
                rec['items'].append({'type': 'stump', 'x': x, 'z': z, 'yaw': 0.0, 's': 1.0, 'a': [0.3, 0.16],
                                     'source': 'luftbild', 'yaw_source': 'luftbild',
                                     'note': 'dark spot in the aerial image (post or stump, kind not certain)'})

        # ---- floors: sub-areas first, the base surface is the rest of the outline
        subs = []
        for f in det.get('floors', []):
            if 'osm_way' in f:
                g = poly_of(nodes, wmap[f['osm_way']]).intersection(poly)
            elif 'circle' in f:
                cx, cz, r = f['circle']
                g = Point(cx, cz).buffer(r, 24)
            else:
                g = Polygon(f['polygon'])
            subs.append((f['kind'], f.get('source', 'luftbild'), g))
        if det.get('fall_sand'):
            # fall protection of sand under slides, swings and riders (assumed; OpenStreetMap does not say)
            pads = [Point(i['x'], i['z']).buffer(PlayRadius(i) + det['fall_sand'], 20) for i in rec['items']
                    if i['type'] in ('slide', 'swing', 'springy', 'seesaw', 'roundabout', 'tower', 'sandpit')]
            if pads:
                subs.append(('sand', 'geschaetzt', unary_union(pads).intersection(poly)))
        taken = unary_union([g for _, _, g in subs]) if subs else None
        base = det.get('base')
        # a floor that lies on another one wins: later entries cut the earlier ones, so the list order is the stacking order
        cut = []
        for k, (kind, src, g) in enumerate(subs):
            above = unary_union([h for _, _, h in subs[k + 1:]]) if k + 1 < len(subs) else None
            g2 = g.difference(above) if above is not None else g
            if not g2.is_empty:
                cut.append((kind, src, g2))
        if base:
            rest = poly.difference(taken) if taken is not None else poly
            if not rest.is_empty:
                cut.insert(0, (base['kind'], base.get('source', 'osm'), rest))
        for kind, src, g in cut:
            rec['floors'].append(floor_record(kind, src, g))

        # ---- fences: OSM barrier ways along the outline (only the parts within 0.8 m of it)
        edge = poly.exterior.buffer(0.8)
        for fw in ways:
            ft = fw.get('tags', {})
            if ft.get('barrier') not in FENCE_TAGS:
                continue
            pts = [to_u(*nodes[n]) for n in fw['nodes'] if n in nodes]
            if len(pts) < 2:
                continue
            for part in get_parts(LineString(pts).intersection(edge)):
                if part.geom_type != 'LineString' or part.length < 1.5:
                    continue
                rec['fences'].append({'p': [round(v, 2) for q in part.coords for v in q], 'h': det.get('fence_h', 1.0),
                                      'kind': det.get('fence_kind', 'staketen'), 'source': 'osm'})

        # ---- furniture mapped in OSM (drawn by the street furniture, listed for the record)
        near = poly.buffer(3.0)
        for nid, etg in ntags.items():
            if etg.get('amenity') in ('bench', 'waste_basket', 'bicycle_parking', 'shelter') and near.contains(Point(*to_u(*nodes[nid]))):
                x, z = to_u(*nodes[nid])
                rec['furniture'].append('%s@%.1f,%.1f' % (etg['amenity'], x, z))
        result.append(rec)

    result.sort(key=lambda r: r['id'])
    props = []
    for pr in spec.get('props', []):
        props.append({'type': pr['type'], 'x': pr['x'], 'z': pr['z'], 'yaw': pr.get('yaw', 0.0), 's': pr.get('s', 1.0), 'a': pr.get('a', []),
                      'source': pr['source'], 'yaw_source': pr.get('yaw_source', 'geschaetzt'), 'note': pr.get('note', '')})
    json.dump({'playgrounds': result, 'props': props}, open(os.path.join(cd, 'playgrounds.json'), 'w'), separators=(',', ':'))
    for r in result:
        kinds = {}
        for i in r['items']:
            kinds[i['type']] = kinds.get(i['type'], 0) + 1
        print(r['id'], r['name'] or '-', 'area', r['area'], 'items', kinds, 'floors', [(f['kind'], f['area']) for f in r['floors']],
              'fences', len(r['fences']), 'furniture', len(r['furniture']))
    for u in unsupported:
        print('unsupported equipment', u)


def PlayRadius(item):
    """Footprint radius of an item (mirrors PlayItems.Radius in PlaygroundGeo.cs; used for fall protection and trees)."""
    a = item.get('a') or []
    def P(i, d): return a[i] if len(a) > i else d
    t = item['type']; s = item.get('s', 1.0) or 1.0
    if t == 'slide': return (1.2 + 1.7 * P(0, 1.3) + 1.2) * s * 0.75
    if t == 'swing': return (P(0, 2) * 0.5 + 1.6) * s
    if t == 'springy': return 0.7 * s
    if t == 'sandpit': return 0.5 * max(P(0, 3), P(1, 3)) * 1.1 * s
    if t == 'seesaw': return 1.5 * s
    if t == 'balance': return 0.5 * P(0, 3) * s + 0.3
    if t == 'roundabout': return 1.1 * s
    if t == 'tower': return 1.7 * s
    if t == 'basin': return P(0, 3) + 0.2
    if t == 'mound': return P(0, 2) + 0.1
    if t == 'ringseat': return P(0, 1.7) + 0.1
    if t == 'log': return 0.5 * math.hypot(P(0, 3), P(1, 0)) + 0.3
    if t == 'stump': return 0.35
    if t == 'post': return 0.3
    return 1.0


if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    ortho = None
    if '--ortho' in sys.argv:
        ortho = sys.argv[sys.argv.index('--ortho') + 1]
        args = [a for a in args if a != ortho]
    main(args[0], args[1], ortho or os.path.join(args[1], 'ortho.jpg'))
