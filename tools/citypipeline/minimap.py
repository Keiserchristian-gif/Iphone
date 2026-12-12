#!/usr/bin/env python3
"""
Map picture for the menu page "Karte" (stylised plan of the whole city region, north up).

  minimap.py <geo dir> <citydata dir> <out dir> [--px 4096] [--aerial] [--preview 1024]

Reads, all from the files the game is built from:
  citydata/city.json            region corner and size (the frame of the picture, see karte_frame below)
  citydata/tile_*.citymesh      buildings: every triangle seen from above gives the footprint
  citydata/street_*.citymesh    carriageways, pedestrian areas, squares, gravel, lawns (sub-meshes by material)
  citydata/bridge_*.citymesh    bridge decks
  citydata/water_mask.png       rivers (1 m per pixel, row 0 = north)
  citydata/terrain.raw|json     relief, drawn as a soft hill shading
  citydata/features.json        road classes (main roads are drawn warmer), tree crowns (the forests on the slopes)
  geo/osm_full.json             railways (OpenStreetMap, ODbL)
Writes into <out dir> (Assets/FPVSim/Textures/Karte/Resources):
  karte_stil.png                the plan, px x px (default 4096 x 4096, drawn at twice that size and scaled down)
  karte_luftbild.jpg            with --aerial: the aerial image (ortho.jpg), darkened and desaturated, same frame

The frame: the picture covers x in [x0, x0 + size] and z in [z0, z0 + size] of Unity (metres, origin at the Deutsches Eck
area, x east, z north); pixel (col, row) of the picture is x = x0 + col * size / px, z = z0 + size - row * size / px
(row 0 = north). x0, z0 and size come from city.json (region_sw minus the origin, and size), so the picture cannot drift
away from the game. karte_frame() is the one place that does this arithmetic; karte_data.py and the unit tests use it too.
Sources: (C) GeoBasis-DE / LVermGeoRP (dl-de/by-2-0), (C) OpenStreetMap contributors (ODbL).
"""
import glob, gzip, json, math, os, struct, sys
import numpy as np
import cv2
from PIL import Image

Image.MAX_IMAGE_PIXELS = None

# ------------------------------------------------------------------------------------------------ frame


def karte_frame(citydata):
    """(x0, z0, size) of the picture in Unity metres, from city.json."""
    c = json.load(open(os.path.join(citydata, 'city.json')))
    ox, oy = c['origin_epsg25832'][:2]
    return c['region_sw'][0] - ox, c['region_sw'][1] - oy, float(c['size'])


# ------------------------------------------------------------------------------------------------ meshes


