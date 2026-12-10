"""
LoD2 buildings (LVermGeo RLP CityGML) -> closed, outward-facing tile meshes for Unity.

What it fixes compared with the first export:
  * ClosureSurfaces are kept. LoD2 buildings are made of BuildingParts; where a tall part meets a lower one the
    visible wall above the lower roof is a ClosureSurface. Leaving them out left holes you could look through.
  * Faces keep the orientation of the CityGML rings (every part is an outward-oriented solid). The old export
    flipped walls towards the building centroid, which turned walls in courtyards and L-shaped houses inwards,
    where back-face culling hid them.
  * Interfaces between parts (the same polygon twice with opposite orientation) are dropped: they are always
    inside the building and only cost triangles.
  * Wall bottoms are pulled 0.6 m below the terrain (DGM1), so no wall ends above a slope.
  * Remaining open edges (T-junctions, small data gaps) are closed with cap polygons, and every building is
    checked: edges must be used equally often in both directions (a closed, consistently oriented surface).
  * Party walls (Brandwände) are found: a wall that lies on another building's wall, facing the other way.

Output per 256 m tile: tile_<i>_<j>.citymesh, version 2:
  'FPVC', int version=2, int nverts, int nsub, nsub x int index count,
  float3 pos[n], float3 nrm[n], float2 uv[n], float2 uv2[n] (building index, kind), uint32 indices per submesh.
  Submeshes: see facade_detail.materials(): facades by style and plaster colour, slate roofs, flat roofs, party walls,
  trim (cornices, soffits, balcony slabs), zinc (gutters, pipes, railings), chimneys.
  kind: 0 facade, 1 roof, 2 closure surface (facade between parts), 3 party wall, 4 cap,
  5 detail (eaves, dormers, chimneys, oriels, balconies: small solids on the building, not part of its closed hull).
Also buildings.json (index, gml id, function, roof type, height, centroid, tile, flags) and buildings_check.json.
"""
import glob, json, os, struct
from collections import Counter, defaultdict
import numpy as np
import mapbox_earcut as ec
import facade_detail as FD
from lxml import etree

G = '{http://www.opengis.net/gml}'
B = '{http://www.opengis.net/citygml/building/1.0}'
KIND_FACADE, KIND_ROOF, KIND_CLOSURE, KIND_PARTY, KIND_CAP = 0, 1, 2, 3, 4
BURY = 0.6          # m below terrain for wall bottoms
KEY = 50            # vertex welding grid: 2 cm


def ring_pts(r):
    pl = r.find('.//' + G + 'posList')
    if pl is None:
        return None
    v = np.array(pl.text.split(), float).reshape(-1, 3)
    if len(v) > 1 and np.allclose(v[0], v[-1]):
        v = v[:-1]
    # drop consecutive duplicates
    keep = [0] + [i for i in range(1, len(v)) if np.abs(v[i] - v[i - 1]).max() > 1e-4]
    v = v[keep]
    if len(v) > 1 and np.abs(v[0] - v[-1]).max() <= 1e-4:
        v = v[:-1]
    return v if len(v) >= 3 else None


def newell(ring):
    n = np.zeros(3)
    for i in range(len(ring)):
        a, b = ring[i], ring[(i + 1) % len(ring)]
        n += [(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])]
    l = np.linalg.norm(n)
    return (n / l, l / 2) if l > 1e-9 else (None, 0.0)


def basis(n):
    a = np.array([1.0, 0, 0]) if abs(n[0]) < 0.9 else np.array([0, 1.0, 0])
    u = np.cross(n, a); u /= np.linalg.norm(u)
    return u, np.cross(n, u)


def triangulate(ext, holes, n):
    """Ear clipping in the polygon's own plane. Returns (P, I) with triangles wound like the ring (CCW about n)."""
    P = np.vstack([ext] + holes)
    u, v = basis(n)
    c = P.mean(0)
    P2 = np.stack([(P - c) @ u, (P - c) @ v], 1)
    rings = np.cumsum([len(ext)] + [len(h) for h in holes]).astype(np.uint32)
    idx = ec.triangulate_float64(P2.astype(np.float64), rings)
    if len(idx) == 0:
        return None
    I = idx.reshape(-1, 3).astype(np.int64)
    # wind every triangle so that its normal agrees with the ring normal
    a, b, cc = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    flip = np.einsum('ij,j->i', np.cross(b - a, cc - a), n) < 0
    I[flip] = I[flip][:, [0, 2, 1]]
    return P, I


