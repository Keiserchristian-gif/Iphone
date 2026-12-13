#!/usr/bin/env python3
"""
Streets, pavements, markings, bridges and street furniture for the city.

  streets.py <geo dir> <citydata dir>

Reads geo/osm_full.json (complete OSM extract), geo/dom/dom1_*.tif (surface model, for bridge decks) and
citydata/terrain.raw|json, water_mask.png, features.json. Writes (Unity coordinates, see export_unity.py):

  street_<i>_<j>.citymesh   ground-level surfaces per 256 m tile: carriageways, car parks, pedestrian streets and
                            squares, footpaths, raised pavements with kerbs, road markings
  bridge_<k>.citymesh       one closed mesh per bridge: deck with carriageway and pavements, parapets or railings,
                            piers (beam bridges) or stone arches (the Balduinbrücke)
  streets.json              list of the above, sub-mesh names, street furniture [type, x, z, yaw, on_deck], statistics
  features.json             roads on real bridges get their deck height (the traffic drives on the deck);
                            roads OSM calls bridges but which lie on the ground get bridge = false;
                            trees standing on a carriageway or footpath move to its edge
  terrain_cut.bin           terrain samples fitted to the street surfaces (see fit_terrain) and to the quays
  bank_mask.png             terrain samples behind a quay wall that Unity sinks to the river bed (see quay.py)
  ground_hint.png           paving or asphalt beside the streets, for the terrain's detail textures

Surfaces follow the terrain (citydata/terrain.raw, the same heightmap Unity's terrain uses) a few centimetres above
it: polygons are cut into 3 m cells so no triangle spans a bump. They form one seamless cover (simplify_together,
narrow gaps closed), their free edges run down into the terrain (emit_aprons), and behind a pavement the ground and
the paths lie at the pavement's height (KerbFill). Materials follow OSM surface=* (asphalt, sett,
paving stones, concrete, gravel); without a tag the road type decides. Pavements come from sidewalk=* (both sides of
urban roads when untagged) and from footway=sidewalk ways, minus buildings and carriageways; they stand 14 cm above the
road with a granite kerb. Markings: centre and lane lines, zebra and signal crossings, stop and give-way lines.

Sub-meshes: see SUBS. Vertex uv = world x/z in metres on horizontal faces, (along, height) on vertical ones.
"""
import glob, gzip, json, math, os, sys
from collections import defaultdict
import numpy as np
import mapbox_earcut as ec
from scipy import ndimage as ndi
import tifffile
from PIL import Image
from shapely import (Polygon, MultiPolygon, LineString, Point, box, union_all, intersection, make_valid,
                     get_parts, STRtree, unary_union, prepare)
from shapely.geometry.polygon import orient
from shapely.ops import substring

from parking import load_osm, to_u, Ground, OX, OY, OZ, RX0, RY0, SIZE
from buildings import TileMesh
from quay import Quay

SUBS = ['asphalt', 'sett', 'paving', 'sidewalk', 'kerb', 'marking', 'concrete', 'stone', 'square', 'gravel', 'metal',
        # the aprons at the surfaces' free edges (emit_aprons): the same materials, drawn after the ambient occlusion
        'asphalt_rim', 'sett_rim', 'paving_rim', 'sidewalk_rim', 'concrete_rim', 'square_rim', 'gravel_rim',
        # the quays (quay.py): the wall's face and the coping stones on its edge
        'quay', 'coping',
        # the forecourt of the Deutsches Eck: a light, fine, water-bound surface (appended: older indices stay)
        'plaza', 'plaza_rim',
        # lawns OpenStreetMap maps: a surface of their own, flush with the paths, so a lawn ends in a line
        'lawn', 'lawn_rim']
S = {n: i for i, n in enumerate(SUBS)}
RIM = {S[n[:-4]]: S[n] for n in SUBS if n.endswith('_rim')}
X0, Z0 = RX0 - OX, RY0 - OY            # south-west corner of the map in Unity coordinates
TILE, CELL = 256.0, 3.0
REGION = box(X0 + 0.5, Z0 + 0.5, X0 + SIZE - 0.5, Z0 + SIZE - 0.5)   # the terrain

ROAD_LIFT = 0.08                        # carriageways and car parks above the terrain (Traffic.RoadLift)
# Every surface lies at the same height above the terrain. With 8, 9 and 9.5 cm for carriageway, square and path,
# a path stood a centimetre above the asphalt beside it, as an open step one looks into from a whoop's height.
LIFT = {'road': ROAD_LIFT, 'lot': ROAD_LIFT, 'ped': ROAD_LIFT, 'foot': ROAD_LIFT}
MARK_LIFT = ROAD_LIFT + 0.015
KERB_H = 0.14                           # pavement above the road
SIDEWALK_TOP = ROAD_LIFT + KERB_H
DECK_BLEND = (0.15, 1.0)                # a bridge deck this far above the street surface: all street .. all deck

DRIVE = {'motorway', 'trunk', 'primary', 'secondary', 'tertiary', 'unclassified', 'residential', 'living_street',
         'service', 'road', 'motorway_link', 'trunk_link', 'primary_link', 'secondary_link', 'tertiary_link'}
HALF = {'trunk': 5.5, 'primary': 5.0, 'secondary': 4.75, 'tertiary': 4.25, 'residential': 3.6, 'unclassified': 3.4,
        'living_street': 3.0, 'service': 2.5, 'road': 3.0}
SIDEWALK_KINDS = {'trunk', 'primary', 'secondary', 'tertiary', 'residential', 'unclassified'}
MARKED = {'trunk', 'primary', 'secondary', 'tertiary'}
FOOT = {'footway', 'cycleway', 'path', 'bridleway', 'track', 'pedestrian'}

SURF = {'asphalt': 'asphalt', 'chipseal': 'asphalt', 'sett': 'sett', 'cobblestone': 'sett',
        'unhewn_cobblestone': 'sett', 'cobblestone:flattened': 'sett', 'paving_stones': 'paving',
        'paving_stones:30': 'paving', 'paved': 'paving', 'concrete:plates': 'paving', 'bricks': 'paving',
        'concrete': 'concrete', 'concrete:lanes': 'concrete', 'metal': 'concrete', 'gravel': 'gravel',
        'fine_gravel': 'gravel', 'compacted': 'gravel', 'pebblestone': 'gravel'}
UNPAVED = {'ground', 'dirt', 'grass', 'earth', 'unpaved', 'sand', 'mud', 'wood', 'grass_paver', 'woodchips',
           'stepping_stones', 'rock'}

# props: [type, x, z, yaw, on_deck] (yaw in degrees from +z towards +x; the prop's front faces that way;
# on_deck = 1: it stands on a bridge deck)
PROP = {'lamp_mast': 0, 'lamp_lantern': 1, 'bench': 2, 'bin': 3, 'bollard': 4, 'bikestand': 5, 'signal_red': 6,
        'signal_green': 7, 'sign_giveway': 8, 'sign_stop': 9, 'sign_zebra': 10, 'busstop': 11, 'cabinet': 12,
        'litfass': 13, 'shelter': 14, 'lamp_bridge': 15}


def fnum(v, default=None):
    try:
        return float(str(v).split()[0].replace(',', '.'))
    except (TypeError, ValueError):
        return default


def clean(g, open_m=0.0, min_area=0.5):
    g = make_valid(g)
    if open_m > 0:
        g = g.buffer(-open_m).buffer(open_m)
    parts = [p for p in get_parts(g) if p.geom_type == 'Polygon' and p.area >= min_area]
    return MultiPolygon(parts) if parts else MultiPolygon()


def polys(g):
    return [p for p in get_parts(g) if p.geom_type == 'Polygon' and not p.is_empty]


class WaterMask:
    def __init__(self, path):
        m = np.asarray(Image.open(path).convert('L')) > 127
        self.m = m[::-1]                 # row 0 = south
        self.n = m.shape[0]

    def __call__(self, x, z):
        c, r = int(x - X0), int(z - Z0)
        return 0 <= c < self.n and 0 <= r < self.n and bool(self.m[r, c])


