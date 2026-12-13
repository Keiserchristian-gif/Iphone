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

from parking import load_osm, to_u, Ground, OX, OY, RX0, RY0, SIZE

HERE = os.path.dirname(os.path.abspath(__file__))
X0, Z0 = RX0 - OX, RY0 - OY
CELL = 1.5
# kinds that get fall protection around them (fall_sand in the spec)
FALL_KINDS = ('slide', 'swing', 'springy', 'seesaw', 'roundabout', 'tower', 'sandpit', 'combo', 'nestswing', 'climbframe',
              'netpyramid', 'climbdome', 'springboard', 'cableway')

# OpenStreetMap playground=* -> model type (see PlaygroundGeo.cs). None = no model (reported as unsupported).
OSM_TYPES = {
    'swing': 'swing', 'basketswing': 'nestswing', 'slide': 'slide', 'springy': 'springy', 'sandpit': 'sandpit',
    'seesaw': 'seesaw', 'balance_beam': 'balance', 'roundabout': 'roundabout', 'structure': 'combo',
    'climbingframe': 'climbframe', 'playhouse': 'playhouse', 'spring_board': 'springboard', 'balance_board': 'springboard',
    'stepping_post': 'stump', 'balance': 'balance', 'speaking_tube': 'speakingtube', 'musical_instrument': 'musical', 'horizontal_bar': 'bars',
    'climbing_net': 'netpyramid', 'zipwire': 'cableway', 'trampoline': 'trampoline', 'table_tennis': 'tabletennis',
}
# OpenStreetMap playground=* values that are part of another item (the ladder of a mapped slide): no model, not reported
OSM_PART_OF = {'ladder'}
# leisure=pitch points (sport=*) inside a playground -> model type
PITCH_TYPES = {'table_tennis': 'tabletennis', 'basketball': 'hoop'}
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


def floor_record(kind, source, geom, edge=None):
    """A floor as data. `edge` ('holz' timber beams, 'stein' kerb stones) adds the outline of every piece as `rings`: the importer
    sets a low border along them (sand areas), see PlayMesh.AddEdge."""
    v, t = triangulate(geom)
    rec = {'kind': kind, 'source': source, 'area': round(float(geom.area), 1),
           'v': [c for p in v for c in p], 't': [i for tr in t for i in tr]}
    if edge and edge != 'none':
        rec['edge'] = edge
        rec['rings'] = [{'p': [round(c, 2) for xy in list(pg.exterior.coords)[:-1] for c in xy]} for pg in pieces(geom) if pg.area >= 1.0]
    return rec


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


def load_relations(path):
    """Multipolygon relations of the OSM file: id -> (tags, [outer way ids])."""
    out = {}
    for e in json.load(open(path))['elements']:
        if e['type'] == 'relation':
            out[e['id']] = (e.get('tags', {}), [m['ref'] for m in e.get('members', []) if m['type'] == 'way' and m.get('role', 'outer') in ('outer', '')])
    return out


def sites(spec, nodes, ways, wmap, rels, region):
    """The playgrounds to build: (id, outline polygon, OSM tags, OSM reference). From OSM ways (any leisure: playgrounds, pitches,
    fitness stations) and multipolygon relations listed in the spec, or from an outline drawn by hand for a playground OSM only
    has as a point. Outlines are clipped to the map (1 m inside its edge)."""
    inner = region.buffer(-1.0)
    out = []
    ids = spec.get('ids', {})
    for w in ways:
        if str(w['id']) not in ids:
            continue
        poly = poly_of(nodes, w)
        if poly is None:
            continue
        out.append((ids[str(w['id'])], poly, w.get('tags', {}), 'way/%d' % w['id']))
    for rid, pid in spec.get('relations', {}).items():
        tg, outers = rels[int(rid)]
        parts = [poly_of(nodes, wmap[o]) for o in outers if o in wmap]
        out.append((pid, unary_union([pg for pg in parts if pg is not None]), tg, 'relation/%s' % rid))
    for pid, det in spec.get('playgrounds', {}).items():
        if 'outline' in det:
            pts = det['outline']
            out.append((pid, Polygon([(pts[i], pts[i + 1]) for i in range(0, len(pts), 2)]), {}, det.get('osm', '')))
    res = []
    for pid, poly, tg, ref in out:
        poly = make_valid(poly) if not poly.is_valid else poly
        if not inner.contains(poly):
            poly = poly.intersection(inner)
        if poly.is_empty:
            continue
        res.append((pid, poly, tg, ref))
    return res


