"""
Facade styles and building details for the LoD2 export (buildings.py).

Styles: every building gets one of the facade styles of FacadeGen.cs, chosen from OpenStreetMap (churches, the palace,
castles and fortifications, construction year, building type) and otherwise from the district: the Altstadt is mostly
old-town and baroque houses, the Südliche Vorstadt Gründerzeit, flat-roofed and tall blocks are post-war.
Each style has a few plaster colours typical for Koblenz; style x colour is one facade material (submesh).

Details (face kind 5, "attachment": separate small solids that the closure check skips):
  * eaves: pitched roofs reach 0.3-0.5 m beyond the walls (roof plate, fascia, soffit), with a gutter and a downpipe
  * cornices under eaves (Gründerzeit, baroque, palace) and along the top of flat-roofed walls
  * chimneys with a cover plate on pitched residential roofs
  * shed dormers with a window (the front maps a window of the facade texture) and slate cheeks
  * oriels (Erker) on Gründerzeit street facades, balconies on post-war facades, both at the window bays of the
    texture so they line up with the painted windows
All geometry is in CityGML coordinates (x east, y north, z up); buildings.py converts and winds it for Unity.
"""
import json, math, os
import numpy as np
from shapely.geometry import Polygon, LineString, Point, box as sbox
from shapely.strtree import STRtree
from shapely.ops import unary_union
from shapely.validation import make_valid

KIND_ATTACH = 5
from collections import Counter
STATS = Counter()     # triangles per detail type (printed by buildings.export)


def _counted(f):
    def g(out, *a, **k):
        n0 = sum(len(it[2]) for it in out.items)
        r = f(out, *a, **k)
        STATS[f.__name__] += sum(len(it[2]) for it in out.items) - n0
        return r
    g.__name__ = f.__name__
    return g

# window layout of the facade textures, metres (must match FacadeGen.Styles; a Unity test compares them via city.json)
STYLE_GEOM = {
    'Altstadt':     dict(bays=3, groundH=4.0, floorH=3.2, winW=1.05, winH=1.55, shutters=True),
    'Gruenderzeit': dict(bays=3, groundH=4.4, floorH=3.7, winW=1.15, winH=2.0, shutters=False),
    'Nachkrieg':    dict(bays=2, groundH=3.6, floorH=3.0, winW=2.2, winH=1.45, shutters=False),
    'Barock':       dict(bays=4, groundH=4.2, floorH=3.4, winW=0.95, winH=1.7, shutters=True),
    'Schloss':      dict(bays=3, groundH=4.6, floorH=4.4, winW=1.3, winH=2.6, shutters=False),
    'Kirche':       dict(bays=2, groundH=3.0, floorH=9.0, winW=1.5, winH=6.0, shutters=False),
    'Bruchstein':   dict(bays=2, groundH=3.5, floorH=3.6, winW=0.8, winH=1.2, shutters=False),
    'Moderne':      dict(bays=2, groundH=4.2, floorH=3.1, winW=3.4, winH=1.35, shutters=False),
}
TEX_W = 8.0   # metres per texture repeat along the wall (FacadeGen.WidthM)

# plaster colours (sRGB tint of the near-white texture), typical for the Koblenz old town and its districts
PALETTE = {
    'Altstadt':     [(0.93, 0.76, 0.66), (0.94, 0.84, 0.60), (0.90, 0.87, 0.80)],
    'Gruenderzeit': [(0.87, 0.81, 0.69), (0.83, 0.83, 0.81), (0.91, 0.79, 0.57)],
    'Nachkrieg':    [(0.88, 0.86, 0.80), (0.81, 0.81, 0.79), (0.89, 0.85, 0.75), (0.87, 0.80, 0.69), (0.80, 0.84, 0.81)],
    'Barock':       [(0.93, 0.81, 0.57), (0.91, 0.73, 0.67), (0.96, 0.94, 0.89)],
    'Kirche':       [(0.91, 0.86, 0.75), (0.85, 0.81, 0.69)],
    'Schloss':      [(0.96, 0.93, 0.85)],
    'Bruchstein':   [(1.0, 1.0, 1.0)],
    'Moderne':      [(0.84, 0.84, 0.83), (0.90, 0.86, 0.78), (0.78, 0.76, 0.72)],
}
ORDER = ['Altstadt', 'Gruenderzeit', 'Nachkrieg', 'Barock', 'Kirche', 'Schloss', 'Bruchstein', 'Moderne']
FACADE_SUBS = [(s, c) for s in ORDER for c in range(len(PALETTE[s]))]
SUB_OF = {k: i for i, k in enumerate(FACADE_SUBS)}
N_FACADE = len(FACADE_SUBS)
SUB_ROOF, SUB_FLAT, SUB_PARTY, SUB_TRIM, SUB_METAL, SUB_CHIMNEY = range(N_FACADE, N_FACADE + 6)
N_SUBS = N_FACADE + 6


def materials():
    """The submesh materials, in order, for city.json (read by CityImporter)."""
    m = [{'name': f'Fassade_{s}_{c}', 'kind': 'facade', 'style': s, 'tint': list(PALETTE[s][c])} for s, c in FACADE_SUBS]
    m += [{'name': 'Dach_Schiefer', 'kind': 'roof'}, {'name': 'Dach_Flach', 'kind': 'roof_flat'},
          {'name': 'Brandwand', 'kind': 'party'}, {'name': 'Gesims', 'kind': 'trim'},
          {'name': 'Zink', 'kind': 'metal'}, {'name': 'Schornstein', 'kind': 'chimney'}]
    return m


def style_table():
    """The window layout per style, for city.json (a Unity test checks it against FacadeGen.Styles)."""
    return [dict(name=k, **{kk: v for kk, v in g.items() if kk != 'shutters'}) for k, g in STYLE_GEOM.items()]


def hsh(*a):
    h = 2166136261
    for v in a:
        for ch in str(v):
            h = ((h ^ ord(ch)) * 16777619) & 0xffffffff
    return h / 0xffffffff


