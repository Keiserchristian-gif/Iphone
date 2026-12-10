"""Water mask for the Unity import: OSM river and water areas (natural=water, not ponds/basins) rasterised onto
the terrain grid (terrain.json), 1 px = 1 m, PNG row 0 = north. The elevation model has no usable surface for the
Moselle (no laser returns from water, the gaps are interpolated as ramps), so the importer takes the rivers from here.
Usage: python3 water_mask.py <geo dir with osm.json> <out dir with terrain.json>"""
import json, os, sys
import numpy as np
from pyproj import Transformer
from PIL import Image, ImageDraw

geo, out = sys.argv[1], sys.argv[2]
d = json.load(open(os.path.join(geo, 'osm.json')))
city = json.load(open(os.path.join(out, 'city.json')))
ter = json.load(open(os.path.join(out, 'terrain.json')))
OX, OY = city['origin_epsg25832'][:2]
X0, Z0, S, N = ter['x0'], ter['z0'], ter['size'], ter['resolution']
tr = Transformer.from_crs(4326, 25832, always_xy=True)
nodes = {e['id']: tr.transform(e['lon'], e['lat']) for e in d['elements'] if e['type'] == 'node'}
ways = {e['id']: e for e in d['elements'] if e['type'] == 'way'}


def px(n):
    x, y = nodes[n]
    return (x - OX) - X0, (N - 1) - ((y - OY) - Z0)


def rings(ids):
    segs = [list(ways[w]['nodes']) for w in ids if w in ways]
    out = []
    while segs:
        r = segs.pop(0)
        grown = True
        while r[0] != r[-1] and grown:
            grown = False
            for i, s in enumerate(segs):
                if s[0] == r[-1]: r = r + s[1:]
                elif s[-1] == r[-1]: r = r + s[::-1][1:]
                elif s[-1] == r[0]: r = s + r[1:]
                elif s[0] == r[0]: r = s[::-1] + r[1:]
                else: continue
                segs.pop(i); grown = True; break
        out.append(r)
    return out


outer, inner = [], []
for e in d['elements']:
    tg = e.get('tags', {})
    if tg.get('natural') != 'water' and tg.get('waterway') != 'riverbank':
        continue
    if tg.get('water') in ('pond', 'basin'):
        continue
    if e['type'] == 'way':
        outer.append(e['nodes'])
    elif e['type'] == 'relation':
        outer += rings([m['ref'] for m in e['members'] if m['type'] == 'way' and m['role'] == 'outer'])
        inner += rings([m['ref'] for m in e['members'] if m['type'] == 'way' and m['role'] == 'inner'])
img = Image.new('L', (N, N), 0)
dr = ImageDraw.Draw(img)
for fill, rs in ((255, outer), (0, inner)):
    for r in rs:
        pts = [px(n) for n in r if n in nodes]
        if len(pts) > 2:
            dr.polygon(pts, fill=fill)
img.save(os.path.join(out, 'water_mask.png'), optimize=True)
print('water', round(np.asarray(img).mean() / 2.55, 1), '% of the area')
