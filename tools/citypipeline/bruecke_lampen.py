#!/usr/bin/env python3
"""Lamps on the Europabruecke (bridge_32): OSM has none up there, so the bridge was dark at night.

Run after streets.py:  python3 tools/citypipeline/bruecke_lampen.py data/citydata

Reads the deck from bridge_32.citymesh (the road, kerb and sidewalk faces that look up), and puts a tall bridge lamp
(prop kind 15, 'lamp_bridge') on alternating edges every 24 m, 1 m inside the deck's edge, its arm turned over the
carriageway. Props on the deck rectangle that are ordinary lamps (kinds 0, 1) are dropped first, so a second run gives
the same file. Prop record: [kind, x, z, yaw, deck 1]; Unity puts a deck prop on the deck's surface.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np

BRIDGE = 32
LAMP = 15
Z0, Z1, STEP = -212.0, 296.0, 24.0


def load(path):
    import gzip, struct
    raw = open(path, 'rb').read()
    if raw[:2] == b'\x1f\x8b':
        raw = gzip.decompress(raw)
    ver, nv, ns = struct.unpack('<iii', raw[4:16])
    o = 16
    counts = struct.unpack('<%di' % ns, raw[o:o + 4 * ns]); o += 4 * ns
    pos = np.frombuffer(raw, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12
    nrm = np.frombuffer(raw, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12
    o += nv * 8 * (2 if ver >= 2 else 1)
    subs = []
    for c in counts:
        subs.append(np.frombuffer(raw, '<u4', c, o).reshape(-1, 3)); o += c * 4
    return pos, nrm, subs


def main(cd):
    path = os.path.join(cd, 'streets.json')
    d = json.load(open(path))
    names = d['subs']
    pos, nrm, subs = load(os.path.join(cd, 'bridge_%d.citymesh' % BRIDGE))
    use = np.zeros(len(pos), bool)
    for nm in ('asphalt', 'sidewalk', 'kerb'):
        t = subs[names.index(nm)]
        if len(t):
            use[np.unique(t)] = True
    use &= nrm[:, 1] > 0.9
    p = pos[use]
    d['prop_types']['lamp_bridge'] = LAMP
    # drop ordinary lamps on the deck rectangle (and earlier results of this script)
    xs0, xs1 = p[:, 0].min() - 1.0, p[:, 0].max() + 1.0
    zs0, zs1 = p[:, 2].min() - 1.0, p[:, 2].max() + 1.0
    keep = [q for q in d['props'] if not (q[0] in (0, 1, LAMP) and xs0 < q[1] < xs1 and zs0 < q[2] < zs1 and q[4] == 1)]
    new = []
    side = 1
    z = Z0
    while z <= Z1:
        m = np.abs(p[:, 2] - z) < 4.0
        if m.sum() > 20:
            lo, hi = float(p[m, 0].min()), float(p[m, 0].max())
            x = lo + 1.0 if side > 0 else hi - 1.0
            yaw = 90.0 if side > 0 else -90.0          # the arm points over the carriageway
            new.append([LAMP, round(x, 2), round(z, 2), yaw, 1])
            side = -side
        z += STEP
    d['props'] = keep + new
    json.dump(d, open(path, 'w'))
    print('Europabruecke: %d Lampen gesetzt' % len(new))


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else 'data/citydata')