def rect_of(poly):
    """Centre, long side, short side and heading of the long side (degrees) of a polygon's minimum rotated rectangle."""
    r = poly.minimum_rotated_rectangle
    c = list(r.exterior.coords)
    e1 = (c[1][0] - c[0][0], c[1][1] - c[0][1]); e2 = (c[2][0] - c[1][0], c[2][1] - c[1][1])
    l1, l2 = math.hypot(*e1), math.hypot(*e2)
    e = e1 if l1 >= l2 else e2
    return r.centroid, max(l1, l2), min(l1, l2), math.degrees(math.atan2(e[0], e[1])) % 180.0


def floor_geom(f, nodes, wmap, poly):
    if 'osm_way' in f:
        return poly_of(nodes, wmap[f['osm_way']]).intersection(poly)
    if 'circle' in f:
        cx, cz, r = f['circle']
        return Point(cx, cz).buffer(r, 24)
    if 'ellipse' in f:
        from shapely import affinity
        cx, cz, rx, rz = f['ellipse'][:4]
        rot = f['ellipse'][4] if len(f['ellipse']) > 4 else 0.0
        e = affinity.scale(Point(0, 0).buffer(1.0, 24), rx, rz)
        return affinity.translate(affinity.rotate(e, -rot, origin=(0, 0)), cx, cz)
    pts = f['polygon']
    return Polygon([(pts[i], pts[i + 1]) for i in range(0, len(pts), 2)] if not isinstance(pts[0], list) else pts)