class Dom:
    def __init__(self, geo, x0=399000, y1=5581000, n=3000):
        H = np.full((n, n), np.nan, np.float32)
        for f in glob.glob(os.path.join(geo, 'dom', 'dom1_32_*_1_rp_2024.tif')):
            p = os.path.basename(f).split('_')
            tx, ty = int(p[2]), int(p[3])
            r0 = (y1 // 1000 - ty - 1) * 1000; c0 = (tx - x0 // 1000) * 1000
            H[r0:r0 + 1000, c0:c0 + 1000] = tifffile.imread(f)
        self.h, self.x0, self.y1 = H, x0, y1

    def low(self, x, z):
        """A low quantile of the surface model around (x, z): the deck, not a car or a lamp post on it."""
        X, Y = x + OX, z + OY
        r, c = int(self.y1 - Y), int(X - self.x0)
        q = self.h[max(r - 1, 0):r + 2, max(c - 1, 0):c + 2]
        if q.size == 0 or np.isnan(q).all():
            return np.nan
        return float(np.nanpercentile(q, 25)) - OZ


# ------------------------------------------------------------------------------------------- mesh output

class Out:
    """Collects triangles per tile (ground) or per bridge, written as citymesh v2 files."""

    def __init__(self):
        self.tiles = defaultdict(lambda: TileMesh(len(SUBS)))
        self.tris = 0

    def tile(self, x, z):
        return (int((x - X0) // TILE), int((z - Z0) // TILE))


def add_tris(tm, sub, P, I, n, uv):
    if len(I) == 0:
        return
    tm.add(sub, np.asarray(P, np.float32), np.asarray(I, np.uint32).reshape(-1, 3), np.asarray(n, np.float32),
           np.asarray(uv, np.float32), 0, 0)


def tri_poly(pg):
    """Earcut a polygon in the x/z plane. Returns (verts N x 2, triangle indices M x 3)."""
    rings = [np.asarray(pg.exterior.coords)[:-1]] + [np.asarray(r.coords)[:-1] for r in pg.interiors]
    rings = [r for r in rings if len(r) >= 3]
    if not rings:
        return None, None
    V = np.vstack(rings)[:, :2]
    ends = np.cumsum([len(r) for r in rings]).astype(np.uint32)
    I = ec.triangulate_float64(V.astype(np.float64), ends)
    if len(I) == 0:
        return None, None
    return V, np.asarray(I, np.int64).reshape(-1, 3)


def orient_up(P, I, up=True):
    """Unity: the front face has normal Cross(b - a, c - a); make it point up (or down)."""
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    ny = np.cross(b - a, c - a)[:, 1]
    flip = ny < 0 if up else ny > 0
    I = I.copy()
    I[flip, 1], I[flip, 2] = I[flip, 2], I[flip, 1].copy()
    return I


def grid_pieces(geom, cell=CELL, simplify=0.06):
    """The polygon cut into cells aligned to the map corner (first 64 m, then `cell`).
    simplify = 0 for surfaces that share their edges with others (see simplify_together)."""
    out = []
    if simplify > 0:
        geom = geom.simplify(simplify)
    geom = make_valid(geom).intersection(REGION)
    # the cells must cover the whole 64 m block: 21 cells of 3 m are 63 m, and the last metre of every block was
    # missing (a trench across every street, every 64 m)
    k = int(math.ceil(64 / cell - 1e-9))
    for pg in polys(geom):
        minx, minz, maxx, maxz = pg.bounds
        for cx in range(int((minx - X0) // 64), int((maxx - X0) // 64) + 1):
            for cz in range(int((minz - Z0) // 64), int((maxz - Z0) // 64) + 1):
                bx0, bz0 = X0 + cx * 64, Z0 + cz * 64
                part = pg.intersection(box(bx0, bz0, bx0 + 64, bz0 + 64))
                if part.is_empty:
                    continue
                xs = bx0 + np.arange(k + 1) * cell; zs = bz0 + np.arange(k + 1) * cell
                pminx, pminz, pmaxx, pmaxz = part.bounds
                ix0 = max(int((pminx - bx0) // cell), 0); ix1 = min(int((pmaxx - bx0) // cell), k - 1)
                iz0 = max(int((pminz - bz0) // cell), 0); iz1 = min(int((pmaxz - bz0) // cell), k - 1)
                boxes = [box(xs[i], zs[j], xs[i] + cell, zs[j] + cell)
                         for i in range(ix0, ix1 + 1) for j in range(iz0, iz1 + 1)]
                if not boxes:
                    continue
                for q in intersection(part, np.array(boxes, dtype=object)):
                    out.extend(p for p in polys(q) if p.area > 1e-4)
    return out


def emit_surface(out, geom, sub, height, up=True, cell=CELL, mesh_of=None, uv_scale=1.0, simplify=0.06, edges=None):
    """Horizontal surface: geom cut into cells, each vertex at height(x, z).
    edges: an EdgeList that notes the pieces' free edges for emit_aprons."""
    n = 0
    for pg in grid_pieces(geom, cell, simplify):
        V, I = tri_poly(pg)
        if V is None:
            continue
        y = height(V[:, 0], V[:, 1])
        P = np.column_stack([V[:, 0], y, V[:, 1]])
        I = orient_up(P, I, up)
        c = pg.representative_point()
        tm = mesh_of(c.x, c.y) if mesh_of else out.tiles[out.tile(c.x, c.y)]
        add_tris(tm, sub, P, I, (0, 1 if up else -1, 0), V * uv_scale)
        if edges is not None:
            edges.add(pg, height, sub, tm)
        n += len(I)
    out.tris += n
    return n


def densify(coords, step):
    c = np.asarray(coords)[:, :2]
    pts = [c[0]]
    for a, b in zip(c[:-1], c[1:]):
        d = np.linalg.norm(b - a)
        k = max(1, int(math.ceil(d / step)))
        for t in range(1, k + 1):
            pts.append(a + (b - a) * t / k)
    return np.array(pts)


def emit_walls(out, geom, sub, top, bottom, step=2.0, mesh_of=None, skip=None, probe=0.0):
    """Vertical faces along every ring of geom, facing outwards, from top(x, z) down to bottom(x, z).
    skip(x, z) -> True leaves a segment out (e.g. where a bridge meets the road); it is asked at the segment's
    middle, moved `probe` metres outwards."""
    n = 0
    for pg in polys(make_valid(geom).intersection(REGION)):
        pg = orient(pg, 1.0)                      # exterior counter-clockwise: outward = right-hand side
        for ring in [pg.exterior] + list(pg.interiors):
            c = densify(ring.coords, step)
            if len(c) < 2:
                continue
            a, b = c[:-1], c[1:]
            d = b - a
            L = np.linalg.norm(d, axis=1)
            ok = L > 1e-3
            if skip is not None:
                mid = (a + b) / 2
                if probe:
                    Lq = np.where(L > 1e-9, L, 1.0)
                    mid = mid + probe * np.column_stack([d[:, 1], -d[:, 0]]) / Lq[:, None]
                ok &= ~np.array([skip(x, z) for x, z in mid])
            a, b, d, L = a[ok], b[ok], d[ok], L[ok]
            if len(a) == 0:
                continue
            nrm = np.column_stack([d[:, 1], np.zeros(len(d)), -d[:, 0]]) / L[:, None]   # right of travel in x/z
            ta, tb = top(a[:, 0], a[:, 1]), top(b[:, 0], b[:, 1])
            ba, bb = bottom(a[:, 0], a[:, 1]), bottom(b[:, 0], b[:, 1])
            m = len(a)
            P = np.zeros((m * 4, 3), np.float32)
            P[0::4] = np.column_stack([a[:, 0], ta, a[:, 1]])
            P[1::4] = np.column_stack([b[:, 0], tb, b[:, 1]])
            P[2::4] = np.column_stack([b[:, 0], bb, b[:, 1]])
            P[3::4] = np.column_stack([a[:, 0], ba, a[:, 1]])
            s0 = np.cumsum(np.r_[0, L[:-1]])
            UV = np.zeros((m * 4, 2), np.float32)
            UV[0::4] = np.column_stack([s0, ta]); UV[1::4] = np.column_stack([s0 + L, tb])
            UV[2::4] = np.column_stack([s0 + L, bb]); UV[3::4] = np.column_stack([s0, ba])
            base = np.arange(m) * 4
            I = np.column_stack([base, base + 1, base + 2, base, base + 2, base + 3])
            # winding: front face towards nrm
            p0, p1, p2 = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
            f = np.einsum('ij,ij->i', np.cross(p1 - p0, p2 - p0), nrm) < 0
            I[f] = I[f][:, [0, 2, 1, 3, 5, 4]]
            N = np.repeat(nrm, 4, axis=0)
            for k in range(m):
                cx, cz = (a[k] + b[k]) / 2
                tm = mesh_of(cx, cz) if mesh_of else out.tiles[out.tile(cx, cz)]
                tm.pos.append(P[4 * k:4 * k + 4]); tm.nrm.append(N[4 * k:4 * k + 4]); tm.uv.append(UV[4 * k:4 * k + 4])
                tm.uv2.append(np.zeros((4, 2), np.float32))
                tm.sub[sub].append((I[k].reshape(2, 3) - 4 * k) + tm.count)
                tm.count += 4
            n += 2 * m
    out.tris += n
    return n


def box_mesh(tm, sub, centre, fwd, right, up, size):
    """An oriented box (size = along fwd, along right, along up) added to tm; faces outward."""
    c = np.asarray(centre, np.float32)
    ax = [np.asarray(v, np.float32) for v in (fwd, right, up)]
    hs = np.asarray(size, np.float32) / 2
    for k in range(3):
        for sgn in (-1, 1):
            nrm = ax[k] * sgn
            u, v = ax[(k + 1) % 3], ax[(k + 2) % 3]
            hu, hv = hs[(k + 1) % 3], hs[(k + 2) % 3]
            fc = c + nrm * hs[k]
            P = np.array([fc - u * hu - v * hv, fc + u * hu - v * hv, fc + u * hu + v * hv, fc - u * hu + v * hv])
            I = np.array([[0, 1, 2], [0, 2, 3]])
            if np.dot(np.cross(P[1] - P[0], P[2] - P[0]), nrm) < 0:
                I = I[:, [0, 2, 1]]
            UV = np.array([[0, 0], [2 * hu, 0], [2 * hu, 2 * hv], [0, 2 * hv]])
            tm.add(sub, P, I.astype(np.uint32), nrm, UV.astype(np.float32), 0, 0)


def write_gz(tm, path):
    """citymesh v2, gzip-compressed (the reader in CityImporter recognises the gzip header)."""
    nv, nt = tm.write(path)
    raw = open(path, 'rb').read()
    with open(path, 'wb') as fo, gzip.GzipFile(fileobj=fo, mode='wb', compresslevel=9, mtime=0, filename='') as f:
        f.write(raw)      # mtime 0: the same mesh gives the same bytes
    return nv, nt


# ------------------------------------------------------------------------------------------- seamless ground

def simplify_together(layers, tol):
    """Simplifies the surfaces as one cover, so that neighbours keep their common edge. Simplified one by one
    (as before), two neighbours dropped different points of a shared curve and a ragged slit opened between
    asphalt and paving, with the terrain showing through."""
    from shapely import coverage_simplify
    parts, owner = [], []
    for k, lay in enumerate(layers):
        for pg in polys(make_valid(lay[1])):
            parts.append(pg); owner.append(k)
    simp = coverage_simplify(np.array(parts, dtype=object), tol)
    by = defaultdict(list)
    for k, g in zip(owner, simp):
        by[k].extend(p for p in polys(make_valid(g)) if p.area > 1e-4)
    before = sum(len(p.exterior.coords) + sum(len(r.coords) for r in p.interiors) for p in parts)
    after = sum(len(p.exterior.coords) + sum(len(r.coords) for r in p.interiors) for ps in by.values() for p in ps)
    print('surfaces simplified together: points', before, '->', after)
    return [(lay[0], MultiPolygon(by[k]) if by[k] else MultiPolygon()) + tuple(lay[2:]) for k, lay in enumerate(layers)]


def match_vertices(layers, tol=1e-6):
    """Gives neighbouring surfaces the same points along their common edges: a point of one polygon that lies
    on an edge of another is added to that edge. A path that ends at a carriageway has its corner there, the
    carriageway a long straight edge without it; with heights read from the terrain at each one's own points, the
    two edges parted wherever the ground is not plane, and one looked into the slit."""
    from shapely import get_coordinates, points, linestrings
    geoms = [p for lay in layers for p in polys(lay[1])]
    P = np.unique(get_coordinates(geoms), axis=0)
    tree = STRtree(points(P))

    def ring(coords):
        c = np.asarray(coords)[:, :2]
        a, b = c[:-1], c[1:]
        seg = linestrings(np.stack([a, b], axis=1))
        si, pi = tree.query(seg, predicate='dwithin', distance=tol)
        if len(si) == 0:
            return c, 0
        d = b[si] - a[si]
        L2 = np.einsum('ij,ij->i', d, d)
        t = np.einsum('ij,ij->i', P[pi] - a[si], d) / np.maximum(L2, 1e-18)
        Lk = np.sqrt(L2)
        inner = (t * Lk > 10 * tol) & ((1 - t) * Lk > 10 * tol)
        si, pi, t = si[inner], pi[inner], t[inner]
        if len(si) == 0:
            return c, 0
        order = np.lexsort((t, si))
        si, pi = si[order], pi[order]
        out, k = [], 0
        for i in range(len(a)):
            out.append(a[i])
            while k < len(si) and si[k] == i:
                out.append(P[pi[k]]); k += 1
        out.append(b[-1])
        return np.array(out), len(si)

    added = skipped = 0
    res = []
    for lay in layers:
        new = []
        for pg in polys(lay[1]):
            ext, n0 = ring(pg.exterior.coords)
            holes = []
            for r in pg.interiors:
                h, n1 = ring(r.coords)
                holes.append(h); n0 += n1
            q = Polygon(ext, holes) if n0 else pg
            if n0 and not q.is_valid:
                q, n0 = pg, 0                 # a point a hair off the edge that would fold it: leave this one
                skipped += 1
            added += n0
            new.append(q)
        res.append((lay[0], MultiPolygon(new) if new else MultiPolygon()) + tuple(lay[2:]))
    print('points added to match neighbours:', added, '| polygons left as they were:', skipped)
    return res


class Field:
    """A grid over the terrain (`per_m` samples a metre), read bilinearly at Unity x/z (arrays or numbers)."""

    def __init__(self, A, ground, per_m):
        self.A, self.x0, self.z0, self.k = A, ground.x0, ground.z0, per_m

    def __call__(self, x, z):
        A = self.A
        c = np.clip((np.asarray(x, np.float64) - self.x0) * self.k, 0, A.shape[1] - 1.001)
        r = np.clip((np.asarray(z, np.float64) - self.z0) * self.k, 0, A.shape[0] - 1.001)
        c0, r0 = c.astype(np.int64), r.astype(np.int64)
        tx, ty = c - c0, r - r0
        return ((A[r0, c0] * (1 - tx) + A[r0, c0 + 1] * tx) * (1 - ty)
                + (A[r0 + 1, c0] * (1 - tx) + A[r0 + 1, c0 + 1] * tx) * ty)


def raster(geom, ground, per_m):
    """geom as a mask on a grid of `per_m` samples a metre over the terrain (sample = pixel centre)."""
    import cv2
    m = (ground.n - 1) * per_m + 1
    img = np.zeros((m, m), np.uint8)
    SH = 4
    for pg in polys(geom):
        rings = [pg.exterior] + list(pg.interiors)
        pts = [np.round((np.asarray(r.coords)[:, :2] - (ground.x0, ground.z0)) * per_m * (1 << SH)).astype(np.int32)
               for r in rings]
        cv2.fillPoly(img, pts, 1, shift=SH)       # even-odd: the holes stay empty
    return img > 0


class KerbFill(Field):
    """How far the ground is lifted to the pavements' height, 0..1 (times KERB_H).

    The elevation model has no kerbs worth the name: a pavement 14 cm above the carriageway stood as a plate on
    the ground, with a wall of 22 cm at its back, towards the houses. In reality the ground behind a kerb lies at
    the pavement's height. So the ground is lifted where a pavement is and for `reach` metres beyond it, falling
    off; never at a carriageway or car park and `clear` metres around them (there the kerb is the step)."""

    def __init__(self, ground, pavements, road_level, reach=2.0, clear=0.8, ramp=0.9):
        from scipy.ndimage import distance_transform_edt
        k = 2
        sw = raster(pavements, ground, k)
        road = raster(road_level, ground, k)
        d_sw = distance_transform_edt(~sw).astype(np.float32) / k
        d_road = distance_transform_edt(~road).astype(np.float32) / k
        w = np.clip(1 - d_sw / reach, 0, 1) * np.clip((d_road - clear) / ramp, 0, 1)
        super().__init__(w.astype(np.float32), ground, k)
        print('ground lifted to the pavements: %.1f %% of the terrain' % (100 * float((w > 0.05).mean())))


LAWN_TAGS = {'landuse': ('grass', 'meadow', 'village_green', 'flowerbed'), 'natural': ('grassland', 'scrub', 'shrubbery')}


MOWN_TAGS = {'landuse': ('grass', 'village_green')}


def osm_lawns(nodes, ways, tags=LAWN_TAGS, parts=False):
    """The areas OpenStreetMap maps as lawn or low planting (closed ways only)."""
    out = []
    for w in ways:
        tg = w.get('tags', {})
        nd = w['nodes']
        if len(nd) < 4 or nd[0] != nd[-1] or not any(tg.get(k) in v for k, v in tags.items()):
            continue
        pts = [to_u(*nodes[n]) for n in nd if n in nodes]
        if len(pts) >= 4:
            out.append(make_valid(Polygon(pts)))
    return out if parts else union_all(out)


def lawn_surface(nodes, ways, slope, taken, max_slope=0.30, flat=0.12, cell=3.0):
    """The mown lawns as a surface like the paths: the terrain blends its ground over 1.1 m samples, so a lawn there
    ends in a soft, pale seam a metre wide and carries blots of whatever the aerial image shows. Not on slopes
    (a bank of grass follows the terrain better than 3 m cells do) and not where another surface or a house is."""
    keep = []; steep = []
    for pg in osm_lawns(nodes, ways, MOWN_TAGS, parts=True):
        for p in polys(pg):
            if p.area < 8.0:
                continue
            c = np.asarray(p.exterior.coords)
            c = np.vstack([c[::max(1, len(c) // 24)], [[p.representative_point().x, p.representative_point().y]]])
            if np.median(slope(c[:, 0], c[:, 1])) > max_slope:
                continue
            keep.append(p)
            # and inside a lawn not where the ground bends: over a bank's edge the cells fold into facets with a
            # zigzag crease, and the terrain's own grass follows the ground there
            x0, y0, x1, y1 = p.bounds
            X, Y = np.meshgrid(np.arange(x0, x1 + cell, cell), np.arange(y0, y1 + cell, cell))
            X = X.ravel(); Y = Y.ravel()
            s = slope(X, Y) > flat
            steep += [box(x - cell / 2, y - cell / 2, x + cell / 2, y + cell / 2) for x, y in zip(X[s], Y[s])]
    if not keep:
        return MultiPolygon()
    lawn = union_all(keep).difference(taken)
    if steep:
        lawn = lawn.difference(union_all(steep).buffer(cell, quad_segs=2))
    return clean(lawn, 0.5, 8.0)


def canopy_masks(ground, dom, buildings, above=2.0, grow=2, near=4):
    """Where the aerial photo does not show the ground but something standing on it: the surface model lies more
    than `above` metres over the terrain. Two masks on the terrain's grid, row 0 = south: tree crowns, and roofs
    with whatever else stands within `near` metres of a building (eaves, bay windows, a tree against the wall:
    the surface model draws a house a metre or two wider than its footprint, and that rim is no wood).
    Both grown by `grow` metres, because the rim of a crown is lower than `above` and just as green."""
    from scipy.ndimage import binary_dilation, binary_opening
    n = ground.n
    r0 = int(dom.y1 - (ground.z0 + OY)); c0 = int(ground.x0 + OX - dom.x0)
    rows = np.clip(r0 - np.arange(n), 0, dom.h.shape[0] - 1); cols = np.clip(c0 + np.arange(n), 0, dom.h.shape[1] - 1)
    high = np.nan_to_num(dom.h[np.ix_(rows, cols)] - OZ - ground.H, nan=0.0) > above
    built = raster(buildings, ground, 1)
    at_house = binary_dilation(built, iterations=near)
    crowns = binary_dilation(binary_opening(high & ~at_house), iterations=grow) & ~at_house
    roofs = (binary_dilation(high, iterations=grow) | binary_dilation(built, iterations=grow)) & ~crowns
    return crowns, roofs, built & roofs


def write_ground_hint(cd, ground, layers, low, lawns, crowns, roofs, built, reach=8.0):
    """ground_hint.png (1 m per pixel, row 0 = north): what the map knows about the ground and the aerial photo
    cannot see (GroundDetail.Classify reads the ground from the photo's colour).
    Red: the hard ground beside the streets. 120 = paving (the nearest surface within `reach` metres is a
    pavement, a path, a square), 240 = asphalt, 50 = a gravel path, 0 = no hint; 100, 220 and 30 = under such a
    surface itself. The photo
    cannot tell paving from asphalt in the shade of a house: beside a pavement lay stains of asphalt, beside a
    carriageway stains of paving.
    Green: 255 = lawn or planting according to OpenStreetMap.
    Blue: the photo does not show the ground here (see canopy_masks) but 255 = a tree crown, 128 = a roof or
    what else stands at a building or is too slim for a crown (a lamp post, a lattice tower, a young tree),
    170 = a building's footprint: a patch of 128 with no 170 in it is no house. Read as ground, every crown was a blot of lawn on the paving under it and
    its shadow a blot of asphalt on the lawn."""
    from scipy.ndimage import distance_transform_edt
    paved = union_all([g for (name, g, sub, key, cell) in layers
                       if SUBS[sub] in ('sett', 'paving', 'sidewalk', 'kerb', 'concrete', 'square')])
    tar = union_all([g for (name, g, sub, key, cell) in layers if SUBS[sub] == 'asphalt'] + [low])
    dp = distance_transform_edt(~raster(paved, ground, 1))
    dt = distance_transform_edt(~raster(tar, ground, 1))
    hint = np.zeros(dp.shape + (3,), np.uint8)
    hint[(dt < dp) & (dt < reach), 0] = 240
    hint[(dp <= dt) & (dp < reach), 0] = 120
    hint[(dt < 0.5) | (dp < 0.5), 0] -= 20          # 220, 100: under a street surface itself
    # gravel paths (parks, the plateau at the cable car's upper station): the light ground the photo shows beside
    # them is trodden earth, not paving stones. 50 = the nearest surface is a gravel path, 30 = under it
    gravel = union_all([g for (name, g, sub, key, cell) in layers if SUBS[sub] == 'gravel'])
    if not gravel.is_empty:
        dg = distance_transform_edt(~raster(gravel, ground, 1))
        near = (dg < dp) & (dg < dt) & (dg < reach) & (dt >= 0.5) & (dp >= 0.5)
        hint[near, 0] = 50
        hint[near & (dg < 0.5), 0] = 30
    hint[raster(lawns, ground, 1), 1] = 255
    hint[crowns, 2] = 255
    hint[roofs, 2] = 128
    hint[built, 2] = 170
    Image.fromarray(hint[::-1]).save(os.path.join(cd, 'ground_hint.png'), optimize=True)
    print('ground hint: paving %.1f %%, asphalt %.1f %%, lawn %.1f %%, crowns %.1f %%, roofs %.1f %% of the terrain' %
          tuple(100 * float(m.mean()) for m in ((hint[..., 0] > 60) & (hint[..., 0] < 180), hint[..., 0] > 180,
                                                hint[..., 1] > 0, hint[..., 2] > 200, (hint[..., 2] > 60) & (hint[..., 2] < 200))))


class EdgeList:
    """The free edges of the surface pieces: those on the rim of everything paved, not against a building."""

    def __init__(self, cover, buildings):
        cover = make_valid(cover).intersection(REGION)
        segs = []
        for pg in polys(cover):
            for ring in [pg.exterior] + list(pg.interiors):
                c = np.asarray(ring.coords)[:, :2]
                for i in range(0, len(c) - 1, 8):
                    segs.append(LineString(c[i:i + 9]))
        self.rim = STRtree(segs)
        self.buildings = buildings
        self.rings = []                     # (xz ring without the closing point, heights, sub, mesh)
        self.key = None                     # the layer kind of the pieces added next ('sw' = pavement)
        self.kinds = []                     # per ring

    def add(self, pg, height, sub, tm):
        pg = orient(pg, 1.0)                # exterior counter-clockwise: outward = right-hand side
        for ring in [pg.exterior] + list(pg.interiors):
            c = np.asarray(ring.coords)[:-1, :2]
            if len(c) >= 3:
                self.rings.append((c, np.asarray(height(c[:, 0], c[:, 1]), np.float64), sub, tm))
                self.kinds.append(self.key)


def emit_kerb_faces(out, edges, others, sub, bottom, probe=0.1):
    """The vertical faces of the pavements where another surface lies beside them (`others`), from the pavement's
    edge down to bottom(x, z). Built from the edges of the pavement's own pieces, so a face ends exactly at the
    surface above it. Built from the pavement's outline (as before), face and surface had different points and a
    slit opened between the kerb's face and its top wherever the ground is not plane."""
    from shapely import contains_xy
    prepare(others)
    n = 0
    for (c, y, s, tm), kind in zip(edges.rings, edges.kinds):
        if kind != 'sw':
            continue
        nxt = np.roll(c, -1, axis=0); yn = np.roll(y, -1)
        d = nxt - c
        L = np.linalg.norm(d, axis=1)
        ok = L > 1e-3
        nrm = np.column_stack([d[:, 1], -d[:, 0]]) / np.where(L > 1e-9, L, 1.0)[:, None]
        mid = (c + nxt) / 2 + nrm * probe
        ok &= contains_xy(others, mid[:, 0], mid[:, 1])
        if not ok.any():
            continue
        a, b, ya, yb, nr, Lk = c[ok], nxt[ok], y[ok], yn[ok], nrm[ok], L[ok]
        ba, bb = bottom(a[:, 0], a[:, 1]), bottom(b[:, 0], b[:, 1])
        m = len(a)
        P = np.zeros((m * 4, 3), np.float32)
        P[0::4] = np.column_stack([a[:, 0], ya, a[:, 1]]); P[1::4] = np.column_stack([b[:, 0], yb, b[:, 1]])
        P[2::4] = np.column_stack([b[:, 0], bb, b[:, 1]]); P[3::4] = np.column_stack([a[:, 0], ba, a[:, 1]])
        UV = np.zeros((m * 4, 2), np.float32)
        UV[0::4] = np.column_stack([np.zeros(m), ya]); UV[1::4] = np.column_stack([Lk, yb])
        UV[2::4] = np.column_stack([Lk, bb]); UV[3::4] = np.column_stack([np.zeros(m), ba])
        base = np.arange(m) * 4
        I = np.column_stack([base, base + 1, base + 2, base, base + 2, base + 3])
        N3 = np.column_stack([nr[:, 0], np.zeros(m), nr[:, 1]])
        p0, p1, p2 = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
        f = np.einsum('ij,ij->i', np.cross(p1 - p0, p2 - p0), N3) < 0
        I[f] = I[f][:, [0, 2, 1, 3, 5, 4]]
        tm.pos.append(P); tm.nrm.append(np.repeat(N3, 4, axis=0).astype(np.float32)); tm.uv.append(UV)
        tm.uv2.append(np.zeros((m * 4, 2), np.float32))
        tm.sub[sub].append(I.reshape(-1, 3) + tm.count)
        tm.count += m * 4
        n += 2 * m
    out.tris += n
    return n


def emit_aprons(out, edges, terrain, width=0.45, below=0.05, quay=None):
    """Every free edge of a surface gets a strip that falls from the edge into the terrain, `width` metres out.
    The surfaces lie 8 to 22 cm above the terrain (so the coarser terrain in the distance cannot cut them); their
    rim stood in the air and one saw under it from a whoop's height.
    The aprons are sub-meshes of their own (RIM): Unity draws them after the ambient occlusion pass, which otherwise
    paints a black band into the crease between apron and terrain, around every car park and path.
    The outer edge of a quay's band gets the quay wall instead: a vertical face from the band's own points down to
    below the water (quay.bottom), under a high wall in two stages with a ledge just above the water. Its uv is
    (metres along the wall, height): the ground shader lays the ashlar by it. Returns (apron triangles, wall triangles)."""
    from shapely import points, contains_xy
    n = nq = 0
    # all edges at once: is the middle on the rim?
    mids, where = [], []
    for k, (c, y, sub, tm) in enumerate(edges.rings):
        m = (c + np.roll(c, -1, axis=0)) / 2
        mids.append(m); where.append(np.full(len(m), k))
    if not mids:
        return 0, 0
    mids = np.vstack(mids); where = np.concatenate(where)
    hit = edges.rim.query(points(mids), predicate='dwithin', distance=1e-4)[0]
    free = np.zeros(len(mids), bool); free[hit] = True
    start = np.r_[0, np.cumsum([len(r[0]) for r in edges.rings])]
    prepare(edges.buildings)
    for k, (c, y, sub, tm) in enumerate(edges.rings):
        f = free[start[k]:start[k + 1]]
        if not f.any():
            continue
        nxt = np.roll(c, -1, axis=0)
        d = nxt - c
        L = np.linalg.norm(d, axis=1)
        f &= L > 1e-3
        nrm = np.column_stack([d[:, 1], -d[:, 0]]) / np.where(L > 1e-9, L, 1.0)[:, None]
        if quay is not None and quay.runs and edges.kinds[k] == 'quay':
            mid = (c + nxt) / 2
            wall = f & quay.is_wall(mid)
            run = wall & quay.is_run(mid)
            out_dir, u, yl, w = quay.profile(c, y)

            def face(P, uv, N3, sub):
                I = np.array([[0, 1, 2], [0, 2, 3]])
                if np.dot(np.cross(P[1] - P[0], P[2] - P[0]), N3) < 0:
                    I = I[:, [0, 2, 1]]
                add_tris(tm, sub, P, I, N3, uv)

            for i in np.nonzero(wall)[0]:
                j = (i + 1) % len(c)
                N3 = (nrm[i][0], 0.0, nrm[i][1])
                if run[i]:
                    ui, uj = u[i], u[j]
                    if abs(uj - ui) > 3 * L[i] + 1.0:      # the edge where a closed wall's metres start again
                        uj = ui - L[i]
                else:                                       # a wall's end, running inland
                    ui, uj = u[i], u[i] - L[i]
                wi, wj = (w[i], w[j]) if run[i] else (0.0, 0.0)
                if wi <= 0 and wj <= 0:
                    P = np.array([[c[i][0], y[i], c[i][1]], [c[j][0], y[j], c[j][1]],
                                  [c[j][0], quay.bottom, c[j][1]], [c[i][0], quay.bottom, c[i][1]]])
                    face(P, np.array([[ui, y[i]], [uj, y[j]], [uj, quay.bottom], [ui, quay.bottom]]), N3, S['quay'])
                    nq += 2
                    continue
                # the wall in two stages: down to the ledge, the ledge, and from its front down below the water
                a, b = c[i] + out_dir[i] * wi, c[j] + out_dir[j] * wj
                P = np.array([[c[i][0], y[i], c[i][1]], [c[j][0], y[j], c[j][1]],
                              [c[j][0], yl[j], c[j][1]], [c[i][0], yl[i], c[i][1]]])
                face(P, np.array([[ui, y[i]], [uj, y[j]], [uj, yl[j]], [ui, yl[i]]]), N3, S['quay'])
                P = np.array([[c[i][0], yl[i], c[i][1]], [c[j][0], yl[j], c[j][1]], [b[0], yl[j], b[1]], [a[0], yl[i], a[1]]])
                face(P, P[:, [0, 2]], (0.0, 1.0, 0.0), S['quay'])
                P = np.array([[a[0], yl[i], a[1]], [b[0], yl[j], b[1]], [b[0], quay.bottom, b[1]], [a[0], quay.bottom, a[1]]])
                face(P, np.array([[ui, yl[i]], [uj, yl[j]], [uj, quay.bottom], [ui, quay.bottom]]), N3, S['quay'])
                nq += 6
            f &= ~wall
        # not into a house: the wall stands in the terrain anyway
        mid = (c + nxt) / 2 + nrm * 0.2
        f &= ~contains_xy(edges.buildings, mid[:, 0], mid[:, 1])
        if not f.any():
            continue
        # direction at each vertex: between its two edges where both are free (no notch at a corner)
        prev_f, prev_n = np.roll(f, 1), np.roll(nrm, 1, axis=0)
        for i in np.nonzero(f)[0]:
            j = (i + 1) % len(c)
            da = nrm[i] + prev_n[i] if prev_f[i] else nrm[i]
            db = nrm[i] + nrm[j] if f[j] else nrm[i]
            da = da / max(np.dot(da, nrm[i]), 0.7); db = db / max(np.dot(db, nrm[i]), 0.7)
            pa, pb = c[i] + da * width, c[j] + db * width
            ya, yb = y[i], y[j]
            ta = min(float(terrain(pa[0], pa[1])) - below, ya - 0.10)
            tb = min(float(terrain(pb[0], pb[1])) - below, yb - 0.10)
            P = np.array([[c[i][0], ya, c[i][1]], [c[j][0], yb, c[j][1]], [pb[0], tb, pb[1]], [pa[0], ta, pa[1]]])
            I = orient_up(P, np.array([[0, 1, 2], [0, 2, 3]]))
            add_tris(tm, RIM.get(sub, sub), P, I, (0, 1, 0), P[:, [0, 2]])
            n += 2
    out.tris += n + nq
    return n, nq


# ------------------------------------------------------------------------------------------- Deutsches Eck

# The Kaiser-Wilhelm-Denkmal as Unity builds it (Editor/Denkmal.cs: Centre, Yaw, ArcCentre, ArcR; keep in step).
DENKMAL = (-55.5, -56.0)
DENKMAL_YAW = math.radians(35.0)
DENKMAL_ARC = (-59.0, -58.0, 33.0)


def denkmal_local(x, z):
    """World x/z to the monument's own axes: across, and along its axis towards the forecourt (north-east)."""
    dx, dz = np.asarray(x, np.float64) - DENKMAL[0], np.asarray(z, np.float64) - DENKMAL[1]
    c, s = math.cos(DENKMAL_YAW), math.sin(DENKMAL_YAW)
    return dx * c - dz * s, dx * s + dz * c


def in_denkmal(x, z, margin=0.0):
    """The footprint of the monument's terrace (round, inside its retaining wall) and of the stairs in front."""
    lx, lz = denkmal_local(x, z)
    return (np.hypot(np.asarray(x) - DENKMAL_ARC[0], np.asarray(z) - DENKMAL_ARC[1]) < DENKMAL_ARC[2] + 1.2 + margin) \
        | ((np.abs(lx) < 26.5 + margin) & (lz > -6.0) & (lz < 24.0 + margin))


def flatten_denkmal(ground, margin=4.5):
    """The elevation model holds the monument's base: the terrace at 11.6 m, the stairs, the mound under the
    pedestal. As terrain it was a heap with the aerial image smeared over it, and the square's paving was pulled up
    its sides. Unity builds terrace and stairs as stone (Denkmal.Terrace), so here the ground under them becomes
    the square: the heights around the footprint, carried inwards (each sample the mean of its neighbours).
    ground.H0 keeps the untouched heights (fit_terrain writes the difference for Unity)."""
    if not hasattr(ground, 'H0'):
        ground.H0 = ground.H.copy()
    r = 60
    c0, r0 = int(round(DENKMAL[0] - ground.x0)) - r, int(round(DENKMAL[1] - ground.z0)) - r
    cc, rr = np.meshgrid(np.arange(c0, c0 + 2 * r + 1), np.arange(r0, r0 + 2 * r + 1))
    x, z = cc + ground.x0, rr + ground.z0
    inside = in_denkmal(x, z, margin)
    W = ground.H[r0:r0 + 2 * r + 1, c0:c0 + 2 * r + 1].astype(np.float64)
    old = W.copy()
    ring = ndi.binary_dilation(inside, iterations=3) & ~inside
    W[inside] = np.median(W[ring])
    for _ in range(4000):
        m = (np.roll(W, 1, 0) + np.roll(W, -1, 0) + np.roll(W, 1, 1) + np.roll(W, -1, 1)) / 4
        W[inside] = m[inside]
    ground.H[r0:r0 + 2 * r + 1, c0:c0 + 2 * r + 1] = W.astype(ground.H.dtype)
    print('Deutsches Eck: ground under the monument levelled at %d samples, %.1f to %.1f m (was up to %.1f m)'
          % (int(inside.sum()), float(W[inside].min()), float(W[inside].max()), float(old[inside].max())))


# the cable car's stations as Editor/SeilbahnBuilder.cs builds them, in a station's own axes (z from the rope's
# end point "front", 12 m from the station node towards the line; x across): the platform slab and the gravel round it
STATION_FRONT = 12.0
STATION_SLAB = (9.2, 23.0, -18.5)        # half width, half length, middle along z (superellipse of the 6th degree)
STATION_APRON = (17.7, 29.0)             # the gravel's half sizes round the same middle (4th degree)
STATION_PIT = (6.4, -39.5, 2.6, 0.6)     # under the slab: half width, z from, z to, depth


def flatten_stations(ground, cd, blend=9.0):
    """The cable car's stations stand at ground level (photo seilbahn_04: no plinth, no steps; the gravel runs up
    to the platform). The elevation model falls by two metres across the valley station, so the station stood on a
    plinth a metre high with stairs. Here the ground under a station and its gravel becomes level, at the median
    height under the roof, and runs out into the terrain over `blend` metres. Under the platform slab it lies
    STATION_PIT[3] lower (the slab's bed; the cabins pass just over the slab).
    ground.H0 keeps the untouched heights (fit_terrain writes the difference for Unity)."""
    path = os.path.join(cd, 'seilbahn.json')
    if not os.path.exists(path):
        return
    pts = json.load(open(path))['points']
    if len(pts) < 2:
        return
    if not hasattr(ground, 'H0'):
        ground.H0 = ground.H.copy()
    for a, b in ((0, 1), (len(pts) - 1, len(pts) - 2)):
        node = np.array([pts[a]['x'], pts[a]['z']], float)
        d = np.array([pts[b]['x'], pts[b]['z']], float) - node
        d /= np.hypot(*d)
        front = node + d * STATION_FRONT
        r = 70
        c0, r0 = int(round(front[0] - ground.x0)) - r, int(round(front[1] - ground.z0)) - r
        cc, rr = np.meshgrid(np.arange(c0, c0 + 2 * r + 1), np.arange(r0, r0 + 2 * r + 1))
        x, z = cc + ground.x0 - front[0], rr + ground.z0 - front[1]
        lz = x * d[0] + z * d[1]                    # along the axis, towards the line
        lx = x * d[1] - z * d[0]                    # across, to the right
        W = ground.H[r0:r0 + 2 * r + 1, c0:c0 + 2 * r + 1].astype(np.float64)
        old = W.copy()
        roof = (np.abs(lx) / 11.7) ** 4 + (np.abs(lz + 21.6) / 21.6) ** 4 < 1.0
        level = float(np.median(W[roof]))
        pad = (np.abs(lx) / (STATION_APRON[0] + 1.5)) ** 4 + (np.abs(lz - STATION_SLAB[2]) / (STATION_APRON[1] + 1.5)) ** 4 < 1.0
        w = np.clip(1.0 - ndi.distance_transform_edt(~pad) / blend, 0.0, 1.0)
        w = w * w * (3.0 - 2.0 * w)
        W = W * (1.0 - w) + level * w
        pit = (np.abs(lx) < STATION_PIT[0]) & (lz > STATION_PIT[1]) & (lz < STATION_PIT[2])
        W[pit] = level - STATION_PIT[3]
        ground.H[r0:r0 + 2 * r + 1, c0:c0 + 2 * r + 1] = W.astype(ground.H.dtype)
        print('cable car station at %.0f %.0f: ground levelled at %.2f m over %d samples (was %.2f to %.2f m)'
              % (node[0], node[1], level, int(pad.sum()), float(old[pad].min()), float(old[pad].max())))


def station_ground(cd, grow=0.0, radius=None):
    """The ground the cable car's stations stand on: the gravel round each platform (SeilbahnBuilder.cs lays it),
    grown by `grow` metres; or, with `radius`, a circle of that size round each roof's middle."""
    path = os.path.join(cd, 'seilbahn.json')
    if not os.path.exists(path):
        return MultiPolygon()
    pts = json.load(open(path))['points']
    out = []
    for a, b in ((0, 1), (len(pts) - 1, len(pts) - 2)):
        node = np.array([pts[a]['x'], pts[a]['z']], float)
        d = np.array([pts[b]['x'], pts[b]['z']], float) - node
        d /= np.hypot(*d)
        mid = node + d * (STATION_FRONT + STATION_SLAB[2])
        if radius is not None:
            out.append(Point(*mid).buffer(radius))
            continue
        t = np.linspace(0, 2 * np.pi, 97)[:-1]
        c, sn = np.cos(t), np.sin(t)
        lx = (STATION_APRON[0] + grow) * np.sign(c) * np.sqrt(np.abs(c))
        lz = (STATION_APRON[1] + grow) * np.sign(sn) * np.sqrt(np.abs(sn))
        out.append(Polygon(np.c_[mid[0] + lz * d[0] + lx * d[1], mid[1] + lz * d[1] - lx * d[0]]))
    return union_all(out)


def at_deutsches_eck(pg):
    """The square at the tip (place=square 'Deutsches Eck'): its middle lies within 120 m of the monument."""
    c = pg.centroid
    return math.hypot(c.x - DENKMAL[0], c.y - DENKMAL[1]) < 120.0


# ------------------------------------------------------------------------------------------- main

def main(geo, cd):
    nodes, ntags, ways = load_osm(os.path.join(geo, 'osm_full.json'))
    ground = Ground(cd)
    gvec = np.vectorize(ground, otypes=[float])
    water = WaterMask(os.path.join(cd, 'water_mask.png'))
    dom = Dom(geo)
    rng = np.random.default_rng(3)
    flatten_denkmal(ground)
    flatten_stations(ground, cd)
    quay = Quay(ground, os.path.join(cd, 'water_mask.png'), REGION)
    quay.write_mask(cd)

    def upts(w):
        return np.array([to_u(*nodes[n]) for n in w['nodes'] if n in nodes])

    def layer(tg):
        return fnum(tg.get('layer'), 0) or 0

    # ---------------------------------------------------------------- buildings (to clip pavements and squares)
    blds = []
    for w in ways:
        tg = w.get('tags', {})
        b = tg.get('building')
        if b and b not in ('roof', 'carport', 'canopy', 'no') and layer(tg) >= 0 and tg.get('location') != 'underground':
            p = upts(w)
            if len(p) >= 4:
                pg = make_valid(Polygon(p))
                # kiosks and sheds that only OpenStreetMap knows (no LoD2 model) would leave a hole in the paving
                if pg.area > 60:
                    blds.append(pg)
    B = union_all(blds)
    print('buildings', len(blds))

    # ---------------------------------------------------------------- classify ways
    drive, foot, sidewalk_ways, lots, ped_areas, squares, bridges = [], [], [], [], [], [], []
    platforms = []
    for w in ways:
        tg = w.get('tags', {})
        hw = tg.get('highway')
        p = upts(w)
        if len(p) < 2:
            continue
        under = tg.get('tunnel') not in (None, 'no') or tg.get('covered') == 'yes' or layer(tg) < 0 or tg.get('indoor') == 'yes'
        is_bridge = tg.get('bridge') not in (None, 'no')
        closed = w['nodes'][0] == w['nodes'][-1] and len(p) >= 4
        if tg.get('amenity') == 'parking' and closed and tg.get('parking', 'surface') in ('surface', 'street_side', 'lane', 'layby') and not under:
            lots.append((Polygon(p), tg))
            continue
        if tg.get('place') == 'square' and closed:
            squares.append((Polygon(p), tg))
            continue
        if hw in ('pedestrian', 'footway') and closed and (tg.get('area') == 'yes' or hw == 'pedestrian') and not under:
            ped_areas.append((Polygon(p), tg))
            continue
        if (hw == 'platform' or (tg.get('public_transport') == 'platform' and 'railway' not in tg)) and not under \
                and not is_bridge:
            # bus platforms: a strip of pavement at the kerb (the paths to it ended in the open without it)
            platforms.append(Polygon(p) if closed else LineString(p).buffer(1.25, cap_style='flat'))
            continue
        if under or tg.get('area') == 'yes' or hw is None:
            if is_bridge and tg.get('railway') in ('rail', 'light_rail') and not under:
                bridges.append((w, p, tg))
            continue
        if is_bridge and (hw in DRIVE or hw in FOOT) and layer(tg) >= 0:
            bridges.append((w, p, tg))
            continue
        if hw in DRIVE:
            if hw == 'service' and tg.get('service') in ('driveway', 'drive-through') and tg.get('access') == 'private':
                pass
            drive.append((w, p, tg))
        elif hw == 'footway' and tg.get('footway') == 'sidewalk':
            sidewalk_ways.append((w, p, tg))
        elif hw in FOOT:
            # crossings too: the carriageway cuts them, and what is left joins the path to the kerb (without them
            # every path ended a metre short of the road, in a round stub)
            foot.append((w, p, tg))
    print('ways: drive', len(drive), 'foot', len(foot), 'sidewalk ways', len(sidewalk_ways), 'platforms', len(platforms),
          'lots', len(lots),
          'pedestrian areas', len(ped_areas), 'squares', len(squares), 'bridge ways', len(bridges))

    def half_width(tg, hw):
        w = fnum(tg.get('width'))
        if w and 2 <= w <= 30:
            return w / 2
        h = HALF.get(hw.replace('_link', ''), 3.0)
        if hw.endswith('_link'):
            h = 3.5
        if hw == 'service':
            h = {'parking_aisle': 2.75, 'driveway': 1.8, 'alley': 2.0}.get(tg.get('service'), 2.5)
        lanes = fnum(tg.get('lanes'))
        if lanes and lanes >= 2:
            h = max(h, lanes * 1.6 + 0.3)
        return h

    def surface(tg, hw, pts=None):
        m = surface_of(tg, hw)
        if m == 'asphalt' and pts is not None and len(pts):
            # Around the Kaiser-Wilhelm-Denkmal there is no asphalt: the ways in front of the stairs and along the
            # terrace are grey stone paving (aerial image, photos deutsches_eck_01/_02). As asphalt they crossed the
            # light forecourt as black bands.
            c = np.asarray(pts, np.float64)[:, :2].mean(axis=0)
            if math.hypot(c[0] - DENKMAL[0], c[1] - DENKMAL[1]) < 130.0:
                return 'paving'
        return m

    def surface_of(tg, hw):
        s = tg.get('surface')
        if s in UNPAVED:
            return None
        if s in SURF:
            return SURF[s]
        if hw in ('pedestrian', 'living_street', 'footway'):
            return 'paving'
        if hw in ('path', 'track', 'bridleway'):
            return None if s is None and hw == 'track' else 'gravel'
        return 'asphalt'

    # ---------------------------------------------------------------- bridges first: which are real?
    bridge_info = build_bridges_info(bridges, dom, ground, half_width)
    real_bridge_ids = {w['id'] for c in bridge_info for (w, p, tg) in c['ways']}
    # OSM bridges that lie on the ground (deck = terrain): ordinary roads
    for (w, p, tg) in bridges:
        if w['id'] not in real_bridge_ids:
            hw = tg.get('highway')
            if hw in DRIVE:
                drive.append((w, p, tg))
            elif hw in FOOT:
                foot.append((w, p, tg))
    print('real bridges', len(bridge_info), [c['name'] for c in bridge_info])
    # the quays: behind a wall the ground is flat at the crown's height, and every surface reads that ground
    # (after the bridges were told from roads on the ground: a gangway starts at the quay's edge)
    quay.fill(ground)

    # ---------------------------------------------------------------- carriageways
    junction_use = defaultdict(int)
    for (w, p, tg) in drive:
        for i, n in enumerate(w['nodes']):
            junction_use[n] += 2 if i in (0, len(w['nodes']) - 1) else 1
    junctions = {n for n, k in junction_use.items() if k >= 3 and n in nodes}

    by_mat = defaultdict(list)
    road_lines = []
    order = ['asphalt', 'concrete', 'sett', 'paving', 'gravel']
    # What meets a carriageway at each node: (way id, material, half width, the way ends there).
    # A carriageway used to end in a half-round everywhere. Where it stopped (a cul-de-sac, the start of a
    # pedestrian street) the asphalt ended as a round tongue, and where an asphalt side road met a paved street
    # its half-round lay on the paving as a dark oval: asphalt is cut first, so it won.
    meets = defaultdict(list)
    for (w, p, tg) in drive:
        m = surface(tg, tg['highway'], p)
        if m is None:
            continue
        ns = w['nodes']
        for i, n in enumerate(ns):
            meets[n].append((w['id'], m, half_width(tg, tg['highway']), i in (0, len(ns) - 1)))
    # where the road goes on as a bridge or into a tunnel (built elsewhere) the half-round stays: it laps under the deck
    driven = {w['id'] for (w, p, tg) in drive}
    goes_on = {n for w in ways if w.get('tags', {}).get('highway') in DRIVE and w['id'] not in driven for n in w['nodes']}
    ends = {'flat': 0, 'cut back': 0}

    def end_of(w, m, n):
        """How the carriageway of way w (material m) ends at its end node n: (round cap, metres to cut back)."""
        others = [o for o in meets[n] if o[0] != w['id']]
        if n in goes_on:
            return True, 0.0
        if not others:
            ends['flat'] += 1
            return False, 0.0                      # it just stops: a straight edge across
        if all(o[1] in order and m in order and order.index(o[1]) > order.index(m) for o in others):
            if len(others) == 1 and others[0][3]:
                ends['flat'] += 1
                return False, 0.0                  # the same street goes on in another material
            ends['cut back'] += 1
            return False, max(o[2] for o in others)   # a side road: it ends at the edge of the street it meets
        return True, 0.0

    for (w, p, tg) in drive:
        hw = tg['highway']
        m = surface(tg, hw, p)
        if m is None:
            continue
        h = half_width(tg, hw)
        ln = LineString(p)
        ns = w['nodes']
        if ns[0] == ns[-1] or ln.length < 2.0:
            shape = ln.buffer(h, cap_style='round', join_style='round', quad_segs=4)
        else:
            (r0, c0), (r1, c1) = end_of(w, m, ns[0]), end_of(w, m, ns[-1])
            if c0 + c1 > ln.length - 1.0:
                c0 = c1 = 0.0
            body = substring(ln, c0, ln.length - c1) if (c0 > 0 or c1 > 0) else ln
            shape = body.buffer(h, cap_style='flat', join_style='round', quad_segs=4)
            caps = [Point(body.coords[k]).buffer(h, quad_segs=4) for k, r in ((0, r0), (-1, r1)) if r]
            if caps:
                shape = union_all([shape] + caps)
        by_mat[m].append(shape)
        road_lines.append((ln, h, hw, w, tg))
    print('carriageway ends: straight', ends['flat'], '| cut back to the street they meet', ends['cut back'])
    C_all = union_all([g for k in by_mat for g in by_mat[k]])
    C_all = make_valid(C_all.buffer(2.0, quad_segs=4).buffer(-2.0, quad_segs=4))     # round the kerb corners
    taken = MultiPolygon()
    carriage = {}
    for m in order:
        if m not in by_mat:
            continue
        g = union_all(by_mat[m]).buffer(2.0, quad_segs=4).buffer(-2.0, quad_segs=4)
        g = make_valid(g).intersection(C_all).difference(taken)
        carriage[m] = clean(g, 0.0, 0.5)
        taken = union_all([taken, carriage[m]])
    C = clean(taken, 0.0, 0.5)
    print('carriageway m²', int(C.area))

    # ---------------------------------------------------------------- car parks
    lot_g = []
    for pg, tg in lots:
        pg = make_valid(pg)
        lot_g.append(pg)
    LOTS = clean(union_all(lot_g).difference(C).difference(B), 0.3, 4.0) if lot_g else MultiPolygon()

    # ---------------------------------------------------------------- pedestrian streets and squares
    ped_lines, sq = [], []
    for (w, p, tg) in foot:
        if tg['highway'] == 'pedestrian':
            h = (fnum(tg.get('width')) or 9.0) / 2
            m = surface(tg, 'pedestrian', p) or 'paving'
            ped_lines.append((LineString(p).buffer(min(h, 6.0), cap_style='round', quad_segs=4), m))
    for pg, tg in ped_areas + squares:
        pg = make_valid(pg)
        m = surface(tg, 'pedestrian', [pg.centroid.coords[0]]) or 'paving'
        if tg.get('place') == 'square' and 'surface' not in tg and at_deutsches_eck(pg):
            # the forecourt of the Deutsches Eck: a wide, even, nearly white water-bound surface, no setts
            sq.append((pg, 'plaza'))
            continue
        sq.append((pg, 'square' if (m == 'paving' and pg.area > 300) else m))
    PED_by = defaultdict(list)
    for g, m in ped_lines + sq:
        PED_by[m].append(g)
    PED = {}
    taken2 = union_all([C, LOTS])
    for m in ['square', 'paving', 'sett', 'asphalt', 'concrete', 'gravel', 'plaza']:
        if m in PED_by:
            g = clean(union_all(PED_by[m]).difference(taken2).difference(B), 0.3, 2.0)
            PED[m] = g
            taken2 = union_all([taken2, g])

    # ---------------------------------------------------------------- pavements
    sw = []
    for (ln, h, hw, w, tg) in road_lines:
        if hw not in SIDEWALK_KINDS:
            continue
        side = tg.get('sidewalk', tg.get('sidewalk:both'))
        left = tg.get('sidewalk:left'); right = tg.get('sidewalk:right')
        if side in ('both', 'yes'):
            l = r = True
        elif side == 'left':
            l, r = True, False
        elif side == 'right':
            l, r = False, True
        elif side in ('no', 'none', 'separate'):
            l = r = False
        else:
            l = r = True                     # untagged urban road: assume pavements
        if left is not None:
            l = left == 'yes'
        if right is not None:
            r = right == 'yes'
        W = fnum(tg.get('sidewalk:width')) or (2.5 if hw in ('primary', 'secondary', 'trunk') else 2.0)
        if l and r:
            sw.append(ln.buffer(h + W, cap_style='flat', quad_segs=4))
        elif l:
            sw.append(ln.buffer(h + W, single_sided=True, cap_style='flat'))
        elif r:
            sw.append(ln.buffer(-(h + W), single_sided=True, cap_style='flat'))
    for (w, p, tg) in sidewalk_ways:
        W = fnum(tg.get('width')) or 2.0
        sw.append(LineString(p).buffer(W / 2, cap_style='round', quad_segs=4))
    sw += [make_valid(g) for g in platforms]
    SW = union_all(sw)
    SW = SW.difference(C).difference(LOTS).difference(union_all(list(PED.values())) if PED else MultiPolygon()).difference(B)
    SW = clean(SW, 0.3, 2.0)

    # ---------------------------------------------------------------- footpaths
    taken3 = union_all([C, LOTS, SW] + list(PED.values()))
    FOOTP = defaultdict(list)
    for (w, p, tg) in foot:
        hw = tg['highway']
        if hw == 'pedestrian':
            continue
        m = surface(tg, hw, p)
        if m is None:
            continue
        W = fnum(tg.get('width')) or (2.0 if hw in ('footway', 'cycleway') else 1.6)
        FOOTP[m].append(LineString(p).buffer(min(W, 4) / 2, cap_style='round', quad_segs=3))
    FOOT_G = {}
    for m, gs in FOOTP.items():
        g = clean(union_all(gs).difference(taken3).difference(B), 0.2, 1.0)
        FOOT_G[m] = g
        taken3 = union_all([taken3, g])

    # ---------------------------------------------------------------- narrow gaps
    # A strip of bare terrain under 1.5 m between two surfaces (a bus platform and its carriageway, a path and the
    # pavement beside it) is a mapping gap, not a verge: it lay as a ditch between them. It goes to the pavement if
    # it touches one, else to the path or square, else to the car park or carriageway next to it.
    owners = [('sw', None)] + [('foot', m) for m in FOOT_G] + [('ped', m) for m in PED] + [('lot', None)] \
        + [('road', m) for m in carriage]

    def geom_of(o):
        return {'sw': lambda: SW, 'foot': lambda: FOOT_G[o[1]], 'ped': lambda: PED[o[1]], 'lot': lambda: LOTS,
                'road': lambda: carriage[o[1]]}[o[0]]()

    ALL = union_all([geom_of(o) for o in owners])
    gaps = polys(clean(ALL.buffer(0.75, quad_segs=3).buffer(-0.75, quad_segs=3).difference(ALL).difference(B), 0.0, 0.05))
    grown = [g.buffer(0.12) for g in gaps]
    add = defaultdict(list)
    cand = {o: geom_of(o) for o in owners}
    for o in owners:
        prepare(cand[o])
    for g, gb in zip(gaps, grown):
        best, share = None, 0.0
        for o in owners:
            if not cand[o].intersects(gb):
                continue
            a = cand[o].intersection(gb).area
            if o[0] == 'sw' and a > 0.02:
                best = o
                break
            if o[0] in ('foot', 'ped'):
                a *= 4.0                      # rather a path than asphalt
            if a > share:
                best, share = o, a
        if best is not None:
            add[best].append(g)
    for o, gs in add.items():
        g = union_all([geom_of(o)] + gs)
        if o[0] == 'sw':
            SW = clean(g, 0.0, 2.0)
        elif o[0] == 'foot':
            FOOT_G[o[1]] = clean(g, 0.0, 1.0)
        elif o[0] == 'ped':
            PED[o[1]] = clean(g, 0.0, 2.0)
        elif o[0] == 'lot':
            LOTS = clean(g, 0.0, 4.0)
        else:
            carriage[o[1]] = clean(g, 0.0, 0.5)
    C = clean(union_all(list(carriage.values())), 0.0, 0.5)
    print('narrow gaps closed:', len(gaps), 'm²', int(sum(g.area for g in gaps)),
          {o[0] + ('_' + o[1] if o[1] else ''): len(gs) for o, gs in add.items()})
    KERB = clean(SW.intersection(union_all([C, LOTS]).buffer(0.25)), 0.0, 0.05)
    SW_top = clean(SW.difference(KERB), 0.0, 0.05)
    print('pavement m²', int(SW.area))

    # where a bridge sits on the ground at its ends, the bridge mesh is the road: no ground surface there
    LOW = union_all([c['low'] for c in bridge_info]) if bridge_info else MultiPolygon()

    # No surface lies in the river. Dropping only the pieces whose middle is in the water kept a landing stage that
    # starts on the bank whole: off the Deutsches Eck its paving lay as a pale slab under the water.
    LANDQ = make_valid(quay.land.buffer(0.2, quad_segs=2))

    def not_water(g):
        keep = [p for p in polys(make_valid(g.intersection(LANDQ)))
                if p.area > 0.3 and not water(p.representative_point().x, p.representative_point().y)]
        return MultiPolygon(keep) if keep else MultiPolygon()

    out = Out()

    gfield = Field(ground.H.astype(np.float64), ground, 1)     # the terrain, read like Ground but for whole arrays

    def hfun(lift):
        return lambda x, z: gfield(x, z) + lift

    # ---------------------------------------------------------------- the surfaces, as one seamless cover
    # (name, geometry, sub-mesh, lift key, cell)
    # every surface ends at the band on top of a quay; the band itself joins the cover as two layers of its own
    LOWQ = union_all([LOW, quay.cut])
    layers = [('road_' + m, not_water(g.difference(LOWQ)), S[m], 'road', CELL) for m, g in carriage.items()]
    layers.append(('lots', not_water(LOTS.difference(LOWQ)), S['asphalt'], 'lot', CELL))
    layers += [('ped_' + m, not_water(g.difference(LOWQ)), S[m], 'ped', CELL) for m, g in PED.items()]
    # All layers are cut into the same cells. Neighbours then have the same points along their common edge and
    # read the terrain's height there once. With 3 m cells for the pavement, 6 m for the kerb stones beside it
    # and 4 m for paths, each followed the terrain at its own points only: on a ramp or a camber a slit of some
    # centimetres opened between pavement and kerb, and one saw through it under the pavement.
    layers += [('foot_' + m, not_water(g.difference(LOWQ)), S[m], 'foot', CELL) for m, g in FOOT_G.items()]
    layers.append(('sidewalk', not_water(SW_top.difference(LOWQ)), S['sidewalk'], 'sw', CELL))
    layers.append(('kerb_top', not_water(KERB.difference(LOWQ)), S['kerb'], 'sw', CELL))
    # the mown lawns, flush with the paths
    def slope(x, z):
        return np.hypot(gfield(x + 1.0, z) - gfield(x - 1.0, z), gfield(x, z + 1.0) - gfield(x, z - 1.0)) / 2.0
    taken3 = union_all([g for (name, g, sub, key, cell) in layers] + [LOWQ, B, quay.coping, quay.paving])
    LAWN = not_water(lawn_surface(nodes, ways, slope, taken3).intersection(REGION))
    print('lawn m²', round(LAWN.area), 'pieces', len(polys(LAWN)))
    layers.append(('lawn', LAWN, S['lawn'], 'foot', CELL))
    # the coping runs on under a house standing at the water, so the wall below it has no gap
    layers.append(('quay_coping', quay.coping, S['coping'], 'quay', CELL))
    layers.append(('quay_paving', clean(quay.paving.difference(LOW).difference(B), 0.0, 0.05), S['paving'], 'quay', CELL))
    # no street surface on the gravel round the cable car's stations: the map has asphalt paths through them, which
    # lay as dark loops on the gravel (photo seilbahn_04: gravel all round). They end just under the gravel's rim.
    SG = station_ground(cd, -0.4)
    if not SG.is_empty:
        layers = [(name, clean(g.difference(SG), 0.0, 0.05) if g.intersects(SG) else g, sub, key, cell)
                  for (name, g, sub, key, cell) in layers]
    layers = match_vertices(simplify_together(layers, 0.06))
    SWg = union_all([g for (name, g, sub, key, cell) in layers if key == 'sw'])
    road_level = union_all([g for (name, g, sub, key, cell) in layers if key in ('road', 'lot')] + [LOW])
    COVER = union_all([g for (name, g, sub, key, cell) in layers] + [LOW])

    # round the stations nothing of the map's buildings is drawn (the upper station's shop exists in OpenStreetMap
    # only): as a building its footprint was a grey blot of paving in the lawn
    write_ground_hint(cd, ground, layers, LOW, osm_lawns(nodes, ways),
                      *canopy_masks(ground, dom, B.difference(station_ground(cd, radius=45.0))))

    # behind a pavement the ground lies at the pavement's height, not 14 cm lower at the carriageway's: see KerbFill
    fill = KerbFill(ground, SWg, road_level)
    heights = {'road': hfun(LIFT['road']), 'lot': hfun(LIFT['lot']), 'sw': hfun(SIDEWALK_TOP),
               'ped': lambda x, z: gfield(x, z) + LIFT['ped'] + KERB_H * fill(x, z),
               'foot': lambda x, z: gfield(x, z) + LIFT['foot'] + KERB_H * fill(x, z),
               'quay': lambda x, z: gfield(x, z) + LIFT['ped'] + KERB_H * fill(x, z)}
    stats = {}
    edges = EdgeList(COVER, B)
    for (name, g, sub, key, cell) in layers:
        edges.key = key
        stats[name] = emit_surface(out, g, sub, heights[key], cell=cell, simplify=0.0, edges=edges)
    # kerb faces where a pavement meets another surface (flush where the ground is lifted to it, a kerb at the
    # carriageway); its free edges get an apron like every other surface's
    others = union_all([g for (name, g, sub, key, cell) in layers if key != 'sw'] + [LOW]).buffer(0.03)
    stats['kerb_faces'] = emit_kerb_faces(out, edges, others, S['kerb'], hfun(-0.1))

    # ---------------------------------------------------------------- markings
    marks, bridge_marks = road_markings(road_lines + [(LineString(p), half_width(tg, tg['highway']), tg['highway'], w, tg)
                                                      for c in bridge_info for (w, p, tg) in c['ways'] if tg.get('highway') in DRIVE],
                                        nodes, ntags, junctions)
    M = clean(union_all(marks).intersection(C), 0.0, 0.01) if marks else MultiPolygon()
    stats['markings'] = emit_surface(out, not_water(M.difference(LOWQ)), S['marking'], hfun(MARK_LIFT))
    print('ground tris', out.tris, stats)

    # ---------------------------------------------------------------- bridges
    bridge_meshes = []
    BM = union_all(bridge_marks) if bridge_marks else MultiPolygon()
    for k, c in enumerate(bridge_info):
        tm = TileMesh(len(SUBS))
        n = build_bridge(c, tm, ground, gvec, BM)
        bridge_meshes.append((c, tm, n))

    # ---------------------------------------------------------------- the terrain under and beside the streets
    terrain = fit_terrain(cd, ground, [tm for tm in out.tiles.values() if tm.count] + [tm for (c, tm, n) in bridge_meshes],
                          B, fill)
    # a surface's free edge runs down into the terrain: no surface ends as a plate floating over the ground
    stats['aprons'], stats['quay_walls'] = emit_aprons(out, edges, terrain, quay=quay)
    print('aprons', stats['aprons'], '| quay wall faces', stats['quay_walls'])

    # ---------------------------------------------------------------- write
    for f in glob.glob(os.path.join(cd, 'street_*.citymesh')) + glob.glob(os.path.join(cd, 'bridge_*.citymesh')):
        os.remove(f)
    tiles = []
    for (i, j), tm in sorted(out.tiles.items()):
        if tm.count == 0:
            continue
        nv, nt = write_gz(tm, os.path.join(cd, f'street_{i}_{j}.citymesh'))
        tiles.append({'i': i, 'j': j, 'verts': nv, 'tris': nt})
    blist = []
    for k, (c, tm, n) in enumerate(bridge_meshes):
        nv, nt = write_gz(tm, os.path.join(cd, f'bridge_{k}.citymesh'))
        blist.append({'k': k, 'name': c['name'], 'verts': nv, 'tris': nt, 'stone': c['stone']})
    total_ground = sum(t['tris'] for t in tiles)
    print('street tiles', len(tiles), 'tris', total_ground, '| bridges', [(b['name'], b['tris']) for b in blist])

    # ---------------------------------------------------------------- traffic on the decks
    update_features(cd, bridge_info, ground)
    # trees on top of a quay stand behind its band (under the band the terrain is sunk), none in the river
    fpath = os.path.join(cd, 'features.json')
    feats = json.load(open(fpath))
    prepare(B)
    feats['trees'], t_moved, t_gone = quay.move_trees(feats['trees'], ground, lambda x, z: B.intersects(Point(x, z).buffer(0.6)))
    T = np.array([[t[0], t[2]] for t in feats['trees']])
    on = in_denkmal(T[:, 0], T[:, 1], 0.8) if len(T) else np.zeros(0, bool)
    n_monument = int(on.sum())
    # and none where Unity sinks the terrain to the river bed: on the mapped rivers and within a metre of them,
    # and on ground below the water level
    # (its terrain samples lie 1.1 m apart and take the nearest pixel of the mask)
    wm = np.asarray(Image.open(os.path.join(cd, 'water_mask.png')).convert('L'))[::-1] > 127
    wm = ndi.binary_dilation(wm, iterations=1)
    ri = np.clip(np.round(T[:, 1] - ground.z0).astype(int), 0, wm.shape[0] - 1)
    ci = np.clip(np.round(T[:, 0] - ground.x0).astype(int), 0, wm.shape[1] - 1)
    wm |= getattr(ground, 'H0', ground.H) < quay.top           # low ground Unity takes for river as well
    wet = wm[ri, ci] & ~on
    on |= wet
    print('trees standing in a river: removed', int(wet.sum()))
    feats['trees'] = [t for t, o in zip(feats['trees'], on) if not o]
    json.dump(feats, open(fpath, 'w'))
    print('trees at the quays: moved', t_moved, '| removed', t_gone, '| on the monument\'s terrace and stairs: removed', n_monument)
    # a path of two metres with a trunk in its middle: the trees come from crowns seen from above, which reach over
    # paths and roads. Such a tree moves to the nearest edge, or goes if the edge is far
    clear_trees(cd, union_all([C] + list(FOOT_G.values())), B, ground)

    # ---------------------------------------------------------------- street furniture
    props = street_props(nodes, ntags, road_lines, C, B, water, rng)
    # furniture standing on a bridge deck (lamps, signs on the bridge): Unity puts it on the deck, the rest on the ground
    DECKS = union_all([c['foot'].difference(c['low']) for c in bridge_info]) if bridge_info else MultiPolygon()
    prepare(DECKS)
    props, p_moved, p_gone = quay.move_props(props)
    print('furniture at the quays: moved', p_moved, '| removed', p_gone)
    props = [(a, x, z, y, 1 if DECKS.contains(Point(x, z)) else 0) for a, x, z, y in props]
    cnt = defaultdict(int)
    for pr in props:
        cnt[pr[0]] += 1
    inv = {v: k for k, v in PROP.items()}
    print('props', len(props), {inv[k]: v for k, v in sorted(cnt.items())})

    json.dump({'subs': SUBS, 'road_lift': ROAD_LIFT, 'sidewalk_top': SIDEWALK_TOP, 'tiles': tiles, 'bridges': blist,
               'props': [[int(a), round(float(x), 2), round(float(z), 2), round(float(y), 1), d] for a, x, z, y, d in props],
               'prop_types': PROP, 'stats': {k: int(v) for k, v in stats.items()}},
              open(os.path.join(cd, 'streets.json'), 'w'))


# ------------------------------------------------------------------------------------------- markings

def walk_polyline(p):
    seg = np.linalg.norm(np.diff(p, axis=0), axis=1)
    return seg, np.concatenate([[0], np.cumsum(seg)])


def frame_at(p, idx):
    """Direction (unit, x/z) of polyline p at vertex idx and the right-hand normal."""
    a = p[max(idx - 1, 0)]; b = p[min(idx + 1, len(p) - 1)]
    t = b - a
    t = t / (np.linalg.norm(t) + 1e-9)
    return t, np.array([t[1], -t[0]])


def rect(c, t, r, along, across):
    """Rectangle centred at c, `along` long in direction t, `across` wide in direction r."""
    a, b = t * along / 2, r * across / 2
    return Polygon([c - a - b, c + a - b, c + a + b, c - a + b])


def dashes(ln, offset, dash, gap, width, start_skip, end_skip):
    L = ln.length
    out = []
    s = start_skip
    base = ln.offset_curve(offset) if abs(offset) > 1e-3 else ln
    if base.is_empty or base.geom_type != 'LineString':
        return out
    BL = base.length
    while s + dash <= L - end_skip:
        a, b = s / L * BL, (s + dash) / L * BL
        seg = substring(base, a, b)
        if seg.length > 0.2:
            out.append(seg.buffer(width / 2, cap_style='flat'))
        s += dash + gap
    return out


def road_markings(road_lines, nodes, ntags, junctions):
    marks, bridge_marks = [], []
    for (ln, h, hw, w, tg) in road_lines:
        nds = [n for n in w['nodes'] if n in nodes]
        p = np.asarray(ln.coords)
        is_bridge = tg.get('bridge') not in (None, 'no')
        target = bridge_marks if is_bridge else marks
        if hw in MARKED and ln.length > 12:
            lanes = int(fnum(tg.get('lanes'), 0) or 0)
            oneway = tg.get('oneway') in ('yes', '1', 'true')
            # cut the line into runs between junctions, leave the junction areas free
            idx = [0] + [i for i, n in enumerate(nds) if n in junctions and 0 < i < len(nds) - 1] + [len(nds) - 1]
            for a, b in zip(idx[:-1], idx[1:]):
                if b - a < 1:
                    continue
                run = LineString(p[a:b + 1])
                if run.length < 14:
                    continue
                sk0 = h + 4 if nds[a] in junctions else 2.0
                sk1 = h + 4 if nds[b] in junctions else 2.0
                if oneway:
                    n = max(lanes, 1 if h < 4 else 2)
                    for k in range(1, n):
                        target += dashes(run, -h + k * 2 * h / n, 3.0, 6.0, 0.12, sk0, sk1)
                else:
                    if lanes >= 4:
                        target += dashes(run, 0.0, 1e4, 0.0, 0.12, sk0, sk1) or [run.buffer(0.06, cap_style='flat')]
                        per = lanes // 2
                        for k in range(1, per):
                            for sgn in (-1, 1):
                                target += dashes(run, sgn * k * h / per, 3.0, 6.0, 0.12, sk0, sk1)
                    elif h >= 3.0:
                        target += dashes(run, 0.0, 3.0, 6.0, 0.12, sk0, sk1)
        # nodes on this way: crossings, signals, give way
        for i, n in enumerate(nds):
            tgn = ntags.get(n)
            if not tgn:
                continue
            c = np.array(to_u(*nodes[n]))
            t, r = frame_at(p, min(i, len(p) - 1))
            cr = tgn.get('crossing'); ref = tgn.get('crossing_ref'); mk = tgn.get('crossing:markings')
            if tgn.get('highway') == 'crossing' or cr:
                if cr in ('zebra', 'marked', 'uncontrolled') or ref == 'zebra' or mk in ('zebra', 'yes'):
                    # zebra: 0.5 m stripes, 0.5 m apart, 4 m long in the driving direction
                    k = int(h * 2 / 1.0)
                    for j in range(k + 1):
                        o = -h + 0.25 + j * 1.0
                        if o > h - 0.25:
                            break
                        target.append(rect(c + r * o, t, r, 4.0, 0.5))
                elif cr == 'traffic_signals' or ref == 'traffic_signals' or tgn.get('highway') == 'traffic_signals':
                    # pedestrian crossing at lights: two broken lines 4 m apart, stop lines 1 m in front
                    for side in (-2.0, 2.0):
                        k = int(2 * h / 0.75)
                        for j in range(k):
                            o = -h + 0.25 + j * 0.75
                            target.append(rect(c + t * side + r * o, t, r, 0.12, 0.5))
                    oneway = tg.get('oneway') in ('yes', '1', 'true')
                    for sgn in ((1,) if oneway else (1, -1)):
                        # traffic moving in direction sgn*t stops before the crossing, on its right-hand half
                        cc = c - sgn * t * 3.3 + (r * sgn) * (h / 2 if not oneway else 0)
                        target.append(rect(cc, t, r, 0.5, h if not oneway else 2 * h))
            elif tgn.get('highway') in ('traffic_signals', 'stop', 'give_way'):
                oneway = tg.get('oneway') in ('yes', '1', 'true')
                d = tgn.get('direction') or tgn.get('traffic_signals:direction')
                dirs = []
                if d == 'forward':
                    dirs = [1]
                elif d == 'backward':
                    dirs = [-1]
                else:
                    # towards the nearer junction (within 40 m) along the way
                    for sgn in ((1,) if oneway else (1, -1)):
                        j = i
                        dist = 0.0
                        while 0 <= j + sgn < len(nds) and dist < 40:
                            dist += np.linalg.norm(np.array(to_u(*nodes[nds[j + sgn]])) - np.array(to_u(*nodes[nds[j]])))
                            j += sgn
                            if nds[j] in junctions:
                                dirs.append(sgn)
                                break
                    if not dirs:
                        dirs = [1] if oneway else [1, -1]
                for sgn in dirs:
                    half_w = (2 * h) if oneway else h
                    cc = c - sgn * t * 0.5 + (r * sgn) * (0 if oneway else h / 2)
                    if tgn.get('highway') == 'give_way':
                        for j in range(int(half_w / 0.75) + 1):
                            o = -half_w / 2 + 0.25 + j * 0.75
                            if o > half_w / 2 - 0.25:
                                break
                            target.append(rect(cc + r * o, t, r, 0.5, 0.5))
                    else:
                        target.append(rect(cc, t, r, 0.5, half_w))
    return marks, bridge_marks


# ------------------------------------------------------------------------------------------- bridges

def build_bridges_info(bridges, dom, ground, half_width):
    """Groups bridge ways into structures and measures their decks in the surface model.
    A structure is real when its deck stands at least 2.5 m above the terrain somewhere."""
    items = []
    for (w, p, tg) in bridges:
        kind = 'rail' if tg.get('railway') else ('drive' if tg.get('highway') in DRIVE else 'foot')
        if kind == 'drive':
            h = half_width(tg, tg['highway'])
        elif kind == 'rail':
            h = 2.6
        else:
            h = (fnum(tg.get('width')) or 3.0) / 2
        ln = LineString(p)
        if ln.length < 6:
            continue
        # deck profile: every metre, low quantile of the surface model, then a running median
        n = max(2, int(ln.length) + 1)
        ss = np.linspace(0, ln.length, n)
        pts = np.array([ln.interpolate(s).coords[0] for s in ss])
        d = np.array([dom.low(x, z) for x, z in pts])
        g = np.array([ground(x, z) for x, z in pts])
        d = np.where(np.isnan(d), g, d)
        k = 9
        if len(d) > k:
            pad = np.pad(d, k // 2, mode='edge')
            d = np.array([np.median(pad[i:i + k]) for i in range(len(d))])
        # the last metres of a way often catch what stands next to the bridge head (a building, the deck above
        # in a car park's ramp): where an end departs from the line of the deck behind it, follow that line
        e = min(8, len(d) // 4)
        if kind != 'foot' and e >= 2 and len(d) >= 4 * e:
            m = min(15, len(d) - 2 * e)
            for end in (0, 1):
                inner = d[e:e + m] if end == 0 else d[len(d) - e - m:len(d) - e]
                xs = ss[e:e + m] if end == 0 else ss[len(d) - e - m:len(d) - e]
                k1, k0 = np.polyfit(xs, inner, 1) if m >= 3 else (0.0, float(np.mean(inner)))
                k1 = float(np.clip(k1, -0.12, 0.12))
                k0 = float(np.mean(inner) - k1 * np.mean(xs))
                rng_ = range(0, e) if end == 0 else range(len(d) - e, len(d))
                for i in rng_:
                    pred = k0 + k1 * ss[i]
                    if abs(d[i] - pred) > 1.5:
                        d[i] = pred
        lerp = np.interp(ss, [0, ss[-1]], [g[0], g[-1]])
        # tree crowns over a footbridge, a building next to it: keep the deck near the straight line. Only for
        # footbridges: OSM splits long road and rail bridges mid-span (Europabrücke), where the 'ground' under the
        # way's ends is the river, and their decks in the surface model are reliable
        bad = ((d - lerp) > 9.0) & (kind == 'foot')
        d = np.where(bad, np.maximum(lerp, g + 0.3), d)
        d = np.maximum(d, g)
        items.append({'w': w, 'p': p, 'tg': tg, 'kind': kind, 'h': h, 'ln': ln, 'ss': ss, 'pts': pts, 'deck': d,
                      'ground': g, 'clear': float(np.max(d - g))})
    # cluster: ways whose buffers touch (parallel decks, consecutive segments)
    geoms = [it['ln'].buffer(it['h'] + 1.5) for it in items]
    parent = list(range(len(items)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    tree = STRtree(geoms)
    for i, g in enumerate(geoms):
        for j in tree.query(g):
            if j != i and geoms[i].intersects(geoms[j]) and abs(np.median(items[i]['deck']) - np.median(items[j]['deck'])) < 4:
                if items[i]['kind'] == items[j]['kind'] or 'foot' in (items[i]['kind'], items[j]['kind']):
                    parent[find(i)] = find(j)
    groups = defaultdict(list)
    for i in range(len(items)):
        groups[find(i)].append(items[i])
    info = []
    for g in groups.values():
        if max(it['clear'] for it in g) < 2.5:
            continue
        kinds = {it['kind'] for it in g}
        kind = 'drive' if 'drive' in kinds else ('rail' if 'rail' in kinds else 'foot')
        names = [it['tg'].get('name') for it in g if it['tg'].get('name')]
        name = names[0] if names else {'drive': 'Straßenbrücke', 'rail': 'Eisenbahnbrücke', 'foot': 'Fußgängerbrücke'}[kind]
        main = max(g, key=lambda it: it['ln'].length)
        if main['ln'].length < 12:
            continue
        # footprint: carriageways (+ pavements on road bridges without separate footways), footways, tracks
        has_foot = any(it['kind'] == 'foot' for it in g)
        carr, rest = [], []
        for it in g:
            if it['kind'] == 'drive':
                carr.append(it['ln'].buffer(it['h'], cap_style='flat', join_style='round'))
                sw = 0.6 if has_foot else 2.2
                rest.append(it['ln'].buffer(it['h'] + sw, cap_style='flat', join_style='round'))
            else:
                rest.append(it['ln'].buffer(it['h'], cap_style='flat', join_style='round'))
        foot_print = make_valid(union_all(carr + rest).buffer(1.2, join_style='mitre').buffer(-1.2, join_style='mitre'))
        foot_print = clean(foot_print, 0.0, 2.0)
        carr_g = clean(make_valid(union_all(carr)).intersection(foot_print), 0.0, 0.5) if carr else MultiPolygon()
        stone = any('Balduin' in (it['tg'].get('name') or '') for it in g)
        c = {'ways': [(it['w'], it['p'], it['tg']) for it in g], 'items': g, 'main': main, 'kind': kind,
             'name': name, 'foot': foot_print, 'carr': carr_g, 'stone': stone}
        c['deck_at'] = deck_function(g, ground)
        # where the deck meets the ground: the bridge mesh replaces the ground surfaces there
        low = []
        for it in g:
            for (x, z), dd, gg in zip(it['pts'], it['deck'], it['ground']):
                if dd - gg < 1.2:
                    low.append(Point(x, z).buffer(it['h'] + 2.5, quad_segs=3))
        c['low'] = make_valid(union_all(low).intersection(foot_print.buffer(0.5))) if low else MultiPolygon()
        info.append(c)
    return info


def deck_function(items, ground):
    """deck(x, z): the deck height of the nearest bridge way at that point.
    The deck is measured along the way's centre line. Where a bridge comes down to the ground, the terrain across its
    width is not level with that line, and a deck taken from the line alone dips below the terrain (the terrain then
    shows through as a dark, ragged band along the kerb) or stands off it. So within the last metre above the ground
    the deck goes over into the street surface, which follows the terrain at every point (ROAD_LIFT above it)."""
    lines = [it['ln'] for it in items]
    tree = STRtree(lines)

    def f(xs, zs):
        xs = np.atleast_1d(xs); zs = np.atleast_1d(zs)
        out = np.empty(len(xs))
        for k, (x, z) in enumerate(zip(xs, zs)):
            pt = Point(x, z)
            j = tree.nearest(pt)
            it = items[j]
            s = it['ln'].project(pt)
            d = np.interp(s, it['ss'], it['deck'])
            g = ground(x, z) + ROAD_LIFT
            c = d - g                                   # clearance above the street surface
            t = min(max((c - DECK_BLEND[0]) / (DECK_BLEND[1] - DECK_BLEND[0]), 0.0), 1.0)
            out[k] = g + max(c, 0.0) * t * t * (3 - 2 * t)
        return out
    return f


def build_bridge(c, tm, ground, gvec, marks):
    deck = c['deck_at']
    main = c['main']
    stone = c['stone']
    fp = c['foot']
    carr = c['carr']
    drive = c['kind'] == 'drive'
    out = Out()
    mesh_of = lambda x, z: tm
    thick = 1.4 if drive else (1.6 if c['kind'] == 'rail' else 0.8)

    # parameter along the main way, for arches and piers
    mln = main['ln']

    def s_of(x, z):
        return np.array([mln.project(Point(a, b)) for a, b in zip(np.atleast_1d(x), np.atleast_1d(z))])

    gmain = main['ground']; dmain = main['deck']; ss = main['ss']
    # spans: stone bridge = arches of ~22 m with 4 m piers wherever the deck is high; beam bridges: piers every 45 m
    piers = []
    clear = dmain - gmain
    L = mln.length
    if stone:
        s = 0.0
        high = clear > 5.0
        if high.any():
            s0, s1 = ss[high][0], ss[high][-1]
            n = max(1, int(round((s1 - s0) / 22.0)))
            span = (s1 - s0) / n
            piers = [s0 + k * span for k in range(n + 1)]
    else:
        spacing = 45.0 if drive or c['kind'] == 'rail' else 25.0
        high = clear > 4.0
        if high.any():
            s0, s1 = ss[high][0], ss[high][-1]
            n = max(1, int(round((s1 - s0) / spacing)))
            piers = [s0 + k * (s1 - s0) / n for k in range(1, n)] if n > 1 else [(s0 + s1) / 2]
            if (s1 - s0) < spacing * 0.8:
                piers = []

    def bottom(x, z):
        d = deck(x, z) - thick
        if not stone or len(piers) < 2:
            return d
        s = s_of(x, z)
        g = gvec(x, z)
        res = d.copy()
        PW = 4.0
        for k in range(len(piers)):
            inp = np.abs(s - piers[k]) < PW / 2
            res[inp] = g[inp] - 5.0
        for a, b in zip(piers[:-1], piers[1:]):
            a2, b2 = a + PW / 2, b - PW / 2
            ins = (s >= a2) & (s <= b2)
            if not ins.any():
                continue
            u = (s[ins] - a2) / (b2 - a2)
            gmin = float(np.min(np.interp(np.linspace(a2, b2, 12), ss, gmain)))
            spring = gmin + 1.5
            crown = float(np.min(np.interp(np.linspace(a2, b2, 12), ss, dmain))) - 1.3
            rise = max(crown - spring, 0.5)
            res[ins] = np.minimum(d[ins], spring + rise * np.sqrt(np.clip(1 - (2 * u - 1) ** 2, 0, 1)))
        return res

    deck_v = lambda x, z: deck(x, z)
    # top: carriageway, pavements (raised on road bridges), kerbs
    side = clean(fp.difference(carr), 0.0, 0.2) if drive else fp
    raise_h = KERB_H if drive else 0.0
    top = lambda x, z: deck(x, z) + raise_h
    cell = 1.0 if stone else 2.0
    n = 0
    if drive:
        n += emit_surface(out, carr, S['asphalt'], deck_v, cell=cell, mesh_of=mesh_of)
        kerb = clean(side.intersection(carr.buffer(0.25)), 0.0, 0.02)
        n += emit_surface(out, clean(side.difference(kerb), 0.0, 0.05), S['sidewalk'], top, cell=cell, mesh_of=mesh_of)
        n += emit_surface(out, kerb, S['kerb'], top, cell=cell, mesh_of=mesh_of)
        # the kerb faces: the pavements' edges towards the carriageway
        near_carr = carr.buffer(0.3)
        prepare(near_carr)
        n += emit_walls(out, side, S['kerb'], top, lambda x, z: deck(x, z) - 0.05, step=2.0, mesh_of=mesh_of,
                        skip=lambda x, z: not near_carr.contains(Point(x, z)))
        m = clean(marks.intersection(carr), 0.0, 0.01)
        n += emit_surface(out, m, S['marking'], lambda x, z: deck(x, z) + 0.015, cell=cell, mesh_of=mesh_of)
    else:
        n += emit_surface(out, fp, S['gravel' if c['kind'] == 'rail' else 'paving'], top, cell=cell, mesh_of=mesh_of)

    body = S['stone'] if stone else S['concrete']
    # underside and sides
    n += emit_surface(out, fp, body, bottom, up=False, cell=1.0 if stone else 3.0, mesh_of=mesh_of)
    def at_ground(x, z):
        return deck(x, z)[0] - ground(x, z) < 1.0
    # the sides start as soon as the deck leaves the ground, so no gap opens under a ramp; the parapets later
    n += emit_walls(out, fp, body, top, bottom, step=1.0 if stone else 2.0, mesh_of=mesh_of,
                    skip=lambda x, z: deck(x, z)[0] - ground(x, z) < 0.3)

    # parapets / railings along the edges, not where the bridge meets the road
    rail_h = 1.1
    for pg in polys(fp):
        pg = orient(pg, 1.0)
        for ring in [pg.exterior] + list(pg.interiors):
            cpts = densify(ring.coords, 2.0)
            for a, b in zip(cpts[:-1], cpts[1:]):
                mid = (a + b) / 2
                if at_ground(*mid):
                    continue
                d = b - a
                L2 = np.linalg.norm(d)
                if L2 < 0.05:
                    continue
                t = np.array([d[0], 0, d[1]]) / L2
                nr = np.array([d[1], 0, -d[0]]) / L2          # outward
                ya, yb = top(*a)[0], top(*b)[0]
                y0 = (ya + yb) / 2
                slope = (yb - ya) / L2
                up = np.array([0, 1, 0.0])
                # tilted boxes along the slope: fwd follows the deck
                fwd = np.array([t[0], slope, t[2]]); fwd /= np.linalg.norm(fwd)
                upv = np.cross(fwd, nr) if np.cross(fwd, nr)[1] > 0 else -np.cross(fwd, nr)
                if stone:
                    centre = np.array([mid[0], y0 + 0.5, mid[1]]) - nr * 0.25
                    box_mesh(tm, S['stone'], centre, fwd, nr, upv, (L2 * math.sqrt(1 + slope ** 2) + 0.02, 0.5, 1.0))
                else:
                    centre = np.array([mid[0], y0 + 0.2, mid[1]]) - nr * 0.15
                    box_mesh(tm, S['concrete'], centre, fwd, nr, upv, (L2 * math.sqrt(1 + slope ** 2) + 0.02, 0.3, 0.4))
                    centre = np.array([mid[0], y0 + rail_h, mid[1]]) - nr * 0.12
                    box_mesh(tm, S['metal'], centre, fwd, nr, upv, (L2 * math.sqrt(1 + slope ** 2) + 0.02, 0.08, 0.1))
                    pc = np.array([a[0], ya + 0.4 + (rail_h - 0.4) / 2, a[1]]) - nr * 0.12
                    box_mesh(tm, S['metal'], pc, t, nr, up, (0.06, 0.06, rail_h - 0.4))
                    # middle bar
                    centre = np.array([mid[0], y0 + 0.75, mid[1]]) - nr * 0.12
                    box_mesh(tm, S['metal'], centre, fwd, nr, upv, (L2 * math.sqrt(1 + slope ** 2), 0.04, 0.04))
                n += 36
    # piers of beam bridges: under the main way, 60 % of the deck's width
    if not stone:
        for sp in piers:
            q = np.array(mln.interpolate(sp).coords[0])
            k = min(int(sp), len(main['pts']) - 2)
            t2 = main['pts'][k + 1] - main['pts'][k]
            t2 /= np.linalg.norm(t2) + 1e-9
            r2 = np.array([t2[1], -t2[0]])
            cut = LineString([q - r2 * 40, q + r2 * 40]).intersection(fp)
            if cut.is_empty:
                continue
            cc = np.array([pp for g in get_parts(cut) for pp in g.coords])
            proj = (cc - q) @ r2
            lo, hi = proj.min(), proj.max()
            mid = q + r2 * (lo + hi) / 2
            width = max((hi - lo) * 0.6, 2.0)
            yt = deck(*mid)[0] - thick + 0.05
            yb = ground(*mid) - 5.0
            box_mesh(tm, S['concrete'], (mid[0], (yt + yb) / 2, mid[1]), (t2[0], 0, t2[1]), (r2[0], 0, r2[1]),
                     (0, 1, 0), (2.2, width, yt - yb))
            n += 12
    return n + out.tris


def update_features(cd, bridge_info, ground):
    """Roads on real bridges get the deck height every 5 m; OSM bridges on the ground become plain roads."""
    path = os.path.join(cd, 'features.json')
    feats = json.load(open(path))
    drive = [c for c in bridge_info if c['kind'] == 'drive']
    nb = nf = 0
    for r in feats['roads']:
        if not r.get('bridge'):
            continue
        P = np.array(r['pts'])
        ln = LineString(P[:, [0, 2]])
        # the structure that carries most of the road; its deck function gives the height of the nearest way
        best, share = None, 0.0
        for c in drive:
            f = ln.intersection(c['foot'].buffer(2)).length / max(ln.length, 1e-6)
            if f > share:
                best, share = c, f
        if best is None or share < 0.5:
            r['bridge'] = False
            r['pts'] = [[x, round(ground(x, z), 2), z] for x, y, z in r['pts']]
            nf += 1
            continue
        n = max(2, int(ln.length / 5) + 1)
        pts = []
        for s in np.linspace(0, ln.length, n):
            x, z = ln.interpolate(s).coords[0]
            y = float(best['deck_at'](x, z)[0])
            if not best['foot'].buffer(2).contains(Point(x, z)):
                y = ground(x, z)      # the ramp end beyond the structure
            pts.append([round(x, 2), round(y, 2), round(z, 2)])
        r['pts'] = pts
        nb += 1
    json.dump(feats, open(path, 'w'))
    print('features: roads on bridge decks', nb, '| on the ground', nf)


def fit_terrain(cd, ground, meshes, buildings, fill, margin=0.0, deepest=0.5, deepest_at_walls=0.35):
    """Writes terrain_cut.bin: the terrain samples that change so the terrain fits the street surfaces.
    Returns the fitted terrain as a Field.

    Lowered: the surfaces follow the terrain at their vertices, a few centimetres above it. But the elevation model
    has the real kerbs, ruts and edges in it, a metre apart: between two vertices the terrain rises through the
    asphalt and shows as a dark, ragged band, mostly along kerbs. So where a surface lies (and a metre around it), the
    terrain is pressed under the surface's own plane, by at most `deepest` (a wall of rock that a path crosses stays).
    Lifted: behind a pavement, to the pavement's height (see KerbFill).
    The surfaces themselves do not change, nor does terrain.raw: Unity applies the samples when it builds its terrain
    (CityImporter.BuildTerrain).  Format: int32 count, then count x (uint32 row * n + col, uint16 height as in
    terrain.raw), little-endian, gzip-compressed."""
    from scipy.ndimage import minimum_filter
    n = ground.n
    H = ground.H
    m = 2 * n - 1                                     # half-metre grid over the terrain
    fine = np.full((m, m), np.inf, np.float32)
    road_like = [k for k, name in enumerate(SUBS) if name not in ('marking', 'metal') and not name.endswith('_rim')]
    for tm in meshes:
        pos = np.vstack(tm.pos); nrm = np.vstack(tm.nrm)
        for sub in road_like:
            if not tm.sub[sub]:
                continue
            I = np.vstack(tm.sub[sub]).astype(np.int64)
            I = I[nrm[I[:, 0], 1] > 0.5]              # upward faces only
            if len(I) == 0:
                continue
            # a pavement: the terrain may come up to 8.5 cm under it (the lifted ground), not only to the carriageway's
            lift = 0.085 if SUBS[sub] in ('sidewalk', 'kerb') else ROAD_LIFT
            a, b, c = pos[I[:, 0]].astype(np.float64), pos[I[:, 1]].astype(np.float64), pos[I[:, 2]].astype(np.float64)
            # bridge decks and piers: only where they lie on the ground
            cx, cz = (a[:, 0] + b[:, 0] + c[:, 0]) / 3, (a[:, 2] + b[:, 2] + c[:, 2]) / 3
            gy = np.array([ground(x, z) for x, z in zip(cx, cz)])
            near = np.abs((a[:, 1] + b[:, 1] + c[:, 1]) / 3 - lift - gy) < 1.0
            a, b, c = a[near], b[near], c[near]
            if len(a) == 0:
                continue
            # grid coordinates (half metres from the terrain's corner)
            ax, az = (a[:, 0] - ground.x0) * 2, (a[:, 2] - ground.z0) * 2
            bx, bz = (b[:, 0] - ground.x0) * 2, (b[:, 2] - ground.z0) * 2
            cx, cz = (c[:, 0] - ground.x0) * 2, (c[:, 2] - ground.z0) * 2
            x0 = np.floor(np.minimum(np.minimum(ax, bx), cx)).astype(np.int64)
            z0 = np.floor(np.minimum(np.minimum(az, bz), cz)).astype(np.int64)
            wx = np.ceil(np.maximum(np.maximum(ax, bx), cx)).astype(np.int64) - x0
            wz = np.ceil(np.maximum(np.maximum(az, bz), cz)).astype(np.int64) - z0
            den = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
            ok = np.abs(den) > 1e-9
            den = np.where(ok, den, 1.0)
            for dz in range(int(wz.max()) + 1):
                for dx in range(int(wx.max()) + 1):
                    sel = ok & (wx >= dx) & (wz >= dz)
                    if not sel.any():
                        continue
                    px, pz = (x0 + dx).astype(np.float64), (z0 + dz).astype(np.float64)
                    u = ((bz - cz) * (px - cx) + (cx - bx) * (pz - cz)) / den
                    v = ((cz - az) * (px - cx) + (ax - cx) * (pz - cz)) / den
                    w = 1 - u - v
                    sel &= (u >= -1e-6) & (v >= -1e-6) & (w >= -1e-6) & (px >= 0) & (pz >= 0) & (px < m) & (pz < m)
                    if not sel.any():
                        continue
                    y = (u * a[:, 1] + v * b[:, 1] + w * c[:, 1] - lift)[sel]
                    np.minimum.at(fine, (pz[sel].astype(np.int64), px[sel].astype(np.int64)), y.astype(np.float32))
    direct = fine[::2, ::2]
    around = minimum_filter(fine, size=5, mode='nearest')[::2, ::2]      # +- 1 m
    from shapely import contains_xy
    rr, cc = np.nonzero(np.isfinite(around))
    at_wall = np.zeros((n, n), bool)
    if len(rr):
        at_wall[rr, cc] = contains_xy(buildings.buffer(1.0), cc + ground.x0, rr + ground.z0)
    # at a building only the surface right there counts, and less deep: the walls reach 0.6 m into the terrain
    limit = np.where(at_wall, direct, around) - margin
    lifted = H + KERB_H * fill.A[::2, ::2]
    new = np.minimum(lifted, limit)
    new = np.maximum(new, H - np.where(at_wall, deepest_at_walls, deepest))
    # against the untouched elevation model: the ground behind the quays (quay.fill) is part of what Unity gets
    base = getattr(ground, 'H0', H)
    change = np.isfinite(new) & (np.abs(new - base) > 0.01)
    rr, cc = np.nonzero(change)
    old, val = base[rr, cc], new[rr, cc]
    t = json.load(open(os.path.join(cd, 'terrain.json')))
    q = np.floor((val - t['hmin']) / (t['hmax'] - t['hmin']) * 65535).clip(0, 65535).astype('<u2')
    rec = np.zeros(len(rr), dtype=[('i', '<u4'), ('h', '<u2')])
    rec['i'] = rr * n + cc; rec['h'] = q
    with open(os.path.join(cd, 'terrain_cut.bin'), 'wb') as fo, \
            gzip.GzipFile(fileobj=fo, mode='wb', compresslevel=9, mtime=0, filename='') as f:
        f.write(np.int32(len(rec)).tobytes()); f.write(rec.tobytes())
    low, up = val < old, val > old
    print('terrain fitted to the streets: samples', len(rec),
          '| lowered %d, mean %.2f m, deepest %.2f m, over 10 cm: %d' %
          (int(low.sum()), float((old - val)[low].mean()) if low.any() else 0,
           float((old - val).max()) if low.any() else 0, int(((old - val) > 0.1).sum())),
          '| lifted %d, mean %.2f m' % (int(up.sum()), float((val - old)[up].mean()) if up.any() else 0))
    fitted = base.astype(np.float64).copy()
    fitted[rr, cc] = t['hmin'] + q / 65535.0 * (t['hmax'] - t['hmin'])
    return Field(fitted, ground, 1)


def clear_trees(cd, hard, buildings, ground, reach=3.5, beyond=0.8):
    """Trees whose trunk stands on a carriageway or a footpath move just beyond its nearest edge (at most `reach`
    metres, never into a building, another hard surface or a parked car), the others are removed."""
    path = os.path.join(cd, 'features.json')
    feats = json.load(open(path))
    parts = polys(hard)
    tree = STRtree(parts)
    prepare(buildings)
    cars = []
    pk = os.path.join(cd, 'parked.json')
    if os.path.exists(pk):
        cars = [Point(c[0], c[2]) for c in json.load(open(pk))['cars']]
    ctree = STRtree(cars) if cars else None
    kept, moved, gone = [], 0, 0
    for t in feats['trees']:
        pt = Point(t[0], t[2])
        inside = [j for j in tree.query(pt, predicate='within')]
        if not inside:
            kept.append(t)
            continue
        pg = parts[inside[0]]
        best = None
        for ring in [pg.exterior] + list(pg.interiors):
            q = ring.interpolate(ring.project(pt))
            d = pt.distance(q)
            if best is None or d < best[0]:
                best = (d, q)
        d, q = best
        ok = False
        if 1e-6 < d <= reach:
            k = (d + beyond) / d
            x, z = pt.x + (q.x - pt.x) * k, pt.y + (q.y - pt.y) * k
            np_ = Point(x, z)
            ok = (REGION.contains(np_) and len(tree.query(np_.buffer(0.4), predicate='intersects')) == 0
                  and not buildings.intersects(np_.buffer(0.6))
                  and (ctree is None or len(ctree.query(np_.buffer(3.0), predicate='intersects')) == 0))
        if ok:
            kept.append([round(x, 2), round(ground(x, z), 2), round(z, 2)] + list(t[3:]))
            moved += 1
        else:
            gone += 1
    feats['trees'] = kept
    json.dump(feats, open(path, 'w'))
    print('trees on roads and paths: moved', moved, '| removed', gone, '| trees', len(kept))


# ------------------------------------------------------------------------------------------- props

def street_props(nodes, ntags, road_lines, C, B, water, rng):
    """[type, x, z, yaw]: OSM furniture, traffic lights and signs at the kerbs, extra lamps along dark streets."""
    lines = [rl[0] for rl in road_lines]
    tree = STRtree(lines)
    props = []
    prepare(C); prepare(B)
    C_bd = C.boundary

    def nearest_road(x, z):
        j = tree.nearest(Point(x, z))
        return road_lines[j]

    def yaw_of(v):
        return math.degrees(math.atan2(v[0], v[1]))

    def inside_building(x, z):
        return B.contains(Point(x, z))

    def to_kerb(x, z, margin=0.5):
        """A point on the carriageway moves to the nearest kerb (+ margin)."""
        pt = Point(x, z)
        if not C.contains(pt):
            return x, z
        q = C_bd.interpolate(C_bd.project(pt))
        v = np.array([q.x - x, q.y - z]); d = np.linalg.norm(v) + 1e-9
        return q.x + v[0] / d * margin, q.y + v[1] / d * margin

    def road_dir(x, z):
        ln, h, hw, w, tg = nearest_road(x, z)
        s = ln.project(Point(x, z))
        a = np.array(ln.interpolate(max(s - 1, 0)).coords[0]); b = np.array(ln.interpolate(min(s + 1, ln.length)).coords[0])
        t = b - a; t /= np.linalg.norm(t) + 1e-9
        q = np.array(ln.interpolate(s).coords[0])
        return t, q, h, hw

    lamps = []
    for n, tg in ntags.items():
        if n not in nodes:
            continue
        x, z = to_u(*nodes[n])
        if not (X0 < x < X0 + SIZE and Z0 < z < Z0 + SIZE) or water(x, z):
            continue
        kind = None
        if tg.get('highway') == 'street_lamp':
            t, q, h, hw = road_dir(x, z)
            x, z = to_kerb(x, z)
            if inside_building(x, z):
                continue
            v = q - np.array([x, z])
            typ = 'lamp_mast' if hw in ('trunk', 'primary', 'secondary', 'tertiary') or hw.endswith('_link') else 'lamp_lantern'
            props.append((PROP[typ], x, z, yaw_of(v) if np.linalg.norm(v) > 0.3 else yaw_of(np.array([t[1], -t[0]]))))
            lamps.append((x, z))
            continue
        a = tg.get('amenity'); br = tg.get('barrier'); mm = tg.get('man_made'); adv = tg.get('advertising')
        if a == 'bench':
            kind = 'bench'
        elif a == 'waste_basket':
            kind = 'bin'
        elif br == 'bollard':
            kind = 'bollard'
        elif a == 'bicycle_parking':
            kind = 'bikestand'
        elif mm == 'street_cabinet':
            kind = 'cabinet'
        elif adv == 'column':
            kind = 'litfass'
        elif tg.get('highway') == 'bus_stop':
            kind = 'busstop'
        if kind is None:
            continue
        if inside_building(x, z):
            continue
        t, q, h, hw = road_dir(x, z)
        if kind in ('bench', 'bin', 'cabinet', 'bikestand', 'busstop', 'litfass'):
            x, z = to_kerb(x, z, 0.8)
        face = q - np.array([x, z])
        if kind == 'bikestand':
            cap = int(fnum(tg.get('capacity'), 4) or 4)
            k = int(np.clip(math.ceil(cap / 2), 1, 6))
            for j in range(k):
                o = (j - (k - 1) / 2) * 1.0
                props.append((PROP['bikestand'], x + t[0] * o, z + t[1] * o, yaw_of(t)))
            continue
        if kind == 'bench':
            yaw = yaw_of(face) if np.linalg.norm(face) > 0.3 else yaw_of(t)
            dr = fnum(tg.get('direction'))
            if dr is not None:
                yaw = dr
            props.append((PROP['bench'], x, z, yaw))
            continue
        if kind == 'busstop':
            props.append((PROP['busstop'], x, z, yaw_of(t)))
            if tg.get('shelter') == 'yes':
                nn = face / (np.linalg.norm(face) + 1e-9)
                props.append((PROP['shelter'], x - nn[0] * 1.6, z - nn[1] * 1.6, yaw_of(nn)))
            continue
        props.append((PROP[kind], x, z, yaw_of(t) if kind == 'cabinet' else rng.uniform(0, 360)))

    # traffic lights and signs at the kerb of each approach
    signals = []
    way_of_node = defaultdict(list)
    for rl in road_lines:
        w = rl[3]
        for i, n in enumerate(w['nodes']):
            way_of_node[n].append((rl, i))
    for n, tg in ntags.items():
        if n not in nodes or n not in way_of_node:
            continue
        hwn = tg.get('highway')
        cr = tg.get('crossing')
        sig = hwn == 'traffic_signals' or cr == 'traffic_signals'
        zebra = cr in ('zebra',) or tg.get('crossing_ref') == 'zebra'
        sign = hwn in ('give_way', 'stop')
        if not (sig or zebra or sign):
            continue
        c = np.array(to_u(*nodes[n]))
        for (ln, h, hw, w, wtg), i in way_of_node[n]:
            p = np.asarray(ln.coords)
            nds = [k for k in w['nodes'] if k in nodes]
            if i >= len(p):
                continue
            t, r = frame_at(p, i)
            oneway = wtg.get('oneway') in ('yes', '1', 'true')
            dirs = [1] if oneway else [1, -1]
            d = tg.get('direction') or tg.get('traffic_signals:direction')
            if d == 'forward':
                dirs = [1]
            elif d == 'backward':
                dirs = [-1]
            for sgn in dirs:
                pos = c - sgn * t * 2.0 + (r * sgn) * (h + 0.6)
                if inside_building(*pos) or water(*pos):
                    continue
                if any(np.hypot(*(pos - q)) < 2.5 for q in signals):
                    continue
                signals.append(pos)
                yaw = yaw_of(-sgn * t)          # the sign faces the approaching traffic
                if sig:
                    props.append((PROP['signal_red' if rng.random() < 0.5 else 'signal_green'], pos[0], pos[1], yaw))
                elif zebra:
                    props.append((PROP['sign_zebra'], pos[0], pos[1], yaw))
                else:
                    props.append((PROP['sign_stop' if hwn == 'stop' else 'sign_giveway'], pos[0], pos[1], yaw))

    # extra lamps where a street has none for a long stretch
    grid = defaultdict(list)
    for x, z in lamps:
        grid[(int(x // 20), int(z // 20))].append((x, z))

    def lamp_near(x, z, d=20.0):
        cx, cz = int(x // 20), int(z // 20)
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                for (a, b) in grid.get((cx + i, cz + j), ()):
                    if (a - x) ** 2 + (b - z) ** 2 < d * d:
                        return True
        return False
    added = 0
    for (ln, h, hw, w, tg) in road_lines:
        if hw not in ('primary', 'secondary', 'tertiary', 'residential', 'unclassified', 'living_street') or ln.length < 30:
            continue
        side = 1
        s = 12.0
        while s < ln.length - 8:
            q = np.array(ln.interpolate(s).coords[0])
            if not lamp_near(*q):
                a = np.array(ln.interpolate(max(s - 1, 0)).coords[0]); b = np.array(ln.interpolate(min(s + 1, ln.length)).coords[0])
                t = (b - a) / (np.linalg.norm(b - a) + 1e-9); r = np.array([t[1], -t[0]])
                pos = q + r * side * (h + 0.7)
                if not inside_building(*pos) and not water(*pos) and not C.contains(Point(*pos)):
                    typ = 'lamp_mast' if hw in ('primary', 'secondary', 'tertiary') else 'lamp_lantern'
                    props.append((PROP[typ], pos[0], pos[1], yaw_of(-r * side)))
                    grid[(int(pos[0] // 20), int(pos[1] // 20))].append(tuple(pos))
                    added += 1
                side = -side
            s += 32.0
    print('lamps added along dark streets', added)
    return props


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