# --------------------------------------------------------------------------------------------- styles

def _osm_polys(osm_path):
    """OSM buildings as (shapely polygon in EPSG:25832, tags), ways and multipolygon relations."""
    from pyproj import Transformer
    d = json.load(open(osm_path))
    t = Transformer.from_crs(4326, 25832, always_xy=True)
    nodes = {e['id']: t.transform(e['lon'], e['lat']) for e in d['elements'] if e['type'] == 'node' and 'lon' in e}
    ways = {e['id']: e for e in d['elements'] if e['type'] == 'way'}
    out = []

    def ring(w):
        pts = [nodes[n] for n in w.get('nodes', []) if n in nodes]
        return pts if len(pts) >= 4 else None
    for e in d['elements']:
        tg = e.get('tags', {})
        if not ('building' in tg or tg.get('historic') in ('castle', 'fort', 'city_gate', 'tower', 'church')):
            continue
        try:
            if e['type'] == 'way':
                r = ring(e)
                if r:
                    out.append((make_valid(Polygon(r)), tg))
            elif e['type'] == 'relation':
                rs = [ring(ways[m['ref']]) for m in e.get('members', []) if m.get('type') == 'way'
                      and m.get('role') == 'outer' and m['ref'] in ways]
                ps = [make_valid(Polygon(r)) for r in rs if r]
                if ps:
                    out.append((unary_union(ps), tg))
        except Exception:
            pass
    return out


CHURCH_WORDS = ('kirche', 'kapelle', 'basilika', 'kastor', 'florin', 'liebfrauen', 'jakobus')
RUBBLE_NAMES = ('alte burg', 'deutschherren', 'altlöhrtor', 'teicherturm', 'wetterturm', 'heribertsturm',
                'johannisturm', 'rheinburg', 'pegelhaus')
PALACE_NAMES = ('kurfürstliches schloss', 'dikasterial')
# names that only borrow a church's name (Grundschule St. Kastor, Pfarrheim ...) are not churches
NOT_CHURCH_WORDS = ('schule', 'kita', 'kindergarten', 'gymnasium', 'heim', 'haus', 'zentrum', 'büro')


def style_from_tags(tg):
    name = (tg.get('name') or '').lower()
    b = tg.get('building', '')
    hist = tg.get('historic', '')
    if b in ('church', 'chapel', 'cathedral') or tg.get('amenity') == 'place_of_worship' or hist == 'church' or \
            (any(w in name for w in CHURCH_WORDS) and not any(w in name for w in NOT_CHURCH_WORDS)):
        return 'Kirche'
    if any(w in name for w in PALACE_NAMES):
        return 'Schloss'
    if any(w in name for w in RUBBLE_NAMES) or hist in ('castle', 'fort', 'city_gate', 'tower') or b in ('castle', 'bunker'):
        return 'Bruchstein'
    sd = tg.get('start_date', '')
    yr = None
    for tok in sd.replace('~', ' ').replace('.', ' ').replace('-', ' ').split():
        if tok[:4].isdigit():
            yr = int(tok[:4]); break
    if yr:
        if yr < 1650:
            return 'Altstadt'
        if yr < 1800:
            return 'Barock'
        if yr < 1918:
            return 'Gruenderzeit'
        if yr >= 1945:
            return 'Nachkrieg'
    if b in ('garage', 'garages', 'roof', 'industrial', 'retail', 'commercial', 'office', 'warehouse', 'hospital',
             'school', 'university', 'parking', 'service', 'transformer_tower', 'kiosk'):
        return 'Nachkrieg'
    return None


def district_style(x, y, h, bi, ox, oy):
    """Style by district (Unity coordinates of the centroid), for buildings OSM says nothing about."""
    ux, uz = x - ox, y - oy
    r = hsh('st', bi)
    if -980 < ux < -80 and -650 < uz < -150:            # Altstadt between Mosel, Rhine and the old ring
        return 'Altstadt' if r < 0.48 else ('Barock' if r < 0.70 else ('Gruenderzeit' if r < 0.84 else 'Nachkrieg'))
    if 150 < ux < 700 and -900 < uz < -150:              # Ehrenbreitstein valley town
        return 'Altstadt' if r < 0.5 else ('Barock' if r < 0.72 else ('Gruenderzeit' if r < 0.85 else 'Nachkrieg'))
    if uz < -650 and ux < 0:                             # Südliche Vorstadt, around the palace
        return 'Gruenderzeit' if r < 0.62 else ('Nachkrieg' if r < 0.88 else 'Barock')
    if uz > 0 and ux < -100:                             # Lützel / Neuendorf
        return 'Nachkrieg' if r < 0.55 else ('Gruenderzeit' if r < 0.85 else 'Altstadt')
    return 'Gruenderzeit' if r < 0.45 else ('Nachkrieg' if r < 0.85 else 'Altstadt')


def assign_styles(blds, osm_path, ox, oy, log=print):
    """b['style'], b['colour'] (palette index) and b['facade_sub'] for every building."""
    osm = _osm_polys(osm_path) if osm_path and os.path.exists(osm_path) else []
    tree = STRtree([p for p, _ in osm]) if osm else None
    counts = {}
    for bi, b in enumerate(blds):
        fp = b.get('footprint')
        style = None
        if tree is not None and fp is not None and not fp.is_empty:
            best, share = None, 0.0
            for j in tree.query(fp):
                p, tg = osm[j]
                try:
                    a = fp.intersection(p).area
                except Exception:
                    continue
                s = a / max(min(fp.area, p.area), 1e-6)
                if s > share:
                    best, share = tg, s
            if best is not None and share > 0.3:
                style = style_from_tags(best)
                b['osm_name'] = best.get('name', '')
        try:
            h = float(b.get('height') or 0)
        except ValueError:
            h = 0.0
        flat = b.get('roofType') == '1000'
        if style is None:
            if h > 21 or (flat and h > 13):
                style = 'Moderne'          # big flat-roofed blocks of the 1950s-70s: window bands
            elif flat and h > 7:
                style = 'Nachkrieg'
            else:
                style = district_style(b['cx'], b['cy'], h, bi, ox, oy)
        # an old-town style on a big flat-roofed block looks wrong: those were rebuilt after the war
        if style in ('Altstadt', 'Barock') and flat and h > 9:
            style = 'Nachkrieg'
        name = (b.get('osm_name') or '').lower()
        colour = 1 if (style == 'Kirche' and 'kastor' in name) else int(hsh('col', bi) * len(PALETTE[style])) % len(PALETTE[style])
        if style == 'Kirche' and 'kastor' not in name:
            colour = 0
        b['style'], b['colour'] = style, colour
        b['facade_sub'] = SUB_OF[(style, colour)]
        counts[style] = counts.get(style, 0) + 1
    log('styles', counts)