def triangulate_axis(ext, holes, n):
    """Ear clipping after dropping the dominant axis (robust for slightly warped rings)."""
    k = int(np.argmax(np.abs(n)))
    ax = [i for i in range(3) if i != k]
    P = np.vstack([ext] + holes)
    P2 = P[:, ax] - P[:, ax].mean(0)
    rings = np.cumsum([len(ext)] + [len(h) for h in holes]).astype(np.uint32)
    idx = ec.triangulate_float64(P2.astype(np.float64), rings)
    if len(idx) == 0:
        return None
    I = idx.reshape(-1, 3).astype(np.int64)
    a, b, cc = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    flip = np.einsum('ij,j->i', np.cross(b - a, cc - a), n) < 0
    I[flip] = I[flip][:, [0, 2, 1]]
    return P, I


def triangulate_split(ext, n):
    """A ring that runs through the same point twice is two rings glued at that point: triangulate each."""
    keys = [vkey(p) for p in ext]
    seen = {}
    for i, k in enumerate(keys):
        if k in seen:
            j = seen[k]
            a, b = ext[j:i], np.vstack([ext[i:], ext[:j]])
            parts = []
            for ring in (a, b):
                if len(ring) < 3:
                    continue
                nn, ar = newell(ring)
                if nn is None or ar < 1e-4:
                    continue
                r = triangulate_split(ring, n)
                if r is None:
                    return None
                parts.append(r)
            if not parts:
                return None
            P = np.vstack([p for p, _ in parts]); off = np.cumsum([0] + [len(p) for p, _ in parts[:-1]])
            I = np.vstack([i_ + o for (_, i_), o in zip(parts, off)])
            return P, I
        seen[k] = i
    return triangulate(ext, [], n) or triangulate_axis(ext, [], n)


def tri_area(P, I):
    return float(np.linalg.norm(np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]), axis=1).sum() / 2)


class Terrain:
    def __init__(self, dgm, x0=399000, y1=5581000):
        self.h, self.x0, self.y1 = dgm, x0, y1
        self.water = None

    def __call__(self, x, y):
        """Lowest DGM height within about 1.5 m: safe against the half-metre offset of Unity's heightmap grid and
        its bilinear interpolation on slopes."""
        c, r = int(np.floor(x - self.x0)), int(np.floor(self.y1 - y))
        q = self.h[max(r - 1, 0):r + 3, max(c - 1, 0):c + 3]
        if q.size == 0 or np.isnan(q).all():
            return np.nan
        g = float(np.nanmin(q))
        if self.water is not None:
            m, wx0, wy0, bed = self.water
            mc, mr = int(np.floor(x - wx0)), int(np.floor(y - wy0))
            # the importer also sinks every spot lower than the river's surface (about 1.5 m above the lowest point)
            if m[max(mr - 2, 0):mr + 3, max(mc - 2, 0):mc + 3].any() or g < bed + 4.0 + 2.5:
                g = min(g, bed)
        return g


def read_buildings(files, region):
    """Yield dicts: gml id, function, roof type, height, parts = [list of (surface tag, ext, holes)]."""
    RX0, RY0, RX1, RY1 = region
    for f in files:
        for ev, el in etree.iterparse(f, tag=B + 'Building'):
            parts = list(el.iter(B + 'BuildingPart')) or [el]
            out = []
            for part in parts:
                polys = []
                for tag in ('WallSurface', 'RoofSurface', 'GroundSurface', 'ClosureSurface',
                            'OuterCeilingSurface', 'OuterFloorSurface'):
                    for s in part.iter(B + tag):
                        for poly in s.iter(G + 'Polygon'):
                            e = poly.find(G + 'exterior')
                            if e is None:
                                continue
                            ext = ring_pts(e)
                            if ext is None:
                                continue
                            holes = [h for h in (ring_pts(i) for i in poly.findall(G + 'interior')) if h is not None]
                            polys.append((tag, ext, holes))
                if polys:
                    out.append(polys)
            def txt(tag):
                t = el.find('.//' + B + tag)
                return t.text if t is not None else ''
            info = {'gml': el.get('{http://www.opengis.net/gml}id', ''), 'function': txt('function'),
                    'roofType': txt('roofType'), 'height': txt('measuredHeight')}
            el.clear()
            while el.getprevious() is not None:
                del el.getparent()[0]
            if not out:
                continue
            allp = np.vstack([p[1] for ps in out for p in ps])
            cx, cy = allp[:, 0].mean(), allp[:, 1].mean()
            if not (RX0 < cx < RX1 and RY0 < cy < RY1):
                continue
            info['parts'] = out
            info['cx'], info['cy'] = cx, cy
            yield info


