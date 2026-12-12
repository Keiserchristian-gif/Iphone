#!/usr/bin/env python3
"""
Data of the menu page "Karte": categories, entries (with texts, quality tag and start place) and map labels.

  karte_data.py <geo dir> <citydata dir> <out dir> [--eintraege tools/citypipeline/karte_eintraege.json]

Reads
  citydata/playgrounds.json      the 26 playgrounds: name, centre, area, devices (with source), floors, fences, start
  tools/citypipeline/karte_eintraege.json   the hand-written entries (landmarks, orientation, flight routes) with their texts
  citydata/seilbahn.json, features.json (bridge decks, trees), terrain.raw, buildings.json (heights, styles), water_mask.png
  geo/osm_full.json              street, square, water and place names for the labels (OpenStreetMap, ODbL; not in the
                                 repo, fetched from api.openstreetmap.org for the map's bounding box; only the derived labels are kept)
Writes <out dir>/karte_daten.json (read by the game: Runtime/Core/MapModel.cs).

Every number in a text comes from the data (placeholders {hr} {bh} {dh} {len} {baeume} of karte_eintraege.json are filled here);
the start place of an entry is a spot a drone can stand on (street, square, path or lawn, at least 2.5 m from a building or water),
found with the same masks the map picture is drawn from.
"""
import json, math, os, re, sys
import numpy as np
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import minimap

NAMES = {
    'slide': 'Rutsche', 'swing': 'Schaukel', 'springy': 'Federwippe', 'sandpit': 'Sandkasten', 'seesaw': 'Wippe',
    'balance': 'Balancierbalken', 'roundabout': 'Karussell', 'tower': 'Spielturm', 'basin': 'Becken', 'mound': 'Sandbeet',
    'ringseat': 'Ringsitz', 'log': 'Holzstamm', 'stump': 'Baumstumpf', 'post': 'Pfosten', 'combo': 'Spielkombination',
    'nestswing': 'Nestschaukel', 'climbframe': 'Klettergerüst', 'netpyramid': 'Kletternetz', 'climbdome': 'Kletterkuppel',
    'springboard': 'Federbrett', 'playhouse': 'Spielhaus', 'tabletennis': 'Tischtennisplatte', 'hoop': 'Basketballkorb', 'goal': 'Tor',
    'cableway': 'Seilbahn', 'bars': 'Reck', 'calisthenics': 'Calisthenics-Gerät', 'speakingtube': 'Sprechrohr', 'musical': 'Klangspiel',
    'hill': 'Spielhügel', 'quarterpipe': 'Quarterpipe', 'funbox': 'Funbox', 'grindrail': 'Rail', 'bench': 'Bank', 'bin': 'Mülleimer',
    'picnic': 'Picknicktisch', 'gate': 'Tor im Zaun', 'sail': 'Sonnensegel', 'trampoline': 'Bodentrampolin',
}
PLURAL = {
    'slide': 'Rutschen', 'swing': 'Schaukeln', 'springy': 'Federwippen', 'sandpit': 'Sandkästen', 'seesaw': 'Wippen',
    'balance': 'Balancierbalken', 'roundabout': 'Karussells', 'tower': 'Spieltürme', 'basin': 'Becken', 'mound': 'Sandbeete',
    'ringseat': 'Ringsitze', 'log': 'Holzstämme', 'stump': 'Baumstümpfe', 'post': 'Pfosten', 'combo': 'Spielkombinationen',
    'nestswing': 'Nestschaukeln', 'climbframe': 'Klettergerüste', 'netpyramid': 'Kletternetze', 'climbdome': 'Kletterkuppeln',
    'springboard': 'Federbretter', 'playhouse': 'Spielhäuser', 'tabletennis': 'Tischtennisplatten', 'hoop': 'Basketballkörbe', 'goal': 'Tore',
    'cableway': 'Seilbahnen', 'bars': 'Recks', 'calisthenics': 'Calisthenics-Geräte', 'speakingtube': 'Sprechrohre', 'musical': 'Klangspiele',
    'hill': 'Spielhügel', 'quarterpipe': 'Quarterpipes', 'funbox': 'Funboxen', 'grindrail': 'Rails', 'bench': 'Bänke', 'bin': 'Mülleimer',
    'picnic': 'Picknicktische', 'gate': 'Tore im Zaun', 'sail': 'Sonnensegel', 'trampoline': 'Bodentrampoline',
}
FLOORS = {'pflaster': 'Pflaster', 'sand': 'Sand', 'erde': 'Erde', 'epdm': 'EPDM', 'gummi': 'Gummi rot', 'kies': 'Kies', 'rasen': 'Rasen',
          'asphalt': 'Asphalt', 'beton': 'Beton', 'kunstrasen': 'Kunstrasen', 'tartan': 'Tartan', 'fallschutz': 'Fallschutz dunkel', 'mulch': 'Mulch'}
