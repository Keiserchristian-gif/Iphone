#!/usr/bin/env python3
"""
Koblenz Altstadt -> Unity data (FPV Sim).

Reads the raw open data (LVermGeo RLP LoD2, DGM1, DOM1, DOP20; OpenStreetMap) and writes:
  terrain.raw / terrain.json   2049x2049 uint16 heightmap at 1 m, row 0 = south
  ortho.jpg                    8192x8192 aerial image at 0.25 m, row 0 = north (image order)
  tile_<i>_<j>.citymesh        buildings per 256 m tile (walls by plaster colour + roofs)
  features.json                trees, roads, cable car in Unity coordinates
  city.json                    region, origin, attribution

Unity coordinates: X = east - OX, Y = height - OZ, Z = north - OY  (left-handed, y up).
Usage: export_unity.py <geo dir> <out dir>
"""
import glob, json, os, struct, sys
import numpy as np
import mapbox_earcut as ec
import tifffile
from lxml import etree
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
OX, OY, OZ = 400880.0, 5580100.0, 60.0          # origin near the Deutsches Eck
SIZE = 2048                                      # metres, square region
RX0, RY0 = 399736.0, 5578724.0                   # south-west corner
RX1, RY1 = RX0 + SIZE, RY0 + SIZE
TILE = 256
NT = SIZE // TILE
WALL_COLOURS = 8
G = '{http://www.opengis.net/gml}'
B = '{http://www.opengis.net/citygml/building/1.0}'

geo, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)


def U(p):
    """EPSG:25832 (x, y, z) -> Unity (X, Y, Z)."""
    p = np.asarray(p, np.float64)
    return np.stack([p[..., 0] - OX, p[..., 2] - OZ, p[..., 1] - OY], -1)


