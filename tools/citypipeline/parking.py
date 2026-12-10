#!/usr/bin/env python3
"""
Parked cars for the city, and the aerial image without them.

  parking.py <geo dir> <citydata dir>

Reads geo/osm_full.json (complete OSM extract of the region), geo/ortho_raw.jpg (the untouched aerial image,
0.25 m/px, row 0 = north) and citydata/terrain.raw|json, citydata/features.json (trees). Writes

  citydata/parked.json   {"cars": [[x, y, z, yaw_deg, type, paint], ...]} in Unity coordinates;
                         type 0 small car, 1 saloon, 2 van (the traffic models); paint = Traffic.PaintColours index
  citydata/ortho.jpg     the aerial image with the cars painted out on every carriageway and car park

Where cars stand:
  * kerbside parking mapped in OSM (parking:left|right|both = lane, street_side, on_kerb, half_on_kerb, with
    :orientation parallel / diagonal / perpendicular),
  * car parks (amenity=parking, surface and street_side areas; not underground or multi-storey): stalls 2.5 x 5 m in
    rows along the area's long side,
  * on other residential streets only where the aerial image shows a car at the kerb.
A slot is taken when the aerial image shows a car there; mapped spaces are also filled at random to a plausible
occupancy (cars under tree crowns are hidden in the photo). No car may touch a building, a tree trunk or another car,
and none stands within 9 m of a junction or 5 m of a pedestrian crossing.
"""
import json, math, os, sys
from collections import defaultdict
import numpy as np
from PIL import Image
import cv2
from pyproj import Transformer
from shapely.geometry import Polygon, Point, LineString, box
from shapely.affinity import rotate, translate
from shapely.strtree import STRtree
from shapely.ops import unary_union

OX, OY, OZ = 400880.0, 5580100.0, 60.0
RX0, RY0, SIZE, RES = 399480.0, 5578696.0, 2304.0, 0.25    # as export_unity.py
RX1, RY1 = RX0 + SIZE, RY0 + SIZE

DRIVE = {'primary', 'secondary', 'tertiary', 'residential', 'unclassified', 'living_street', 'service', 'trunk'}
HALF = {'trunk': 5.5, 'primary': 5.0, 'secondary': 4.75, 'tertiary': 4.25, 'residential': 3.6,
        'unclassified': 3.4, 'living_street': 3.0, 'service': 2.5}
KERB_STREETS = {'tertiary', 'residential', 'unclassified', 'living_street'}
TYPES = [(3.9, 1.74), (4.65, 1.82), (5.3, 1.98)]          # length, width (Traffic.CarMesh)
TYPE_SHARE = [0.40, 0.48, 0.12]
PAINT = np.array([[0.90, 0.90, 0.89], [0.04, 0.04, 0.05], [0.62, 0.64, 0.66], [0.27, 0.28, 0.30],
                  [0.06, 0.11, 0.26], [0.55, 0.05, 0.06]])
PAINT_SHARE = np.array([25, 20, 20, 20, 8, 7], float) / 100


def load_osm(path):
    d = json.load(open(path))
    els = d['elements']
    t = Transformer.from_crs(4326, 25832, always_xy=True)
    nodes, ntags, ways = {}, {}, []
    for e in els:
        if e['type'] == 'node':
            nodes[e['id']] = t.transform(e['lon'], e['lat'])
            if e.get('tags'):
                ntags[e['id']] = e['tags']
    for e in els:
        if e['type'] == 'way':
            ways.append(e)
    return nodes, ntags, ways


def to_u(x, y):
    return x - OX, y - OY      # Unity x, z


class Ground:
    def __init__(self, d):
        t = json.load(open(os.path.join(d, 'terrain.json')))
        n = t['resolution']
        raw = np.fromfile(os.path.join(d, 'terrain.raw'), '<u2').reshape(n, n).astype(np.float32)
        self.H = t['hmin'] + raw / 65535 * (t['hmax'] - t['hmin'])
        self.n, self.x0, self.z0 = n, t['x0'], t['z0']

    def __call__(self, x, z):
        c = min(max(x - self.x0, 0), self.n - 1.001); r = min(max(z - self.z0, 0), self.n - 1.001)
        c0, r0 = int(c), int(r); tx, ty = c - c0, r - r0
        H = self.H
        return float((H[r0, c0] * (1 - tx) + H[r0, c0 + 1] * tx) * (1 - ty) + (H[r0 + 1, c0] * (1 - tx) + H[r0 + 1, c0 + 1] * tx) * ty)