# --------------------------------------------------------------------------------------------- geometry pieces

class Pieces:
    """Collects (sub, P, I, n, uv) in CityGML coordinates."""

    def __init__(self):
        self.items = []

    def poly(self, sub, pts, n, uv):
        pts = np.asarray(pts, float)
        k = len(pts)
        I = np.array([[0, i, i + 1] for i in range(1, k - 1)], np.int64)
        self.items.append((sub, pts, I, np.asarray(n, float) / np.linalg.norm(n), np.asarray(uv, float)))

    def quad(self, sub, a, b, c, d, n, uv=None):
        P = np.array([a, b, c, d], float)
        self.poly(sub, P, n, uv if uv is not None else metric_uv(P, n))

    def box(self, sub, o, ex, ey, ez, skip=(), uvf=None):
        """A box from corner o spanned by ex, ey, ez (orthogonal). skip: faces to leave out ('-z', '+x', ...)."""
        o = np.asarray(o, float); ex = np.asarray(ex, float); ey = np.asarray(ey, float); ez = np.asarray(ez, float)
        faces = {
            '-x': (o, o + ey, o + ey + ez, o + ez, -ex), '+x': (o + ex, o + ex + ez, o + ex + ey + ez, o + ex + ey, ex),
            '-y': (o, o + ez, o + ex + ez, o + ex, -ey), '+y': (o + ey, o + ex + ey, o + ex + ey + ez, o + ey + ez, ey),
            '-z': (o, o + ex, o + ex + ey, o + ey, -ez), '+z': (o + ez, o + ey + ez, o + ex + ey + ez, o + ex + ez, ez),
        }
        for k, (a, b, c, d, n) in faces.items():
            if k in skip:
                continue
            P = np.array([a, b, c, d])
            self.poly(sub, P, n, uvf(P, n) if uvf else metric_uv(P, n))


def metric_uv(P, n):
    """Planar mapping in metres: horizontal along the face and up for walls, x/y for horizontal faces."""
    n = np.asarray(n, float) / np.linalg.norm(n)
    if abs(n[2]) > 0.7:
        return P[:, :2].copy()
    h = np.array([n[1], -n[0], 0.0]); h /= np.linalg.norm(h)
    return np.stack([P @ h, P[:, 2]], 1)


def roof_uv(region, size):
    rx0, ry0 = region[0], region[1]
    return lambda P: np.stack([(P[:, 0] - rx0) / size, (P[:, 1] - ry0) / size], 1)


def facade_u(P, w, ox, oy):
    """Metres along the wall, growing the way the facade texture's u does (see wall_fit for the texture's own u)."""
    return (P[..., 0] - ox) * w[1] - (P[..., 1] - oy) * w[0]


def pier_width(g):
    """Width of the plain plaster between two openings of a style's texture, on every floor (FacadeGen.cs)."""
    bay = TEX_W / g['bays']
    side = 0.04 + 0.46 * g['winW'] if g['shutters'] else 0.22      # hinged shutter, or surround and lintel
    upper = bay - g['winW'] - 2 * side
    shop = bay * 0.24 - 0.16                                       # shop windows take 76 % of a bay, plus frames
    return max(0.2, min(upper, shop) - 0.1)


def wall_fit(umin, umax, g, key):
    """
    How one wall takes the facade texture: texture u = a * (metres along the wall) + b. Returns (a, b, n, k).

    A wall gets a whole number n of window bays, stretched or squeezed to its width (at most by a factor of
    1.41, a single bay down to 0.6), so no window is cut at a house corner. It starts with bay k of the texture,
    chosen so that a wall with few bays still has the door. A wall narrower than 0.6 bays gets no opening at
    all (n = 0): it is mapped onto the plaster between two bays.
    """
    bay = TEX_W / g['bays']
    w = max(umax - umin, 1e-3)
    r = w / bay
    if r < 0.6:
        # squeezed onto the plaster, but by no more than a factor of 3: beyond that the plaster's grain smears
        a = max(min(w, pier_width(g)) / w, 1 / 3)
        return a, -a * (umin + umax) / 2, 0, 0
    n = max(1, int(math.floor(r)))
    if r / n > (n + 1) / r:                                        # nearer to n + 1 bays on a log scale
        n += 1
    bays, door = g['bays'], g['bays'] // 2
    if n >= bays:
        k = int(hsh(key, 'bay') * bays) % bays
    elif n == 1:
        k = door if hsh(key, 'door') < 0.45 else (door + 1 + int(hsh(key, 'bay') * (bays - 1))) % bays
    else:
        k = door - int(hsh(key, 'bay') * n) % n                    # the door is one of the n bays
    a = n * bay / w
    return a, k * bay - a * umin, n, k