KINDS = {'spielplatz': 'Spielplatz', 'skatepark': 'Skatepark', 'bolzplatz': 'Bolzplatz', 'calisthenics': 'Calisthenics-Anlage', 'spielpunkte': 'Spielpunkte'}
# what a whoop pilot looks for first
WHOOP_ORDER = ['slide', 'swing', 'nestswing', 'tower', 'combo', 'climbdome', 'climbframe', 'netpyramid', 'basin', 'roundabout', 'quarterpipe',
               'funbox', 'grindrail', 'cableway', 'calisthenics', 'hoop', 'goal', 'tabletennis', 'balance', 'springy', 'seesaw', 'stump', 'log',
               'sandpit', 'playhouse', 'musical', 'speakingtube', 'hill', 'springboard', 'trampoline', 'sail']

KATEGORIEN = [
    {'id': 'spiel', 'name': 'Spielplätze', 'form': 'kreis', 'farbe': 'D55E00'},
    {'id': 'sehen', 'name': 'Sehenswürdigkeiten', 'form': 'stern', 'farbe': 'CC79A7'},
    {'id': 'start', 'name': 'Startpunkte', 'form': 'dreieck', 'farbe': '0072B2'},
    {'id': 'orient', 'name': 'Wasser, Brücken, Plätze', 'form': 'quadrat', 'farbe': '009E73'},
    {'id': 'flug', 'name': 'Gute Flugstrecken', 'form': 'raute', 'farbe': 'E69F00'},
]
QUELLEN = ('Kartendaten: © OpenStreetMap-Mitwirkende (ODbL). Gelände, Gebäude, Luftbild: © GeoBasis-DE / LVermGeoRP (dl-de/by-2-0). '
           'Beschriftungen aus OpenStreetMap.')


def load_osm(path, cd):
    from pyproj import Transformer
    d = json.load(open(path))
    ox, oy = json.load(open(os.path.join(cd, 'city.json')))['origin_epsg25832'][:2]
    tr = Transformer.from_crs(4326, 25832, always_xy=True)
    nodes, ways, rels = {}, {}, []
    for e in d['elements']:
        if e['type'] == 'node':
            x, y = tr.transform(e['lon'], e['lat'])
            nodes[e['id']] = (x - ox, y - oy, e.get('tags', {}))
        elif e['type'] == 'way':
            ways[e['id']] = e
        else:
            rels.append(e)
    return nodes, ways, rels


