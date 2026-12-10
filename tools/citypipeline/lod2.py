# LoD2 CityGML -> compact binary meshes (walls, roofs) in local coords
import sys, json, numpy as np, mapbox_earcut as ec
from lxml import etree
OX, OY, OZ = 400880.0, 5580100.0, 60.0
X0, X1, Y0, Y1 = 399750, 401750, 5578850, 5580650
NS = {'gml':'http://www.opengis.net/gml','bldg':'http://www.opengis.net/citygml/building/1.0'}
G='{http://www.opengis.net/gml}'; B='{http://www.opengis.net/citygml/building/1.0}'
out = {'wall':[], 'roof':[]}
def tri(ext, holes):
    P = np.vstack([ext]+holes)
    if len(P) < 3: return None
    n = np.zeros(3)
    for ring in [ext]:
        for i in range(len(ring)):
            a, b = ring[i], ring[(i+1)%len(ring)]
            n += [(a[1]-b[1])*(a[2]+b[2]), (a[2]-b[2])*(a[0]+b[0]), (a[0]-b[0])*(a[1]+b[1])]
    if np.linalg.norm(n) < 1e-9: return None
    n /= np.linalg.norm(n)
    ax = np.argmax(np.abs(n)); keep = [i for i in range(3) if i != ax]
    P2 = P[:, keep].astype(np.float64)
    rings = np.cumsum([len(ext)]+[len(h) for h in holes]).astype(np.uint32)
    idx = ec.triangulate_float64(P2, rings)
    if len(idx) == 0: return None
    return P, idx.reshape(-1,3), n
def ring_pts(r):
    pl = r.find('.//'+G+'posList')
    if pl is None: return None
    v = np.array(pl.text.split(), float).reshape(-1,3)
    if np.allclose(v[0], v[-1]): v = v[:-1]
    return v
bid = 0
for f in sys.argv[2:]:
    for ev, el in etree.iterparse(f, tag=B+'Building'):
        env = el.find('.//'+G+'posList')
        if env is not None:
            c = np.array(env.text.split()[:2], float)
            if not (X0 < c[0] < X1 and Y0 < c[1] < Y1):
                el.clear(); continue
        bid += 1
        zs=[float(t) for pl in el.iter(G+'posList') for t in pl.text.split()[2::3]]
        base_z=min(zs) if zs else 0.0
        for kind, tag in (('wall','WallSurface'),('roof','RoofSurface')):
            for s in el.iter(B+tag):
                for poly in s.iter(G+'Polygon'):
                    e = poly.find(G+'exterior'); 
                    if e is None: continue
                    ext = ring_pts(e)
                    if ext is None or len(ext) < 3: continue
                    holes = [h for h in (ring_pts(i) for i in poly.findall(G+'interior')) if h is not None and len(h)>=3]
                    r = tri(ext, holes)
                    if r is None: continue
                    P, I, n = r
                    out[kind].append((bid, P, I, n, base_z))
        el.clear()
        while el.getprevious() is not None: del el.getparent()[0]
print('buildings', bid)
meta = {}
for kind, items in out.items():
    pos=[]; nrm=[]; uv=[]; bids=[]; idx=[]; base=0
    for b, P, I, n, bz in items:
        L = P - [OX, OY, OZ]
        if kind == 'wall':
            # u along wall horizontal, v absolute height
            h = np.array([-n[1], n[0], 0.0]); hn = np.linalg.norm(h)
            h = h/hn if hn > 1e-6 else np.array([1.0,0,0])
            u = L @ h; v = P[:,2] - bz
            uvs = np.stack([u, v], 1)
        else:
            uvs = L[:, :2]
        pos.append(L); nrm.append(np.repeat([n], len(L), 0)); uv.append(uvs)
        bids.append(np.full(len(L), b)); idx.append(I + base); base += len(L)
    pos=np.vstack(pos).astype(np.float32); nrm=np.vstack(nrm).astype(np.float32)
    uv=np.vstack(uv).astype(np.float32); bids=np.concatenate(bids).astype(np.float32); idx=np.vstack(idx).astype(np.uint32)
    # convert to y-up: (x, z, -y)
    pos=(pos[:,[0,2,1]]*[1,1,-1]).astype(np.float32); nrm=(nrm[:,[0,2,1]]*[1,1,-1]).astype(np.float32)
    for nm, a in (('pos',pos),('nrm',nrm),('uv',uv),('bid',bids),('idx',idx)):
        a.tofile(f'{sys.argv[1]}/{kind}_{nm}.bin')
    meta[kind] = {'verts': len(pos), 'tris': len(idx)}
    print(kind, meta[kind])
json.dump(meta, open(f'{sys.argv[1]}/meta.json','w'))
