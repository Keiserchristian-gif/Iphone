# tree positions from nDSM (DOM-DGM) + orthophoto greenness + OSM trees; car paths from OSM
import numpy as np, tifffile, glob, json, sys
from PIL import Image
from pyproj import Transformer
Image.MAX_IMAGE_PIXELS=None
OX, OY, OZ = 400880.0, 5580100.0, 60.0
X0, X1, Y0, Y1 = 399750, 401750, 5578850, 5580650
def mosaic(pat):
    H = np.full((3000,3000), np.nan, np.float32)
    for f in glob.glob(pat):
        p=f.split('/')[-1].split('_'); tx,ty=int(p[2]),int(p[3])
        r0=(5581-ty-1)*1000; c0=(tx-399)*1000
        H[r0:r0+1000,c0:c0+1000]=tifffile.imread(f)
    return H
dgm=mosaic('geo/dgm1_*.tif'); dom=mosaic('geo/dom/dom1_*.tif')
nd = dom-dgm
ortho = np.asarray(Image.open('scene/ortho_full.jpg').resize((2000,1800)), np.float32)  # 1 m/px over bbox
rng=np.random.default_rng(7)
trees=[]
step=5
for yy in range(Y0+step, Y1-step, step):
    for xx in range(X0+step, X1-step, step):
        jx=xx+rng.uniform(-2,2); jy=yy+rng.uniform(-2,2)
        r=int(5581000-jy); c=int(jx-399000)
        h=nd[r,c]
        if not (3.0 < h < 35): continue
        oc=int(jx-X0); orow=int(Y1-jy)
        R,G,B_=ortho[orow,oc]
        exg=2*G-R-B_
        if exg < 12 or G < 45: continue
        # canopy local max-ish: reject if building-like flat (low local variance)
        win=nd[r-2:r+3,c-2:c+3]
        if np.nanstd(win) < 0.4: continue
        if dgm[r,c]-OZ < 2.0: continue
        trees.append([round(jx-OX,2), round(float(dgm[r,c])-OZ,2), round(-(jy-OY),2), round(float(h),1)])
print('trees', len(trees))
# OSM
d=json.load(open('geo/osm.json'))
t=Transformer.from_crs(4326,25832,always_xy=True)
nodes={e['id']:(e['lon'],e['lat']) for e in d['elements'] if e['type']=='node' and 'lon' in e}
def loc(lon,lat):
    x,y=t.transform(lon,lat); return x,y
def zat(x,y):
    r=int(5581000-y); c=int(x-399000)
    if 0<=r<3000 and 0<=c<3000 and not np.isnan(dgm[r,c]): return float(dgm[r,c])
    return OZ
roads=[]; cable=[]
for e in d['elements']:
    if e['type']!='way' or 'tags' not in e: continue
    tg=e['tags']
    pts=[loc(*nodes[n]) for n in e['nodes'] if n in nodes]
    pts=[(x,y) for x,y in pts if X0<x<X1 and Y0<y<Y1]
    if len(pts)<2: continue
    if tg.get('highway') in ('primary','secondary','tertiary','residential','unclassified','trunk') and tg.get('bridge')!='yes' and tg.get('tunnel')!='yes':
        roads.append({'lanes':int(tg.get('lanes','2').split(';')[0]) if tg.get('lanes','2').split(';')[0].isdigit() else 2,
                      'oneway':tg.get('oneway')=='yes','kind':tg['highway'],
                      'pts':[[round(x-OX,2), round(zat(x,y)-OZ,2), round(-(y-OY),2)] for x,y in pts]})
    if 'aerialway' in tg:
        cable.append({'name':tg.get('name',''),'pts':[[round(x-OX,2), round(zat(x,y)-OZ,2), round(-(y-OY),2)] for x,y in pts]})
print('roads',len(roads),'cable',len(cable),[c['name'] for c in cable])
json.dump({'trees':trees,'roads':roads,'cable':cable}, open('scene/features.json','w'))