class Ground:
    """1 m masks of the game (where a drone can stand), terrain heights, buildings, trees, bridge decks."""

    def __init__(self, cd):
        g = minimap.ground_masks(cd)
        self.x0, self.z0, self.size = g['frame']
        self.n = int(self.size)
        self.walk, self.build, self.water, self.bridge = g['walk'], g['build'], g['water'], g['bridge']
        free = self.walk & ~self.build & ~self.water
        self.clear = ndimage.distance_transform_edt(free | (self.bridge & False))
        self.free = free
        self.wdist = ndimage.distance_transform_edt(~self.water)          # distance to water for land
        self.wdepth = ndimage.distance_transform_edt(self.water)          # distance to shore for water
        t = json.load(open(os.path.join(cd, 'terrain.json')))
        N = t['resolution']
        raw = np.fromfile(os.path.join(cd, 'terrain.raw'), '<u2').reshape(N, N).astype(np.float32)
        self.H = t['hmin'] + raw / 65535.0 * (t['hmax'] - t['hmin'])      # row 0 = south
        self.feat = json.load(open(os.path.join(cd, 'features.json')))
        self.trees = np.array([[t[0], t[2]] for t in self.feat['trees']], np.float32)
        self.buildings = json.load(open(os.path.join(cd, 'buildings.json')))
        self.decks = [r for r in self.feat['roads'] if r.get('bridge') and not r.get('tunnel')]

    def colrow(self, x, z):
        return int(round(x - self.x0)), int(round(self.z0 + self.size - z))

    def terrain(self, x, z):
        i = int(round(z - self.z0)); j = int(round(x - self.x0))
        i = max(0, min(self.H.shape[0] - 1, i)); j = max(0, min(self.H.shape[1] - 1, j))
        return float(self.H[i, j])

    def terrain_max(self, x, z, r):
        i0 = int(round(z - self.z0)); j0 = int(round(x - self.x0)); r = int(r)
        sub = self.H[max(0, i0 - r):i0 + r + 1, max(0, j0 - r):j0 + r + 1]
        return float(sub.max())

    def trees_near(self, x, z, r):
        d = np.hypot(self.trees[:, 0] - x, self.trees[:, 1] - z)
        return int((d < r).sum())

    def building_height(self, x, z, r=30, style=None):
        best = 0.0
        for b in self.buildings:
            if math.hypot(b['x'] - x, b['z'] - z) <= r and (style is None or b.get('style') == style):
                best = max(best, float(b['height']))
        return best

    def snap_water(self, x, z, r=120):
        """The water pixel near (x, z) farthest from both shores: a point that is surely on the river."""
        c, rw = self.colrow(x, z); r = int(r)
        sub = self.wdepth[max(0, rw - r):rw + r + 1, max(0, c - r):c + r + 1]
        k = np.unravel_index(np.argmax(sub), sub.shape)
        rr, cc = max(0, rw - r) + k[0], max(0, c - r) + k[1]
        return self.x0 + cc, self.z0 + self.size - rr

    def find_start(self, x, z, dmin, blick=None, rmax=260.0, clear_min=2.5):
        """Nearest free standing place to (x, z) that is at least dmin away from it; nose towards (x, z) or the given point."""
        c, rw = self.colrow(x, z); R = int(rmax)
        r0, r1, c0, c1 = max(0, rw - R), min(self.n, rw + R + 1), max(0, c - R), min(self.n, c + R + 1)
        sub = self.clear[r0:r1, c0:c1]
        rr, cc = np.mgrid[r0:r1, c0:c1]
        dist = np.hypot(cc - c, rr - rw)
        ok = (sub >= clear_min) & (dist >= dmin) & (dist <= rmax) & (self.wdist[r0:r1, c0:c1] >= 1.5)
        if not ok.any():
            return None
        # prefer a bit of room around the spot: score = distance minus a bonus for clearance (capped)
        score = np.where(ok, dist - np.minimum(sub, 6.0) * 2.0, 1e9)
        k = np.unravel_index(np.argmin(score), score.shape)
        px = self.x0 + (c0 + k[1]); pz = self.z0 + self.size - (r0 + k[0])
        tx, tz = (blick if blick else (x, z))
        yaw = (math.degrees(math.atan2(tx - px, tz - pz)) + 360.0) % 360.0
        return {'x': round(float(px), 1), 'z': round(float(pz), 1), 'yaw': round(yaw), 'modus': 'boden'}

    def deck_start(self, x, z, rmax=60.0):
        """On the carriageway of the bridge nearest to (x, z): the point of the road polyline closest to it, heading along the road."""
        best = None
        for r in self.decks:
            p = r['pts']
            for i in range(len(p) - 1):
                ax, ay, az = p[i]; bx, by, bz = p[i + 1]
                dx, dz = bx - ax, bz - az
                L2 = dx * dx + dz * dz
                if L2 < 1e-6:
                    continue
                t = max(0.0, min(1.0, ((x - ax) * dx + (z - az) * dz) / L2))
                px, pz = ax + t * dx, az + t * dz
                d = math.hypot(px - x, pz - z)
                if best is None or d < best[0]:
                    best = (d, px, pz, ay + t * (by - ay), math.degrees(math.atan2(dx, dz)) % 360.0)
        if best is None or best[0] > rmax:
            return None
        d, px, pz, py, yaw = best
        return {'x': round(px, 1), 'z': round(pz, 1), 'y': round(py, 2), 'yaw': round(yaw), 'modus': 'deck'}