def vkey(p):
    return (int(round(p[0] * KEY)), int(round(p[1] * KEY)), int(round(p[2] * KEY)))


def split_tjunctions(rings, tol=0.01):
    """Insert every vertex of the building that lies on a ring edge into that edge, so neighbouring faces share
    the same edge pieces (T-junctions leave hairline cracks and break the closure check)."""
    pts = {}
    for r in rings:
        for p in r:
            pts.setdefault(vkey(p), p)
    P = np.array(list(pts.values()))
    out = []
    for r in rings:
        new = []
        for i in range(len(r)):
            a, b = r[i], r[(i + 1) % len(r)]
            new.append(a)
            ab = b - a; L2 = ab @ ab
            if L2 < 1e-8:
                continue
            t = (P - a) @ ab / L2
            m = (t > 1e-4) & (t < 1 - 1e-4)
            if not m.any():
                continue
            cand = P[m]; tc = t[m]
            d = np.linalg.norm(cand - (a + np.outer(tc, ab)), axis=1)
            on = d < tol
            for k in np.argsort(tc[on]):
                q = cand[on][k]
                if vkey(q) != vkey(new[-1]):
                    new.append(q)
        out.append(np.array(new))
    return out


def wall_strip(loop, tol=0.05):
    """If a non-planar loop runs along a top edge and back along the ground edge below it (every vertex has a partner
    straight above or below), return one vertical quad per edge of the top run, wound like the loop."""
    m = len(loop)
    if m < 4:
        return None
    nrm, _ = newell(loop)
    if nrm is not None and np.abs((loop - loop.mean(0)) @ nrm).max() < 0.3:
        return None                                      # planar: an ordinary cap
    xy = loop[:, :2]
    partner = {}
    for i in range(m):
        d = np.linalg.norm(xy - xy[i], axis=1); d[i] = 1e9
        cand = [j for j in np.where(d < tol)[0] if abs(loop[j, 2] - loop[i, 2]) > 0.3]
        if not cand:
            return None
        partner[i] = cand[0]
    quads = []
    for i in range(m):
        j = (i + 1) % m
        if partner[i] == j:
            continue                                     # a vertical seam
        a, b = i, j
        if loop[a, 2] < loop[partner[a], 2]:
            continue                                     # walk the top run only
        pa, pb = partner[a], partner[b]
        q = np.array([loop[a], loop[b], loop[pb], loop[pa]])
        if newell(q)[0] is not None:
            quads.append(q)
    return quads or None


def directed_edges(rings):
    d = Counter()
    for r in rings:
        for i in range(len(r)):
            a, b = vkey(r[i]), vkey(r[(i + 1) % len(r)])
            if a != b:
                d[(a, b)] += 1
    return d


def unmatched(d):
    """Directed edges a->b used more often than b->a (each excess use once)."""
    out = []
    for (a, b), c in d.items():
        k = c - d.get((b, a), 0)
        out += [(a, b)] * max(k, 0)
    return out


def cap_loops(excess, pts):
    """Chain reversed excess edges into closed loops (the cap must run against the open boundary)."""
    nxt = defaultdict(list)
    for a, b in excess:
        nxt[b].append(a)           # reversed: b -> a
    loops = []
    used = 0
    while True:
        start = next((k for k, v in nxt.items() if v), None)
        if start is None:
            break
        loop = [start]; cur = start
        for _ in range(500):
            if not nxt[cur]:
                break
            n = nxt[cur].pop()
            if n == start:
                loops.append(loop); break
            loop.append(n); cur = n
        used += 1
        if used > 2000:
            break
    return [np.array([pts[k] for k in l]) for l in loops if len(l) >= 3]