def wall_bays(u, g, key, margin):
    """
    The window bays of a wall as wall_fit lays them out: [(centre in metres along the wall, centre in texture u)]
    for the bays whose centre is at least `margin` from the wall's ends, and the wall's stretch (metres of wall
    per metre of texture).
    """
    umin, umax = float(u.min()), float(u.max())
    a, b, n, k = wall_fit(umin, umax, g, key)
    bay = TEX_W / g['bays']
    out = []
    for j in range(n):
        ut = (k + j + 0.5) * bay
        c = (ut - b) / a
        if umin + margin < c < umax - margin:
            out.append((c, ut))
    return out, 1.0 / a


# --------------------------------------------------------------------------------------------- details

def details(b, faces, party_idx, ctx):
    """Attachment pieces of one building. faces: [(tag, ext, holes)], party_idx: indices of party walls."""
    from buildings import newell, vkey
    out = Pieces()
    style = b['style']; g = STYLE_GEOM[style]
    fsub = b['facade_sub']
    base_z = b['base_z']
    rng_key = b['gml']
    terrain = ctx['terrain']
    ruv = ctx['roof_uv']
    ox, oy = ctx['ox'], ctx['oy']
    house = style in ('Altstadt', 'Gruenderzeit', 'Barock', 'Schloss')

    info = []
    wall_edges = {}
    for fi, (tag, ext, holes) in enumerate(faces):
        n, area = newell(ext)
        info.append((n, area))
        if n is None:
            continue
        if tag in ('WallSurface', 'ClosureSurface') and abs(n[2]) < 0.08 and fi not in party_idx:
            for i in range(len(ext)):
                wall_edges[(vkey(ext[i]), vkey(ext[(i + 1) % len(ext)]))] = fi

    # every roof's edges, and how high each wall reaches (a flat roof gets no parapet where it meets another roof
    # of the house or a wall that rises above it)
    roof_edges = set()
    wall_top = {}
    for fi, (tag, ext, holes) in enumerate(faces):
        if info[fi][0] is None:
            continue
        if tag == 'RoofSurface':
            for i in range(len(ext)):
                roof_edges.add((vkey(ext[i]), vkey(ext[(i + 1) % len(ext)])))
        else:
            wall_top[fi] = ext[:, 2].max()

    # ---- eaves, gutters, downpipes, cornices; dormers on the eave side
    roof_area = 0.0
    pitched = []
    for fi, (tag, ext, holes) in enumerate(faces):
        n, area = info[fi]
        if n is None or tag != 'RoofSurface' or area < 2:
            continue
        roof_area += area
        zmin, zmax = ext[:, 2].min(), ext[:, 2].max()
        flat = n[2] > 0.97
        if 0.2 < n[2] <= 0.97:
            pitched.append((fi, ext, n, area, zmin, zmax))
        # a flat roof of some size: the wall goes on above it as a parapet, and a big one carries a stair head and fans
        walled = flat and area >= 12 and zmax - zmin < 0.1 and style not in ('Kirche', 'Bruchstein')
        if walled:
            walled = parapet(out, ext, style, roof_edges, wall_edges, wall_top)
            if walled and style in ('Nachkrieg', 'Moderne') and area >= 60:
                rooftop(out, ext, area, zmax, rng_key + str(fi))
        # roof edges over facade walls, merged into straight runs (the data splits edges at every T-junction)
        runs = []
        for i in range(len(ext)):
            p, q = ext[i], ext[(i + 1) % len(ext)]
            if np.linalg.norm((q - p)[:2]) < 0.05 or abs(p[2] - q[2]) > 0.05:
                continue
            wf = wall_edges.get((vkey(q), vkey(p)))
            if wf is None:
                continue
            wn = info[wf][0]
            w = np.array([wn[0], wn[1], 0.0]); w /= np.linalg.norm(w)
            if runs and np.allclose(runs[-1][1], p, atol=0.03) and runs[-1][2] @ w > 0.999 and abs(runs[-1][1][2] - p[2]) < 0.05:
                runs[-1][1] = q
            else:
                runs.append([p, q, w])
        if len(runs) > 1 and np.allclose(runs[-1][1], runs[0][0], atol=0.03) and runs[-1][2] @ runs[0][2] > 0.999:
            runs[0][0] = runs[-1][0]; runs.pop()
        for i, (p, q, w) in enumerate(runs):
            L = np.linalg.norm((q - p)[:2])
            if L < 1.5:
                continue
            if flat:
                cornice(out, p, q, w, style, walled)
            elif p[2] <= zmin + 0.05:
                eave(out, p, q, w, n, style, terrain, ruv, hsh(rng_key, i))
                if house and ctx['dormers'] and abs(n[2]) < 0.9 and n[2] > 0.45:
                    dormers(out, p, q, w, n, ext, style, fsub, ruv, hsh(rng_key, 'd', fi, i), ctx)

    # ---- chimneys
    if house and pitched and roof_area > 25:
        k = int(np.clip(round(roof_area / 110), 1, 4))
        areas = np.array([a for _, _, _, a, _, _ in pitched])
        for c in range(k):
            r = hsh(rng_key, 'ch', c)
            j = int(np.searchsorted(np.cumsum(areas) / areas.sum(), r))
            j = min(j, len(pitched) - 1)
            chimney(out, pitched[j], hsh(rng_key, 'cp', c), hsh(rng_key, 'cq', c))

    # ---- oriels and balconies on facades
    try:
        height = float(b.get('height') or 0)
    except ValueError:
        height = 0.0
    residential = (b.get('function') or '').startswith('31001_1') and 7 < height < 35
    if style in ('Gruenderzeit', 'Nachkrieg', 'Moderne', 'Schloss', 'Kirche') and ctx['street'] is not None:
        for fi, (tag, ext, holes) in enumerate(faces):
            n, area = info[fi]
            if n is None or tag != 'WallSurface' or fi in party_idx or abs(n[2]) > 0.03 or area < 25:
                continue
            w = np.array([n[0], n[1], 0.0]); w /= np.linalg.norm(w)
            street = faces_street(ext, w, ctx['street'])
            if style == 'Gruenderzeit' and street and hsh(rng_key, 'erker', fi) < 0.45:
                oriel(out, ext, w, g, base_z, fsub, ox, oy, rng_key + str(fi))
            if style == 'Kirche' and area > 40:
                buttresses(out, ext, w, g, base_z, ox, oy, rng_key + str(fi))
                continue
            if style in ('Nachkrieg', 'Moderne') and residential and area > 40 and hsh(rng_key, 'balc', fi) < (0.25 if street else 0.45):
                balconies(out, ext, w, g, base_z, ox, oy, rng_key + str(fi))
            if style == 'Gruenderzeit' and not street and hsh(rng_key, 'balcg', fi) < 0.3:
                balconies(out, ext, w, g, base_z, ox, oy, rng_key + str(fi), iron=True)
    return out.items