# ---------------------------------------------------------------------------------------------------- playgrounds

def device_list(items):
    c = {}
    for it in items:
        c[it['type']] = c.get(it['type'], 0) + 1
    order = sorted(c, key=lambda t: (-c[t], t))
    return c, ', '.join('%d %s' % (c[t], (PLURAL if c[t] > 1 else NAMES).get(t, t)) for t in order)


def quality(items):
    if not items:
        return 'umriss', 'Nur Umriss: für diesen Platz sind keine Geräte gebaut.'
    cnt = {'osm': 0, 'luftbild': 0, 'foto': 0, 'geschaetzt': 0}
    for it in items:
        cnt[it['source']] = cnt.get(it['source'], 0) + 1
    n = len(items)
    parts = []
    if cnt['osm']: parts.append('%d aus OpenStreetMap' % cnt['osm'])
    if cnt['luftbild']: parts.append('%d aus dem Luftbild' % cnt['luftbild'])
    if cnt['foto']: parts.append('%d nach Foto' % cnt['foto'])
    if cnt['geschaetzt']: parts.append('%d geschätzt' % cnt['geschaetzt'])
    txt = 'Geräte: ' + ', '.join(parts) + '. Die Form jedes Geräts ist ein eigenes Modell.'
    if cnt['geschaetzt'] * 2 >= n:
        return 'geschaetzt', txt
    if cnt['geschaetzt'] > 0:
        return 'teils', txt
    return ('osm' if cnt['osm'] >= cnt['luftbild'] else 'luftbild'), txt