def export(files, region, dgm, U, out, wall_colours=8, tile=256, size=2048, seed=11, log=print, osm_path=None,
           features_path=None, detail=True):
    RX0, RY0, RX1, RY1 = region
    terrain = Terrain(dgm)
    # the Unity importer carves the mapped rivers (water_mask.png) 3.5 m under the water surface: walls standing in
    # the river (quays, bridge piers) must reach down into that bed as well
    mp = os.path.join(out, 'water_mask.png')
    if os.path.exists(mp):
        from PIL import Image
        m = np.array(Image.open(mp).convert('L'))[::-1] > 127          # row 0 = south
        terrain.water = (m, region[0], region[1], float(np.nanmin(dgm)) - 4.0)
    rng = np.random.default_rng(seed)
    tiles = {}
    meta = []
    check = Counter()
    open_buildings = []
    bad_faces = []

    # pass 1: read everything (needed for party-wall detection across buildings)
    blds = list(read_buildings(files, region))
    log('buildings read', len(blds))
    # footprints (ground surfaces) for matching OpenStreetMap, then a facade style and colour per building
    from shapely.geometry import Polygon as _Poly, MultiPoint as _MP
    from shapely.ops import unary_union as _union
    for b in blds:
        gs = [ext for ps in b['parts'] for tag, ext, holes in ps if tag == 'GroundSurface']
        polys = []
        for ext in gs:
            try:
                pg = _Poly(ext[:, :2])
                polys.append(pg if pg.is_valid else pg.buffer(0))
            except Exception:
                pass
        fp = _union(polys) if polys else None
        if fp is None or fp.is_empty:
            fp = _MP([tuple(p[:2]) for ps in b['parts'] for _, ext, _ in ps for p in ext]).convex_hull
        b['footprint'] = fp
    FD.assign_styles(blds, osm_path, U.ox, U.oy, log=log)
    street = FD.street_index(features_path, U.ox, U.oy) if features_path else None

    for bi, b in enumerate(blds):
        polys = []    # (kind, ext, holes)
        ground_rings = []
        part_ground = []
        for ps in b['parts']:
            gz = [p[1][:, 2].min() for p in ps if p[0] == 'GroundSurface']
            g0 = min(gz) if gz else min(p[1][:, 2].min() for p in ps)
            part_ground.append(g0)
            for tag, ext, holes in ps:
                polys.append((tag, ext, holes, g0))

        # weld vertices closer than 3 cm (the data has 1-2 cm mismatches between parts)
        reps = {}
        def snap(r):
            out = []
            for p in r:
                k = tuple(int(round(v / 0.03)) for v in p)
                hit = None
                for dx in (-1, 0, 1):
                    for dy in (-1, 0, 1):
                        for dz in (-1, 0, 1):
                            q = reps.get((k[0] + dx, k[1] + dy, k[2] + dz))
                            if q is not None and np.abs(q - p).max() < 0.03:
                                hit = q; break
                        if hit is not None: break
                    if hit is not None: break
                if hit is None:
                    reps[k] = p; hit = p
                out.append(hit)
            out = np.array(out)
            keep = [i for i in range(len(out)) if np.abs(out[i] - out[i - 1]).max() > 1e-6]
            return out[keep] if len(keep) >= 3 else None
        snapped = []
        for tag, ext, holes, g0 in polys:
            e2 = snap(ext)
            if e2 is None:
                continue
            snapped.append((tag, e2, [h2 for h2 in (snap(h) for h in holes) if h2 is not None], g0))
        polys = snapped
        # every vertex of a ground surface is a wall bottom, also on stepped ground on a slope
        ground_keys = {vkey(p) for tag, ext, holes, g0 in polys if tag == 'GroundSurface' for p in ext}

        def lower(r, g0):
            r = r.copy()
            bottom = np.array([p[2] <= g0 + 0.05 or vkey(p) in ground_keys for p in r])
            for i in np.nonzero(bottom)[0]:
                t = terrain(r[i, 0], r[i, 1])
                if not np.isnan(t):
                    r[i, 2] = min(r[i, 2], t - BURY)
            return r

        # the same polygon twice with opposite orientation is an interface between parts (never visible): drop
        # both; the same polygon twice with the same orientation is a duplicate: keep one
        def poly_sig(ext):
            return frozenset(vkey(p) for p in ext)
        groups = defaultdict(list)
        for k, (tag, ext, holes, g0) in enumerate(polys):
            if tag != 'GroundSurface' and not holes:
                groups[poly_sig(ext)].append(k)
        drop = set()
        for ks in groups.values():
            if len(ks) < 2:
                continue
            ns = [newell(polys[k][1])[0] for k in ks]
            pos_, neg = [], []
            ref = next((n for n in ns if n is not None), None)
            if ref is None:
                continue
            for k, n in zip(ks, ns):
                (pos_ if n is not None and n @ ref > 0 else neg).append(k)
            m = min(len(pos_), len(neg))
            drop.update(pos_[:m] + neg[:m])
            check['interface_faces_dropped'] += 2 * m
            rest = pos_[m:] + neg[m:]
            drop.update(rest[1:])
            check['duplicate_faces_dropped'] += max(len(rest) - 1, 0)
        lowered = []
        for tag, ext, holes, g0 in polys:
            lowered.append((tag, lower(ext, g0), [lower(h, g0) for h in holes]))
        b['base_z'] = min(part_ground)

        # split T-junctions (all rings of the building at once)
        flat = []
        for tag, ext, holes in lowered:
            flat += [ext] + holes
        flat = split_tjunctions(flat)
        it = iter(flat)
        lowered = [(tag, next(it), [next(it) for _ in holes]) for tag, ext, holes in lowered]

        rings_all = []
        faces = []
        for k, (tag, ext, holes) in enumerate(lowered):
            if k in drop:
                continue
            rings_all += [ext] + holes
            if tag == 'GroundSurface':
                continue
            faces.append((tag, ext, holes))

        # caps for anything still open
        d = directed_edges(rings_all)
        exc = unmatched(d)
        caps = []
        if exc:
            pts = {}
            for r in rings_all:
                for p in r:
                    pts[vkey(p)] = p
            for loop in cap_loops(exc, pts):
                n, area = newell(loop)
                if n is None or area >= 2000:
                    continue
                walls = wall_strip(loop)
                if walls:
                    # a missing run of walls: the open boundary is the roof edge above the ground edge
                    caps += [('Cap', q, []) for q in walls]
                    check['walls_rebuilt'] += len(walls)
                else:
                    caps.append(('Cap', loop, []))
            check['caps'] += len(caps)
            d2 = directed_edges(rings_all + [c[1] for c in caps])
            rest = unmatched(d2)
            if rest:
                # last resort: a plate with nothing under it (a canopy, an overhang). Give the faces on the open
                # boundary a back side, so the plate is closed from below as well.
                rs = set(rest)
                for tag, ext, holes in list(faces):
                    if any((vkey(ext[i]), vkey(ext[(i + 1) % len(ext)])) in rs for i in range(len(ext))):
                        caps.append(('Under', ext[::-1].copy(), [h[::-1].copy() for h in holes]))
                        check['backsides'] += 1
                d2 = directed_edges(rings_all + [c[1] for c in caps] + [h for c in caps for h in c[2]])
                rest = unmatched(d2)
            if rest:
                open_buildings.append({'index': bi, 'gml': b['gml'], 'open_edges': len(rest)})
        faces += caps
        b['faces'] = faces

    # party walls: a wall on another building's wall, facing the other way
    planes = defaultdict(list)
    for bi, b in enumerate(blds):
        for fi, (tag, ext, holes) in enumerate(b['faces']):
            if tag not in ('WallSurface', 'ClosureSurface'):
                continue
            n, area = newell(ext)
            if n is None or abs(n[2]) > 0.3 or area < 2:
                continue
            ang = int(round(np.degrees(np.arctan2(n[1], n[0])) / 4)) % 90
            planes[ang].append((bi, fi, n, float(n @ ext[0]), ext))
    party = set()
    for ang, items in planes.items():
        opp = planes.get((ang + 45) % 90, [])
        for bi, fi, n, dist, ext in items:
            for bj, fj, n2, dist2, ext2 in opp:
                if bj == bi or n @ n2 > -0.995 or abs(dist + dist2) > 0.25:
                    continue
                # overlap along the wall and in height
                hdir = np.array([-n[1], n[0], 0.0])
                a0, a1 = sorted([(ext @ hdir).min(), (ext @ hdir).max()])
                b0, b1 = sorted([(ext2 @ hdir).min(), (ext2 @ hdir).max()])
                ov = min(a1, b1) - max(a0, b0)
                if ov < 0.6 * (a1 - a0) or ov < 1.0:
                    continue
                z0 = max(ext[:, 2].min(), ext2[:, 2].min()); z1 = min(ext[:, 2].max(), ext2[:, 2].max())
                if z1 - z0 < 1.0:
                    continue
                party.add((bi, fi))
                break
    check['party_walls'] = len(party)

    # meshes
    party_of = defaultdict(set)
    for (bi_, fi_) in party:
        party_of[bi_].add(fi_)
    ctx = {'terrain': terrain, 'roof_uv': FD.roof_uv(region, size), 'ox': U.ox, 'oy': U.oy, 'street': street,
           'dormers': True, 'region': region, 'size': size}

    def emit(tm, sub, P, I, n, uv, bi, kind):
        L = U(P)
        nu = np.array([n[0], n[2], n[1]])
        # CityGML is right-handed (x east, y north, z up); Unity is left-handed (x east, y up, z north).
        # Swapping y and z mirrors, so a triangle that is CCW about n in CityGML is CW about nu in Unity,
        # which is exactly Unity's front face (clockwise). Check it instead of trusting it:
        a, bb, c = L[I[:, 0]], L[I[:, 1]], L[I[:, 2]]
        front = np.einsum('ij,j->i', np.cross(bb - a, c - a), nu)
        I = I.copy()
        I[front < 0] = I[front < 0][:, [0, 2, 1]]
        tm.add(sub, L, I, nu, uv, bi, kind)
        return len(I)

    attach_tris = 0
    for bi, b in enumerate(blds):
        cx, cy = b['cx'], b['cy']
        ti, tj = int((cx - RX0) // tile), int((cy - RY0) // tile)
        tm = tiles.setdefault((ti, tj), TileMesh(FD.N_SUBS))
        colour = b['facade_sub']
        base_z = b['base_z']
        tris = 0
        for fi, (tag, ext, holes) in enumerate(b['faces']):
            n, area = newell(ext)
            if n is None:
                check['degenerate'] += 1
                continue
            r = triangulate(ext, holes, n)
            hole_area = sum(newell(h)[1] for h in holes)
            want = area - hole_area

            def bad(r):
                return r is None or (want > 0.05 and abs(tri_area(*r) - want) > 0.03 * want + 0.05)
            if bad(r):
                # earcut trips over rings that touch themselves or are slightly warped: retry in the plane of the
                # dominant axis, then split the ring at the vertex where it touches itself
                r2 = triangulate_axis(ext, holes, n)
                if not bad(r2):
                    r = r2; check['triangulation_retried'] += 1
                else:
                    r3 = triangulate_split(ext, n) if not holes else None
                    if bad(r3) and len(ext) == 4 and not holes:
                        # a warped quad: take the diagonal that folds least
                        best = None
                        for I4 in ([[0, 1, 2], [0, 2, 3]], [[1, 2, 3], [1, 3, 0]]):
                            I4 = np.array(I4)
                            rr = (ext.copy(), I4)
                            if best is None or tri_area(*rr) < tri_area(*best):
                                best = rr
                        a_, b_, c_ = best[0][best[1][:, 0]], best[0][best[1][:, 1]], best[0][best[1][:, 2]]
                        fl = np.einsum('ij,j->i', np.cross(b_ - a_, c_ - a_), n) < 0
                        best[1][fl] = best[1][fl][:, [0, 2, 1]]
                        r3 = best
                    if not bad(r3):
                        r = r3; check['triangulation_retried'] += 1
                    elif r is None:
                        r = r2 or r3
            if r is None:
                check['triangulation_failed'] += 1; bad_faces.append(bi)
                if os.environ.get('DBG_FACES'):
                    log('FAIL', bi, tag, round(area, 2), len(ext), len(holes), np.round(n, 3).tolist(), np.round(ext - ext.mean(0), 2).tolist())
                continue
            if bad(r):
                check['triangulation_area_mismatch'] += 1; bad_faces.append(bi)
                if os.environ.get('DBG_FACES'):
                    log('BAD', bi, tag, round(area, 2), round(tri_area(*r), 2), len(ext), len(holes), np.round(n, 3).tolist(),
                        np.round(ext - ext.mean(0), 2).tolist())
            P, I = r
            L = U(P)
            nu = np.array([n[0], n[2], n[1]])
            if tag == 'RoofSurface' or (tag == 'Cap' and nu[1] > 0.5):
                kind, sub = KIND_ROOF, (FD.SUB_FLAT if nu[1] > 0.97 else FD.SUB_ROOF)
                uv = np.stack([(P[:, 0] - RX0) / size, (P[:, 1] - RY0) / size], 1)
            else:
                if (bi, fi) in party:
                    kind, sub = KIND_PARTY, FD.SUB_PARTY
                else:
                    kind = {'ClosureSurface': KIND_CLOSURE, 'Cap': KIND_CAP, 'Under': KIND_CAP}.get(tag, KIND_FACADE)
                    sub = colour
                h = np.array([nu[2], 0.0, -nu[0]]); hl = np.linalg.norm(h)
                h = h / hl if hl > 1e-6 else np.array([1.0, 0, 0])
                u = L @ h
                if kind != KIND_PARTY:
                    # whole window bays per wall, none on a narrow one (facade_detail.wall_fit)
                    fa, fb, _, _ = FD.wall_fit(float(u.min()), float(u.max()), FD.STYLE_GEOM[b['style']], b['gml'] + str(fi))
                    u = fa * u + fb
                uv = np.stack([u, P[:, 2] - base_z], 1)
            tris += emit(tm, sub, P, I, n, uv, bi, kind)
        # details: eaves, gutters, chimneys, dormers, oriels, balconies (separate small solids, kind 5)
        if detail:
            try:
                items = FD.details(b, b['faces'], party_of[bi], ctx)
            except Exception as ex:   # a detail must never cost the building
                check['detail_errors'] += 1
                items = []
            for sub, P, I, n, uv in items:
                k = emit(tm, sub, P, I, n, uv, bi, FD.KIND_ATTACH)
                tris += k; attach_tris += k
        meta.append({'index': bi, 'gml': b['gml'], 'function': b['function'], 'roofType': b['roofType'],
                     'style': b['style'], 'name': b.get('osm_name', ''),
                     'height': b['height'], 'x': round(cx - U.ox, 2), 'z': round(cy - U.oy, 2),
                     'base': round(base_z - U.oz, 2), 'tile': [ti, tj], 'tris': tris})

    tile_info = []
    for (i, j), tm in sorted(tiles.items()):
        v, t = tm.write(os.path.join(out, f'tile_{i}_{j}.citymesh'))
        tile_info.append({'i': i, 'j': j, 'verts': v, 'tris': t})
    json.dump(meta, open(os.path.join(out, 'buildings.json'), 'w'))
    check['buildings'] = len(blds)
    check['detail_tris'] = attach_tris
    log('details', dict(FD.STATS))
    check['buildings_open'] = len(open_buildings)
    check['bad_face_buildings'] = sorted(set(bad_faces))
    json.dump({'summary': dict(check), 'open': open_buildings}, open(os.path.join(out, 'buildings_check.json'), 'w'), indent=1)
    log('buildings', dict(check))
    return tile_info


class TileMesh:
    def __init__(self, nsub):
        self.pos, self.nrm, self.uv, self.uv2 = [], [], [], []
        self.sub = [[] for _ in range(nsub)]
        self.count = 0

    def add(self, sub, P, I, n, uv, bid, kind):
        base = self.count
        self.pos.append(P); self.nrm.append(np.repeat([n], len(P), 0)); self.uv.append(uv)
        self.uv2.append(np.tile([float(bid), float(kind)], (len(P), 1)))
        self.sub[sub].append(I + base)
        self.count += len(P)

    def write(self, path):
        pos = np.vstack(self.pos).astype('<f4'); nrm = np.vstack(self.nrm).astype('<f4')
        uv = np.vstack(self.uv).astype('<f4'); uv2 = np.vstack(self.uv2).astype('<f4')
        subs = [np.vstack(s).astype('<u4').ravel() if s else np.zeros(0, '<u4') for s in self.sub]
        with open(path, 'wb') as f:
            f.write(b'FPVC'); f.write(struct.pack('<iii', 2, len(pos), len(subs)))
            for s in subs:
                f.write(struct.pack('<i', len(s)))
            f.write(pos.tobytes()); f.write(nrm.tobytes()); f.write(uv.tobytes()); f.write(uv2.tobytes())
            for s in subs:
                f.write(s.tobytes())
        return len(pos), sum(len(s) for s in subs) // 3