class Aerial:
    """The untouched aerial image; samples an oriented rectangle (Unity x/z, yaw, length, width)."""
    def __init__(self, path):
        self.img = np.asarray(Image.open(path).convert('RGB'))
        self.lum = cv2.cvtColor(self.img, cv2.COLOR_RGB2GRAY).astype(np.float32)

    def px(self, x, z):
        # Unity x/z -> pixel column/row (row 0 = north)
        return (x + OX - RX0) / RES, (RY1 - (z + OY)) / RES

    def rect(self, x, z, yaw, length, width, step=0.25):
        f = np.array([math.sin(math.radians(yaw)), math.cos(math.radians(yaw))])
        s = np.array([f[1], -f[0]])
        us = np.arange(-length / 2, length / 2 + 1e-6, step)
        vs = np.arange(-width / 2, width / 2 + 1e-6, step)
        U, V = np.meshgrid(us, vs)
        X = x + U * f[0] + V * s[0]
        Z = z + U * f[1] + V * s[1]
        c, r = self.px(X, Z)
        c = np.clip(c.astype(int), 0, self.img.shape[1] - 1); r = np.clip(r.astype(int), 0, self.img.shape[0] - 1)
        return self.img[r, c].reshape(-1, 3).astype(np.float32), self.lum[r, c].ravel()

    def car_score(self, x, z, yaw, ref):
        """How much a car-sized rectangle differs from the asphalt next to it: contrast and colour distance."""
        rgb, lum = self.rect(x, z, yaw, 4.2, 1.7)
        green = np.mean((rgb[:, 1] > rgb[:, 0] + 6) & (rgb[:, 1] > rgb[:, 2] + 6))
        if green > 0.35:
            return 0.0, rgb.mean(0), True                  # tree crown: the photo can't tell
        d = np.linalg.norm(rgb.mean(0) - ref)
        return float(np.std(lum) * 0.6 + d * 0.8), rgb.mean(0), False


KERB_T, KERB_STRICT_T, LOT_T = 30.0, 38.0, 30.0     # photo score: a car is there (see slot() in main)


def offset_line(pts, d):
    """Polyline pts (N x 2) offset d metres to the right (positive) of its direction."""
    out = []
    n = len(pts)
    for i in range(n):
        a = pts[max(i - 1, 0)]; b = pts[min(i + 1, n - 1)]
        t = b - a; tl = np.linalg.norm(t)
        if tl < 1e-6:
            out.append(pts[i]); continue
        t /= tl
        out.append(pts[i] + np.array([t[1], -t[0]]) * d)
    return np.array(out)


def walk(pts, spacing, start=0.0):
    """Points every `spacing` metres along a polyline with their heading (yaw, degrees from +z towards +x)."""
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    cum = np.concatenate([[0], np.cumsum(seg)])
    total = cum[-1]
    s = start
    while s <= total:
        i = min(np.searchsorted(cum, s, 'right') - 1, len(seg) - 1)
        if seg[i] < 1e-6:
            s += spacing; continue
        t = (s - cum[i]) / seg[i]
        p = pts[i] + (pts[i + 1] - pts[i]) * t
        d = (pts[i + 1] - pts[i]) / seg[i]
        yield s, total, p, math.degrees(math.atan2(d[0], d[1]))
        s += spacing


def footprint(x, z, yaw, length, width, pad=0.0):
    r = box(-(width / 2 + pad), -(length / 2 + pad), width / 2 + pad, length / 2 + pad)
    # box is in (side, forward); yaw is clockwise from +z, shapely rotates counter-clockwise in (x, z)
    return translate(rotate(r, -yaw, origin=(0, 0)), x, z)