def playground_entries(cd, G):
    d = json.load(open(os.path.join(cd, 'playgrounds.json'), encoding='utf-8'))
    res = []
    for g in sorted(d['playgrounds'], key=lambda g: int(g['id'][1:])):
        items = g['items']
        n = len(items)
        c, lst = device_list(items)
        area = int(round(g['area']))
        fl = {}
        for f in g['floors']:
            fl[f['kind']] = fl.get(f['kind'], 0) + f['area']
        floors = ', '.join(FLOORS.get(k, k) for k, _ in sorted(fl.items(), key=lambda kv: -kv[1]))
        kind = KINDS.get(g['kind'], 'Spielplatz')
        text = '%s mit %d Gerät%s' % (kind, n, '' if n == 1 else 'en') if n else kind + ' ohne gebaute Geräte'
        if lst: text += ': ' + lst
        text += '. Fläche %d m²' % area + (', Boden: ' + floors if floors else '') + '.'
        # tips from the data
        whoop = []
        for t in WHOOP_ORDER:
            if c.get(t):
                whoop.append('%d %s' % (c[t], PLURAL[t]) if c[t] > 1 else NAMES[t])
            if len(whoop) == 3:
                break
        tip = ''
        if whoop:
            tip = 'Für Whoop: ' + (', '.join(whoop[:-1]) + ' und ' + whoop[-1] if len(whoop) > 1 else whoop[0]) + '.'
        r = math.sqrt(area / math.pi) + 10.0
        trees = G.trees_near(g['cx'], g['cz'], r)
        if area >= 1400:
            tip += ' Für 5 Zoll: genug Platz für große Linien (%d m²)' % area + (', %d Bäume im Umkreis' % trees if trees else '') + (', Zaun beachten' if g['fences'] else '') + '.'
        elif area >= 500:
            tip += ' Für 5 Zoll: nur kleine Kreise über der Fläche (%d m²)' % area + (', %d Bäume im Umkreis' % trees if trees else '') + '.'
        else:
            tip += ' Für 5 Zoll zu klein (%d m²), besser Whoop.' % area
        if g['id'] in ('P1', 'P2'):
            tip += ' Für diesen Platz gibt es eine mit dem Flugmodell berechnete Whoop-Linie (tools/film/whoop_line).'
        q, qtxt = quality(items)
        st = g['start']
        res.append({'id': g['id'], 'kat': 'spiel', 'name': g['name'] if g['name'].lower().startswith(('spiel', 'skater', 'bolz', 'basket', 'calis', 'tisch')) else 'Spielplatz ' + g['name'],
                    'kurz': g['id'], 'x': round(g['cx'], 1), 'z': round(g['cz'], 1), 'n': n, 'text': text, 'tipp': tip.strip(),
                    'beleg': q, 'belegtext': qtxt + ' Umriss und Lage: OpenStreetMap' + (' (%s)' % g['osm'] if g.get('osm') else '') + '.',
                    'start': {'x': round(st[0], 1), 'z': round(st[1], 1), 'yaw': round(st[2]), 'modus': 'boden', 'hoehe': 0.3}})
    return res


# ---------------------------------------------------------------------------------------------------- static entries

def fill(text, vals, eid):
    def sub(m):
        k = m.group(1)
        if k not in vals:
            raise SystemExit('entry %s: unknown placeholder {%s}' % (eid, k))
        return str(vals[k])
    return re.sub(r'\{(\w+)\}', sub, text)