def main(geo, cd, ortho=None, cs=None):
    spec = json.load(open(os.path.join(HERE, 'playgrounds_spec.json'), encoding='utf-8'))
    osm_path = os.path.join(geo, 'osm_full.json')
    nodes, ntags, ways = load_osm(osm_path)
    rels = load_relations(osm_path)
    wmap = {w['id']: w for w in ways}
    region = box(X0, Z0, X0 + SIZE, Z0 + SIZE)
    details = spec.get('playgrounds', {})
    result, unsupported = [], []

    # all playground=* equipment nodes, playground=* ways (a playhouse or sandpit drawn as an area) and pitch points
    equip = [(nid, tg, to_u(*nodes[nid])) for nid, tg in ntags.items() if 'playground' in tg]
    pitch_pts = [(nid, tg, to_u(*nodes[nid])) for nid, tg in ntags.items() if tg.get('leisure') == 'pitch']
    equip_ways = [w for w in ways if 'playground' in w.get('tags', {}) and w['nodes'][0] == w['nodes'][-1]]

    for pid, poly, tg, ref in sites(spec, nodes, ways, wmap, rels, region):
        det = details.get(pid, {})
        if poly.geom_type != 'Polygon' and len(pieces(poly)) == 1:
            poly = pieces(poly)[0]
        c = poly.centroid
        parts = pieces(poly)
        rec = {'id': pid, 'name': det.get('title') or tg.get('name', det.get('name', '')), 'osm': ref,
               'kind': det.get('kind', 'spielplatz'),
               'surface': tg.get('surface', det.get('surface', '')), 'access': tg.get('access', det.get('access', '')),
               'op': tg.get('operator', ''), 'cx': round(c.x, 2), 'cz': round(c.y, 2), 'area': round(poly.area, 0),
               # a playground of several parts (P3) lists the further parts' rings in `parts`, the outline is the largest one
               'outline': [round(v, 2) for p in list(max(parts, key=lambda q: q.area).exterior.coords)[:-1] for v in p],
               'parts': [{'p': [round(v, 2) for p in list(q.exterior.coords)[:-1] for v in p]} for q in sorted(parts, key=lambda q: -q.area)[1:]],
               'floors': [], 'items': [], 'fences': [], 'furniture': []}
        if det.get('clipped'):
            rec['note'] = det['clipped']

        # ---- equipment mapped as points inside (or at the edge of) the outline
        zone = poly.buffer(2.5)
        skip = set(det.get('skip_nodes', []))
        for nid, etg, (x, z) in equip:
            if nid in skip or not zone.contains(Point(x, z)):
                continue
            kind = OSM_TYPES.get(etg['playground'])
            if kind is None:
                if etg['playground'] not in OSM_PART_OF:
                    unsupported.append((pid, etg['playground'], x, z))
                continue
            over = det.get('node_overrides', {}).get(str(nid), {})
            yaw = over.get('yaw', default_yaw(kind, x, z, poly))
            item = {'type': kind, 'x': round(over.get('x', x), 2), 'z': round(over.get('z', z), 2), 'yaw': round(yaw, 1), 's': 1.0,
                    'a': over.get('a', []), 'source': 'osm', 'yaw_source': over.get('yaw_source', 'osm' if 'yaw' in over else 'geschaetzt'),
                    'note': 'OSM playground=%s node %d' % (etg['playground'], nid) + ('; ' + over['note'] if 'note' in over else '')}
            rec['items'].append(item)
        for nid, etg, (x, z) in pitch_pts:
            kind = PITCH_TYPES.get(etg.get('sport', ''))
            if kind is None or nid in skip or not zone.contains(Point(x, z)):
                continue
            over = det.get('node_overrides', {}).get(str(nid), {})
            rec['items'].append({'type': kind, 'x': round(over.get('x', x), 2), 'z': round(over.get('z', z), 2),
                                 'yaw': round(over.get('yaw', default_yaw(kind, x, z, poly)), 1), 's': 1.0, 'a': over.get('a', []),
                                 'source': 'osm', 'yaw_source': over.get('yaw_source', 'geschaetzt'),
                                 'note': 'OSM leisure=pitch sport=%s node %d' % (etg.get('sport'), nid)})
        for w in equip_ways:
            kind = OSM_TYPES.get(w['tags']['playground'])
            wp = poly_of(nodes, w)
            if kind not in ('playhouse', 'sandpit') or wp is None or w['id'] in skip or not zone.contains(wp.centroid):
                continue
            cc, L, S, head = rect_of(wp)
            # the long side runs along the item's x axis (sandpit: a[0] width along x)
            rec['items'].append({'type': kind, 'x': round(cc.x, 2), 'z': round(cc.y, 2), 'yaw': round((head - 90.0) % 180.0, 1), 's': 1.0,
                                 'a': [round(L, 2), round(S, 2)] if kind == 'sandpit' else [], 'source': 'osm', 'yaw_source': 'osm',
                                 'note': 'OSM playground=%s way %d (outline: position, size, direction)' % (w['tags']['playground'], w['id'])})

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
        edges = {}
        for f in det.get('floors', []):
            geo = floor_geom(f, nodes, wmap, poly).intersection(poly)
            if f['kind'] == 'sand' and 'osm_way' not in f and not geo.is_empty:
                # a hand-read sand area gets a natural outline from the aerial image (sandshape.py) and a border
                from sandshape import organic_sand
                seed = int(round(geo.centroid.x * 31.7 + geo.centroid.y * 17.3))
                geo = organic_sand(geo, seed, ortho).intersection(poly)
                edges[len(subs)] = f.get('edge', 'holz')
            subs.append((f['kind'], f.get('source', 'luftbild'), geo))
        if det.get('fall_sand'):
            # fall protection under slides, swings and riders (assumed; OpenStreetMap does not say), sand unless the spec names another
            pads = [Point(i['x'], i['z']).buffer(PlayRadius(i) + det['fall_sand'], 20) for i in rec['items']
                    if i['type'] in FALL_KINDS]
            if pads:
                subs.append((det.get('fall_kind', 'sand'), 'geschaetzt', unary_union(pads).intersection(poly)))
        taken = unary_union([g for _, _, g in subs]) if subs else None
        base = det.get('base')
        # a floor that lies on another one wins: later entries cut the earlier ones, so the list order is the stacking order
        cut = []
        for k, (kind, src, g) in enumerate(subs):
            above = unary_union([h for _, _, h in subs[k + 1:]]) if k + 1 < len(subs) else None
            g2 = g.difference(above) if above is not None else g
            if not g2.is_empty:
                cut.append((kind, src, g2, edges.get(k)))
        if base:
            rest = poly.difference(taken) if taken is not None else poly
            if not rest.is_empty:
                cut.insert(0, (base['kind'], base.get('source', 'osm'), rest, None))
        for kind, src, g, edge in cut:
            if g.area >= 0.5:
                rec['floors'].append(floor_record(kind, src, g, edge))

        # ---- fences: OSM barrier ways along the outline (only the parts within 0.8 m of it), and fences drawn by hand
        edge = poly.boundary.buffer(0.8)
        if det.get('osm_fences', True):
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
        for f in det.get('fences', []):
            rec['fences'].append({'p': f['p'], 'h': f.get('h', det.get('fence_h', 1.0)), 'kind': f.get('kind', det.get('fence_kind', 'staketen')),
                                  'source': f.get('source', 'luftbild')})

        # ---- furniture mapped in OSM (drawn by the street furniture, listed for the record)
        near = poly.buffer(3.0)
        for nid, etg in ntags.items():
            if etg.get('amenity') in ('bench', 'waste_basket', 'bicycle_parking', 'shelter') and near.contains(Point(*to_u(*nodes[nid]))):
                x, z = to_u(*nodes[nid])
                rec['furniture'].append('%s@%.1f,%.1f' % (etg['amenity'], x, z))
        rec['_poly'] = poly
        result.append(rec)

    starts_and_checks(result, spec, nodes, ways, cd)
    gr = Ground(cd)
    for r in result:
        for v in r['views'].values():
            # PhotoTour adds the ground under the camera to camera and target: give the target its own ground
            v[5] = round(v[5] + gr(v[3], v[4]) - gr(v[0], v[1]), 2)
    for r in result:
        r.pop('_poly', None)
    if cs:
        write_starts_cs(result, cs)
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
              'fences', len(r['fences']), 'furniture', len(r['furniture']), 'start', r['start'], 'check', r['check'])
    for u in unsupported:
        print('unsupported equipment', u)


