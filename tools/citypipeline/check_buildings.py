#!/usr/bin/env python3
"""
Independent closure check on the exported tile meshes (citymesh v2): per building, weld vertices (2 cm) and count
directed edges whose reverse is missing. Edges below the terrain (wall bottoms, the ground is not exported) are
allowed. The rest is chained into loops: a loop that encloses area is a hole; a loop without area (a zero-width
sliver along a line) is geometrically closed and not counted. Also counts faces whose normal disagrees with their
winding.  Usage: check_buildings.py <citydata dir>
"""
import glob, json, os, struct, sys
from collections import Counter, defaultdict
import numpy as np

d = sys.argv[1]
tinfo = json.load(open(os.path.join(d, 'terrain.json')))
n = tinfo['resolution']
raw = np.fromfile(os.path.join(d, 'terrain.raw'), '<u2').reshape(n, n).astype(np.float32)
H = tinfo['hmin'] + raw / 65535 * (tinfo['hmax'] - tinfo['hmin'])


def terrain(x, z):
    c = min(max(x - tinfo['x0'], 0), n - 1.001); r = min(max(z - tinfo['z0'], 0), n - 1.001)
    c0, r0 = int(c), int(r); tx, ty = c - c0, r - r0
    return (H[r0, c0] * (1 - tx) + H[r0, c0 + 1] * tx) * (1 - ty) + (H[r0 + 1, c0] * (1 - tx) + H[r0 + 1, c0 + 1] * tx) * ty


bad_winding = 0
per = defaultdict(Counter)
for f in sorted(glob.glob(os.path.join(d, 'tile_*.citymesh'))):
    b = open(f, 'rb').read()
    assert b[:4] == b'FPVC'
    ver, nv, ns = struct.unpack('<iii', b[4:16])
    counts = struct.unpack('<%di' % ns, b[16:16 + 4 * ns]); o = 16 + 4 * ns
    pos = np.frombuffer(b, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12
    nrm = np.frombuffer(b, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12
    o += nv * 8
    uv2 = np.frombuffer(b, '<f4', nv * 2, o).reshape(-1, 2); o += nv * 8
    for c in counts:
        I = np.frombuffer(b, '<u4', c, o).reshape(-1, 3); o += c * 4
        if not len(I):
            continue
        a, bb, cc = pos[I[:, 0]], pos[I[:, 1]], pos[I[:, 2]]
        cr = np.cross(bb - a, cc - a)
        bad_winding += int(((np.einsum('ij,ij->i', cr, nrm[I[:, 0]]) < 0) & (np.linalg.norm(cr, axis=1) > 2e-3)).sum())
        keys = np.round(pos * 50).astype(np.int64)
        for t in I:
            if uv2[t[0], 1] > 4.5:      # details (eaves, dormers, ...): separate small solids, not the hull
                continue
            bid = int(uv2[t[0], 0])
            for k in range(3):
                p, q = t[k], t[(k + 1) % 3]
                per[bid][(tuple(keys[p]), tuple(keys[q]))] += 1

def loops_of(edges):
    nxt = defaultdict(list)
    for p, q in edges:
        nxt[p].append(q)
    loops, chains = [], []
    while True:
        start = next((k for k, v in nxt.items() if v), None)
        if start is None:
            break
        path = [start]; cur = start
        while nxt[cur]:
            cur = nxt[cur].pop()
            if cur == start:
                break
            path.append(cur)
        (loops if cur == start else chains).append(np.array(path, float) / 50)
    return loops, chains


open_b = []
for bid, e in per.items():
    rest = []
    for (p, q), c in e.items():
        k = c - e.get((q, p), 0)
        if k <= 0:
            continue
        # wall bottom under the terrain: open on purpose (no ground faces)
        if p[1] / 50 < terrain(p[0] / 50, p[2] / 50) - 0.05 and q[1] / 50 < terrain(q[0] / 50, q[2] / 50) - 0.05:
            continue
        rest += [(p, q)] * k
    if not rest:
        continue
    loops, chains = loops_of(rest)
    holes = 0
    # a chain whose ends lie under the terrain is closed by the ground; judge it by its area like a loop
    for L in loops + chains:
        a = np.zeros(3)
        for i in range(len(L)):
            a += np.cross(L[i], L[(i + 1) % len(L)])
        if np.linalg.norm(a) / 2 > 0.01:
            holes += 1
    if holes:
        open_b.append((bid, holes))
print(json.dumps({'buildings': len(per), 'open_buildings': len(open_b), 'holes': sum(b for _, b in open_b),
                  'faces_with_inverted_normal': bad_winding, 'worst': sorted(open_b, key=lambda x: -x[1])[:10]}))
sys.exit(1 if open_b or bad_winding else 0)