def faces_street(ext, w, street):
    """True if a road lies in front of the wall (within 22 m along its normal)."""
    m = ext.mean(0)
    seg = LineString([(m[0] + w[0] * 0.5, m[1] + w[1] * 0.5), (m[0] + w[0] * 22, m[1] + w[1] * 22)])
    tree, lines = street
    for j in tree.query(seg):
        if lines[j].intersects(seg):
            return True
    return False


@_counted
def eave(out, p, q, w, n, style, terrain, ruv, r):
    """Roof overhang beyond the wall top edge p-q (the roof plane continued), fascia, soffit, gutter, downpipe."""
    o = {'Nachkrieg': 0.3, 'Moderne': 0.25, 'Schloss': 0.35, 'Barock': 0.4}.get(style, 0.5)
    t = 0.14
    drop = o * (n @ w) / max(n[2], 0.2)                    # the roof keeps falling outwards
    dz = np.array([0, 0, 1.0])
    pa, qa = p + w * o - dz * drop, q + w * o - dz * drop
    # top: continues the roof
    out.quad(SUB_ROOF, p, q, qa, pa, n, uv=ruv(np.array([p, q, qa, pa])))
    # fascia (front) and soffit (under)
    out.quad(SUB_TRIM, pa, qa, qa - dz * t, pa - dz * t, w)
    out.quad(SUB_TRIM, p - dz * t, pa - dz * t, qa - dz * t, q - dz * t, -dz)
    e = (q - p) / np.linalg.norm(q - p)
    out.quad(SUB_TRIM, p, pa, pa - dz * t, p - dz * t, -e)
    out.quad(SUB_TRIM, q, q - dz * t, qa - dz * t, qa, e)
    # cornice under the soffit
    if style in ('Gruenderzeit', 'Barock', 'Schloss'):
        ch, cd = (0.38, 0.2) if style != 'Barock' else (0.3, 0.16)
        out.box(SUB_TRIM, p - dz * (t + ch), q - p, w * cd, dz * ch, skip=('-y',))
    # gutter in front of the fascia
    gz = pa[2] - t - 0.02
    g0 = np.array([pa[0], pa[1], gz - 0.11]) + w * 0.01
    out.box(SUB_METAL, g0, qa - pa, w * 0.13, dz * 0.11)
    # downpipe at one end
    L = np.linalg.norm(q - p)
    if L > 4.0:
        s = 0.25 if r < 0.5 else L - 0.35
        c = p + e * s + w * 0.07
        gnd = terrain(c[0], c[1])
        if not np.isnan(gnd) and gz - gnd > 2:
            out.box(SUB_METAL, np.array([c[0], c[1], gnd - 0.1]) - e * 0.045, e * 0.09, w * 0.09, dz * (gz - 0.1 - gnd + 0.1),
                    skip=('-z',))


@_counted
def cornice(out, p, q, w, style, walled=False):
    """Top of a flat-roofed wall: a stone cornice on old houses, a metal coping on post-war ones (theirs lies on
    the parapet where the roof has one)."""
    dz = np.array([0, 0, 1.0])
    if style in ('Nachkrieg', 'Moderne'):
        if np.linalg.norm(q - p) > 3.0 and not walled:
            out.box(SUB_METAL, p - dz * 0.12, q - p, w * 0.06, dz * 0.14, skip=('-y', '-z'))
    elif style in ('Kirche', 'Bruchstein'):
        return
    else:
        out.box(SUB_TRIM, p - dz * 0.45, q - p, w * 0.24, dz * 0.45, skip=('-y',))