def load_mesh(path):
    """A citymesh file: vertex positions (Unity x, y, z) and one triangle index array per sub-mesh."""
    raw = open(path, 'rb').read()
    if raw[:2] == b'\x1f\x8b':
        raw = gzip.decompress(raw)
    assert raw[:4] == b'FPVC'
    ver, nv, ns = struct.unpack('<iii', raw[4:16])
    o = 16
    counts = struct.unpack('<%di' % ns, raw[o:o + 4 * ns]); o += 4 * ns
    pos = np.frombuffer(raw, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12
    o += nv * 12                                                  # normals
    o += nv * 8 * (2 if ver >= 2 else 1)                          # uv, uv2
    subs = []
    for c in counts:
        subs.append(np.frombuffer(raw, '<u4', c, o).reshape(-1, 3)); o += c * 4
    return pos, subs


class Canvas:
    """Masks at the drawing size. x, z (Unity metres) to pixel: col = (x - x0) * s, row = (z0 + size - z) * s."""

    def __init__(self, frame, px):
        self.x0, self.z0, self.size = frame
        self.px = px
        self.s = px / self.size

    def col(self, x):
        return (np.asarray(x, np.float64) - self.x0) * self.s

    def row(self, z):
        return (self.z0 + self.size - np.asarray(z, np.float64)) * self.s

    def blank(self, dtype=np.uint8):
        return np.zeros((self.px, self.px), dtype)

    def tris(self, mask, pos, tri, value=255):
        """Fills the triangles (seen from above) into mask. Sub-pixel precision through a 4 bit shift."""
        if len(tri) == 0:
            return
        P = pos[tri]                                              # n, 3, 3
        xy = np.stack([self.col(P[..., 0]), self.row(P[..., 2])], -1)
        xy = np.round(xy * 16).astype(np.int32)
        ok = (xy[..., 0].max(1) >= 0) & (xy[..., 1].max(1) >= 0) & (xy[..., 0].min(1) < self.px * 16) & (xy[..., 1].min(1) < self.px * 16)
        polys = list(xy[ok])
        for i in range(0, len(polys), 200000):
            cv2.fillPoly(mask, polys[i:i + 200000], value, lineType=cv2.LINE_8, shift=4)

    def poly(self, mask, pts_xz, value=255, closed=True, width=0.0):
        """A polygon (filled) or a polyline of the given width in metres."""
        a = np.stack([self.col([p[0] for p in pts_xz]), self.row([p[1] for p in pts_xz])], -1)
        a = np.round(a * 16).astype(np.int32)
        if closed and width <= 0:
            cv2.fillPoly(mask, [a], value, lineType=cv2.LINE_8, shift=4)
        else:
            cv2.polylines(mask, [a], closed, value, max(1, int(round(width * self.s))), lineType=cv2.LINE_8, shift=4)


# ------------------------------------------------------------------------------------------------ colours (RGB)

LAND = (236, 233, 224)
GREEN = (205, 224, 184)
GREEN_DARK = (190, 214, 170)
WATER = (165, 204, 232)
WATER_EDGE = (118, 170, 207)
BUILD = (216, 207, 192)
BUILD_EDGE = (176, 165, 148)
ROAD = (255, 255, 255)
ROAD_EDGE = (186, 182, 172)
MAJOR = (255, 234, 168)
MAJOR_EDGE = (212, 184, 112)
PEDEST = (246, 238, 222)
PEDEST_EDGE = (214, 204, 186)
PLAZA = (244, 236, 218)
RAIL = (132, 134, 146)
BRIDGE_EDGE = (96, 108, 130)
LAWN = (200, 222, 178)

SUBS = ['asphalt', 'sett', 'paving', 'sidewalk', 'kerb', 'marking', 'concrete', 'stone', 'square', 'gravel', 'metal',
        'asphalt_rim', 'sett_rim', 'paving_rim', 'sidewalk_rim', 'concrete_rim', 'square_rim', 'gravel_rim',
        'quay', 'coping', 'plaza', 'plaza_rim', 'lawn', 'lawn_rim']
S = {n: i for i, n in enumerate(SUBS)}


def paint(img, mask, rgb):
    img[mask > 0] = rgb


def dilate(mask, r):
    if r <= 0:
        return mask
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    return cv2.dilate(mask, k)


def draw_meshes(cd, cv):
    """The mesh layers of the game (carriageways, pedestrian areas, squares, lawns, bridges, buildings) as 8-bit masks."""
    m = {k: cv.blank() for k in ('road', 'major', 'ped', 'plaza', 'lawn', 'bridge', 'build', 'sidew')}
    for f in sorted(glob.glob(os.path.join(cd, 'street_*.citymesh'))):
        pos, subs = load_mesh(f)
        for name, key in (('asphalt', 'road'), ('asphalt_rim', 'road'), ('concrete', 'road'), ('concrete_rim', 'road'),
                          ('sett', 'ped'), ('sett_rim', 'ped'), ('paving', 'ped'), ('paving_rim', 'ped'),
                          ('square', 'plaza'), ('square_rim', 'plaza'), ('plaza', 'plaza'), ('plaza_rim', 'plaza'),
                          ('gravel', 'ped'), ('gravel_rim', 'ped'), ('lawn', 'lawn'), ('lawn_rim', 'lawn'),
                          ('sidewalk', 'sidew'), ('sidewalk_rim', 'sidew')):
            cv.tris(m[key], pos, subs[S[name]])
    for f in sorted(glob.glob(os.path.join(cd, 'bridge_*.citymesh'))):
        pos, subs = load_mesh(f)
        for sub in subs:
            cv.tris(m['bridge'], pos, sub)
    for f in sorted(glob.glob(os.path.join(cd, 'tile_*.citymesh'))):
        pos, subs = load_mesh(f)
        for sub in subs:
            cv.tris(m['build'], pos, sub)
    return m


def ground_masks(cd):
    """1 m per pixel (row 0 = north): where a drone can stand (street, pedestrian area, square, lawn, sidewalk), buildings, water, bridges."""
    frame = karte_frame(cd)
    n = int(frame[2])
    cv = Canvas(frame, n)
    m = draw_meshes(cd, cv)
    wm = np.array(Image.open(os.path.join(cd, 'water_mask.png')).convert('L'))[:n, :n] > 127
    walk = (m['road'] | m['ped'] | m['plaza'] | m['lawn'] | m['sidew']) > 0
    return {'walk': walk, 'build': m['build'] > 0, 'water': wm, 'bridge': m['bridge'] > 0, 'frame': frame}


def build(geo, cd, px, ss=2):
    frame = karte_frame(cd)
    cv = Canvas(frame, px * ss)
    s = cv.s
    print('frame x0=%.1f z0=%.1f size=%.0f, %d px (%.3f m/px)' % (frame + (px, frame[2] / px)))

    m = draw_meshes(cd, cv)
    print('meshes drawn')

    # --- road classes (main roads warmer): the polylines of features.json, widened, cut with the carriageway mask
    feat = json.load(open(os.path.join(cd, 'features.json')))
    mj = cv.blank()
    for r in feat['roads']:
        if r['kind'] in ('trunk', 'primary', 'secondary') and not r['tunnel']:
            cv.poly(mj, [(p[0], p[2]) for p in r['pts']], 255, closed=False, width=14.0)
    m['major'] = cv2.bitwise_and(mj, cv2.bitwise_or(m['road'], m['bridge']))

    # --- water (1 m mask, smooth edge from a cubic upscale), vegetation
    wm = np.array(Image.open(os.path.join(cd, 'water_mask.png')).convert('L'), np.float32) / 255.0
    n = wm.shape[0]
    M = np.float32([[s, 0, 0], [0, s, 0]])
    water = cv2.warpAffine(wm, M, (cv.px, cv.px), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    water = cv2.GaussianBlur(water, (0, 0), 0.8 * s)                  # the 1 m mask would show as steps when zoomed in
    water = (water > 0.5).astype(np.uint8) * 255
    water = cv2.morphologyEx(water, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    hint = np.array(Image.open(os.path.join(cd, 'ground_hint.png')).convert('RGB'))
    lawn_h = cv2.warpAffine((hint[..., 1] > 200).astype(np.float32), M, (cv.px, cv.px), flags=cv2.INTER_LINEAR)
    m['lawn'] = cv2.bitwise_or(m['lawn'], (lawn_h > 0.5).astype(np.uint8) * 255)
    # vegetation from the aerial image (excess green at 1 m per pixel): lawns and parks light, forest and tree-covered slopes dark
    a = np.asarray(Image.open(os.path.join(cd, 'ortho.jpg')).convert('RGB').resize((n - 1, n - 1), Image.BOX)).astype(np.float32)
    exg = 2 * a[..., 1] - a[..., 0] - a[..., 2]
    lum = a.mean(-1)
    veg = (exg > 10).astype(np.uint8) * 255
    forest = ((exg > 10) & (lum < 78)).astype(np.uint8) * 255
    k5 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))
    veg = cv2.morphologyEx(cv2.morphologyEx(veg, cv2.MORPH_CLOSE, k5), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    forest = cv2.morphologyEx(cv2.morphologyEx(forest, cv2.MORPH_CLOSE, k5), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    Mv = np.float32([[s, 0, 0], [0, s, 0]])
    crowns = (cv2.warpAffine(cv2.GaussianBlur(veg, (0, 0), 1.2).astype(np.float32), Mv, (cv.px, cv.px), flags=cv2.INTER_LINEAR) > 127).astype(np.uint8) * 255
    forest = (cv2.warpAffine(cv2.GaussianBlur(forest, (0, 0), 1.5).astype(np.float32), Mv, (cv.px, cv.px), flags=cv2.INTER_LINEAR) > 127).astype(np.uint8) * 255
    print('masks done')

    # --- relief
    t = json.load(open(os.path.join(cd, 'terrain.json')))
    N = t['resolution']
    raw = np.fromfile(os.path.join(cd, 'terrain.raw'), '<u2').reshape(N, N).astype(np.float32)
    H = t['hmin'] + raw / 65535.0 * (t['hmax'] - t['hmin'])           # row 0 = south
    H = H[::-1]                                                      # row 0 = north
    H = cv2.GaussianBlur(H, (0, 0), 4.0)
    gy, gx = np.gradient(H, 1.0)                                      # metres per metre; gy along rows = southwards
    ex = 2.2
    # light from the north-west: normal (-gx, 1/ex, ...); rows grow southwards, so the northward slope is -gy
    nx, ny, nz = -gx * ex, gy * ex, np.ones_like(H)
    nl = np.sqrt(nx * nx + ny * ny + nz * nz)
    lx, ly, lz = -0.55, -0.55, 0.63                                   # towards the light: west, north, up
    shade = np.clip((nx * lx + ny * ly + nz * lz) / nl, 0, 1)
    shade = (shade - 0.62) / 0.38                                     # flat ground = 0 after this
    shade = cv2.resize(shade.astype(np.float32), (cv.px, cv.px), interpolation=cv2.INTER_LINEAR)
    print('relief done')

    # --- compose
    img = np.empty((cv.px, cv.px, 3), np.uint8)
    img[:] = LAND
    paint(img, crowns, GREEN)
    paint(img, forest, GREEN_DARK)
    paint(img, m['lawn'], LAWN)
    # relief multiplies the land (before water, roads and buildings)
    k = np.clip(1.0 + shade * 0.20, 0.86, 1.08)[..., None]
    img = np.clip(img.astype(np.float32) * k, 0, 255).astype(np.uint8)
    # water with an edge line
    paint(img, dilate(water, int(round(1.3 * s))), WATER_EDGE)
    paint(img, water, WATER)
    # rails (OpenStreetMap)
    rail = cv.blank()
    rail_in = cv.blank()
    d = json.load(open(os.path.join(geo, 'osm_full.json')))
    from pyproj import Transformer
    tr = Transformer.from_crs(4326, 25832, always_xy=True)
    ox, oy = json.load(open(os.path.join(cd, 'city.json')))['origin_epsg25832'][:2]
    nodes = {e['id']: tr.transform(e['lon'], e['lat']) for e in d['elements'] if e['type'] == 'node'}
    for e in d['elements']:
        tg = e.get('tags', {})
        if e['type'] == 'way' and tg.get('railway') in ('rail',) and tg.get('service') not in ('siding', 'yard', 'spur') and not tg.get('tunnel'):
            pts = [(nodes[i][0] - ox, nodes[i][1] - oy) for i in e['nodes'] if i in nodes]
            if len(pts) > 1:
                cv.poly(rail, pts, 255, closed=False, width=3.2)
    # pedestrian and plaza areas
    paint(img, dilate(cv2.bitwise_or(m['ped'], m['plaza']), 1), PEDEST_EDGE)
    paint(img, m['ped'], PEDEST)
    paint(img, m['plaza'], PLAZA)
    # buildings
    paint(img, dilate(m['build'], max(1, int(round(0.7 * s)))), BUILD_EDGE)
    paint(img, m['build'], BUILD)
    # carriageways over everything, with a casing
    road = cv2.bitwise_or(m['road'], m['bridge'])
    paint(img, dilate(road, max(1, int(round(0.8 * s)))), ROAD_EDGE)
    paint(img, dilate(cv2.bitwise_and(m['major'], road), max(1, int(round(0.8 * s)))), MAJOR_EDGE)
    paint(img, road, ROAD)
    paint(img, m['major'], MAJOR)
    # the rail over the ground, under the bridges
    paint(img, rail, RAIL)
    # bridges: dark casing, white deck
    br = dilate(m['bridge'], max(2, int(round(1.6 * s))))
    paint(img, br, BRIDGE_EDGE)
    paint(img, m['bridge'], ROAD)
    paint(img, cv2.bitwise_and(m['major'], m['bridge']), MAJOR)
    out = cv2.resize(img, (px, px), interpolation=cv2.INTER_AREA)
    return out, frame


def aerial(cd, px, frame):
    a = Image.open(os.path.join(cd, 'ortho.jpg')).convert('RGB')
    a = a.resize((px, px), Image.LANCZOS)
    arr = np.asarray(a).astype(np.float32)
    g = arr.mean(-1, keepdims=True)
    arr = (arr * 0.7 + g * 0.3) * 0.62                                # a little less colour, darker: markers and labels stand out
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


if __name__ == '__main__':
    args = sys.argv[1:]
    geo, cd, out = args[0], args[1], args[2]
    px = int(args[args.index('--px') + 1]) if '--px' in args else 4096
    prev = int(args[args.index('--preview') + 1]) if '--preview' in args else 0
    os.makedirs(out, exist_ok=True)
    img, frame = build(geo, cd, px)
    im = Image.fromarray(img)
    if prev:
        im.resize((prev, prev), Image.LANCZOS).save(os.path.join(out, 'preview.png'))
    else:
        im.save(os.path.join(out, 'karte_stil.png'), optimize=True)
        print('karte_stil.png', os.path.getsize(os.path.join(out, 'karte_stil.png')) // 1024, 'KB')
    if '--aerial' in args:
        aerial(cd, px, frame).save(os.path.join(out, 'karte_luftbild.jpg'), quality=90, subsampling=0)
        print('karte_luftbild.jpg', os.path.getsize(os.path.join(out, 'karte_luftbild.jpg')) // 1024, 'KB')
