"""Rheinseilbahn (Koblenz cable car) for the FPV Sim: stations and towers from OpenStreetMap, heights from the
official surface model.

    python3 seilbahn.py <geo dir> <citydata dir>

Reads the cable line from <citydata>/features.json ('cable', exported by export_unity.py from the OSM way
aerialway=gondola "Rheinseilbahn") and the station / pylon nodes from <geo>/osm_full.json. The rope height at each
tower comes from DOM1 (highest surface point within 4 m of the OSM node, minus the saddle), the ground from DGM1.
Writes <citydata>/seilbahn.json, which Editor/SeilbahnBuilder.cs turns into stations, towers, ropes and cabins.
"""
import glob
import json
import os
import re
import sys

import numpy as np
import tifffile

OX, OY, OZ = 400880.0, 5580100.0, 60.0
STATION_ROPE = 8.0      # rope above the station floor, m (DOM: station roofs about 11 m above ground)
SADDLE = 1.0            # top of a tower above its rope saddles, m


def load(pattern):
    tiles = {}
    for f in glob.glob(pattern):
        m = re.search(r'_(\d{3})_(\d{4})_', os.path.basename(f))
        tiles[(int(m[1]), int(m[2]))] = tifffile.imread(f)
    return tiles


def sample(tiles, x, z):
    e, n = x + OX, z + OY
    k = (int(e // 1000), int(n // 1000))
    a = tiles.get(k)
    if a is None:
        return None
    r = int(999 - (n - k[1] * 1000))
    c = int(e - k[0] * 1000)
    return float(a[r, c]) - OZ


def main(geo, out):
    feats = json.load(open(os.path.join(out, 'features.json')))
    cable = [c for c in feats.get('cable', []) if c['name'] == 'Rheinseilbahn']
    if not cable:
        print('no Rheinseilbahn in features.json')
        return
    pts = cable[0]['pts']
    dom = load(os.path.join(geo, 'dom', '*.tif'))
    dgm = load(os.path.join(geo, 'dgm1_*.tif'))
    points = []
    for i, (x, _, z) in enumerate(pts):
        ground = sample(dgm, x, z)
        station = i == 0 or i == len(pts) - 1
        if station:
            rope = ground + STATION_ROPE
            top = rope + 3.0
        else:
            top = max(sample(dom, x + dx, z + dz) or ground for dx in range(-4, 5) for dz in range(-4, 5))
            rope = top - SADDLE
        points.append({'kind': 'station' if station else 'pylon', 'x': round(x, 2), 'z': round(z, 2),
                       'ground': round(ground, 2), 'rope': round(rope, 2), 'top': round(top, 2)})
        print(points[-1])
    json.dump({'name': 'Rheinseilbahn', 'points': points,
               'source': 'OpenStreetMap (aerialway), DOM1/DGM1 LVermGeo RP'},
              open(os.path.join(out, 'seilbahn.json'), 'w'), indent=1)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