# ---------------------------------------------------------------- terrain (DGM1)
def mosaic(pattern, x0=399000, y1=5581000, n=3000):
    H = np.full((n, n), np.nan, np.float32)
    for f in glob.glob(pattern):
        p = os.path.basename(f).split('_')
        tx, ty = int(p[2]), int(p[3])
        r0 = (y1 // 1000 - ty - 1) * 1000
        c0 = (tx - x0 // 1000) * 1000
        H[r0:r0 + 1000, c0:c0 + 1000] = tifffile.imread(f)
    return H


dgm = mosaic(os.path.join(geo, 'dgm1_32_*_*_1_rp_2024.tif'))
# rows of the mosaic run north->south starting at y=5581000; columns east from x=399000
r_n = int(5581000 - RY1); c_w = int(RX0 - 399000)
hm = dgm[r_n:r_n + SIZE + 1, c_w:c_w + SIZE + 1][::-1]  # flip: row 0 = south
if np.isnan(hm).any():
    hm = np.where(np.isnan(hm), np.nanmin(hm), hm)
hmin, hmax = float(hm.min()), float(hm.max())
q = np.round((hm - hmin) / (hmax - hmin) * 65535).astype('<u2')
q.tofile(os.path.join(out, 'terrain.raw'))
json.dump({'resolution': SIZE + 1, 'size': SIZE, 'x0': RX0 - OX, 'z0': RY0 - OY,
           'hmin': hmin - OZ, 'hmax': hmax - OZ}, open(os.path.join(out, 'terrain.json'), 'w'), indent=1)
print('terrain', q.shape, hmin, hmax)


def ground(x, y):
    r = int(5581000 - y); c = int(x - 399000)
    if 0 <= r < 3000 and 0 <= c < 3000 and not np.isnan(dgm[r, c]):
        return float(dgm[r, c])
    return OZ


# ---------------------------------------------------------------- aerial image (DOP20)
RES = 0.25
NPX = int(SIZE / RES)
ortho_path = os.path.join(out, 'ortho.jpg')
if not os.path.exists(ortho_path):
    canvas = Image.new('RGB', (NPX, NPX))
    for f in sorted(glob.glob(os.path.join(geo, 'dop20rgb_32_*_2_rp_2025.jp2'))):
        p = os.path.basename(f).split('_')
        tx, ty = int(p[2]) * 1000, int(p[3]) * 1000
        # does the 2 km tile touch the region?
        if tx + 2000 <= RX0 or tx >= RX1 or ty + 2000 <= RY0 or ty >= RY1:
            continue
        im = Image.open(f); im.load()
        im = im.resize((int(2000 / RES), int(2000 / RES)), Image.LANCZOS)
        canvas.paste(im, (int((tx - RX0) / RES), int((RY1 - (ty + 2000)) / RES)))
        print('ortho tile', os.path.basename(f))
    canvas.save(ortho_path, quality=88)
print('ortho', NPX)

# ---------------------------------------------------------------- buildings (LoD2)


def ring_pts(r):
    pl = r.find('.//' + G + 'posList')
    if pl is None:
        return None
    v = np.array(pl.text.split(), float).reshape(-1, 3)
    if np.allclose(v[0], v[-1]):
        v = v[:-1]
    return v if len(v) >= 3 else None


def newell(ring):
    n = np.zeros(3)
    for i in range(len(ring)):
        a, b = ring[i], ring[(i + 1) % len(ring)]
        n += [(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])]
    l = np.linalg.norm(n)
    return n / l if l > 1e-9 else None


def triangulate(ext, holes, n):
    P = np.vstack([ext] + holes)
    ax = int(np.argmax(np.abs(n)))
    keep = [i for i in range(3) if i != ax]
    rings = np.cumsum([len(ext)] + [len(h) for h in holes]).astype(np.uint32)
    idx = ec.triangulate_float64(P[:, keep].astype(np.float64), rings)
    if len(idx) == 0:
        return None
    return P, idx.reshape(-1, 3)


class TileMesh:
    def __init__(self):
        self.pos, self.nrm, self.uv = [], [], []
        self.sub = [[] for _ in range(WALL_COLOURS + 1)]
        self.count = 0

    def add(self, sub, P, I, n, uv):
        base = self.count
        self.pos.append(P); self.nrm.append(np.repeat([n], len(P), 0)); self.uv.append(uv)
        self.sub[sub].append(I + base)
        self.count += len(P)

    def write(self, path):
        pos = np.vstack(self.pos).astype('<f4'); nrm = np.vstack(self.nrm).astype('<f4'); uv = np.vstack(self.uv).astype('<f4')
        subs = [np.vstack(s).astype('<u4').ravel() if s else np.zeros(0, '<u4') for s in self.sub]
        with open(path, 'wb') as f:
            f.write(b'FPVC'); f.write(struct.pack('<iii', 1, len(pos), len(subs)))
            for s in subs:
                f.write(struct.pack('<i', len(s)))
            f.write(pos.tobytes()); f.write(nrm.tobytes()); f.write(uv.tobytes())
            for s in subs:
                f.write(s.tobytes())
        return len(pos), sum(len(s) for s in subs) // 3


tiles = {}
nb = 0
rng = np.random.default_rng(11)
for f in sorted(glob.glob(os.path.join(geo, 'LoD2_32_*_2_RP.gml'))):
    for ev, el in etree.iterparse(f, tag=B + 'Building'):
        polys = []  # (kind, ext, holes)
        for kind, tag in (('wall', 'WallSurface'), ('roof', 'RoofSurface'), ('ground', 'GroundSurface')):
            for s in el.iter(B + tag):
                for poly in s.iter(G + 'Polygon'):
                    e = poly.find(G + 'exterior')
                    if e is None:
                        continue
                    ext = ring_pts(e)
                    if ext is None:
                        continue
                    holes = [h for h in (ring_pts(i) for i in poly.findall(G + 'interior')) if h is not None]
                    polys.append((kind, ext, holes))
        el.clear()
        while el.getprevious() is not None:
            del el.getparent()[0]
        if not polys:
            continue
        allp = np.vstack([p[1] for p in polys])
        cx, cy = allp[:, 0].mean(), allp[:, 1].mean()
        if not (RX0 < cx < RX1 and RY0 < cy < RY1):
            continue
        nb += 1
        ti, tj = int((cx - RX0) // TILE), int((cy - RY0) // TILE)
        tm = tiles.setdefault((ti, tj), TileMesh())
        base_z = allp[:, 2].min()
        centroid = U(np.array([cx, cy, allp[:, 2].mean()]))
        colour = int(rng.integers(0, WALL_COLOURS))
        for kind, ext, holes in polys:
            if kind == 'ground':
                continue
            n = newell(ext)
            if n is None:
                continue
            r = triangulate(ext, holes, n)
            if r is None:
                continue
            P, I = r
            L = U(P)
            nu = np.array([n[0], n[2], n[1]])  # normal in Unity axes
            if kind == 'wall':
                if np.dot(nu, L.mean(0) - centroid) < 0:
                    nu = -nu
                h = np.array([nu[2], 0.0, -nu[0]]); hl = np.linalg.norm(h)
                h = h / hl if hl > 1e-6 else np.array([1.0, 0, 0])
                uv = np.stack([L @ h, P[:, 2] - base_z], 1)
                sub = colour
            else:
                if nu[1] < 0:
                    nu = -nu
                uv = np.stack([(P[:, 0] - RX0) / SIZE, (P[:, 1] - RY0) / SIZE], 1)
                sub = WALL_COLOURS
            # winding: Unity front face normal = cross(b-a, c-a)
            a, b, c = L[I[:, 0]], L[I[:, 1]], L[I[:, 2]]
            flip = np.einsum('ij,j->i', np.cross(b - a, c - a), nu) < 0
            I = I.copy(); I[flip] = I[flip][:, [0, 2, 1]]
            tm.add(sub, L, I, nu, uv)

tile_info = []
for (i, j), tm in sorted(tiles.items()):
    v, t = tm.write(os.path.join(out, f'tile_{i}_{j}.citymesh'))
    tile_info.append({'i': i, 'j': j, 'verts': v, 'tris': t})
print('buildings', nb, 'tiles', len(tile_info), 'tris', sum(t['tris'] for t in tile_info))

# ---------------------------------------------------------------- vegetation + OSM features
dom = mosaic(os.path.join(geo, 'dom', 'dom1_32_*_*_1_rp_2024.tif'))
nd = dom - dgm
ortho_small = np.asarray(Image.open(ortho_path).resize((SIZE, SIZE)), np.float32)  # 1 m/px, row 0 = north
trees = []
step = 5
for yy in range(int(RY0) + step, int(RY1) - step, step):
    for xx in range(int(RX0) + step, int(RX1) - step, step):
        jx = xx + rng.uniform(-2, 2); jy = yy + rng.uniform(-2, 2)
        r = int(5581000 - jy); c = int(jx - 399000)
        h = nd[r, c]
        if not (3.0 < h < 35):
            continue
        R, Gc, Bc = ortho_small[int(RY1 - jy), int(jx - RX0)]
        if 2 * Gc - R - Bc < 12 or Gc < 45:
            continue
        if np.nanstd(nd[r - 2:r + 3, c - 2:c + 3]) < 0.4:
            continue
        if dgm[r, c] - OZ < 2.0:
            continue
        trees.append([round(jx - OX, 2), round(float(dgm[r, c]) - OZ, 2), round(jy - OY, 2), round(float(h), 1)])

from pyproj import Transformer
d = json.load(open(os.path.join(geo, 'osm.json')))
t = Transformer.from_crs(4326, 25832, always_xy=True)
nodes = {e['id']: t.transform(e['lon'], e['lat']) for e in d['elements'] if e['type'] == 'node' and 'lon' in e}
roads, cable = [], []
for e in d['elements']:
    if e['type'] != 'way' or 'tags' not in e:
        continue
    tg = e['tags']
    pts = [nodes[n] for n in e['nodes'] if n in nodes]
    pts = [(x, y) for x, y in pts if RX0 < x < RX1 and RY0 < y < RY1]
    if len(pts) < 2:
        continue
    up = [[round(x - OX, 2), round(ground(x, y) - OZ, 2), round(y - OY, 2)] for x, y in pts]
    hw = tg.get('highway')
    if hw in ('primary', 'secondary', 'tertiary', 'residential', 'unclassified', 'trunk', 'living_street', 'service', 'pedestrian'):
        lanes = tg.get('lanes', '2').split(';')[0]
        roads.append({'kind': hw, 'lanes': int(lanes) if lanes.isdigit() else 2, 'oneway': tg.get('oneway') == 'yes',
                      'bridge': tg.get('bridge') == 'yes', 'tunnel': tg.get('tunnel') == 'yes', 'pts': up})
    if 'aerialway' in tg:
        cable.append({'name': tg.get('name', ''), 'pts': up})
json.dump({'trees': trees, 'roads': roads, 'cable': cable}, open(os.path.join(out, 'features.json'), 'w'))
print('trees', len(trees), 'roads', len(roads), 'cable', len(cable))

json.dump({
    'origin_epsg25832': [OX, OY, OZ], 'region_sw': [RX0, RY0], 'size': SIZE, 'tile': TILE,
    'wall_colours': WALL_COLOURS, 'water_level': 0.75, 'tiles': tile_info,
    'spawn': [-15.0, 0.0, 15.0, 217.0],   # on the plaza, looking at the monument (x, -, z, yaw)
    'landmarks': {'deutsches_eck': [-60.0, -45.0], 'spitze': [0.0, 30.0]},
    'attribution': '©GeoBasis-DE / LVermGeoRP (2026), dl-de/by-2-0, www.lvermgeo.rlp.de; © OpenStreetMap-Mitwirkende (ODbL)',
}, open(os.path.join(out, 'city.json'), 'w'), indent=1)
print('done')