@_counted
def parapet(out, ext, style, roof_edges, wall_edges, wall_top):
    """Round a flat roof the wall goes on above the roof: a low parapet (Attika) under a metal coping, along every
    edge that is not shared with another roof of the house and has no wall rising above it. True if any was built."""
    from buildings import vkey
    H = 0.5 if style == 'Moderne' else 0.4 if style == 'Nachkrieg' else 0.3
    T = 0.25
    dz = np.array([0, 0, 1.0])
    if Polygon(ext[:, :2]).buffer(-0.7).is_empty:          # a strip too narrow for two parapets
        return False
    k = len(ext)
    turn = sum(ext[i][0] * ext[(i + 1) % k][1] - ext[(i + 1) % k][0] * ext[i][1] for i in range(k))
    sgn = 1.0 if turn > 0 else -1.0                         # counter-clockwise from above: the roof lies to the left
    runs = []                                               # [p, q, direction] or None for an edge without
    for i in range(k):
        p, q = ext[i], ext[(i + 1) % k]
        d = np.array([q[0] - p[0], q[1] - p[1], 0.0])
        L = np.linalg.norm(d)
        if L < 0.05:
            continue
        d /= L
        wf = wall_edges.get((vkey(q), vkey(p)))
        if abs(p[2] - q[2]) > 0.05 or (vkey(q), vkey(p)) in roof_edges or (wf is not None and wall_top[wf] > max(p[2], q[2]) + 0.3):
            runs.append(None)
        elif runs and runs[-1] is not None and runs[-1][2] @ d > 0.999 and np.allclose(runs[-1][1], p, atol=0.03):
            runs[-1][1] = q
        else:
            runs.append([p, q, d])
    if len(runs) > 1 and runs[0] is not None and runs[-1] is not None and runs[-1][2] @ runs[0][2] > 0.999 \
            and np.allclose(runs[-1][1], runs[0][0], atol=0.03):
        runs[0][0] = runs[-1][0]; runs.pop()
    built = False
    for i, run in enumerate(runs):
        if run is None:
            continue
        p, q, d = run
        L = np.linalg.norm((q - p)[:2])
        if L < 0.3:
            continue
        # where the roof's outline turns outwards (a re-entrant corner) the piece runs on by its own thickness,
        # so the two meet in a full corner
        ext_a = ext_b = 0.0
        prev, nxt = runs[i - 1], runs[(i + 1) % len(runs)]
        if prev is not None and prev is not run and np.allclose(prev[1], p, atol=0.03) and sgn * (prev[2][0] * d[1] - prev[2][1] * d[0]) < -0.05:
            ext_a = T
        if nxt is not None and nxt is not run and np.allclose(nxt[0], q, atol=0.03) and sgn * (d[0] * nxt[2][1] - d[1] * nxt[2][0]) < -0.05:
            ext_b = T
        inw = sgn * np.array([-d[1], d[0], 0.0])
        o = np.array([p[0], p[1], max(p[2], q[2]) - 0.02]) - d * ext_a
        ex = d * (L + ext_a + ext_b)
        # the two long faces, an end face only where the parapet stops, and the coping as its metal top
        skip = ['-z', '+z']
        if prev is not None and np.allclose(prev[1], p, atol=0.03):
            skip.append('-x')
        if nxt is not None and np.allclose(nxt[0], q, atol=0.03):
            skip.append('+x')
        out.box(SUB_TRIM, o, ex, inw * T, dz * (H + 0.02), skip=skip)
        top = o + dz * (H + 0.02)
        out.quad(SUB_METAL, top, top + ex, top + ex + inw * T, top + inw * T, dz)
        built = True
    return built


@_counted
def rooftop(out, ext, area, z, key):
    """What stands on a big flat roof of a post-war block: the head of the staircase or lift (from 120 m2) and one
    or two fan housings, set well back from the edge and in line with the roof's longest side."""
    poly = Polygon(ext[:, :2])
    if not poly.is_valid:
        return
    k = len(ext)
    j = max(range(k), key=lambda i: np.linalg.norm((ext[(i + 1) % k] - ext[i])[:2]))
    e = np.array([ext[(j + 1) % k][0] - ext[j][0], ext[(j + 1) % k][1] - ext[j][1], 0.0]); e /= max(np.linalg.norm(e), 1e-6)
    w = np.array([-e[1], e[0], 0.0])
    dz = np.array([0, 0, 1.0])
    taken = []

    def place(a, b, margin, tag):
        inner = poly.buffer(-(margin + np.hypot(a, b) / 2))
        if inner.is_empty:
            return None
        x0, y0, x1, y1 = inner.bounds
        for t in range(24):
            c = np.array([x0 + (x1 - x0) * ((hsh(key, tag, 'x') + t * 0.618) % 1.0), y0 + (y1 - y0) * ((hsh(key, tag, 'y') + t * 0.381) % 1.0), z])
            if inner.contains(Point(c[0], c[1])) and all(np.linalg.norm(c - o) > r + np.hypot(a, b) / 2 + 0.8 for o, r in taken):
                taken.append((c, np.hypot(a, b) / 2))
                return c - e * a / 2 - w * b / 2
        return None

    if area >= 120:
        a, b, h = 3.4, 2.6, 2.5
        o = place(a, b, 2.0, 'head')
        if o is not None:
            o[2] = z - 0.05
            out.box(SUB_TRIM, o, e * a, w * b, dz * (h + 0.05), skip=('-z', '+z'))
            out.box(SUB_METAL, o - e * 0.08 - w * 0.08 + dz * (h + 0.05), e * (a + 0.16), w * (b + 0.16), dz * 0.07, skip=('-z',))
    for c in range(1 if area < 200 else 2):
        a, b, h = 1.5, 0.9, 0.75
        o = place(a, b, 1.5, 'fan%d' % c)
        if o is not None:
            o[2] = z + 0.12
            out.box(SUB_METAL, o - dz * 0.12, e * a, w * b, dz * (h + 0.12), skip=('-z',))


@_counted
def chimney(out, face, ra, rb):
    fi, ext, n, area, zmin, zmax = face
    poly = Polygon(ext[:, :2])
    if not poly.is_valid:
        poly = make_valid(poly)
    inner = poly.buffer(-0.9)
    if inner.is_empty:
        return
    x0, y0, x1, y1 = inner.bounds
    # plane: n . P = n . ext[0]
    c0 = n @ ext[0]

    def zat(x, y):
        return (c0 - n[0] * x - n[1] * y) / n[2]
    e = np.array([-n[1], n[0], 0.0]); e /= max(np.linalg.norm(e), 1e-6)    # along the slope's contour
    w = np.array([n[0], n[1], 0.0]); w /= max(np.linalg.norm(w), 1e-6)     # downhill
    for k in range(24):
        fx = x0 + (x1 - x0) * ((ra * 7.31 + k * 0.618) % 1.0)
        fy = y0 + (y1 - y0) * ((rb * 3.17 + k * 0.381) % 1.0)
        z = zat(fx, fy)
        if not inner.contains(Point(fx, fy)) or z < zmin + 0.65 * (zmax - zmin) or z > zmax - 0.3:
            continue
        a, bdim = 0.75, 0.5
        o = np.array([fx, fy, 0.0]) - e * a / 2 - w * bdim / 2
        corners = [o, o + e * a, o + w * bdim, o + e * a + w * bdim]
        zb = min(zat(c[0], c[1]) for c in corners) - 0.2
        top = zmax + 0.6 + 0.4 * ra
        o[2] = zb
        dz = np.array([0, 0, 1.0])
        out.box(SUB_CHIMNEY, o, e * a, w * bdim, dz * (top - zb), skip=('-z',))
        oc = np.array([o[0], o[1], top]) - e * 0.06 - w * 0.06
        out.box(SUB_TRIM, oc, e * (a + 0.12), w * (bdim + 0.12), dz * 0.08)
        return