def main(geo, out):
    rng = np.random.default_rng(7)
    nodes, ntags, ways = load_osm(os.path.join(geo, 'osm_full.json'))
    ground = Ground(out)
    aerial = Aerial(os.path.join(geo, 'ortho_raw.jpg'))
    trees = json.load(open(os.path.join(out, 'features.json')))['trees']

    def upts(w):
        p = [to_u(*nodes[n]) for n in w['nodes'] if n in nodes]
        return np.array(p)

    # obstacles: buildings (OSM outlines), tree trunks
    blds = []
    for w in ways:
        tg = w.get('tags', {})
        if 'building' in tg or 'building:part' in tg:
            p = upts(w)
            if len(p) >= 4:
                pg = Polygon(p)
                if pg.is_valid and pg.area > 4:
                    blds.append(pg)
    btree = STRtree(blds)
    trunk = STRtree([Point(t[0], t[2]).buffer(0.8) for t in trees])

    # junctions and crossings: no parking there
    use = defaultdict(int)
    roads = []
    for w in ways:
        tg = w.get('tags', {})
        if tg.get('highway') in DRIVE and tg.get('area') != 'yes':
            if tg.get('highway') == 'service' and tg.get('service') in ('driveway', 'drive-through', 'emergency_access'):
                continue
            roads.append(w)
            for i, n in enumerate(w['nodes']):
                use[n] += 2 if i in (0, len(w['nodes']) - 1) else 1
    no_park = [Point(*to_u(*nodes[n])).buffer(9.0) for n, k in use.items() if k >= 3 and n in nodes]
    no_park += [Point(*to_u(*nodes[n])).buffer(5.0) for n, tg in ntags.items()
                if tg.get('highway') in ('crossing', 'traffic_signals') or tg.get('crossing')]
    no_park = unary_union(no_park)

    placed = []            # (footprint, record)
    ptree_items = []

    def free(fp):
        if fp.intersects(no_park):
            return False
        for i in btree.query(fp):
            if blds[i].intersects(fp):
                return False
        if len(trunk.query(fp, predicate='intersects')):
            return False
        for g in ptree_items:
            if g.intersects(fp):
                return False
        return True

    def place(x, z, yaw, typ, paint):
        fp = footprint(x, z, yaw, TYPES[typ][0], TYPES[typ][1], 0.25)
        if not free(fp):
            return False
        ptree_items.append(fp)
        y = min(ground(px, pz) for px, pz in np.array(fp.exterior.coords)[:4])
        placed.append([round(x, 2), round(y - OZ, 3), round(z, 2), round(yaw % 360, 1), typ, paint])
        return True

    def pick_type(rng_):
        return int(rng_.choice(3, p=TYPE_SHARE))

    def pick_paint(rgb=None):
        if rgb is not None:
            # the paint nearest to the colour in the photo (the photo is a bit darker and warmer than paint)
            c = np.clip(rgb / 255.0 * 1.15, 0, 1)
            return int(np.argmin(np.linalg.norm(PAINT - c, axis=1)))
        return int(rng.choice(len(PAINT), p=PAINT_SHARE))


    stats = defaultdict(int)

    # ------------------------------------------------------------ where cars can stand (and the photo is retouched)
    img = aerial.img
    r_, g_, b_ = (img[..., k].astype(np.int16) for k in range(3))
    green = (g_ > r_ + 6) & (g_ > b_ + 4)
    region = np.zeros(aerial.lum.shape, np.uint8)

    def fill(mask, pg, value=255):
        for g in getattr(pg, 'geoms', [pg]):
            if g.is_empty:
                continue
            c, r = aerial.px(*np.array(g.exterior.coords).T)
            cv2.fillPoly(mask, [np.stack([c, r], 1).astype(np.int32)], value)

    for w in roads:
        p = upts(w)
        if len(p) >= 2:
            fill(region, LineString(p).buffer(HALF.get(w['tags']['highway'], 3.0) + 2.4, cap_style=2))
    lots = []
    for w in ways:
        tg = w.get('tags', {})
        if tg.get('amenity') == 'parking' and tg.get('parking') not in ('underground', 'multi-storey', 'rooftop'):
            p = upts(w)
            if len(p) >= 4:
                pg = Polygon(p).buffer(0)
                if not pg.is_empty and pg.area >= 20:
                    lots.append(pg)
                    fill(region, pg.buffer(0.5))
    for b in blds:
        fill(region, b, 0)

    def slot(x, z, yaw):
        """How much a car-sized rectangle stands out from the ring around it (a car seen from above); None where
        tree crowns hide the ground."""
        rin, lin = aerial.rect(x, z, yaw, 4.2, 1.7)
        if np.mean((rin[:, 1] > rin[:, 0] + 6) & (rin[:, 1] > rin[:, 2] + 4)) > 0.3:
            return None, None
        rout, _ = aerial.rect(x, z, yaw, 5.6, 2.9)
        ring = (rout.sum(0) - rin.sum(0)) / max(len(rout) - len(rin), 1)
        m = rin.mean(0)
        return float(np.linalg.norm(m - ring) + 0.6 * np.std(lin)), m

    scores = defaultdict(list)

    # ------------------------------------------------------------ kerbside parking along roads
    for w in roads:
        tg = w['tags']; kind = tg['highway']
        p = upts(w)
        if len(p) < 2:
            continue
        try:
            half = float(tg.get('width', '').replace(' m', '')) / 2
        except ValueError:
            half = HALF.get(kind, 3.0)
        oneway = tg.get('oneway') == 'yes'
        lanes = int(tg['lanes']) if tg.get('lanes', '').isdigit() else (1 if oneway else 2)
        # a parked car's inner side stays clear of the traffic lanes (Traffic.cs: lanes 1.7 m right of the centre)
        min_off = (lanes - 1) * 1.6 + 1.9 if oneway else 1.7 + 3.2 * (max(lanes // 2, 1) - 1) + 1.85
        # the lane itself as the "no car" reference for the photo test
        for s_, total, pt, yaw in walk(p, 23.0, 5.0):
            sc, _ = slot(pt[0], pt[1], yaw)
            if sc is not None:
                scores['lane'].append(sc)
        for side, sgn in (('left', -1), ('right', 1)):
            mode = tg.get(f'parking:{side}', tg.get('parking:both', tg.get('parking:lane:' + side, tg.get('parking:lane:both'))))
            orient = tg.get(f'parking:{side}:orientation', tg.get('parking:both:orientation', 'parallel'))
            if mode in ('no', 'separate', 'no_parking', 'no_stopping', 'fire_lane'):
                continue
            tagged = mode in ('lane', 'street_side', 'on_kerb', 'half_on_kerb', 'shoulder', 'parallel', 'diagonal', 'perpendicular')
            if mode in ('parallel', 'diagonal', 'perpendicular'):
                orient = mode
            if not tagged and kind not in KERB_STREETS:
                continue
            if orient == 'perpendicular':
                off, spacing, turn = half + 2.6, 2.5, 90
            elif orient == 'diagonal':
                off, spacing, turn = half + 1.9, 3.3, 45
            else:
                base = {'on_kerb': half + 0.4, 'half_on_kerb': half - 0.1, 'street_side': half + 1.0}.get(mode, half - 1.0)
                off, spacing, turn = max(base, min_off), 5.7, 0
            q = offset_line(p, sgn * off)
            for s_, total, pt, yaw in walk(q, spacing, start=spacing / 2):
                if s_ < 4 or total - s_ < 4:
                    continue
                cyaw = yaw + turn * sgn + (180 if rng.random() < 0.5 else 0)
                sc, rgb = slot(pt[0], pt[1], cyaw)
                if sc is not None:
                    scores['kerb_tagged' if tagged else 'kerb'].append(sc)
                if tagged:
                    take = (rng.random() < 0.6) if sc is None else (sc > KERB_T or rng.random() < 0.15)
                else:
                    take = sc is not None and sc > KERB_STRICT_T
                if take and place(pt[0], pt[1], cyaw, pick_type(rng), pick_paint(rgb if sc is not None and sc > KERB_T else None)):
                    stats['kerb_mapped' if tagged else 'kerb_photo'] += 1

    # ------------------------------------------------------------ car parks
    for pg in lots:
        rr = pg.minimum_rotated_rectangle
        rc = np.array(rr.exterior.coords)[:4]
        e1, e2 = rc[1] - rc[0], rc[2] - rc[1]
        long_v, short_l = (e1, np.linalg.norm(e2)) if np.linalg.norm(e1) >= np.linalg.norm(e2) else (e2, np.linalg.norm(e1))
        axis = long_v / np.linalg.norm(long_v)
        ayaw = math.degrees(math.atan2(axis[0], axis[1]))
        inner = pg.buffer(-0.2)
        cx, cz = np.array(rr.centroid.coords[0])
        side = np.array([axis[1], -axis[0]])
        # rows across the short side: stalls (5 m) / aisle (6 m) / stalls ... ; a narrow area is one parallel row
        if short_l < 4.2:
            rows = [(0.0, 0)]; spacing = 5.7
        elif short_l < 8.0:
            rows = [(0.0, 90)]; spacing = 2.5
        else:
            rows = []; v = -short_l / 2 + 2.7; k = 0
            while v < short_l / 2 - 2.3:
                rows.append((v, 90)); v += 5.0 if k % 2 == 0 else 11.0
                k += 1
            spacing = 2.5
        L = np.linalg.norm(long_v)
        for v, turn in rows:
            for u in np.arange(-L / 2 + spacing / 2, L / 2, spacing):
                x, z = cx + axis[0] * u + side[0] * v, cz + axis[1] * u + side[1] * v
                yaw = ayaw + turn + (180 if rng.random() < 0.5 else 0)
                if not inner.contains(footprint(x, z, yaw, 4.8 if turn else 5.4, 2.3)):
                    continue
                sc, rgb = slot(x, z, yaw)
                if sc is not None:
                    scores['lot'].append(sc)
                take = (rng.random() < 0.55) if sc is None else (sc > LOT_T or rng.random() < 0.2)
                if take and place(x, z, yaw, pick_type(rng), pick_paint(rgb if sc is not None and sc > LOT_T else None)):
                    stats['car_park'] += 1
    for k, v in scores.items():
        print('scores', k, len(v), np.percentile(v, [25, 50, 75, 90, 97]).round(1))

    # ------------------------------------------------------------ retouch: paint the cars out of the photo
    # on carriageways, kerbs and car parks: blobs that stand out from the asphalt around them (cars, their shadows,
    # markings), but nothing green (trees and bushes stay) and no large patch (a building's shadow stays)
    med = cv2.medianBlur(img, 31)
    dev = np.abs(img.astype(np.int16) - med.astype(np.int16)).max(2)
    greenish = cv2.dilate(green.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    lotmask = np.zeros(region.shape, np.uint8)
    for pg in lots:
        fill(lotmask, pg.buffer(0.5))
    # on car parks the cars stand close together and dark cars barely differ from the asphalt: a lower threshold,
    # and blobs may be large (cars joined by the stall lines); a car park has no building shadows to protect
    thr = np.where(lotmask > 0, 15, 22)
    cand = ((dev > thr) & ~greenish & (region > 0)).astype(np.uint8)
    cand = cv2.morphologyEx(cand, cv2.MORPH_OPEN, np.ones((2, 2), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(cand, 8)
    area = st[:, cv2.CC_STAT_AREA] * RES * RES
    inlot = np.zeros(n, bool)
    ys, xs = np.nonzero(lotmask)
    inlot[np.unique(lab[ys, xs])] = True
    ok = (area >= 0.4) & ((area <= 30) | (inlot & (area <= 600))); ok[0] = False
    m = (ok[lab]).astype(np.uint8) * 255
    m = cv2.dilate(m, np.ones((3, 3), np.uint8))
    m[greenish] = 0
    outimg = cv2.inpaint(img, np.where(lotmask > 0, 0, m).astype(np.uint8), 4, cv2.INPAINT_TELEA)
    # car parks: inpainting whole rows of cars smears; lay plain asphalt in the car park's own colour instead
    noise = rng.normal(0, 4.5, img.shape[:2]).astype(np.float32)
    noise = cv2.GaussianBlur(noise, (3, 3), 0) * 1.6
    for pg in lots:
        one = np.zeros(region.shape, np.uint8)
        fill(one, pg.buffer(0.5))
        sel = (one > 0) & (m > 0)
        if not sel.any():
            continue
        ref = (one > 0) & (m == 0) & ~greenish
        base = np.median(img[ref], 0) if ref.sum() > 50 else np.array([105, 105, 105])
        outimg[sel] = np.clip(base[None, :] + noise[sel][:, None], 0, 255).astype(np.uint8)
    # soften the seams of the filled patches
    edge = cv2.morphologyEx(m, cv2.MORPH_GRADIENT, np.ones((3, 3), np.uint8)) > 0
    blur = cv2.GaussianBlur(outimg, (5, 5), 0)
    outimg[edge] = blur[edge]
    Image.fromarray(outimg).save(os.path.join(out, 'ortho.jpg'), quality=88)
    stats['retouched_m2'] = round(float((m > 0).sum()) * RES * RES)

    json.dump({'cars': placed}, open(os.path.join(out, 'parked.json'), 'w'))
    print('parked', len(placed), dict(stats))


def _mid(p):
    i = len(p) // 2
    a = p[max(i - 1, 0)]; b = p[i]
    return (a + b) / 2


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
