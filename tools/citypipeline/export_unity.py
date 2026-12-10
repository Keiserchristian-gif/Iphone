#!/usr/bin/env python3
"""
Koblenz Altstadt -> Unity data (FPV Sim).

Reads the raw open data (LVermGeo RLP LoD2, DGM1, DOM1, DOP20; OpenStreetMap) and writes:
  terrain.raw / terrain.json   2305x2305 uint16 heightmap at 1 m, row 0 = south (Unity resamples it to 2049)
  ortho.jpg                    9216x9216 aerial image at 0.25 m, row 0 = north (image order)
  tile_<i>_<j>.citymesh        buildings per 256 m tile (walls by plaster colour + roofs)
  features.json                trees, roads, cable car in Unity coordinates
  city.json                    region, origin, attribution

Unity coordinates: X = east - OX, Y = height - OZ, Z = north - OY  (left-handed, y up).
Usage: export_unity.py <geo dir> <out dir> [--only buildings,...]
  --only: export just these parts (terrain, ortho, buildings, features, city) and keep the other files.
  Trees in features.json are never regenerated when features are exported with --only (they stay as they are).
"""
import glob, json, os, struct, sys
import numpy as np
import mapbox_earcut as ec
import buildings
import facade_detail
import tifffile
from lxml import etree
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
OX, OY, OZ = 400880.0, 5580100.0, 60.0          # origin near the Deutsches Eck
SIZE = 2304                                      # metres, square region (9 tiles of 256 m)
RX0, RY0 = 399480.0, 5578696.0                   # south-west corner; west to the Europabrücke, north edge = the DGM tiles (5581000)
OLD_RX0 = 399736.0                               # west edge of the first 2048 m region (its trees are kept as they are)
RX1, RY1 = RX0 + SIZE, RY0 + SIZE
TILE = 256
NT = SIZE // TILE
WALL_COLOURS = 8
G = '{http://www.opengis.net/gml}'
B = '{http://www.opengis.net/citygml/building/1.0}'

geo, out = sys.argv[1], sys.argv[2]
ONLY = None
if '--only' in sys.argv:
    ONLY = set(sys.argv[sys.argv.index('--only') + 1].split(','))


def want(part):
    return ONLY is None or part in ONLY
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
if want('terrain'):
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
if want('ortho') and not os.path.exists(ortho_path):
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

# ---------------------------------------------------------------- buildings (LoD2), see buildings.py
U.ox, U.oy, U.oz = OX, OY, OZ
if want('buildings'):
    for old in glob.glob(os.path.join(out, 'tile_*.citymesh')):
        os.remove(old)
    tile_info = buildings.export(sorted(glob.glob(os.path.join(geo, 'LoD2_32_*_2_RP.gml'))), (RX0, RY0, RX1, RY1),
                                 dgm, U, out, wall_colours=WALL_COLOURS, tile=TILE, size=SIZE,
                                 osm_path=os.path.join(geo, 'osm_full.json'),
                                 features_path=os.path.join(out, 'features.json'))
    print('tiles', len(tile_info), 'tris', sum(t['tris'] for t in tile_info))
else:
    tile_info = json.load(open(os.path.join(out, 'city.json')))['tiles']

# ---------------------------------------------------------------- vegetation + OSM features
def make_trees(x_max=None, seed=11):
    rng = np.random.default_rng(seed)
    dom = mosaic(os.path.join(geo, 'dom', 'dom1_32_*_*_1_rp_2024.tif'))
    nd = dom - dgm
    ortho_small = np.asarray(Image.open(ortho_path).resize((SIZE, SIZE)), np.float32)  # 1 m/px, row 0 = north
    trees = []
    step = 5
    for yy in range(int(RY0) + step, int(RY1) - step, step):
        for xx in range(int(RX0) + step, int(x_max if x_max else RX1) - step, step):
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

    return trees


if ONLY is not None and 'trees' in ONLY:
    trees = make_trees()
elif ONLY is not None and 'trees_west' in ONLY:
    # the strip added in the west gets new trees; the ones in the first region stay exactly as they are
    old = [t for t in json.load(open(os.path.join(out, 'features.json')))['trees'] if t[0] + OX >= OLD_RX0 - 2.5]
    trees = old + [t for t in make_trees(x_max=OLD_RX0, seed=12) if t[0] + OX < OLD_RX0 - 2.5]
else:   # trees stay exactly as they are (see TreeField); only an explicit --only trees remakes them
    trees = json.load(open(os.path.join(out, 'features.json')))['trees']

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
    'wall_colours': facade_detail.N_FACADE, 'water_level': 0.75, 'tiles': tile_info,
    'building_materials': facade_detail.materials(), 'facade_styles': facade_detail.style_table(),
    'spawn': [-15.0, 0.0, 15.0, 217.0],   # on the plaza, looking at the monument (x, -, z, yaw)
    'landmarks': {'deutsches_eck': [-60.0, -45.0], 'spitze': [0.0, 30.0]},
    'attribution': '©GeoBasis-DE / LVermGeoRP (2026), dl-de/by-2-0, www.lvermgeo.rlp.de; © OpenStreetMap-Mitwirkende (ODbL)',
}, open(os.path.join(out, 'city.json'), 'w'), indent=1)
print('done')