def starts_and_checks(result, spec, nodes, ways, cd):
    """Per playground: a start point at its edge (on firm ground, 0.3 m above it, nose into the playground), two photo views
    (whoop height and an oblique overview), and a check of the items (inside the outline, not on each other, not in a
    building, which trees they clear). The start can be fixed in the spec (`start`: [x, z, yaw])."""
    buildings = []
    for w in ways:
        if 'building' in w.get('tags', {}) and len(w['nodes']) >= 4 and w['nodes'][0] == w['nodes'][-1]:
            pg = poly_of(nodes, w)
            if pg is not None and pg.is_valid:
                buildings.append(pg)
    from shapely.strtree import STRtree
    btree = STRtree(buildings) if buildings else None
    trees = json.load(open(os.path.join(cd, 'features.json')))['trees']
    details = spec.get('playgrounds', {})

    # building heights (buildings.json, LoD2 centres) for the footprints, 15 m where none lies inside
    bheight = [15.0] * len(buildings)
    if btree is not None:
        for b in json.load(open(os.path.join(cd, 'buildings.json'))):
            q = Point(b['x'], b['z'])
            for i in btree.query(q):
                if buildings[i].contains(q):
                    bheight[i] = max(bheight[i] if bheight[i] != 15.0 else 0.0, float(b.get('height') or 15.0))

    def blocked(px, pz, py):
        """1 when the point (height py above the ground) lies in a building or a tree crown."""
        q = Point(px, pz)
        if btree is not None and any(buildings[i].contains(q) and py < bheight[i] + 1.0 for i in btree.query(q)):
            return 1
        for t in trees:
            if abs(t[0] - px) > 9 or abs(t[2] - pz) > 9:
                continue
            crown = max(3.0, min(8.0, 0.45 * t[3])) + 1.0
            if math.hypot(t[0] - px, t[2] - pz) < crown and 2.0 < py < t[3] + 1.0:
                return 1
        return 0

    def overview(tx, tz, size, a0):
        """Camera of the oblique overview: the azimuth (and of two pitches the lower) from which the sight line to the
        playground's centre passes the fewest building and tree-crown samples (first photo tour: crowns and roofs in view)."""
        best = None
        for pitch, (back, h) in enumerate(((0.45 * size + 5.0, 0.55 * size + 14.0), (0.3 * size + 4.0, 0.8 * size + 22.0))):
            for k in range(24):
                a = a0 + k * math.pi / 12.0
                cx, cz = tx - math.sin(a) * back, tz - math.cos(a) * back
                hits = 0
                for s in range(1, 25):
                    f = s / 25.0
                    hits += blocked(cx + (tx - cx) * f, cz + (tz - cz) * f, h + (0.5 - h) * f)
                hits += 3 * blocked(cx, cz, h)
                turn = abs(((k + 12) % 24) - 12) / 12.0
                score = hits + 0.5 * turn + 1.5 * pitch
                if best is None or score < best[0]:
                    best = (score, cx, cz, h)
        return best[1], best[2], best[3]

    def in_building(x, z, pad=0.0):
        if btree is None:
            return False
        q = Point(x, z).buffer(pad) if pad > 0 else Point(x, z)
        return any(buildings[i].intersects(q) for i in btree.query(q))

    for r in result:
        poly = r['_poly']
        det = details.get(r['id'], {})
        items = r['items']
        near_trees = [t for t in trees if poly.buffer(12).contains(Point(t[0], t[2]))]
        # building footprints (OSM) next to the playground, for the tests (Tests/EditMode/PlaygroundDataTests.cs)
        zone = poly.buffer(15.0)
        r['buildings'] = [{'p': [round(v, 2) for q in list(b.exterior.coords)[:-1] for v in q]}
                          for b in (buildings[i] for i in (btree.query(zone) if btree is not None else [])) if b.intersects(zone)]
        # ---- checks
        warn = []
        for i, it in enumerate(items):
            rad = PlayRadius(it)
            if not poly.buffer(0.5).contains(Point(it['x'], it['z'])):
                warn.append('%s %d ausserhalb' % (it['type'], i))
            if in_building(it['x'], it['z'], 0.3):
                warn.append('%s %d im Gebaeude' % (it['type'], i))
            for j in range(i + 1, len(items)):
                jt = items[j]
                d = math.hypot(it['x'] - jt['x'], it['z'] - jt['z'])
                if it['type'] in ('stump', 'post', 'log') or jt['type'] in ('stump', 'post', 'log'):
                    continue
                if d < 0.55 * (rad + PlayRadius(jt)):
                    warn.append('%s %d / %s %d zu nah (%.1f m)' % (it['type'], i, jt['type'], j, d))
        cleared = [t for t in near_trees if any(clears_tree(it, t[0], t[2]) for it in items)]
        r['check'] = {'warn': warn, 'trees_cleared': len(cleared), 'trees_cleared_tall': sum(1 for t in cleared if t[3] >= 8)}
        # ---- start point
        if 'start' in det:
            sx, sz, yaw = det['start']
        else:
            if items:
                tx = sum(i['x'] for i in items) / len(items); tz = sum(i['z'] for i in items) / len(items)
            else:
                tx, tz = poly.centroid.x, poly.centroid.y
            best = None
            for inset in (1.5, 1.0, 0.6):
                ring = poly.buffer(-inset)
                if ring.is_empty:
                    continue
                for pg in pieces(ring):
                    ln = pg.exterior
                    n = max(8, int(ln.length / 0.75))
                    for k in range(n):
                        q = ln.interpolate(k / n, normalized=True)
                        x, z = q.x, q.y
                        if in_building(x, z, 1.0):
                            continue
                        clear = min([math.hypot(x - t[0], z - t[2]) - 0.5 for t in near_trees] + [99.0])
                        if clear < 1.0:
                            continue
                        iclear = min([math.hypot(x - it['x'], z - it['z']) - PlayRadius(it) for it in items] + [99.0])
                        if iclear < 1.0:
                            continue
                        d = math.hypot(x - tx, z - tz)
                        score = d - 0.4 * min(iclear, 3.0) - 0.3 * min(clear, 3.0)
                        if best is None or score < best[0]:
                            best = (score, x, z)
                if best:
                    break
            if best is None:
                sx, sz = poly.representative_point().x, poly.representative_point().y
                warn.append('kein freier Startpunkt am Rand')
            else:
                sx, sz = best[1], best[2]
            yaw = math.degrees(math.atan2(tx - sx, tz - sz)) % 360.0
        r['start'] = [round(sx, 2), round(sz, 2), round(yaw, 1)]
        # ---- photo views: [x, z, height above ground, look x, look z, look height above ground, horizontal fov]
        if items:
            tx = sum(i['x'] for i in items) / len(items); tz = sum(i['z'] for i in items) / len(items)
        else:
            tx, tz = poly.centroid.x, poly.centroid.y
        if True:
            minx, minz, maxx, maxz = poly.bounds
            size = max(12.0, min(60.0, math.hypot(maxx - minx, maxz - minz)))
            dx, dz = tx - sx, tz - sz
            L = math.hypot(dx, dz) or 1.0
            ux, uz = dx / L, dz / L
            # whoop view: at the item centroid, unless that is empty ground between two goals (P21 in the first tour):
            # then at the nearest item at least 4 m from the start
            wx, wz = tx, tz
            if items and min(math.hypot(i['x'] - tx, i['z'] - tz) for i in items) > 0.3 * size:
                far = [i for i in items if math.hypot(i['x'] - sx, i['z'] - sz) >= 4.0] or items
                n = min(far, key=lambda i: math.hypot(i['x'] - sx, i['z'] - sz))
                wx, wz = n['x'], n['z']
            hx, hz, hh = overview(tx, tz, size, math.atan2(ux, uz))
            r['views'] = {
                'whoop': [round(sx, 2), round(sz, 2), 0.8, round(wx, 2), round(wz, 2), 0.7, 90],
                'hoch': [round(hx, 2), round(hz, 2), round(hh, 1), round(tx, 2), round(tz, 2), 0.5, 70],
            }
            # hand-set views in the spec win (P3: the Forum building is an OSM relation the occlusion test does not see)
            for k, v in det.get('views', {}).items():
                if v:
                    r['views'][k] = v