@_counted
def dormers(out, p, q, w, n, ext, style, fsub, ruv, r, ctx):
    """Shed dormers along the eave p-q. Front = a window of the facade texture, cheeks and roof in slate."""
    if r > {'Altstadt': 0.65, 'Barock': 0.6, 'Gruenderzeit': 0.5, 'Schloss': 0.95}[style]:
        return
    g = STYLE_GEOM[style]
    tslope = math.sqrt(max(1 - n[2] ** 2, 0)) / n[2]          # rise per metre inwards
    ts = 0.2                                                  # dormer roof pitch (~11°)
    if tslope - ts < 0.3:
        return
    e = np.array([w[1], -w[0], 0.0])                          # facade u grows along e
    L = np.linalg.norm((q - p)[:2])
    pe = p if (q - p) @ e > 0 else q                          # eave end with the smallest u
    margin = 0.04 if g['shutters'] else 0.18
    Wd = g['winW'] + 2 * margin
    H = g['winH'] + 0.3
    sp = {'Altstadt': 3.2, 'Barock': 3.0, 'Gruenderzeit': 3.7, 'Schloss': 4.4}[style]
    nd = int((L - 1.8) // sp)
    if nd < 1:
        return
    poly = Polygon(ext[:, :2])
    if not poly.is_valid:
        poly = make_valid(poly)
    zmax = ext[:, 2].max()
    ze = p[2]
    depth_face = (zmax - ze) / tslope
    df = 0.8
    dd = H / (tslope - ts)
    if df + dd > depth_face - 0.4:
        df = 0.45
        if df + dd > depth_face - 0.4:
            return
    dz = np.array([0, 0, 1.0])
    bay = TEX_W / g['bays']
    k_row = 1
    sill = g['groundH'] + 0.35 + k_row * g['floorH'] + 0.85
    v0, v1 = sill - 0.15, sill + g['winH'] + 0.15
    uc = bay * (g['bays'] // 2 + 0.5)
    span = nd * sp
    s0 = (L - span) / 2 + sp / 2
    for k in range(nd):
        s = s0 + k * sp
        c = pe + e * s - w * df
        c[2] = ze + df * tslope
        fl, fr = c - e * Wd / 2, c + e * Wd / 2
        back = dd + df
        bl = pe + e * (s - Wd / 2) - w * back; bl[2] = ze + back * tslope
        br = pe + e * (s + Wd / 2) - w * back; br[2] = ze + back * tslope
        test = [Point(*(fl[:2] - e[:2] * 0.3)), Point(*(fr[:2] + e[:2] * 0.3)), Point(*bl[:2]), Point(*br[:2])]
        if not all(poly.contains(t) for t in test):
            continue
        flt, frt = fl + dz * H, fr + dz * H
        # front: the window of the texture (u along e, v up), 1:1 in metres
        out.quad(fsub, fl, fr, frt, flt, w, uv=np.array([[uc - Wd / 2, v0], [uc + Wd / 2, v0], [uc + Wd / 2, v1], [uc - Wd / 2, v1]]))
        # slate cheeks
        cheek_uv = lambda P: np.stack([(c[0] - ctx['region'][0] + (P - c) @ w) / ctx['size'],
                                       (c[1] - ctx['region'][1] + (P[:, 2] - c[2])) / ctx['size']], 1)
        Pl = np.array([fl, flt, bl]); out.poly(SUB_ROOF, Pl, -e, cheek_uv(Pl))
        Pr = np.array([fr, br, frt]); out.poly(SUB_ROOF, Pr, e, cheek_uv(Pr))
        # roof with a small overhang to the front and the sides
        ov = 0.18
        fl2 = flt + w * ov - e * 0.08 - dz * ts * ov
        fr2 = frt + w * ov + e * 0.08 - dz * ts * ov
        bl2, br2 = bl - e * 0.08 + dz * 0.02, br + e * 0.08 + dz * 0.02
        rn = np.cross(fr2 - fl2, bl2 - fl2)
        if rn[2] < 0:
            rn = -rn
        out.quad(SUB_ROOF, fl2, fr2, br2, bl2, rn, uv=ruv(np.array([fl2, fr2, br2, bl2])))
        out.quad(SUB_TRIM, flt - e * 0.08, fl2, fr2, frt + e * 0.08, -dz)


def wall_frame(ext, w, ox, oy):
    """The wall polygon in (u, z) coordinates of the facade texture, and a function (u, z) -> point on the wall."""
    u = facade_u(ext, w, ox, oy)
    poly = Polygon(np.stack([u, ext[:, 2]], 1))
    if not poly.is_valid:
        poly = make_valid(poly)
    e = np.array([w[1], -w[0], 0.0])
    p0, u0 = ext[0], u[0]

    def at(uu, z):
        P = p0 + e * (uu - u0)
        return np.array([P[0], P[1], z])
    return poly, at, e


@_counted
def oriel(out, ext, w, g, base_z, fsub, ox, oy, key):
    """An Erker over 2-3 upper floors at the window bay nearest to the middle of the wall."""
    poly, at, e = wall_frame(ext, w, ox, oy)
    u = facade_u(ext, w, ox, oy)
    cs, stretch = wall_bays(u, g, key, 1.5)
    if not cs:
        return
    mid = (u.min() + u.max()) / 2
    uc, ut = min(cs, key=lambda c: abs(c[0] - mid))               # along the wall, and in the texture
    Wt = TEX_W / g['bays'] - 0.25                                  # the bay without its piers, in the texture
    We, De = Wt * stretch, 0.8
    z0 = base_z + g['groundH'] + 0.35 - 0.1
    for nfl in (3, 2):
        z1 = z0 + nfl * g['floorH'] - 0.25
        if poly.contains(sbox(uc - We / 2 - 0.3, z0 - 0.3, uc + We / 2 + 0.3, z1 + 0.8)):
            break
    else:
        return
    dz = np.array([0, 0, 1.0])
    a0, a1 = at(uc - We / 2, z0), at(uc + We / 2, z0)
    f0, f1 = a0 + w * De, a1 + w * De
    H = z1 - z0
    uv_front = np.array([[ut - Wt / 2, z0 - base_z], [ut + Wt / 2, z0 - base_z], [ut + Wt / 2, z1 - base_z], [ut - Wt / 2, z1 - base_z]])
    out.quad(fsub, f0, f1, f1 + dz * H, f0 + dz * H, w, uv=uv_front)
    # sides: plaster between the bays of the texture
    ub = ut + TEX_W / g['bays'] / 2
    out.quad(fsub, a0, f0, f0 + dz * H, a0 + dz * H, -e,
             uv=np.array([[ub - De, z0 - base_z], [ub, z0 - base_z], [ub, z1 - base_z], [ub - De, z1 - base_z]]))
    out.quad(fsub, f1, a1, a1 + dz * H, f1 + dz * H, e,
             uv=np.array([[ub, z0 - base_z], [ub + De, z0 - base_z], [ub + De, z1 - base_z], [ub, z1 - base_z]]))
    # corbel underneath and a zinc roof
    out.box(SUB_TRIM, a0 - dz * 0.35 - e * 0.05, (a1 - a0) + e * 0.1, w * (De + 0.05), dz * 0.35, skip=('-y',))
    rt = z1
    o = at(uc - We / 2 - 0.08, rt)
    out.box(SUB_METAL, o, e * (We + 0.16), w * (De + 0.12), dz * 0.16, skip=('-y',))


@_counted
def buttresses(out, ext, w, g, base_z, ox, oy, key):
    """Stepped stone buttresses between the tall windows of a church wall."""
    poly, at, e = wall_frame(ext, w, ox, oy)
    u = facade_u(ext, w, ox, oy)
    cs, stretch = wall_bays(u, g, key, 1.0)
    bay = TEX_W / g['bays'] * stretch
    dz = np.array([0, 0, 1.0])
    for c, _ in cs:
        ub = c + bay / 2                                   # between two windows
        if not (u.min() + 1.2 < ub < u.max() - 1.2):
            continue
        cut = poly.intersection(LineString([(ub, base_z - 50), (ub, base_z + 200)]))
        if cut.is_empty:
            continue
        top = cut.bounds[3] - 2.5
        if top - base_z < 6:
            continue
        if not poly.contains(sbox(ub - 0.6, base_z + 0.2, ub + 0.6, top)):
            continue
        h1 = base_z + (top - base_z) * 0.55
        o = at(ub - 0.55, base_z - 0.5)
        out.box(SUB_TRIM, o, e * 1.1, w * 1.15, dz * (h1 - base_z + 0.5), skip=('-y',))
        o2 = at(ub - 0.45, h1)
        out.box(SUB_TRIM, o2, e * 0.9, w * 0.75, dz * (top - h1), skip=('-y',))
        # weathering slopes as thin caps
        out.box(SUB_TRIM, at(ub - 0.6, h1) - dz * 0.05, e * 1.2, w * 1.25, dz * 0.12, skip=('-y',))
        out.box(SUB_TRIM, at(ub - 0.5, top) - dz * 0.02, e * 1.0, w * 0.85, dz * 0.3, skip=('-y',))


@_counted
def balconies(out, ext, w, g, base_z, ox, oy, key, iron=False):
    """Balconies in vertical stacks at some window bays (post-war), or a single iron one (Gründerzeit courtyards)."""
    poly, at, e = wall_frame(ext, w, ox, oy)
    u = facade_u(ext, w, ox, oy)
    cs, stretch = wall_bays(u, g, key, 1.0)
    dz = np.array([0, 0, 1.0])
    Wb = (g['winW'] + (0.4 if not iron else 0.3)) * stretch
    Db = 1.25 if not iron else 0.7
    floors = range(0, 8) if not iron else range(0, 1)
    for (uc, ut) in cs:
        if hsh(key, round(ut, 2)) > (0.4 if not iron else 0.35):
            continue
        for k in floors:
            zf = base_z + g['groundH'] + 0.35 + k * g['floorH']
            if not poly.contains(sbox(uc - Wb / 2 - 0.2, zf - 0.3, uc + Wb / 2 + 0.2, zf + 2.4)):
                continue
            a0 = at(uc - Wb / 2, zf - 0.16)
            slab_sub = SUB_TRIM
            out.box(slab_sub, a0, e * Wb, w * Db, dz * 0.16, skip=('-y',))
            top = zf + 1.0
            f0 = a0 + w * Db
            rail_sub = SUB_METAL
            t = 0.05
            # front and side railings (thin boxes)
            out.box(rail_sub, f0 - w * t + dz * 0.16, e * Wb, w * t, dz * (top - zf), skip=('-z',))
            out.box(rail_sub, a0 + dz * 0.16, e * t, w * (Db - t), dz * (top - zf), skip=('-y', '-z', '+y'))
            out.box(rail_sub, a0 + e * (Wb - t) + dz * 0.16, e * t, w * (Db - t), dz * (top - zf), skip=('-y', '-z', '+y'))


def street_index(features_path, ox, oy):
    """Road centre lines (EPSG:25832) from features.json, for the street-facing test."""
    if not os.path.exists(features_path):
        return None
    f = json.load(open(features_path))
    lines = []
    for r in f.get('roads', []):
        pts = [(x + ox, z + oy) for x, y, z in r['pts']]
        if len(pts) >= 2:
            lines.append(LineString(pts))
    if not lines:
        return None
    return STRtree(lines), lines