def static_entries(path, G, cd):
    seil = json.load(open(os.path.join(cd, 'seilbahn.json')))
    pts = seil['points']
    dh = int(round(pts[-1]['ground'] - pts[0]['ground']))
    ln = int(round(math.hypot(pts[-1]['x'] - pts[0]['x'], pts[-1]['z'] - pts[0]['z']) / 10.0) * 10)
    out = []
    for e in json.load(open(path, encoding='utf-8'))['eintraege']:
        e = dict(e)
        x, z = e.get('x'), e.get('z')
        if e.get('wasser'):
            x, z = G.snap_water(x, z)
            e['x'], e['z'] = round(float(x), 1), round(float(z), 1)
        if e.get('linie') == 'seilbahn':
            e['linie'] = [[p['x'], p['z']] for p in pts]
        if 'linie' in e and x is None:
            x, z = e['linie'][len(e['linie']) // 2]
            e['x'], e['z'] = x, z
        style = 'Kirche' if e['id'] in ('kastor', 'liebfrauenkirche', 'florinskirche') else None
        vals = {'hr': int(round(G.terrain_max(x, z, 110) - 0.75)), 'dh': dh, 'len': ln,
                'bh': int(round(G.building_height(x, z, 40, style))), 'baeume': G.trees_near(x, z, 40)}
        for k in ('text', 'tipp', 'belegtext'):
            e[k] = fill(e[k], vals, e['id'])
        if 'bh' in e['text'] and vals['bh'] == 0:
            raise SystemExit('entry %s: no building near' % e['id'])
        s = e.pop('start')
        dmin = e.pop('dmin', 14)
        blick = e.pop('blick', None)
        e.pop('bruecke', None); e.pop('platz', None); e.pop('wasser', None)
        stellen = e.pop('stellen', None)
        e['start'] = None
        if s == 'auto':
            tx, tz = (e['linie'][0] if 'linie' in e and e.get('id', '').startswith('flug_') else (e['x'], e['z']))
            if e['id'] == 'seilbahn_seil':
                tx, tz = e['x'], e['z']
            e['start'] = G.find_start(tx, tz, dmin, blick)
            if e['start'] is None:
                e['stellen'] = 'Kein freier Boden in der Nähe.'
        elif s == 'deck':
            e['start'] = G.deck_start(e['x'], e['z'])
            if e['start'] is None:
                e['stellen'] = 'Kein Brückendeck in den Daten gefunden.'
        elif isinstance(s, dict):
            e['start'] = s
        elif s is None:
            e['stellen'] = stellen or 'Hier gibt es keinen festen Boden zum Starten.'
        if e['start'] is not None:
            e['start'].setdefault('hoehe', 0.3)
        if stellen and e['start'] is not None:
            e['startnote'] = stellen
        out.append(e)
    return out


# ---------------------------------------------------------------------------------------------------- labels

def polyline_len(p):
    return sum(math.hypot(p[i + 1][0] - p[i][0], p[i + 1][1] - p[i][1]) for i in range(len(p) - 1))


def point_at(p, s):
    """Point and unit tangent at arc length s of the polyline."""
    acc = 0.0
    for i in range(len(p) - 1):
        L = math.hypot(p[i + 1][0] - p[i][0], p[i + 1][1] - p[i][1])
        if acc + L >= s and L > 0:
            t = (s - acc) / L
            return (p[i][0] + t * (p[i + 1][0] - p[i][0]), p[i][1] + t * (p[i + 1][1] - p[i][1]))
        acc += L
    return p[-1]


def chain_ways(ways):
    """Join ways (lists of node ids) that share an end node into longer chains."""
    ways = [list(w) for w in ways]
    used = [False] * len(ways)
    ends = {}
    for i, w in enumerate(ways):
        ends.setdefault(w[0], []).append(i); ends.setdefault(w[-1], []).append(i)
    out = []
    for i in range(len(ways)):
        if used[i]:
            continue
        used[i] = True
        ch = ways[i]
        for side in (0, 1):
            while True:
                node = ch[-1] if side == 0 else ch[0]
                nxt = [j for j in ends.get(node, []) if not used[j]]
                if not nxt:
                    break
                j = nxt[0]; used[j] = True
                w = ways[j]
                if side == 0:
                    ch = ch + (w[1:] if w[0] == node else w[::-1][1:])
                else:
                    ch = (w[::-1][:-1] if w[-1] == node else w[:-1]) + ch
        out.append(ch)
    return out


def screen_angle(p0, p1):
    a = math.degrees(math.atan2(-(p1[1] - p0[1]), p1[0] - p0[0]))
    if a > 90: a -= 180
    if a <= -90: a += 180
    return a


def labels(osm, cd, frame):
    nodes, ways, rels = osm
    x0, z0, size = frame
    inside = lambda x, z: x0 <= x <= x0 + size and z0 <= z <= z0 + size
    out = []
    # streets
    LEVEL = {'trunk': 1, 'primary': 1, 'secondary': 1, 'tertiary': 2, 'unclassified': 2, 'residential': 3, 'living_street': 3, 'pedestrian': 3}
    SPACING = {1: 380.0, 2: 260.0, 3: 200.0}
    by_name = {}
    for w in ways.values():
        t = w.get('tags', {})
        hw, name = t.get('highway'), t.get('name')
        if not name or hw not in LEVEL or t.get('area') == 'yes' or t.get('tunnel') in ('yes', 'building_passage'):
            continue
        ids = [n for n in w['nodes'] if n in nodes]
        if len(ids) > 1:
            by_name.setdefault(name, []).append((LEVEL[hw], ids))
    for name, lst in by_name.items():
        lvl = min(l for l, _ in lst)
        for ch in chain_ways([ids for _, ids in lst]):
            p = [(nodes[i][0], nodes[i][1]) for i in ch]
            L = polyline_len(p)
            if L < 28:
                continue
            gap = SPACING[lvl]
            n = max(1, int(L // gap))
            # candidates every 8 m with a straight stretch (heading within 20 degrees over 36 m)
            cand = []
            for s in np.arange(18.0, L - 17.9, 8.0):
                a, b, c = point_at(p, s - 18), point_at(p, s), point_at(p, s + 18)
                h1 = math.atan2(b[1] - a[1], b[0] - a[0]); h2 = math.atan2(c[1] - b[1], c[0] - b[0])
                bend = abs((math.degrees(h2 - h1) + 180) % 360 - 180)
                if inside(b[0], b[1]) and bend < 20:
                    cand.append((s, bend, b, screen_angle(a, c)))
            if not cand:
                continue
            chosen = []
            for k in range(n):
                target = L * (k + 0.5) / n
                best = min(cand, key=lambda cnd: abs(cnd[0] - target) + cnd[1])
                if all(abs(best[0] - c0[0]) > 30 for c0 in chosen):
                    chosen.append(best)
            for s, _, b, ang in chosen:
                out.append([name, round(b[0], 1), round(b[1], 1), round(ang, 1), round(L), lvl, 'str'])
    # places, parks, squares, waters, bridges
    def centroid(ids):
        pts = [nodes[i] for i in ids if i in nodes]
        return (sum(q[0] for q in pts) / len(pts), sum(q[1] for q in pts) / len(pts)) if pts else None
    def area_of(ids):
        pts = [(nodes[i][0], nodes[i][1]) for i in ids if i in nodes]
        return abs(sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))) / 2 if len(pts) > 2 else 0
    seen = set()
    for n_ in nodes.values():
        t = n_[2]
        if t.get('place') == 'square' and t.get('name') and inside(n_[0], n_[1]):
            out.append([t['name'], round(n_[0], 1), round(n_[1], 1), 0, 0, 2, 'platz'])
        if t.get('place') in ('suburb', 'quarter', 'neighbourhood', 'city', 'town', 'village') and t.get('name') and inside(n_[0], n_[1]):
            out.append([t['name'], round(n_[0], 1), round(n_[1], 1), 0, 0, 0 if t['place'] in ('suburb', 'city', 'town', 'village') else 1, 'ort'])
    names0 = {l[0] for l in out}
    for r in rels:
        t = r.get('tags', {}); name = t.get('name')
        if not name or r['type'] != 'relation':
            continue
        isd = t.get('boundary') == 'administrative' and t.get('admin_level') == '10' and name != 'Mitte'
        isq = t.get('place') == 'square'
        if not (isd or isq) or name in names0:
            continue
        pts = [nodes[i] for m in r.get('members', []) if m.get('type') == 'way' and m['ref'] in ways for i in ways[m['ref']]['nodes'] if i in nodes]
        pts = [q for q in pts if inside(q[0], q[1])]
        if len(pts) < 3:
            continue
        cx, cz = sum(q[0] for q in pts) / len(pts), sum(q[1] for q in pts) / len(pts)
        out.append([name, round(cx, 1), round(cz, 1), 0, 0, 0 if isd else 2, 'ort' if isd else 'platz'])
    for w in ways.values():
        t = w.get('tags', {}); name = t.get('name')
        if not name:
            continue
        c = centroid(w['nodes'])
        if not c or not inside(*c):
            continue
        if t.get('place') == 'square' or (t.get('highway') == 'pedestrian' and t.get('area') == 'yes'):
            if ('platz', name) not in seen:
                seen.add(('platz', name)); out.append([name, round(c[0], 1), round(c[1], 1), 0, 0, 2, 'platz'])
        elif t.get('leisure') in ('park', 'garden') and w['nodes'][0] == w['nodes'][-1]:
            a = area_of(w['nodes'])
            if a > 3000 and ('park', name) not in seen:
                seen.add(('park', name)); out.append([name, round(c[0], 1), round(c[1], 1), 0, 0, 1 if a > 25000 else 2, 'park'])
        elif t.get('man_made') == 'bridge' and ('bruecke', name) not in seen:
            pts = np.array([(nodes[i][0], nodes[i][1]) for i in w['nodes'] if i in nodes])
            if len(pts) > 2:
                u, s_, vt = np.linalg.svd(pts - pts.mean(0))
                d = vt[0]; ang = screen_angle((0, 0), (d[0], d[1]))
                seen.add(('bruecke', name)); out.append([name, round(c[0], 1), round(c[1], 1), round(ang, 1), round(float(np.ptp(pts @ d))), 1, 'bruecke'])
    return out


def water_labels(G):
    """Rhein and Mosel: the names run along the river at a few places chosen from the water mask (distance to the shore);
    the direction is the one along which the smoothed mask does not change."""
    sm = ndimage.gaussian_filter(G.water.astype(np.float32), 70.0)
    gy, gx = np.gradient(sm)
    gyy_, gyx_ = np.gradient(gy)
    gxy_, gxx_ = np.gradient(gx)
    out = []
    for name, spots in (('Rhein', [(60, -330), (90, -900), (150, 150), (150, 500)]), ('Mosel', [(-450, -80), (-950, -20)])):
        for sx, sz in spots:
            x, z = G.snap_water(sx, sz, 150)
            c, r = G.colrow(x, z)
            # Hessian of the smoothed mask: across the river it is strongly negative, along it nearly zero
            Hm = np.array([[gxx_[r, c], gxy_[r, c]], [gxy_[r, c], gyy_[r, c]]], np.float64)
            w, v = np.linalg.eigh(Hm)
            d = v[:, np.argmin(np.abs(w))]               # (east, south) in image axes
            ang = screen_angle((0, 0), (d[0], -d[1]))
            out.append([name, round(float(x), 1), round(float(z), 1), round(ang, 1), 0, 0, 'wasser'])
    return out


def main():
    a = sys.argv[1:]
    geo, cd, outdir = a[0], a[1], a[2]
    here = os.path.dirname(os.path.abspath(__file__))
    egn = a[a.index('--eintraege') + 1] if '--eintraege' in a else os.path.join(here, 'karte_eintraege.json')
    frame = minimap.karte_frame(cd)
    G = Ground(cd)
    entries = playground_entries(cd, G) + static_entries(egn, G, cd)
    osm = load_osm(os.path.join(geo, 'osm_full.json'), cd)
    labs = labels(osm, cd, frame) + water_labels(G)
    data = {
        'version': 1,
        'frame': {'x0': frame[0], 'z0': frame[1], 'size': frame[2]},
        'stil': 'karte_stil', 'luftbild': 'karte_luftbild', 'quellen': QUELLEN,
        'kategorien': KATEGORIEN,
        'eintraege': entries,
        'beschriftungen': labs,
    }
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, 'karte_daten.json'), 'w', encoding='utf-8') as f:
        json.dump(data, f, ensure_ascii=False, separators=(',', ':'))
    from collections import Counter
    print('entries', dict(Counter(e['kat'] for e in entries)), 'labels', dict(Counter(l[6] for l in labs)),
          'bytes', os.path.getsize(os.path.join(outdir, 'karte_daten.json')))
    for e in entries:
        if e.get('start') is None:
            print('  no start:', e['id'], e.get('stellen'))


if __name__ == '__main__':
    main()