def write_starts_cs(result, path):
    """Runtime/Core/PlaygroundStarts.cs: the start point and the two photo views of every playground (generated, do not edit)."""
    L = ['// Generated by tools/citypipeline/playgrounds.py from data/citydata/playgrounds.json: do not edit by hand.',
         '// Start point per playground (at its edge, nose into it) and two photo views (PhotoTour.cs): whoop height and an oblique overview.',
         'namespace FPVSim.Core', '{', '    public static class PlaygroundStarts', '    {',
         '        public sealed class Site',
         '        {',
         '            public string id, name;',
         '            public float x, z, yaw;            // start: x/z in Unity metres, heading (0 = +z, clockwise)',
         '            public float[] whoop, hoch;        // views: x, z, height above ground, look x, look z, look height, horizontal fov',
         '        }', '',
         '        /// <summary>Height above the ground the drone starts at (m).</summary>',
         '        public const float Height = 0.3f;', '',
         '        public static readonly Site[] All =', '        {']
    def f(v): return ('%.2f' % v).rstrip('0').rstrip('.') + 'f'
    def arr(a): return 'new[] { ' + ', '.join(f(v) for v in a) + ' }'
    for r in sorted(result, key=lambda r: int(r['id'][1:])):
        x, z, yaw = r['start']
        L.append('            new Site { id = "%s", name = "%s", x = %s, z = %s, yaw = %s, whoop = %s, hoch = %s },'
                 % (r['id'], start_name(r).replace('"', '\\"'), f(x), f(z), f(yaw), arr(r['views']['whoop']), arr(r['views']['hoch'])))
    L += ['        };', '    }', '}', '']
    open(path, 'w', encoding='utf-8').write('\n'.join(L))


def start_name(r):
    """Name of a playground's start point: "Spielplatz <Ort>" (other places by their own name)."""
    n = r['name'] or r['id']
    return n if n.startswith('Spielplatz') or r.get('kind', 'spielplatz') != 'spielplatz' else 'Spielplatz ' + n


def clears_tree(it, x, z):
    """Mirror of PlayItems.ClearsTree (PlaygroundGeo.cs): whether a tree at x/z gives way to the item."""
    if it['type'] == 'sail':
        a = it.get('a') or []
        def P(i, d): return a[i] if len(a) > i else d
        yaw = math.radians(it.get('yaw', 0.0)); c, s = math.cos(yaw), math.sin(yaw)
        for lx, lz in [(P(0, -3), P(1, -1.7)), (P(2, 3), P(3, -1.7)), (P(4, 0), P(5, 3.4))]:
            wx, wz = it['x'] + lx * c + lz * s, it['z'] - lx * s + lz * c
            if math.hypot(wx - x, wz - z) < 1.2:
                return True
        return False
    return math.hypot(x - it['x'], z - it['z']) < PlayRadius(it) + 0.7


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
    # PlaygroundGeoKit.cs
    if t == 'combo': return (0.5 * P(2, 2.4) + 1.45 + (2.0 if P(3, 1) > 0.5 else 2.6)) * s
    if t == 'nestswing': return 2.4 * s
    if t == 'climbframe': return 0.5 * math.hypot(P(0, 2.5), P(1, 1.6)) * s + 0.2
    if t == 'netpyramid': return (P(0, 3) + 0.3) * s
    if t == 'climbdome': return (P(0, 1.6) + 0.2) * s
    if t == 'springboard': return 1.0 * s
    if t == 'playhouse': return 1.3 * s
    if t == 'tabletennis': return 1.65 * s
    if t == 'hoop': return 1.4 * s
    if t == 'goal': return (0.5 * P(0, 3) + 0.4) * s
    if t == 'cableway': return (0.5 * P(0, 15) + 1.2) * s
    if t == 'bars': return (0.5 * P(2, 2.4) + 0.3) * s
    if t == 'calisthenics': return (0.5 * P(0, 3.6) + 0.9) * s
    if t == 'speakingtube': return 0.45 * s
    if t == 'musical': return 0.8 * s
    if t == 'hill': return P(0, 2.5) * s
    if t == 'quarterpipe': return 0.5 * math.hypot(P(0, 4), 3) * s
    if t == 'funbox': return 0.5 * math.hypot(P(0, 4.4), P(1, 2.4)) * s
    if t == 'grindrail': return (0.5 * P(0, 4) + 0.2) * s
    if t == 'bench': return 1.0 * s
    if t == 'bin': return 0.3 * s
    if t == 'picnic': return 1.2 * s
    if t == 'gate': return 0.5 * P(0, 1.2) + 0.1
    if t == 'sail':
        c = [(P(0, -3), P(1, -1.7)), (P(2, 3), P(3, -1.7)), (P(4, 0), P(5, 3.4))]
        return max(0.5, max(math.hypot(x, z) + 0.3 for x, z in c)) * s
    if t == 'trampoline': return (P(0, 0.9) + 0.25) * s
    return 1.0


if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    ortho = None
    if '--ortho' in sys.argv:
        ortho = sys.argv[sys.argv.index('--ortho') + 1]
        args = [a for a in args if a != ortho]
    cs = None
    if '--cs' in sys.argv:
        cs = sys.argv[sys.argv.index('--cs') + 1]
        args = [a for a in args if a != cs]
    main(args[0], args[1], ortho or os.path.join(args[1], 'ortho.jpg'), cs)
